using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // The outcome of testing one link. Blocked means Windows refused to send the test at all
    // ("General failure"), which is what a VPN kill switch does. That says nothing about the link
    // itself, so it never counts as an outage. Sent and Lost count the individual pings behind it.
    internal readonly record struct PingResult(bool Success, long RoundtripTime, bool Blocked = false, int Sent = 1, int Lost = 0)
    {
        public static PingResult Failed => new(false, 0, false, 1, 1);
        public static PingResult BlockedByFirewall => new(false, 0, true, 1, 0);
        public static PingResult Reply(long roundtripTime) => new(true, roundtripTime);

        public double LossPercent => Sent > 0 ? 100.0 * Lost / Sent : 0;

        // Short form for the log: "23ms", "23ms (33% loss)", "N/A", "blocked".
        public string Format()
        {
            bool lossy = Lost > 0 && Sent > 1;
            var loss = ("loss", (object?)LossPercent.ToString("0"));
            return Success ? T(lossy ? "Ping.ShortLoss" : "Ping.Short", ("ping", RoundtripTime), loss)
                : Blocked ? T("Ping.Blocked")
                : T(lossy ? "Ping.NoReplyLoss" : "Ping.NoReply", loss);
        }

        // Long form for the dashboard: "23 ms", "No reply", "Blocked".
        public string Describe() => Success ? T("Ping.Value", ("ping", RoundtripTime)) : Blocked ? T("Ping.ValueBlocked") : T("Ping.ValueNoReply");
    }

    internal enum ProbeMethod { Icmp, Tcp }

    internal sealed record ProbeSettings(ProbeMethod Method, int TcpPort, int PingsPerCheck, int TimeoutMs);

    // Tests one link against every target, sending several pings to each when asked. A target
    // counts as reachable when at least half its pings reply, and its time is the median reply,
    // so one stray spike or drop doesn't decide anything. The link's result combines its
    // targets the same way.
    internal static class LinkProbe
    {
        // Pings to the same target are spread out a little rather than sent in one burst.
        private const int StaggerMs = 15;

        public static async Task<PingResult> ProbeAsync(string adapter, IReadOnlyList<IPAddress> targets, ProbeSettings settings)
        {
            var results = await Task.WhenAll(targets.Select(target => ProbeTargetAsync(adapter, target, settings)));
            return Combine(results);
        }

        private static async Task<PingResult> ProbeTargetAsync(string adapter, IPAddress target, ProbeSettings settings)
        {
            var source = AdapterSnapshot.GetAddress(adapter, target.AddressFamily);
            if (source == null)
            {
                // No address of the right kind (say, no IPv6 on this link), so it can't reach the target.
                return PingResult.Failed;
            }

            var attempts = new Task<PingResult>[Math.Max(1, settings.PingsPerCheck)];
            for (int i = 0; i < attempts.Length; i++)
            {
                int delay = i * StaggerMs;
                attempts[i] = settings.Method == ProbeMethod.Tcp
                    ? TcpAfterAsync(delay, source, target, settings)
                    : Task.Run(async () =>
                    {
                        if (delay > 0)
                        {
                            await Task.Delay(delay);
                        }
                        return IcmpPing.Send(source, target, settings.TimeoutMs);
                    });
            }
            return Combine(await Task.WhenAll(attempts));
        }

        private static async Task<PingResult> TcpAfterAsync(int delay, IPAddress source, IPAddress target, ProbeSettings settings)
        {
            if (delay > 0)
            {
                await Task.Delay(delay);
            }
            return await TcpProbe.ConnectAsync(source, target, settings.TcpPort, settings.TimeoutMs);
        }

        public static PingResult Combine(IReadOnlyList<PingResult> results)
        {
            if (results.Count == 1)
            {
                return results[0];
            }
            int sent = results.Sum(r => r.Sent);
            int lost = results.Sum(r => r.Lost);
            var replies = results.Where(r => r.Success).Select(r => r.RoundtripTime).OrderBy(t => t).ToList();
            if (replies.Count * 2 >= results.Count)
            {
                return new PingResult(true, Median(replies), false, sent, lost);
            }
            int blocked = results.Count(r => r.Blocked);
            return new PingResult(false, 0, blocked * 2 >= results.Count, sent, lost);
        }

        private static long Median(List<long> sorted)
        {
            int middle = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle] + 1) / 2;
        }
    }

    // Times a TCP handshake from one local address, for servers that ignore pings. A refused
    // connection still came back from the server, so it counts as a reply. The socket closes
    // with a reset rather than a normal close, so frequent checks don't pile up TIME_WAIT sockets.
    internal static class TcpProbe
    {
        public static async Task<PingResult> ConnectAsync(IPAddress source, IPAddress destination, int port, int timeoutMs)
        {
            using var socket = new Socket(destination.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            socket.LingerState = new LingerOption(true, 0);
            socket.NoDelay = true;
            try
            {
                socket.Bind(new IPEndPoint(source, 0));
            }
            catch (SocketException)
            {
                return PingResult.Failed;
            }

            using var timeout = new CancellationTokenSource(timeoutMs);
            long started = Stopwatch.GetTimestamp();
            try
            {
                await socket.ConnectAsync(new IPEndPoint(destination, port), timeout.Token);
                return PingResult.Reply(Elapsed(started));
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionRefused)
            {
                return PingResult.Reply(Elapsed(started));
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AccessDenied)
            {
                return PingResult.BlockedByFirewall;
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                return PingResult.Failed;
            }
        }

        private static long Elapsed(long started) => (long)Math.Round(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    // System.Net.NetworkInformation.Ping can't pick a source address, so it would follow whichever
    // route Windows prefers. IcmpSendEcho2Ex / Icmp6SendEcho2 send from a specific local IP, which
    // ties the ping to that adapter (Windows uses the strong host model for sends).
    //
    // ICMP handles and their buffers are kept and reused instead of opened for every ping. Each
    // ping in flight takes one from the pool, so concurrent pings never share one.
    internal static class IcmpPing
    {
        private const int PayloadSize = 32;
        private const int ReplyBufferSize = 256 + PayloadSize; // reply header + echoed data + room for an ICMP error
        private const int IpGeneralFailure = 11050; // IP_GENERAL_FAILURE: the send was refused locally (e.g. by a firewall)
        private const ushort AfInet6 = 23;
        private static readonly IntPtr InvalidHandle = new(-1);

        private sealed class Slot
        {
            public IntPtr Handle;
            public IntPtr Request;
            public IntPtr Reply;
        }

        private static readonly ConcurrentBag<Slot> V4Slots = new();
        private static readonly ConcurrentBag<Slot> V6Slots = new();

        public static PingResult Send(IPAddress source, IPAddress destination, int timeoutMs)
        {
            bool v6 = destination.AddressFamily == AddressFamily.InterNetworkV6;
            var pool = v6 ? V6Slots : V4Slots;
            if (!pool.TryTake(out var slot))
            {
                slot = CreateSlot(v6);
                if (slot == null)
                {
                    return PingResult.Failed;
                }
            }

            try
            {
                return v6 ? SendV6(slot, source, destination, timeoutMs) : SendV4(slot, source, destination, timeoutMs);
            }
            finally
            {
                pool.Add(slot);
            }
        }

        private static Slot? CreateSlot(bool v6)
        {
            IntPtr handle = v6 ? Icmp6CreateFile() : IcmpCreateFile();
            if (handle == InvalidHandle || handle == IntPtr.Zero)
            {
                return null;
            }
            var slot = new Slot
            {
                Handle = handle,
                Request = Marshal.AllocHGlobal(PayloadSize),
                Reply = Marshal.AllocHGlobal(ReplyBufferSize)
            };
            for (int i = 0; i < PayloadSize; i++)
            {
                Marshal.WriteByte(slot.Request, i, (byte)('a' + i % 23));
            }
            return slot;
        }

        private static PingResult SendV4(Slot slot, IPAddress source, IPAddress destination, int timeoutMs)
        {
            uint replies = IcmpSendEcho2Ex(
                slot.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                ToIpAddr(source), ToIpAddr(destination),
                slot.Request, PayloadSize, IntPtr.Zero,
                slot.Reply, ReplyBufferSize, (uint)timeoutMs);
            if (replies == 0)
            {
                return Marshal.GetLastWin32Error() == IpGeneralFailure ? PingResult.BlockedByFirewall : PingResult.Failed;
            }

            // ICMP_ECHO_REPLY: Status and RoundTripTime are the 2nd and 3rd ULONGs, on 32- and 64-bit.
            return Parse((uint)Marshal.ReadInt32(slot.Reply, 4), (uint)Marshal.ReadInt32(slot.Reply, 8));
        }

        private static PingResult SendV6(Slot slot, IPAddress source, IPAddress destination, int timeoutMs)
        {
            uint replies = Icmp6SendEcho2(
                slot.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                ToSockAddrIn6(source), ToSockAddrIn6(destination),
                slot.Request, PayloadSize, IntPtr.Zero,
                slot.Reply, ReplyBufferSize, (uint)timeoutMs);
            if (replies == 0)
            {
                return Marshal.GetLastWin32Error() == IpGeneralFailure ? PingResult.BlockedByFirewall : PingResult.Failed;
            }

            // ICMPV6_ECHO_REPLY: a packed 26-byte IPV6_ADDRESS_EX, padded to 28, then Status and RoundTripTime.
            return Parse((uint)Marshal.ReadInt32(slot.Reply, 28), (uint)Marshal.ReadInt32(slot.Reply, 32));
        }

        private static PingResult Parse(uint status, uint roundTrip) => status switch
        {
            0 => PingResult.Reply(roundTrip),
            IpGeneralFailure => PingResult.BlockedByFirewall,
            _ => PingResult.Failed
        };

        // IPAddr is the address in network byte order, which is exactly the byte layout GetAddressBytes returns.
        private static uint ToIpAddr(IPAddress address) => BitConverter.ToUInt32(address.GetAddressBytes(), 0);

        // SOCKADDR_IN6: family, port, flow info, 16 address bytes, scope ID.
        private static byte[] ToSockAddrIn6(IPAddress address)
        {
            var buffer = new byte[28];
            BitConverter.GetBytes(AfInet6).CopyTo(buffer, 0);
            address.GetAddressBytes().CopyTo(buffer, 8);
            BitConverter.GetBytes((uint)address.ScopeId).CopyTo(buffer, 24);
            return buffer;
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern IntPtr IcmpCreateFile();

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern IntPtr Icmp6CreateFile();

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint IcmpSendEcho2Ex(
            IntPtr icmpHandle,
            IntPtr eventHandle,
            IntPtr apcRoutine,
            IntPtr apcContext,
            uint sourceAddress,
            uint destinationAddress,
            IntPtr requestData,
            ushort requestSize,
            IntPtr requestOptions,
            IntPtr replyBuffer,
            uint replySize,
            uint timeout);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint Icmp6SendEcho2(
            IntPtr icmpHandle,
            IntPtr eventHandle,
            IntPtr apcRoutine,
            IntPtr apcContext,
            byte[] sourceAddress,
            byte[] destinationAddress,
            IntPtr requestData,
            ushort requestSize,
            IntPtr requestOptions,
            IntPtr replyBuffer,
            uint replySize,
            uint timeout);
    }
}
