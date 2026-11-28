using System.Diagnostics;
using System.Net;

namespace NetPulse
{
    // One connection NetPulse can use: the Windows adapter name, the name shown in the UI, and
    // its place in the ranking (0 = primary, the one NetPulse prefers whenever it's healthy).
    internal sealed record Link(string Adapter, string Label, int Rank);

    internal enum MonitorMode { GameServer, Vpn }

    // Everything one monitoring session runs with. It's fixed for the session; settings changed
    // while monitoring apply the next time it starts.
    internal sealed record MonitorOptions
    {
        public required MonitorMode Mode { get; init; }
        public required IReadOnlyList<string> Targets { get; init; }
        public required IReadOnlyList<Link> Links { get; init; }   // ranked: Links[0] is the primary
        public int Threshold { get; init; } = 50;
        public double IntervalSeconds { get; init; } = 1;
        public int MaxFailures { get; init; } = 3;                  // VPN mode: checks in a row to switch
        public int StableChecks { get; init; } = 3;                 // good checks before a higher-ranked link takes back over
        public int ReturnMarginMs { get; init; }                    // how far under the threshold "good" has to be to take back over
        public int SwitchMarginMs { get; init; } = 10;              // how much faster another link must be to count as faster
        public int PingsPerCheck { get; init; } = 1;
        public ProbeMethod Method { get; init; } = ProbeMethod.Icmp;
        public int TcpPort { get; init; } = 443;
    }

    internal sealed record LinkStatus(Link Link, bool Up, PingResult Ping);

    // Everything the UI needs from one check.
    internal sealed record MonitorSnapshot(IReadOnlyList<LinkStatus> Links, Link Active, int Threshold, MonitorMode Mode, Link? Held)
    {
        public LinkStatus StatusOf(Link link) => Links.First(s => s.Link == link);
        public LinkStatus ActiveStatus => StatusOf(Active);
    }

    internal sealed record SwitchEvent(DateTime Time, Link? From, Link To, string Reason, bool Manual);

    // The monitoring loop for both modes. Each check resolves the targets, tests every link from
    // its own address at the same time, then lets the mode's rules decide whether to switch.
    //
    // Game-server mode: the active link fails over after MaxFailures bad checks (straight away if
    // its adapter goes down), but only to a link that's actually doing better. A higher-ranked
    // link takes back over once it has been good for StableChecks checks in a row.
    //
    // VPN mode: every check pings a test address from every link, outside the VPN, and keeps the
    // VPN on whichever link is faster. VPN firewalls block everything outside the tunnel, even for
    // apps excluded from it (ProtonVPN blocks their pings), but traffic to an IP address excluded
    // in the VPN's split tunnelling is let through for any app and over any link, so that's what
    // NetPulse tests. The tunnel moves once another link has been at least SwitchMarginMs faster
    // for MaxFailures checks in a row, which includes the current link not replying.
    //
    // Runs on the UI thread (every await comes back to it), so its state needs no locking and the
    // UI can call RequestSwitch / ResumeAutomatic directly.
    internal sealed class LinkMonitor
    {
        private const int VpnDetectionSeconds = 10;
        private const int FollowVpnGraceSeconds = 30;

        private readonly MonitorOptions options;
        private readonly IReadOnlyList<Link> links;
        private readonly LinkSwitcher switcher;
        private readonly List<TargetResolver> resolvers;
        // Game-server mode: good checks in a row for each higher-ranked link.
        // VPN mode: checks in a row where each other link was faster.
        private readonly Dictionary<Link, int> streaks = new();
        private Link active;
        private Link? held;
        private Link? requested;
        private int failureCount;
        private bool warnedBlocked;
        private bool warnedNoBetterLink;
        private DateTime nextDetection = DateTime.MinValue;
        private DateTime followVpnAfter = DateTime.MinValue;
        private TaskCompletionSource wake = NewWake();

        public LinkMonitor(MonitorOptions options)
        {
            this.options = options;
            links = options.Links.OrderBy(l => l.Rank).ToList();
            active = links[0];
            switcher = new LinkSwitcher((message, level) => Log(message, level));
            resolvers = options.Targets.Select(target => new TargetResolver(target, message => Log(message, LogLevel.Warn))).ToList();
        }

