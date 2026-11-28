using System.Diagnostics;
using System.Net;

namespace NetPulse
{
    internal enum LogLevel { Info, Good, Warn, Switch, Error }

    // Steers traffic between links by route priority instead of disabling adapters, so idle links
    // stay connected and can still be probed. Lower metric = preferred route: the active link gets
    // PreferredMetric and the others get FallbackMetric upwards in their ranked order, so if the
    // active link drops out entirely Windows falls back to the next-ranked one by itself.
    //
    // Everything goes through RouteControl's native calls first. If one fails (an unexpected
    // Windows version, say), that step is redone with PowerShell, which is slower but has the
    // same effect.
    internal sealed class LinkSwitcher
    {
        private const int PreferredMetric = 5;
        private const int FallbackMetric = 50;

        private readonly Action<string, LogLevel> log;
        private bool reportedNativeFailure;

        public LinkSwitcher(Action<string, LogLevel> log) => this.log = log;

        public Task PreferAsync(Link preferred, IReadOnlyList<Link> links) =>
            ApplyMetricsAsync(MetricsFor(preferred, links), T("Switcher.ActionPrefer"));

        public Task RestoreAutomaticAsync(IEnumerable<string> adapters) =>
            ApplyMetricsAsync(adapters.Select(adapter => (adapter, (int?)null)).ToList(), T("Switcher.ActionRestore"));

        private static List<(string Adapter, int? Metric)> MetricsFor(Link preferred, IReadOnlyList<Link> links)
        {
            var metrics = new List<(string, int?)> { (preferred.Adapter, PreferredMetric) };
            int next = FallbackMetric;
            foreach (var link in links.OrderBy(l => l.Rank).Where(l => l != preferred))
            {
                metrics.Add((link.Adapter, next++));
            }
            return metrics;
        }

        // Each adapter is changed on its own, so one missing adapter (say, the tether was
        // unplugged) can't leave another stuck on a manual metric.
        private async Task ApplyMetricsAsync(List<(string Adapter, int? Metric)> metrics, string action)
        {
            var failed = await Task.Run(() =>
            {
                var leftover = new List<(string Adapter, int? Metric, string Error)>();
                foreach (var (adapter, metric) in metrics)
                {
                    try
                    {
                        RouteControl.SetInterfaceMetric(adapter, metric);
                    }
                    catch (Exception ex)
                    {
                        leftover.Add((adapter, metric, ex.Message));
                    }
                }
                return leftover;
            });
            if (failed.Count == 0)
            {
                return;
            }

            ReportNativeFailure(failed[0].Error);
            string script = EachIndependently(failed.Select(f => f.Metric is int value
                ? $"Set-NetIPInterface -InterfaceAlias {Quote(f.Adapter)} -InterfaceMetric {value}"
                : $"Set-NetIPInterface -InterfaceAlias {Quote(f.Adapter)} -AutomaticMetric Enabled"));
            await RunPowerShellAsync(script, action);
        }

        // Moves the VPN tunnel from one link to the other, as fast as possible, since the game is
        // cut off until the VPN has reconnected. The new link becomes preferred, the VPN's pinned
        // routes move to it (see RouteControl.MovePinnedRoutes), then the VPN client's own TCP
        // connections from the old link to those addresses are reset (and only those: excluded
        // apps keep theirs), so the client reconnects over the new link straight away.
        public async Task MoveTunnelAsync(Link from, Link to, IReadOnlyList<Link> links)
        {
            await PreferAsync(to, links);

            RouteControl.MoveOutcome outcome;
            List<IPAddress> moved;
            try
            {
                (outcome, moved) = await Task.Run(() => RouteControl.MovePinnedRoutes(from.Adapter, to.Adapter));
            }
            catch (Exception ex)
            {
                ReportNativeFailure(ex.Message);
                (outcome, moved) = await MovePinnedRoutesWithPowerShellAsync(from, to);
            }

            if (outcome == RouteControl.MoveOutcome.NoGatewayFrom)
            {
                // The old link dropped out completely, taking its routes with it; the VPN client
                // re-pins to the remaining link by itself.
                log(T("Switcher.NoGatewayFrom", ("from", from.Label), ("to", to.Label)), LogLevel.Info);
                return;
            }
            if (outcome == RouteControl.MoveOutcome.NoGatewayTo)
            {
                log(T("Switcher.NoGatewayTo", ("to", to.Label)), LogLevel.Warn);
                return;
            }
            foreach (var address in moved)
            {
                log(T("Switcher.MovedRoute", ("address", address), ("from", from.Label), ("to", to.Label)), LogLevel.Info);
            }
            if (moved.Count == 0)
            {
                log(T("Switcher.NoRoute", ("from", from.Label)), LogLevel.Info);
                return;
            }

            var (reset, names) = await Task.Run(() => VpnDetector.ResetVpnConnections(from, moved.ToHashSet()));
            log(reset > 0
                ? T("Switcher.Reset", ("count", reset), ("names", names), ("from", from.Label), ("to", to.Label))
                : T("Switcher.NothingToReset", ("from", from.Label)),
                reset > 0 ? LogLevel.Info : LogLevel.Warn);
        }

