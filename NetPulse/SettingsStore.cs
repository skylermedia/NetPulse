using System.Text.Json;
using System.Text.Json.Serialization;

namespace NetPulse
{
    // One connection in the ranked list: the Windows adapter and an optional name of your own.
    internal sealed record LinkSetting(string Adapter, string? Name);

    internal sealed record ServerPreset(string Name, string Address);

    // Where NetPulse opens when Windows starts it at sign-in.
    internal enum LaunchView { Dashboard, Tray, Mini }

    // Everything NetPulse remembers between launches. Missing fields fall back to these defaults.
    internal sealed record AppSettings
    {
        // Several servers can be listed, separated by commas.
        public string Server { get; init; } = "ping-naw.ds.on.epicgames.com";
        public int Threshold { get; init; } = 50;
        public double Interval { get; init; } = 1;
        public int MaxFailures { get; init; } = 3;

        // The connections in order of preference; the first is the primary. Null in settings
        // saved before NetPulse supported more than two, which used the three fields below.
        public LinkSetting[]? Links { get; init; }
        public string? EthernetAdapter { get; init; }
        public string? WifiAdapter { get; init; }
        public bool WifiIsPrimary { get; init; }
        // Extra adapter types to list alongside real Ethernet / Wi-Fi hardware.
        public bool ShowVirtualMachineAdapters { get; init; }
        public bool ShowVpnAdapters { get; init; }
        public bool ShowBluetoothAdapters { get; init; }
        public bool ShowWifiDirectAdapters { get; init; }
        public bool ShowOtherAdapters { get; init; }

        // VPN mode: each link pings TestAddress outside the VPN, and NetPulse keeps the tunnel on
        // whichever link is faster by SwitchMarginMs for MaxFailures checks in a row. The address
        // must be excluded from the VPN (ProtonVPN: split tunnelling IP addresses).
        public bool VpnMode { get; init; }
        public string TestAddress { get; init; } = "1.1.1.1";
        public int SwitchMarginMs { get; init; } = 10;

        // How each check tests a link.
        public int PingsPerCheck { get; init; } = 1;
        public ProbeMethod ProbeMethod { get; init; } = ProbeMethod.Icmp;
        public int TcpPort { get; init; } = 443;
        // Switching back to a higher-ranked link: how many good checks in a row it takes, and how
        // far under the threshold a check has to be to count.
        public int StableChecks { get; init; } = 3;
        public int ReturnMarginMs { get; init; }

        // Log
        public bool VerboseLog { get; init; }
        public bool WriteLogFile { get; init; } = true;

        // Startup and games
        public LaunchView AutostartView { get; init; } = LaunchView.Tray;
        public bool StartMonitoringOnLaunch { get; init; }
        public bool AutoMonitorGames { get; init; }
        public string[] GameProcesses { get; init; } = Array.Empty<string>();

        // Mini strip
        public int MiniOpacity { get; init; } = 100;
        public bool MiniShowAllLinks { get; init; }
        public bool MiniLocked { get; init; }
        public bool MiniClickThrough { get; init; }

        public bool HotkeysEnabled { get; init; } = true;

        // Null until you change the list, so new defaults still reach you.
        public ServerPreset[]? ServerPresets { get; init; }

        // Adapters NetPulse put on manual metrics. Set while monitoring and cleared after a clean
        // stop, so a crash or killed process gets cleaned up on the next launch.
        public string[]? AdaptersToRestore { get; init; }
        public int? MiniX { get; init; }
        public int? MiniY { get; init; }

        // The ranked connections, converting settings from before multi-link support.
        public LinkSetting[] RankedLinks()
        {
            if (Links is { Length: > 0 } links)
            {
                return links;
            }
            var ethernet = EthernetAdapter != null ? new LinkSetting(EthernetAdapter, null) : null;
            var wifi = WifiAdapter != null ? new LinkSetting(WifiAdapter, null) : null;
            var ordered = WifiIsPrimary ? new[] { wifi, ethernet } : new[] { ethernet, wifi };
            return ordered.OfType<LinkSetting>().ToArray();
        }

        public ServerPreset[] Presets() => ServerPresets ?? DefaultPresets;

        // The extra adapter types that are listed alongside real Ethernet / Wi-Fi hardware.
        public HashSet<AdapterCategory> ShownAdapterTypes()
        {
            var shown = new HashSet<AdapterCategory>();
            if (ShowVirtualMachineAdapters) shown.Add(AdapterCategory.VirtualMachine);
            if (ShowVpnAdapters) shown.Add(AdapterCategory.Vpn);
            if (ShowBluetoothAdapters) shown.Add(AdapterCategory.Bluetooth);
            if (ShowWifiDirectAdapters) shown.Add(AdapterCategory.WifiDirect);
            if (ShowOtherAdapters) shown.Add(AdapterCategory.Other);
            return shown;
        }

        // Epic Games' regional ping servers (the ones Fortnite's matchmaking measures), plus public DNS.
        public static readonly ServerPreset[] DefaultPresets =
        {
            new(T("Presets.EpicNaEast"), "ping-nae.ds.on.epicgames.com"),
            new(T("Presets.EpicNaCentral"), "ping-nac.ds.on.epicgames.com"),
            new(T("Presets.EpicNaWest"), "ping-naw.ds.on.epicgames.com"),
            new(T("Presets.EpicEurope"), "ping-eu.ds.on.epicgames.com"),
            new(T("Presets.EpicOceania"), "ping-oce.ds.on.epicgames.com"),
            new(T("Presets.EpicBrazil"), "ping-br.ds.on.epicgames.com"),
            new(T("Presets.EpicAsia"), "ping-asia.ds.on.epicgames.com"),
            new(T("Presets.EpicMiddleEast"), "ping-me.ds.on.epicgames.com"),
            new(T("Presets.Cloudflare"), "1.1.1.1"),
            new(T("Presets.Google"), "8.8.8.8"),
            new(T("Presets.Quad9"), "9.9.9.9")
        };
    }

    internal static class SettingsStore
    {
        public static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NetPulse");

        public static readonly string FilePath = Path.Combine(Folder, "settings.json");

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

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