        // message, level, verbose (an every-check detail that quiet logging leaves out)
        public event Action<string, LogLevel, bool>? Logged;
        public event Action<MonitorSnapshot>? Checked;
        public event Action<SwitchEvent>? Switched;
        public event Action<string, string, ToolTipIcon>? Notified;

        public IReadOnlyList<Link> Links => links;
        public Link Active => active;
        public Link? Held => held;
        private bool VpnMode => options.Mode == MonitorMode.Vpn;

        // Moves to the given link at the start of the next check (which is brought forward), and
        // stays there until ResumeAutomatic, unless that link stops working.
        public void RequestSwitch(Link link)
        {
            requested = links.FirstOrDefault(l => l.Adapter == link.Adapter);
            wake.TrySetResult();
        }

        public void ResumeAutomatic()
        {
            if (held != null)
            {
                held = null;
                streaks.Clear();
                Log("Automatic switching resumed.", LogLevel.Info);
            }
        }

        public async Task RunAsync(CancellationToken token)
        {
            int timeout = Math.Max(1000, options.Threshold * 2);
            var probe = new ProbeSettings(options.Method, options.TcpPort, options.PingsPerCheck, timeout);
            long interval = (long)(Math.Max(0.1, options.IntervalSeconds) * Stopwatch.Frequency);

            try
            {
                await StartAsync();

                long next = Stopwatch.GetTimestamp();
                while (!token.IsCancellationRequested)
                {
                    next += interval;
                    try
                    {
                        await CheckAsync(probe, token);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Log($"Error: {ex.Message}", LogLevel.Error);
                    }

                    // Checks start on a fixed rhythm however long each one took, so a slow check
                    // (a dead link waits out its timeout) doesn't stretch the gap to the next. One
                    // that overran starts the next straight away instead of trying to catch up.
                    // A manual switch request wakes the loop early.
                    long now = Stopwatch.GetTimestamp();
                    if (next < now)
                    {
                        next = now;
                    }
                    var delay = Task.Delay(Stopwatch.GetElapsedTime(now, next), token);
                    await Task.WhenAny(delay, wake.Task);
                    if (wake.Task.IsCompleted)
                    {
                        wake = NewWake();
                        next = Stopwatch.GetTimestamp();
                    }
                    if (token.IsCancellationRequested)
                    {
                        break;
                    }
                }
            }
            finally
            {
                await switcher.RestoreAutomaticAsync(links.Select(l => l.Adapter));
            }
        }

        private async Task StartAsync()
        {
            Link? tunnel = null;
            if (VpnMode)
            {
                tunnel = await FindTunnelLinkAsync();
                nextDetection = DateTime.UtcNow.AddSeconds(VpnDetectionSeconds);
            }
            active = tunnel ?? links.FirstOrDefault(l => AdapterSnapshot.IsUp(l.Adapter)) ?? links[0];
            await switcher.PreferAsync(active, links);

            string targets = string.Join(", ", options.Targets);
            if (VpnMode)
            {
                Log($"VPN mode started. The VPN is {(tunnel != null ? "on" : "assumed to be on")} {active.Label}. " +
                    $"Every link pings {targets} outside the VPN; the VPN moves after {options.MaxFailures} checks in a row " +
                    $"where another link is at least {Math.Max(options.SwitchMarginMs, 1)} ms faster.", LogLevel.Info);
            }
            else
            {
                string ranking = string.Join(" → ", links.Select(l => l.Label));
                Log($"Monitoring started on {active.Label} (order: {ranking}), testing {targets}.", LogLevel.Info);
            }
            Switched?.Invoke(new SwitchEvent(DateTime.Now, null, active, "Monitoring started.", false));
        }

        private async Task CheckAsync(ProbeSettings probe, CancellationToken token)
        {
            if (VpnMode && DateTime.UtcNow >= nextDetection)
            {
                await FollowVpnAsync();
            }
            if (requested is { } choice)
            {
                requested = null;
                await ApplyManualChoiceAsync(choice);
            }

            var targets = await ResolveTargetsAsync(token);
            var results = await Task.WhenAll(links.Select(link => AdapterSnapshot.IsUp(link.Adapter)
                ? LinkProbe.ProbeAsync(link.Adapter, targets, probe)
                : Task.FromResult(PingResult.Failed)));
            var statuses = links.Select((link, i) => new LinkStatus(link, AdapterSnapshot.IsUp(link.Adapter), results[i])).ToList();

            if (!warnedBlocked && statuses.Any(s => s.Ping.Blocked))
            {
                warnedBlocked = true;
                WarnBlocked();
            }

            if (VpnMode)
            {
                await EvaluateVpnAsync(statuses);
            }
            else
            {
                await EvaluateGameServerAsync(statuses);
            }

            Checked?.Invoke(new MonitorSnapshot(statuses, active, options.Threshold, options.Mode, held));
        }