        private async Task<(RouteControl.MoveOutcome, List<IPAddress>)> MovePinnedRoutesWithPowerShellAsync(Link from, Link to)
        {
            string script =
                $"$from = {Quote(from.Adapter)}; $to = {Quote(to.Adapter)}; " +
                "$gwFrom = Get-NetRoute -InterfaceAlias $from -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Sort-Object RouteMetric | Select-Object -First 1 -ExpandProperty NextHop; " +
                "$gwTo = Get-NetRoute -InterfaceAlias $to -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Sort-Object RouteMetric | Select-Object -First 1 -ExpandProperty NextHop; " +
                "if (-not $gwFrom) { Write-Output 'NOGATEWAY-FROM'; exit 0 }; " +
                "if (-not $gwTo) { Write-Output 'NOGATEWAY-TO'; exit 0 }; " +
                "@(Get-NetRoute -InterfaceAlias $from -AddressFamily IPv4 -ErrorAction SilentlyContinue) | " +
                "Where-Object { $_.DestinationPrefix -like '*/32' -and $_.NextHop -eq $gwFrom } | ForEach-Object { " +
                "$prefix = $_.DestinationPrefix; $metric = $_.RouteMetric; $_ | Remove-NetRoute -Confirm:$false; " +
                "if (-not (Get-NetRoute -InterfaceAlias $to -DestinationPrefix $prefix -ErrorAction SilentlyContinue)) { " +
                "New-NetRoute -InterfaceAlias $to -DestinationPrefix $prefix -NextHop $gwTo -RouteMetric $metric -PolicyStore ActiveStore | Out-Null }; " +
                "Write-Output \"MOVED $prefix\" }";

            string output = await RunPowerShellAsync(script, T("Switcher.ActionMove", ("to", to.Label)));
            var lines = output.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
            if (lines.Contains("NOGATEWAY-FROM"))
            {
                return (RouteControl.MoveOutcome.NoGatewayFrom, new List<IPAddress>());
            }
            if (lines.Contains("NOGATEWAY-TO"))
            {
                return (RouteControl.MoveOutcome.NoGatewayTo, new List<IPAddress>());
            }
            var moved = new List<IPAddress>();
            foreach (var line in lines.Where(entry => entry.StartsWith("MOVED ", StringComparison.Ordinal)))
            {
                if (IPAddress.TryParse(line["MOVED ".Length..].Split('/')[0], out var address))
                {
                    moved.Add(address);
                }
            }
            return (RouteControl.MoveOutcome.Moved, moved);
        }

        private void ReportNativeFailure(string error)
        {
            if (!reportedNativeFailure)
            {
                reportedNativeFailure = true;
                log(T("Switcher.UsingPowerShell", ("error", error)), LogLevel.Warn);
            }
        }

        // Runs every command even if an earlier one fails; then reports the failure.
        private static string EachIndependently(IEnumerable<string> commands) =>
            "$failed = $false; " +
            string.Join("; ", commands.Select(command =>
                $"try {{ {command} }} catch {{ [Console]::Error.WriteLine($_.Exception.Message); $failed = $true }}")) +
            "; if ($failed) { exit 1 }";

        private static string Quote(string value) => "'" + value.Replace("'", "''") + "'";

        // Runs a PowerShell script elevated (NetPulse itself runs as admin) and returns its output.
        // Failures are logged and return an empty string.
        private async Task<string> RunPowerShellAsync(string script, string action)
        {
            try
            {
                var startInfo = new ProcessStartInfo("powershell.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                startInfo.ArgumentList.Add("-NoProfile");
                startInfo.ArgumentList.Add("-NonInteractive");
                startInfo.ArgumentList.Add("-Command");
                startInfo.ArgumentList.Add("$ErrorActionPreference = 'Stop'; " + script);

                using var process = Process.Start(startInfo)
                    ?? throw new InvalidOperationException(T("Errors.NoPowerShell"));
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();
                string output = await stdout;
                string error = (await stderr).Trim();

                if (process.ExitCode != 0)
                {
                    string firstLine = error.Split('\n').FirstOrDefault()?.Trim() ?? "";
                    log(T("Switcher.Failed", ("action", action),
                        ("error", firstLine.Length > 0 ? firstLine : T("Switcher.ExitCode", ("code", process.ExitCode)))), LogLevel.Error);
                }
                return output;
            }
            catch (Exception ex)
            {
                log(T("Switcher.Failed", ("action", action), ("error", ex.Message)), LogLevel.Error);
                return "";
            }
        }
    }
}
