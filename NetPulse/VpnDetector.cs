using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // Finds which link a VPN tunnel runs over: the link whose address the VPN client's TCP
    // connection to its (public) server starts from.
    //
    // It starts from Windows' connection table, keeps only connections from one of the links'
    // addresses to a public address, and only then asks which program owns each of those. That's
    // a handful of lookups, where listing every process on the PC every few seconds meant
    // hundreds. Program names are remembered while their connections stay open.
    internal static class VpnDetector
    {
        private static readonly string[] VpnProcessKeywords =
        {
            "vpn", "wireguard", "wintun", "tailscale", "zerotier", "mullvad", "openconnect", "pangp", "forti", "nordlynx"
        };

        private static readonly object Gate = new();
        private static readonly Dictionary<int, string?> ProcessNames = new();

        // Null when no VPN connection is found on any of the links.
        public static Link? FindTunnelLink(IReadOnlyList<Link> links)
        {
            var byAddress = new Dictionary<IPAddress, Link>();
            foreach (var link in links)
            {
                if (AdapterSnapshot.GetAddress(link.Adapter) is { } address)
                {
                    byAddress.TryAdd(address, link);
                }
            }
            if (byAddress.Count == 0)
            {
                return null;
            }

            var connections = SocketTable.EstablishedTcp();
            lock (Gate)
            {
                ForgetClosedProcesses(connections);
                foreach (var tcp in connections)
                {
                    if (!IsPrivateAddress(tcp.Remote) && byAddress.TryGetValue(tcp.Local, out var link) && VpnProcessName(tcp.Pid) != null)
                    {
                        return link;
                    }
                }
            }
            return null;
        }

        // Resets the VPN client's TCP connections from `from`'s address to the given servers.
        public static (int Reset, string Names) ResetVpnConnections(Link from, HashSet<IPAddress> servers)
        {
            if (AdapterSnapshot.GetAddress(from.Adapter) is not { } fromAddress)
            {
                return (0, "");
            }

            var connections = SocketTable.EstablishedTcp();
            List<(SocketTable.TcpEntry Tcp, string Name)> vpnConnections;
            lock (Gate)
            {
                vpnConnections = connections
                    .Where(tcp => tcp.Local.Equals(fromAddress) && servers.Contains(tcp.Remote))
                    .Select(tcp => (Tcp: tcp, Name: VpnProcessName(tcp.Pid)))
                    .Where(entry => entry.Name != null)
                    .Select(entry => (entry.Tcp, entry.Name!))
                    .ToList();
            }

            int reset = TcpConnectionReset.Reset(vpnConnections.Select(entry =>
                (new IPEndPoint(entry.Tcp.Local, entry.Tcp.LocalPort), new IPEndPoint(entry.Tcp.Remote, entry.Tcp.RemotePort))));
            string names = string.Join(", ", vpnConnections.Select(entry => entry.Name).Distinct(StringComparer.OrdinalIgnoreCase));
            return (reset, names);
        }

        public static bool IsPrivateAddress(IPAddress address)
        {
            if (IPAddress.IsLoopback(address) || address.AddressFamily != AddressFamily.InterNetwork)
            {
                return true;
            }
            byte[] b = address.GetAddressBytes();
            return b[0] == 10
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
                || b[0] == 0;
        }

        // The program's name if it's a VPN client, otherwise null. Call with Gate held.
        private static string? VpnProcessName(int pid)
        {
            if (!ProcessNames.TryGetValue(pid, out string? name))
            {
                try
                {
                    using var process = Process.GetProcessById(pid);
                    string processName = process.ProcessName;
                    name = VpnProcessKeywords.Any(keyword => processName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                        ? processName
                        : null;
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
                {
                    // The process has already exited.
                    name = null;
                }
                ProcessNames[pid] = name;
            }
            return name;
        }

        // A process ID can be reused once its program exits, so names are only kept while that
        // process still has a connection open. Call with Gate held.
        private static void ForgetClosedProcesses(List<SocketTable.TcpEntry> connections)
        {
            var open = connections.Select(tcp => tcp.Pid).ToHashSet();
            foreach (int pid in ProcessNames.Keys.Where(pid => !open.Contains(pid)).ToList())
            {
                ProcessNames.Remove(pid);
            }
        }
    }

    // Resets (deletes) IPv4 TCP connections, which makes the owning app see the connection drop at
    // once. Used to make a VPN client reconnect over the new link right after a switch. Needs admin.
    internal static class TcpConnectionReset
    {
        private const uint DeleteTcb = 12; // MIB_TCP_STATE_DELETE_TCB

        public static int Reset(IEnumerable<(IPEndPoint Local, IPEndPoint Remote)> connections)
        {
            int count = 0;
            foreach (var (local, remote) in connections)
            {
                if (local.AddressFamily != AddressFamily.InterNetwork || remote.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }

                var row = new MibTcpRow
                {
                    State = DeleteTcb,
                    LocalAddr = ToIpAddr(local.Address),
                    LocalPort = ToNetworkPort(local.Port),
                    RemoteAddr = ToIpAddr(remote.Address),
                    RemotePort = ToNetworkPort(remote.Port)
                };
                if (SetTcpEntry(ref row) == 0)
                {
                    count++;
                }
            }
            return count;
        }

        // Addresses in network byte order (the byte layout GetAddressBytes returns).
        private static uint ToIpAddr(IPAddress address) => BitConverter.ToUInt32(address.GetAddressBytes(), 0);

        // Ports go in the low 16 bits, in network byte order.
        private static uint ToNetworkPort(int port) => (uint)(((port & 0xFF) << 8) | ((port >> 8) & 0xFF));

        [StructLayout(LayoutKind.Sequential)]
        private struct MibTcpRow
        {
            public uint State;
            public uint LocalAddr;
            public uint LocalPort;
            public uint RemoteAddr;
            public uint RemotePort;
        }

        [DllImport("iphlpapi.dll")]
        private static extern uint SetTcpEntry(ref MibTcpRow row);
    }
}
