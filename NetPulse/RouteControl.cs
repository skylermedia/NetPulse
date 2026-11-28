using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // Changes adapter priority and moves routes through Windows' IP Helper API directly, the
    // same calls Set-NetIPInterface and New-NetRoute make underneath. Starting PowerShell and
    // loading its networking module took the best part of a second, and during a switch that
    // time is pure downtime; these calls take a few milliseconds.
    //
    // The rows are handled as raw memory at documented offsets (netioapi.h) instead of as C#
    // structs, so every field Windows returns is passed back to it untouched. Each read is
    // checked against what was asked for, so a layout mismatch throws instead of writing junk,
    // and LinkSwitcher then falls back to PowerShell.
    internal static class RouteControl
    {
        private const ushort AfInet = 2;
        private const ushort AfInet6 = 23;
        private const uint NoError = 0;
        private const uint ErrorNotFound = 1168;
        private const uint ErrorObjectAlreadyExists = 5010;

        // MIB_IPINTERFACE_ROW: 168 bytes.
        private const int InterfaceRowSize = 168;
        private const int IfFamily = 0;               // ADDRESS_FAMILY (USHORT)
        private const int IfLuid = 8;                 // NET_LUID (ULONG64)
        private const int IfUseAutomaticMetric = 44;  // BOOLEAN
        private const int IfSitePrefixLength = 144;   // ULONG
        private const int IfMetric = 148;             // ULONG

        // MIB_IPFORWARD_ROW2: 104 bytes. MIB_IPFORWARD_TABLE2 puts the rows after an 8-byte header.
        private const int RouteRowSize = 104;
        private const int RouteTableHeader = 8;
        private const int RtLuid = 0;                 // NET_LUID
        private const int RtDestinationFamily = 12;   // DestinationPrefix.Prefix.si_family
        private const int RtDestinationAddress = 16;  // DestinationPrefix.Prefix.Ipv4.sin_addr
        private const int RtPrefixLength = 40;        // DestinationPrefix.PrefixLength (UINT8)
        private const int RtNextHopFamily = 44;       // NextHop.si_family
        private const int RtNextHopAddress = 48;      // NextHop.Ipv4.sin_addr
        private const int RtMetric = 84;              // ULONG

        public enum MoveOutcome { Moved, NoGatewayFrom, NoGatewayTo }

        // Sets a fixed interface metric (lower = preferred), or turns automatic metrics back on
        // when metric is null. Applies to IPv4 and IPv6, like Set-NetIPInterface does.
        public static void SetInterfaceMetric(string alias, int? metric)
        {
            ulong luid = GetLuid(alias);
            IntPtr row = Marshal.AllocHGlobal(InterfaceRowSize);
            try
            {
                int updated = 0;
                foreach (ushort family in new[] { AfInet, AfInet6 })
                {
                    Zero(row, InterfaceRowSize);
                    InitializeIpInterfaceEntry(row);
                    Marshal.WriteInt16(row, IfFamily, (short)family);
                    Marshal.WriteInt64(row, IfLuid, (long)luid);
                    uint result = GetIpInterfaceEntry(row);
                    if (result == ErrorNotFound)
                    {
                        continue; // That IP version is turned off on this adapter.
                    }
                    Check(result, T("Errors.ActionReadSettings", ("adapter", alias)));
                    if ((ushort)Marshal.ReadInt16(row, IfFamily) != family || (ulong)Marshal.ReadInt64(row, IfLuid) != luid)
                    {
                        throw new InvalidOperationException(T("Errors.SettingsLayout"));
                    }

                    if (family == AfInet)
                    {
                        // SetIpInterfaceEntry rejects IPv4 rows unless this is 0.
                        Marshal.WriteInt32(row, IfSitePrefixLength, 0);
                    }
                    Marshal.WriteByte(row, IfUseAutomaticMetric, metric == null ? (byte)1 : (byte)0);
                    if (metric is int value)
                    {
                        Marshal.WriteInt32(row, IfMetric, value);
                    }
                    Check(SetIpInterfaceEntry(row), T("Errors.ActionSetPriority", ("adapter", alias)));
                    updated++;
                }
                if (updated == 0)
                {
                    throw new InvalidOperationException(T("Errors.NoIpSettings", ("adapter", alias)));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(row);
            }
        }

        // VPN clients pin their server's address (a /32 route) to the gateway of the link they
        // connected over, and pin split-tunnelled IPs the same way. Those routes win over any
        // metric, so a switch moves them: each /32 on `from` via its gateway is recreated on `to`
        // via `to`'s gateway (with the same metric), then removed from `from`. Returns the
        // addresses that moved.
        public static (MoveOutcome Outcome, List<IPAddress> Moved) MovePinnedRoutes(string fromAlias, string toAlias)
        {
            ulong fromLuid = GetLuid(fromAlias);
            ulong toLuid = GetLuid(toAlias);
            var moved = new List<IPAddress>();

            Check(GetIpForwardTable2(AfInet, out IntPtr table), T("Errors.ActionReadRoutes"));
            try
            {
                int count = Marshal.ReadInt32(table);
                var rows = new IntPtr[count];
                for (int i = 0; i < count; i++)
                {
                    rows[i] = table + RouteTableHeader + i * RouteRowSize;
                    ushort nextHopFamily = (ushort)Marshal.ReadInt16(rows[i], RtNextHopFamily);
                    if ((ushort)Marshal.ReadInt16(rows[i], RtDestinationFamily) != AfInet
                        || (nextHopFamily != AfInet && nextHopFamily != 0))
                    {
                        throw new InvalidOperationException(T("Errors.RoutesLayout"));
                    }
                }

                if (DefaultGateway(rows, fromLuid) is not uint gatewayFrom)
                {
                    return (MoveOutcome.NoGatewayFrom, moved);
                }
                if (DefaultGateway(rows, toLuid) is not uint gatewayTo)
                {
                    return (MoveOutcome.NoGatewayTo, moved);
                }

                foreach (var row in rows)
                {
                    if (Luid(row) != fromLuid || PrefixLength(row) != 32 || NextHop(row) != gatewayFrom)
                    {
                        continue;
                    }
                    uint destination = Destination(row);
                    bool alreadyOnTo = rows.Any(r => Luid(r) == toLuid && PrefixLength(r) == 32 && Destination(r) == destination);
                    if (!alreadyOnTo)
                    {
                        CreateHostRoute(toLuid, destination, gatewayTo, (uint)Marshal.ReadInt32(row, RtMetric));
                    }
                    uint deleted = DeleteIpForwardEntry2(row);
                    if (deleted != NoError && deleted != ErrorNotFound)
                    {
                        Check(deleted, T("Errors.ActionRemoveRoute", ("address", new IPAddress(destination)), ("adapter", fromAlias)));
                    }
                    moved.Add(new IPAddress(destination));
                }
                return (MoveOutcome.Moved, moved);
            }
            finally
            {
                FreeMibTable(table);
            }
        }

        private static void CreateHostRoute(ulong luid, uint destination, uint nextHop, uint metric)
        {
            IntPtr row = Marshal.AllocHGlobal(RouteRowSize);
            try
            {
                Zero(row, RouteRowSize);
                InitializeIpForwardEntry(row);
                Marshal.WriteInt64(row, RtLuid, (long)luid);
                Marshal.WriteInt16(row, RtDestinationFamily, (short)AfInet);
                Marshal.WriteInt32(row, RtDestinationAddress, (int)destination);
                Marshal.WriteByte(row, RtPrefixLength, 32);
                Marshal.WriteInt16(row, RtNextHopFamily, (short)AfInet);
                Marshal.WriteInt32(row, RtNextHopAddress, (int)nextHop);
                Marshal.WriteInt32(row, RtMetric, (int)metric);
                uint result = CreateIpForwardEntry2(row);
                if (result != NoError && result != ErrorObjectAlreadyExists)
                {
                    Check(result, T("Errors.ActionAddRoute", ("address", new IPAddress(destination))));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(row);
            }
        }

        // The next hop of the interface's lowest-metric 0.0.0.0/0 route, or null if it has none.
        private static uint? DefaultGateway(IntPtr[] rows, ulong luid)
        {
            uint? best = null;
            uint bestMetric = uint.MaxValue;
            foreach (var row in rows)
            {
                if (Luid(row) != luid || PrefixLength(row) != 0 || Destination(row) != 0 || NextHop(row) == 0)
                {
                    continue;
                }
                uint metric = (uint)Marshal.ReadInt32(row, RtMetric);
                if (best == null || metric < bestMetric)
                {
                    best = NextHop(row);
                    bestMetric = metric;
                }
            }
            return best;
        }

        private static ulong Luid(IntPtr row) => (ulong)Marshal.ReadInt64(row, RtLuid);
        private static int PrefixLength(IntPtr row) => Marshal.ReadByte(row, RtPrefixLength);
        private static uint Destination(IntPtr row) => (uint)Marshal.ReadInt32(row, RtDestinationAddress);
        private static uint NextHop(IntPtr row) => (uint)Marshal.ReadInt32(row, RtNextHopAddress);

        private static ulong GetLuid(string alias)
        {
            uint result = ConvertInterfaceAliasToLuid(alias, out ulong luid);
            if (result != NoError)
            {
                throw new InvalidOperationException(T("Errors.NoAdapter", ("adapter", alias), ("error", new Win32Exception((int)result).Message)));
            }
            return luid;
        }

        private static void Zero(IntPtr memory, int size) => Marshal.Copy(new byte[size], 0, memory, size);

        private static void Check(uint result, string action)
        {
            if (result != NoError)
            {
                throw new InvalidOperationException(T("Errors.Couldnt", ("action", action), ("error", new Win32Exception((int)result).Message)));
            }
        }

        [DllImport("iphlpapi.dll", CharSet = CharSet.Unicode)]
        private static extern uint ConvertInterfaceAliasToLuid(string alias, out ulong luid);

        [DllImport("iphlpapi.dll")]
        private static extern void InitializeIpInterfaceEntry(IntPtr row);

        [DllImport("iphlpapi.dll")]
        private static extern uint GetIpInterfaceEntry(IntPtr row);

        [DllImport("iphlpapi.dll")]
        private static extern uint SetIpInterfaceEntry(IntPtr row);

        [DllImport("iphlpapi.dll")]
        private static extern uint GetIpForwardTable2(ushort family, out IntPtr table);

        [DllImport("iphlpapi.dll")]
        private static extern void FreeMibTable(IntPtr memory);

        [DllImport("iphlpapi.dll")]
        private static extern void InitializeIpForwardEntry(IntPtr row);

        [DllImport("iphlpapi.dll")]
        private static extern uint CreateIpForwardEntry2(IntPtr row);

        [DllImport("iphlpapi.dll")]
        private static extern uint DeleteIpForwardEntry2(IntPtr row);
    }
}
