using System.Globalization;
using System.Text;

namespace NetPulse
{
    // Everything measured in one monitoring session: every check of every link, how long each
    // link carried the traffic, and every switch. Kept after monitoring stops so the numbers can
    // still be read and exported, and cleared when the next session starts.
    internal sealed class SessionStats
    {
        // About a day of checks per link at one a second; the oldest go first after that.
        private const int MaxSamplesPerLink = 100_000;

        internal readonly record struct Sample(DateTime Time, long? RoundtripTime, int Sent, int Lost, bool Blocked, bool Up, bool Active);

        internal sealed class LinkHistory
        {
            public LinkHistory(Link link) => Link = link;
            public Link Link { get; }
            public List<Sample> Samples { get; } = new();
            public TimeSpan ActiveTime { get; set; }
        }

        internal readonly record struct Summary(
            Link Link, int Checks, double? Average, long? Min, long? Max, long? P95, double? Jitter, double LossPercent, TimeSpan ActiveTime);

        private readonly List<LinkHistory> links = new();
        private readonly List<SwitchEvent> switches = new();
        private DateTime? lastCheck;
        private Link? lastActive;

        public DateTime? Started { get; private set; }
        public DateTime? Stopped { get; private set; }
        public IReadOnlyList<SwitchEvent> Switches => switches;
        public IReadOnlyList<LinkHistory> Links => links;
        public bool IsEmpty => Started == null;

        public void Start(IReadOnlyList<Link> sessionLinks)
        {
            links.Clear();
            links.AddRange(sessionLinks.Select(link => new LinkHistory(link)));
            switches.Clear();
            Started = DateTime.Now;
            Stopped = null;
            lastCheck = null;
            lastActive = null;
        }

        public void Stop()
        {
            if (Started != null && Stopped == null)
            {
                CountActiveTime(DateTime.Now);
                Stopped = DateTime.Now;
            }
        }

        public void Add(MonitorSnapshot snapshot)
        {
            var now = DateTime.Now;
            CountActiveTime(now);
            lastActive = snapshot.Active;
            foreach (var status in snapshot.Links)
            {
                if (links.FirstOrDefault(h => h.Link == status.Link) is not { } history)
                {
                    continue;
                }
                var ping = status.Ping;
                history.Samples.Add(new Sample(now, ping.Success ? ping.RoundtripTime : null, ping.Sent, ping.Lost, ping.Blocked, status.Up, status.Link == snapshot.Active));
                if (history.Samples.Count > MaxSamplesPerLink)
                {
                    history.Samples.RemoveRange(0, history.Samples.Count - MaxSamplesPerLink);
                }
            }
        }

        public void AddSwitch(SwitchEvent change)
        {
            CountActiveTime(DateTime.Now);
            lastActive = change.To;
            switches.Add(change);
        }

        // The time since the last check counts toward whichever link was active then.
        private void CountActiveTime(DateTime now)
        {
            if (lastCheck is { } last && lastActive != null && links.FirstOrDefault(h => h.Link == lastActive) is { } history)
            {
                history.ActiveTime += now - last;
            }
            lastCheck = now;
        }

        // Stats for one link over the whole session, or just the most recent `window`.
        public Summary Summarize(LinkHistory history, TimeSpan? window = null)
        {
            var since = window is { } span ? DateTime.Now - span : DateTime.MinValue;
            var samples = history.Samples.Where(s => s.Time >= since).ToList();
            var times = samples.Where(s => s.RoundtripTime.HasValue).Select(s => s.RoundtripTime!.Value).ToList();
            int sent = samples.Where(s => !s.Blocked).Sum(s => s.Sent);
            int lost = samples.Where(s => !s.Blocked).Sum(s => s.Lost);

            double? jitter = null;
            if (times.Count >= 2)
            {
                // Mean difference between consecutive replies: how much the ping wobbles.
                double total = 0;
                for (int i = 1; i < times.Count; i++)
                {
                    total += Math.Abs(times[i] - times[i - 1]);
                }
                jitter = total / (times.Count - 1);
            }

            long? p95 = null;
            if (times.Count > 0)
            {
                var sorted = times.OrderBy(t => t).ToList();
                p95 = sorted[Math.Clamp((int)Math.Ceiling(sorted.Count * 0.95) - 1, 0, sorted.Count - 1)];
            }

            var active = history.ActiveTime;
            if (Stopped == null && lastActive == history.Link && lastCheck is { } last)
            {
                active += DateTime.Now - last;
            }

            return new Summary(
                history.Link,
                samples.Count,
                times.Count > 0 ? times.Average() : null,
                times.Count > 0 ? times.Min() : null,
                times.Count > 0 ? times.Max() : null,
                p95,
                jitter,
                sent > 0 ? 100.0 * lost / sent : 0,
                active);
        }

        // One line per link for the log: "Ethernet avg 23 ms, 0% loss · Wi-Fi avg 41 ms, 2% loss".
        public string OneLineSummary(TimeSpan window) => string.Join(" · ", links.Select(history =>
        {
            var summary = Summarize(history, window);
            string loss = summary.LossPercent.ToString("0.#");
            return summary.Average is not { } avg
                ? T("Log.SummaryNoReplies", ("link", history.Link.Label), ("loss", loss))
                : summary.Jitter is { } jitter
                    ? T("Log.SummaryJitter", ("link", history.Link.Label), ("average", avg.ToString("0")), ("jitter", jitter.ToString("0")), ("loss", loss))
                    : T("Log.Summary", ("link", history.Link.Label), ("average", avg.ToString("0")), ("loss", loss));
        }));

        public void ExportChecks(string path)
        {
            var csv = new StringBuilder("Time,Connection,Adapter,Active,Up,Ping (ms),Sent,Lost,Blocked\r\n");
            foreach (var (history, sample) in links
                .SelectMany(h => h.Samples.Select(s => (History: h, Sample: s)))
                .OrderBy(entry => entry.Sample.Time))
            {
                csv.Append(CultureInfo.InvariantCulture, $"{sample.Time:yyyy-MM-dd HH:mm:ss.fff},{Csv(history.Link.Label)},{Csv(history.Link.Adapter)},")
                   .Append(CultureInfo.InvariantCulture, $"{sample.Active},{sample.Up},{sample.RoundtripTime},{sample.Sent},{sample.Lost},{sample.Blocked}\r\n");
            }
            File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true));
        }

        public void ExportSwitches(string path)
        {
            var csv = new StringBuilder("Time,From,To,Manual,Reason\r\n");
            foreach (var change in switches)
            {
                csv.Append(CultureInfo.InvariantCulture,
                    $"{change.Time:yyyy-MM-dd HH:mm:ss},{Csv(change.From?.Label ?? "")},{Csv(change.To.Label)},{change.Manual},{Csv(change.Reason)}\r\n");
            }
            File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true));
        }

        private static string Csv(string value) =>
            value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}
