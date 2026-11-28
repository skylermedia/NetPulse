using System.Net.NetworkInformation;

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
    }
}
