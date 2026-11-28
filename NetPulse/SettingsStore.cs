using System.Text.Json;

namespace NetPulse
{
    // Everything NetPulse remembers between launches. Missing fields fall back to these defaults.
    internal sealed record AppSettings
    {
        public string Server { get; init; } = "ping-naw.ds.on.epicgames.com";
        public int Threshold { get; init; } = 50;
        public int Interval { get; init; } = 1;
        public int MaxFailures { get; init; } = 3;
        public string? EthernetAdapter { get; init; }
        public string? WifiAdapter { get; init; }
        public bool WifiIsPrimary { get; init; }
        // Extra adapter types to list alongside real Ethernet / Wi-Fi hardware.
        public bool ShowVirtualMachineAdapters { get; init; }
        public bool ShowVpnAdapters { get; init; }
        public bool ShowBluetoothAdapters { get; init; }
        public bool ShowWifiDirectAdapters { get; init; }
        public bool ShowOtherAdapters { get; init; }
        public bool SettingsExpanded { get; init; } = true;

        // VPN mode: each link pings TestAddress outside the VPN, and NetPulse keeps the tunnel on
        // whichever link is faster by SwitchMarginMs for MaxFailures checks in a row. The address
        // must be excluded from the VPN (ProtonVPN: split tunnelling IP addresses).
        public bool VpnMode { get; init; }
        public string TestAddress { get; init; } = "1.1.1.1";
        public int SwitchMarginMs { get; init; } = 10;

        // Adapters NetPulse put on manual metrics. Set while monitoring and cleared after a clean
        // stop, so a crash or killed process gets cleaned up on the next launch.
        public string[]? AdaptersToRestore { get; init; }
        public int? MiniX { get; init; }
        public int? MiniY { get; init; }
    }

    internal static class SettingsStore
    {
        public static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NetPulse", "settings.json");

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

        public static AppSettings Load(out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(FilePath))
                {
                    return new AppSettings();
                }
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) ?? new AppSettings();
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return new AppSettings();
            }
        }

        // Writes a temporary file and then swaps it in, so a crash or power cut mid-save leaves
        // either the old settings or the new ones, never a half-written file. That matters because
        // the file also holds AdaptersToRestore: if it were corrupted, the next launch would fall
        // back to defaults and never restore the adapters' automatic metrics.
        public static bool Save(AppSettings settings, out string? error)
        {
            error = null;
            string tempPath = FilePath + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, settings, Options);
                    // Make sure the data is on disk before the swap, not just in the OS cache.
                    stream.Flush(flushToDisk: true);
                }
                File.Move(tempPath, FilePath, overwrite: true);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
