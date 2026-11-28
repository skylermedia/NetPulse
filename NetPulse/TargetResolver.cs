using System.Net;
using System.Net.Sockets;

namespace NetPulse
{
    // Turns a server name into an address for the monitor loop (IPv4 if it has one, else IPv6). Looking the name up every
    // check made each check depend on DNS: when the active link's internet dropped, the lookup
    // failed, the whole check was skipped, and the failure was never counted, so NetPulse could
    // stay on a dead link. Now the first lookup is awaited, and after that the last good address
    // is always used straight away while a refresh runs in the background every minute. A failed
    // refresh keeps the old address.
    //
    // Used only from the monitor loop, which runs on the UI thread, so no locking is needed.
    internal sealed class TargetResolver
    {
        private const int RefreshMs = 60_000;

        private readonly string host;
        private readonly Action<string> log;
        private readonly IPAddress? literal;
        private IPAddress? address;
        private long resolvedAt;
        private Task? refresh;
        private bool refreshFailing;

        public TargetResolver(string host, Action<string> log)
        {
            this.host = host;
            this.log = log;
            if (IPAddress.TryParse(host, out var parsed))
            {
                literal = parsed;
            }
        }

        public async Task<IPAddress> GetAsync(CancellationToken token)
        {
            if (literal != null)
            {
                return literal;
            }
            if (address == null)
            {
                // Nothing to fall back on yet, so this lookup has to finish before the check can run.
                address = await ResolveAsync(token);
                resolvedAt = Environment.TickCount64;
                return address;
            }
            if (Environment.TickCount64 - resolvedAt > RefreshMs && refresh is null or { IsCompleted: true })
            {
                refresh = RefreshAsync(token);
            }
            return address;
        }

        private async Task RefreshAsync(CancellationToken token)
        {
            try
            {
                var fresh = await ResolveAsync(token);
                if (!fresh.Equals(address))
                {
                    log(T("Monitor.ServerMoved", ("host", host), ("address", fresh), ("old", address)));
                }
                address = fresh;
                refreshFailing = false;
            }
            catch (OperationCanceledException)
            {
                // Monitoring stopped.
            }
            catch (Exception ex)
            {
                if (!refreshFailing)
                {
                    refreshFailing = true;
                    log(T("Monitor.LookupFailed", ("host", host), ("error", ex.Message), ("address", address)));
                }
            }
            finally
            {
                // Success or not, wait a full period before trying again.
                resolvedAt = Environment.TickCount64;
            }
        }

        private async Task<IPAddress> ResolveAsync(CancellationToken token)
        {
            // IPv4 when the name has one (every link has an IPv4 address), otherwise IPv6.
            var addresses = await Dns.GetHostAddressesAsync(host, token);
            return addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                ?? addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetworkV6)
                ?? throw new InvalidOperationException(T("Errors.NoAddress", ("host", host)));
        }
    }
}
