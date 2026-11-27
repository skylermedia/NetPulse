using System;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Linq;

namespace NetPulse
{
    public partial class Form1 : Form
    {
        // Lower metric = preferred route. The active link gets PreferredMetric, the other FallbackMetric.
        private const int PreferredMetric = 5;
        private const int FallbackMetric = 50;
        private const int MaxStableChecks = 3;

        private CancellationTokenSource? cancellationTokenSource;
        private Task? monitorTask;
        private bool closeAfterStop;

        public Form1()
        {
            InitializeComponent();
            FormClosing += Form1_FormClosing;
        }

        private void Form1_Load(object? sender, EventArgs e)
        {
            PopulateNetworkAdapters();
        }

        private void PopulateNetworkAdapters()
        {
            try
            {
                ethernetComboBox.Items.Clear();
                wifiComboBox.Items.Clear();

                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    var item = new AdapterItem(ni.Name, $"{ni.Name} ({ni.OperationalStatus})");
                    string name = ni.Name.ToLowerInvariant();
                    string description = ni.Description.ToLowerInvariant();

                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet || name.Contains("ethernet") || description.Contains("ethernet"))
                    {
                        ethernetComboBox.Items.Add(item);
                    }
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || name.Contains("wi-fi") || description.Contains("wi-fi") || description.Contains("wireless"))
                    {
                        wifiComboBox.Items.Add(item);
                    }
                }

                ethernetComboBox.DisplayMember = nameof(AdapterItem.Display);
                wifiComboBox.DisplayMember = nameof(AdapterItem.Display);