        // Every target that has an address; a target whose first lookup fails is skipped for this
        // check, and the check only fails when none of them resolve.
        private async Task<List<IPAddress>> ResolveTargetsAsync(CancellationToken token)
        {
            var addresses = new List<IPAddress>();
            Exception? lastError = null;
            foreach (var resolver in resolvers)
            {
                try
                {
                    addresses.Add(await resolver.GetAsync(token));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lastError = ex;
                }
            }
            if (addresses.Count == 0)
            {
                throw lastError ?? new InvalidOperationException("No server to test.");
            }
            return addresses;
        }

        // ---------------------------------------------------------------- Game-server mode

        private async Task EvaluateGameServerAsync(List<LinkStatus> statuses)
        {
            var current = statuses.First(s => s.Link == active);
            int threshold = options.Threshold;

            if (IsGood(current.Ping))
            {
                failureCount = 0;
                warnedNoBetterLink = false;
                Log($"Using {active.Label}: {current.Ping.Format()}", LogLevel.Good, verbose: true);
            }
            else if (current.Ping.Blocked)
            {
                // A blocked test says nothing about the link, so it never counts toward a switch.
                Log($"Couldn't test {active.Label}: the test was blocked on this PC.", LogLevel.Warn, verbose: true);
            }
            else
            {
                // A downed adapter switches right away; a bad check counts toward MaxFailures.
                // The count stops at MaxFailures, so once a better link appears it switches at once.
                failureCount = current.Up ? Math.Min(failureCount + 1, options.MaxFailures) : options.MaxFailures;
                Log(current.Up
                    ? $"{active.Label} issue ({failureCount}/{options.MaxFailures}): {current.Ping.Format()}"
                    : $"{active.Label} adapter is down.", LogLevel.Warn);

                if (failureCount >= options.MaxFailures)
                {
                    if (BestAlternative(statuses, current) is { } better)
                    {
                        string reason = !current.Up
                            ? $"{active.Label} adapter went down."
                            : current.Ping.Success
                                ? $"{active.Label} ping was {current.Ping.RoundtripTime} ms, over the {threshold} ms limit; {better.Link.Label} is {better.Ping.Format()}."
                                : $"{active.Label} stopped replying; {better.Link.Label} is {better.Ping.Format()}.";
                        if (held != null)
                        {
                            held = null;
                            reason += " Your manual choice was released.";
                        }
                        await SwitchToAsync(better.Link, reason, ToolTipIcon.Warning);
                        return;
                    }

                    // Switching to a link that's down or slower would only make things worse.
                    string others = string.Join(", ", statuses.Where(s => s.Link != active)
                        .Select(s => $"{s.Link.Label} {(s.Up ? s.Ping.Format() : "down")}"));
                    Log($"Staying on {active.Label}: no other link is doing any better ({others}).", LogLevel.Warn);
                    if (!warnedNoBetterLink)
                    {
                        warnedNoBetterLink = true;
                        Notified?.Invoke("All connections are struggling",
                            $"{active.Label} is failing, but no other connection is doing better, so NetPulse is staying on {active.Label}.",
                            ToolTipIcon.Warning);
                    }
                }
            }

            if (held != null)
            {
                return; // A manual choice stays put while it works.
            }

            // A higher-ranked link takes back over once it has been good for StableChecks checks in a
            // row. "Good" here can be stricter than the threshold (ReturnMarginMs under it), so a link
            // hovering right at the limit doesn't flip back and forth.
            int returnLimit = Math.Max(1, threshold - options.ReturnMarginMs);
            Link? promote = null;
            foreach (var status in statuses.Where(s => s.Link.Rank < active.Rank))
            {
                bool stable = status.Up && status.Ping.Success && status.Ping.RoundtripTime <= returnLimit;
                int streak = stable ? streaks.GetValueOrDefault(status.Link) + 1 : 0;
                streaks[status.Link] = streak;
                if (stable)
                {
                    Log($"{status.Link.Label} check ({Math.Min(streak, options.StableChecks)}/{options.StableChecks}): {status.Ping.Format()}", LogLevel.Info);
                }
                else
                {
                    Log(status.Up ? $"{status.Link.Label} is: {status.Ping.Format()}" : $"{status.Link.Label} adapter is down.", LogLevel.Warn, verbose: true);
                }
                if (promote == null && streak >= options.StableChecks)
                {
                    promote = status.Link;
                }
            }
            if (promote != null)
            {
                await SwitchToAsync(promote, $"{promote.Label} was stable for {options.StableChecks} checks in a row.", ToolTipIcon.Info);
            }
        }

