using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // Reads Windows' IPv4 TCP connection table directly: the same data Get-NetTCPConnection
    // returns, but without starting PowerShell and WMI, which is far too heavy to run every few
    // seconds next to a game.
    internal static class SocketTable
    {
        private const int AfInet = 2;
        private const int TcpTableOwnerPidConnections = 4; // TCP_TABLE_OWNER_PID_CONNECTIONS
        private const uint TcpStateEstablished = 5;        // MIB_TCP_STATE_ESTAB
        private const uint NoError = 0;
        private const uint ErrorInsufficientBuffer = 122;
        private const int RowSize = 24;                    // MIB_TCPROW_OWNER_PID: 6 DWORDs

        internal readonly record struct TcpEntry(IPAddress Local, int LocalPort, IPAddress Remote, int RemotePort, int Pid);

        public static List<TcpEntry> EstablishedTcp()
        {
            var entries = new List<TcpEntry>();
            int size = 0;
            IntPtr table = IntPtr.Zero;
            try
            {
                // The table can grow between the size query and the read, so retry with room to spare.
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    uint result = GetExtendedTcpTable(table, ref size, false, AfInet, TcpTableOwnerPidConnections, 0);
                    if (result == NoError)
                    {
                        if (table != IntPtr.Zero)
                        {
                            Parse(table, entries);
                        }
                        return entries;
                    }
                    if (result != ErrorInsufficientBuffer)
                    {
                        throw new Win32Exception((int)result);
                    }

                    if (table != IntPtr.Zero)
                    {
                        Marshal.FreeHGlobal(table);
                        table = IntPtr.Zero;
                    }
                    size += 4096;
                    table = Marshal.AllocHGlobal(size);
                }
                throw new InvalidOperationException("The connection table kept changing size.");
            }
            finally
            {
                if (table != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(table);
                }
            }
        }

        private static void Parse(IntPtr table, List<TcpEntry> entries)
        {
            int count = Marshal.ReadInt32(table);
            for (int i = 0; i < count; i++)
            {
                int row = 4 + i * RowSize;
                if ((uint)Marshal.ReadInt32(table, row) != TcpStateEstablished)
                {
                    continue;
                }
                entries.Add(new TcpEntry(
                    ReadAddress(table, row + 4),
                    ReadPort(table, row + 8),
                    ReadAddress(table, row + 12),
                    ReadPort(table, row + 16),
                    Marshal.ReadInt32(table, row + 20)));
            }
        }

        // Addresses are in network byte order, which is the byte layout IPAddress(long) expects.
        private static IPAddress ReadAddress(IntPtr table, int offset) => new((uint)Marshal.ReadInt32(table, offset));

        // Ports sit in the low 16 bits, in network byte order.
        private static int ReadPort(IntPtr table, int offset)
        {
            uint raw = (uint)Marshal.ReadInt32(table, offset);
            return (int)(((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF));
        }

        [DllImport("iphlpapi.dll")]
        private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool order, int addressFamily, int tableClass, uint reserved);
    }
}
