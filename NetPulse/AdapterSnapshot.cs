using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace NetPulse
{
    // One shared copy of the adapter list, so the monitor loop doesn't ask Windows for every
    // adapter's details several times a second. Each query reaches into every network driver, and
    // with some Wi-Fi drivers that polling alone adds lag to everything else on the link, games
    // included. The copy is refreshed when Windows reports an address change (which includes an
    // adapter going down or coming up) and at least every few seconds as a safety net.
    internal static class AdapterSnapshot
    {
        private const int MaxAgeMs = 5000;

        private static readonly object Gate = new();
        private static NetworkInterface[]? cached;
        private static long takenAt;
        private static volatile bool stale = true;

        static AdapterSnapshot()
        {
            NetworkChange.NetworkAddressChanged += (_, _) => stale = true;
            NetworkChange.NetworkAvailabilityChanged += (_, _) => stale = true;
        }

        public static NetworkInterface[] Get()
        {
            lock (Gate)
            {
                if (cached == null || stale || Environment.TickCount64 - takenAt > MaxAgeMs)
                {
                    stale = false;
                    cached = NetworkInterface.GetAllNetworkInterfaces();
                    takenAt = Environment.TickCount64;
                }
                return cached;
            }
        }

        public static void Invalidate() => stale = true;

        public static NetworkInterface? Find(string adapterName) =>
            Get().FirstOrDefault(ni => ni.Name.Equals(adapterName, StringComparison.OrdinalIgnoreCase));

        public static bool IsUp(string adapterName)
        {
            try
            {
                return Find(adapterName)?.OperationalStatus == OperationalStatus.Up;
            }
            catch
            {
                return false;
            }
        }

        // The adapter's own address of the given kind, used as the source of its tests. For IPv6
        // that's a global address: a link-local one can't reach anything past the router.
        public static IPAddress? GetAddress(string adapterName, AddressFamily family = AddressFamily.InterNetwork)
        {
            try
            {
                var addresses = Find(adapterName)?.GetIPProperties().UnicastAddresses.Select(a => a.Address);
                return addresses?.FirstOrDefault(a => a.AddressFamily == family && !IPAddress.IsLoopback(a)
                    && !(family == AddressFamily.InterNetworkV6 && (a.IsIPv6LinkLocal || a.IsIPv6SiteLocal)));
            }
            catch
            {
                return null;
            }
        }
    }
}