        private bool IsGood(PingResult ping) => ping.Success && ping.RoundtripTime <= options.Threshold;

        // The link to fail over to: the highest-ranked one that's good, or failing that the fastest
        // one that replies, as long as it beats the current link (any reply beats none; when both
        // reply it has to be SwitchMarginMs faster, so two struggling links don't swap every few checks).
        private LinkStatus? BestAlternative(List<LinkStatus> statuses, LinkStatus current)
        {
            var candidates = statuses.Where(s => s.Link != current.Link && s.Up && s.Ping.Success).ToList();
            var good = candidates.Where(s => IsGood(s.Ping)).OrderBy(s => s.Link.Rank).FirstOrDefault();
            if (good != null)
            {
                return good;
            }
            var fastest = candidates.OrderBy(s => s.Ping.RoundtripTime).ThenBy(s => s.Link.Rank).FirstOrDefault();
            if (fastest == null)
            {
                return null;
            }
            if (!current.Ping.Success || fastest.Ping.RoundtripTime + Math.Max(1, options.SwitchMarginMs) <= current.Ping.RoundtripTime)
            {
                return fastest;
            }
            return null;
        }

        // ---------------------------------------------------------------- VPN mode

        private async Task EvaluateVpnAsync(List<LinkStatus> statuses)
        {
            var current = statuses.First(s => s.Link == active);
            int margin = Math.Max(options.SwitchMarginMs, 1);
            bool anyFaster = false;

            foreach (var other in statuses.Where(s => s.Link != active))
            {
                // A blocked test says nothing about the link, so it never counts either way.
                bool faster = other.Ping.Success && !current.Ping.Blocked
                    && (!current.Ping.Success || current.Ping.RoundtripTime - other.Ping.RoundtripTime >= margin);
                int streak = faster ? streaks.GetValueOrDefault(other.Link) + 1 : 0;
                streaks[other.Link] = streak;
                if (faster)
                {
                    anyFaster = true;
                    Log($"{other.Link.Label} is faster ({Math.Min(streak, options.MaxFailures)}/{options.MaxFailures}): " +
                        $"{other.Ping.Format()} vs {current.Ping.Format()} on {active.Label}", LogLevel.Warn);
                }
            }
            if (!anyFaster)
            {
                string others = string.Join(" · ", statuses.Where(s => s.Link != active).Select(s => $"{s.Link.Label}: {s.Ping.Format()}"));
                Log($"VPN on {active.Label}: {current.Ping.Format()} · {others}",
                    current.Ping.Success ? LogLevel.Good : LogLevel.Warn, verbose: current.Ping.Success);
            }

            // A manual choice is only left when it stops replying.
            if (held != null && (current.Ping.Success || current.Ping.Blocked))
            {
                return;
            }

            var ready = statuses
                .Where(s => s.Link != active && streaks.GetValueOrDefault(s.Link) >= options.MaxFailures)
                .OrderBy(s => s.Ping.RoundtripTime)
                .FirstOrDefault();
            if (ready != null)
            {
                string reason = current.Ping.Success
                    ? $"{ready.Link.Label} pinged in {ready.Ping.RoundtripTime} ms, {active.Label} took {current.Ping.RoundtripTime} ms."
                    : $"{active.Label} stopped replying.";
                if (held != null)
                {
                    held = null;
                    reason += " Your manual choice was released.";
                }
                await SwitchToAsync(ready.Link, reason, ToolTipIcon.Info);
            }
        }