                if (ethernetComboBox.Items.Count > 0) ethernetComboBox.SelectedIndex = 0;
                if (wifiComboBox.Items.Count > 0) wifiComboBox.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                UpdateStatus($"Error loading adapters: {ex.Message}");
            }
        }

        private async void StartButton_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(serverTextBox.Text)
                || ethernetComboBox.SelectedItem is not AdapterItem ethernet
                || wifiComboBox.SelectedItem is not AdapterItem wifi)
            {
                UpdateStatus("Please fill all fields.");
                return;
            }
            if (ethernet.Name.Equals(wifi.Name, StringComparison.OrdinalIgnoreCase))
            {
                UpdateStatus("Pick two different adapters.");
                return;
            }

            var ethernetLink = new Link(ethernet.Name, "Ethernet");
            var wifiLink = new Link(wifi.Name, "Wi-Fi");
            bool wifiIsPrimary = primaryComboBox.SelectedIndex == 1;
            var primary = wifiIsPrimary ? wifiLink : ethernetLink;
            var backup = wifiIsPrimary ? ethernetLink : wifiLink;

            SetInputsEnabled(false);
            startButton.Enabled = false;
            stopButton.Enabled = true;
            var cts = new CancellationTokenSource();
            cancellationTokenSource = cts;

            try
            {
                monitorTask = MonitorNetworkAsync(
                    serverTextBox.Text.Trim(),
                    (int)thresholdNumeric.Value,
                    (int)intervalNumeric.Value,
                    (int)failuresNumeric.Value,
                    primary,
                    backup,
                    cts.Token);
                await monitorTask;
            }
            catch (Exception ex)
            {
                UpdateStatus($"Error: {ex.Message}");
            }
            finally
            {
                cts.Dispose();
                cancellationTokenSource = null;
                monitorTask = null;
                SetInputsEnabled(true);
                startButton.Enabled = true;
                stopButton.Enabled = false;
                UpdateStatus("Monitoring stopped.");
            }

            if (closeAfterStop)
            {
                Close();
            }
        }

        // Settings are read once at start, so lock them while monitoring to avoid implying live changes.
        private void SetInputsEnabled(bool enabled)
        {
            serverTextBox.Enabled = enabled;
            thresholdNumeric.Enabled = enabled;
            intervalNumeric.Enabled = enabled;
            failuresNumeric.Enabled = enabled;
            ethernetComboBox.Enabled = enabled;
            wifiComboBox.Enabled = enabled;
            primaryComboBox.Enabled = enabled;
        }

        private void StopButton_Click(object? sender, EventArgs e)
        {
            if (cancellationTokenSource != null && !cancellationTokenSource.IsCancellationRequested)
            {
                stopButton.Enabled = false;
                UpdateStatus("Stopping...");
                cancellationTokenSource.Cancel();
            }
        }

        private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            // Let the monitor loop restore the adapter metrics before the window goes away.
            if (monitorTask != null)
            {
                e.Cancel = true;
                closeAfterStop = true;
                cancellationTokenSource?.Cancel();
            }
        }

        private async Task MonitorNetworkAsync(string server, int threshold, int interval, int maxFailures, Link primary, Link backup, CancellationToken token)
        {
            int timeout = Math.Max(1000, threshold * 2);
            int failureCount = 0;
            int primaryStableCount = 0;

            bool onPrimary = IsAdapterUp(primary.Adapter);
            await ApplyPreferredLinkAsync(onPrimary ? primary : backup, onPrimary ? backup : primary);
            UpdateStatus($"Monitoring started on {(onPrimary ? primary : backup).Label} (primary: {primary.Label}, backup: {backup.Label}).");

            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        var target = await ResolveIPv4Async(server, token);

                        // The primary is always probed from its own address, even while the backup carries the traffic.
                        bool isPrimaryUp = IsAdapterUp(primary.Adapter);
                        var primaryPing = isPrimaryUp
                            ? await PingFromAdapterAsync(target, primary.Adapter, timeout)
                            : PingResult.Failed;
                        bool isPrimaryGood = primaryPing.Success && primaryPing.RoundtripTime <= threshold;

                        if (onPrimary)
                        {
                            if (isPrimaryGood)
                            {
                                failureCount = 0;
                                UpdateStatus($"Using {primary.Label}: {primaryPing.RoundtripTime}ms");
                            }
                            else
                            {
                                // A downed adapter switches right away; a bad ping counts toward maxFailures.
                                failureCount = isPrimaryUp ? failureCount + 1 : maxFailures;
                                UpdateStatus(isPrimaryUp
                                    ? $"{primary.Label} Issue ({failureCount}/{maxFailures}): {Format(primaryPing)}"
                                    : $"{primary.Label} adapter is down.");

                                if (failureCount >= maxFailures)
                                {
                                    onPrimary = false;
                                    await ApplyPreferredLinkAsync(backup, primary);
                                    failureCount = 0;
                                    primaryStableCount = 0;
                                    UpdateStatus($"Switched to {backup.Label}");
                                }
                            }
                        }
                        else
                        {
                            var backupPing = await PingFromAdapterAsync(target, backup.Adapter, timeout);
                            UpdateStatus($"Using {backup.Label}: Ping {Format(backupPing)}");

                            if (isPrimaryGood)
                            {
                                primaryStableCount++;
                                UpdateStatus($"{primary.Label} Check ({primaryStableCount}/{MaxStableChecks}): {primaryPing.RoundtripTime}ms");
                                if (primaryStableCount >= MaxStableChecks)
                                {
                                    onPrimary = true;
                                    await ApplyPreferredLinkAsync(primary, backup);
                                    primaryStableCount = 0;
                                    failureCount = 0;
                                    UpdateStatus($"Switched to {primary.Label}");
                                }
                            }
                            else
                            {
                                primaryStableCount = 0;
                                UpdateStatus(isPrimaryUp ? $"{primary.Label} is: {Format(primaryPing)}" : $"{primary.Label} adapter is down.");
                            }
                        }
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus($"Error: {ex.Message}");
                    }

                    // Always wait between checks, including after an error, so failures can't spin the loop.
                    try
                    {
                        await Task.Delay(interval * 1000, token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
            finally
            {
                await RestoreAutomaticMetricsAsync(primary.Adapter, backup.Adapter);
            }
        }

        private static async Task<IPAddress> ResolveIPv4Async(string server, CancellationToken token)
        {
            if (IPAddress.TryParse(server, out var literal))
            {
                return literal.AddressFamily == AddressFamily.InterNetwork
                    ? literal
                    : throw new InvalidOperationException("Only IPv4 servers are supported.");
            }

            var addresses = await Dns.GetHostAddressesAsync(server, AddressFamily.InterNetwork, token);
            return addresses.FirstOrDefault()
                ?? throw new InvalidOperationException($"No IPv4 address found for {server}.");
        }

        private static async Task<PingResult> PingFromAdapterAsync(IPAddress target, string adapterName, int timeout)
        {
            var source = GetAdapterIPv4(adapterName);
            if (source == null)
            {
                return PingResult.Failed;
            }
            return await Task.Run(() => IcmpPing.Send(source, target, timeout));
        }

        private static IPAddress? GetAdapterIPv4(string adapterName)
        {
            try
            {
                return FindAdapter(adapterName)?
                    .GetIPProperties()
                    .UnicastAddresses
                    .Select(a => a.Address)
                    .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));
            }
            catch
            {
                return null;
            }
        }

        private static bool IsAdapterUp(string adapterName)
        {
            try
            {
                return FindAdapter(adapterName)?.OperationalStatus == OperationalStatus.Up;
            }
            catch
            {
                return false;
            }
        }

        private static NetworkInterface? FindAdapter(string adapterName) =>
            NetworkInterface.GetAllNetworkInterfaces()
                .FirstOrDefault(ni => ni.Name.Equals(adapterName, StringComparison.OrdinalIgnoreCase));

        // Steers traffic by route priority instead of disabling adapters, so the idle link
        // stays connected and can still be probed.
        private Task ApplyPreferredLinkAsync(Link preferred, Link fallback) =>
            RunPowerShellAsync(
                $"Set-NetIPInterface -InterfaceAlias {Quote(preferred.Adapter)} -InterfaceMetric {PreferredMetric}; " +
                $"Set-NetIPInterface -InterfaceAlias {Quote(fallback.Adapter)} -InterfaceMetric {FallbackMetric}",
                "set adapter priority");

        private Task RestoreAutomaticMetricsAsync(string firstAdapter, string secondAdapter) =>
            RunPowerShellAsync(
                $"Set-NetIPInterface -InterfaceAlias {Quote(firstAdapter)} -AutomaticMetric Enabled; " +
                $"Set-NetIPInterface -InterfaceAlias {Quote(secondAdapter)} -AutomaticMetric Enabled",
                "restore automatic adapter priority");

        private static string Quote(string value) => "'" + value.Replace("'", "''") + "'";

        private async Task RunPowerShellAsync(string script, string action)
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
                    ?? throw new InvalidOperationException("Could not start PowerShell.");
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();
                await stdout;
                string error = (await stderr).Trim();

                if (process.ExitCode != 0)
                {
                    string firstLine = error.Split('\n').FirstOrDefault()?.Trim() ?? "";
                    UpdateStatus($"Failed to {action}: {(firstLine.Length > 0 ? firstLine : $"exit code {process.ExitCode}")}");
                }
            }
            catch (Exception ex)
            {
                UpdateStatus($"Failed to {action}: {ex.Message}");
            }
        }

        private static string Format(PingResult ping) => ping.Success ? $"{ping.RoundtripTime}ms" : "N/A";

        private void UpdateStatus(string message)
        {
            if (IsDisposed || statusTextBox.IsDisposed)
            {
                return;
            }
            if (statusTextBox.InvokeRequired)
            {
                statusTextBox.BeginInvoke(new Action(() => UpdateStatus(message)));
            }
            else
            {
                statusTextBox.AppendText($"{DateTime.Now:HH:mm:ss}: {message}\r\n");
                statusTextBox.SelectionStart = statusTextBox.Text.Length;
                statusTextBox.ScrollToCaret();
            }
        }
    }

    // One connection's role in monitoring: the Windows adapter name plus the label shown in the log.
    internal sealed record Link(string Adapter, string Label);

    internal sealed record AdapterItem(string Name, string Display)
    {
        public override string ToString() => Display;
    }

    internal readonly record struct PingResult(bool Success, long RoundtripTime)
    {
        public static PingResult Failed => new(false, 0);
    }

    // System.Net.NetworkInformation.Ping can't pick a source address, so it would follow whichever
    // route Windows prefers. IcmpSendEcho2Ex sends from a specific local IP, which ties the ping
    // to that adapter (Windows uses the strong host model for sends).
    internal static class IcmpPing
    {
        private const int PayloadSize = 32;
        private const int ReplyBufferSize = 256 + PayloadSize; // reply header + echoed data + room for an ICMP error
        private static readonly IntPtr InvalidHandle = new(-1);

        public static PingResult Send(IPAddress source, IPAddress destination, int timeoutMs)
        {
            IntPtr handle = IcmpCreateFile();
            if (handle == InvalidHandle || handle == IntPtr.Zero)
            {
                return PingResult.Failed;
            }

            IntPtr request = Marshal.AllocHGlobal(PayloadSize);
            IntPtr reply = Marshal.AllocHGlobal(ReplyBufferSize);
            try
            {
                for (int i = 0; i < PayloadSize; i++)
                {
                    Marshal.WriteByte(request, i, (byte)('a' + i % 23));
                }

                uint replies = IcmpSendEcho2Ex(
                    handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    ToIpAddr(source), ToIpAddr(destination),
                    request, PayloadSize, IntPtr.Zero,
                    reply, ReplyBufferSize, (uint)timeoutMs);
                if (replies == 0)
                {
                    return PingResult.Failed;
                }

                // Status and RoundTripTime are the 2nd and 3rd ULONGs of the reply on both 32- and 64-bit.
                uint status = (uint)Marshal.ReadInt32(reply, 4);
                uint roundTrip = (uint)Marshal.ReadInt32(reply, 8);
                return status == 0 ? new PingResult(true, roundTrip) : PingResult.Failed;
            }
            finally
            {
                Marshal.FreeHGlobal(request);
                Marshal.FreeHGlobal(reply);
                IcmpCloseHandle(handle);
            }
        }

        // IPAddr is the address in network byte order, which is exactly the byte layout GetAddressBytes returns.
        private static uint ToIpAddr(IPAddress address) => BitConverter.ToUInt32(address.GetAddressBytes(), 0);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern IntPtr IcmpCreateFile();

        [DllImport("iphlpapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IcmpCloseHandle(IntPtr handle);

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
    }
}