        // The VPN can also move by itself, e.g. when it reconnects after a drop. Follow it, except
        // just after a switch while the VPN is still reconnecting.
        private async Task FollowVpnAsync()
        {
            nextDetection = DateTime.UtcNow.AddSeconds(VpnDetectionSeconds);
            if (await FindTunnelLinkAsync() is { } movedTo && movedTo != active && DateTime.UtcNow >= followVpnAfter)
            {
                var from = active;
                active = movedTo;
                held = null;
                streaks.Clear();
                await switcher.PreferAsync(active, links);
                Log($"The VPN is now running over {active.Label}; following it.", LogLevel.Info);
                Switched?.Invoke(new SwitchEvent(DateTime.Now, from, active, "The VPN moved by itself.", false));
            }
        }

        // Detection reads Windows' connection table, so it runs off the UI thread and only every
        // few seconds.
        private async Task<Link?> FindTunnelLinkAsync()
        {
            try
            {
                return await Task.Run(() => VpnDetector.FindTunnelLink(links));
            }
            catch (Exception ex)
            {
                Log($"Failed to read the VPN's connection: {ex.Message}", LogLevel.Error);
                return null;
            }
        }

        // ---------------------------------------------------------------- Switching

        private async Task ApplyManualChoiceAsync(Link choice)
        {
            held = choice;
            if (choice == active)
            {
                Log($"Staying on {choice.Label} until you resume automatic switching (or it stops working).", LogLevel.Info);
                return;
            }
            await SwitchToAsync(choice, "You picked it.", ToolTipIcon.Info, manual: true);
            Log($"Holding {choice.Label} until you resume automatic switching (or it stops working).", LogLevel.Info);
        }

        private async Task SwitchToAsync(Link to, string reason, ToolTipIcon icon, bool manual = false)
        {
            var from = active;
            active = to;
            failureCount = 0;
            warnedNoBetterLink = false;
            streaks.Clear();

            if (VpnMode)
            {
                await switcher.MoveTunnelAsync(from, to, links);
                followVpnAfter = DateTime.UtcNow.AddSeconds(FollowVpnGraceSeconds);
                nextDetection = DateTime.UtcNow.AddSeconds(5);
                Log($"Switched the VPN to {to.Label}", LogLevel.Switch);
                Notified?.Invoke($"VPN moved to {to.Label}", reason, icon);
            }
            else
            {
                await switcher.PreferAsync(to, links);
                Log($"Switched to {to.Label}", LogLevel.Switch);
                Notified?.Invoke(to.Rank == 0 ? $"Back on {to.Label}" : $"Switched to {to.Label}", reason, icon);
            }
            Switched?.Invoke(new SwitchEvent(DateTime.Now, from, to, reason, manual));
        }

        // ---------------------------------------------------------------- Messages

        private void WarnBlocked()
        {
            string targets = string.Join(", ", options.Targets);
            if (VpnMode)
            {
                Log($"Pings to {targets} are being blocked outside the VPN, so NetPulse can't compare your connections. " +
                    "Exclude that address from the VPN, then restart monitoring. In ProtonVPN: Settings → Split tunneling → " +
                    $"Standard mode → IP addresses → add {targets}.", LogLevel.Warn);
                Notified?.Invoke("NetPulse can't test your connections",
                    $"Exclude {targets} from your VPN (split tunnelling IP addresses). The NetPulse log has details.", ToolTipIcon.Warning);
            }
            else
            {
                string exe = Environment.ProcessPath ?? "NetPulse.exe";
                Log("NetPulse's tests are being blocked on this PC, so it can't tell whether a connection works. " +
                    "A VPN's firewall or kill switch does this. Exclude NetPulse from the VPN, then restart monitoring. " +
                    $"In ProtonVPN: Settings → Split tunneling → Standard mode → add {exe}. " +
                    "ProtonVPN blocks these pings even for excluded apps, so with ProtonVPN use VPN mode instead.", LogLevel.Warn);
                Notified?.Invoke("NetPulse can't test your connections",
                    "Its tests are blocked, probably by your VPN. The NetPulse log says how to fix it.", ToolTipIcon.Warning);
            }
        }

        private void Log(string message, LogLevel level, bool verbose = false) => Logged?.Invoke(message, level, verbose);

        private static TaskCompletionSource NewWake() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
