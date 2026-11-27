using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace NetPulse
{
    internal enum AdapterCategory
    {
        Ethernet,        // Real wired hardware: always listed in the Ethernet dropdown
        WiFi,            // Real wireless hardware: always listed in the Wi-Fi dropdown
        VirtualMachine,  // Hyper-V/WSL vEthernet, VMware, VirtualBox, Parallels, Docker
        Vpn,             // WireGuard/Wintun, TAP-based and other VPN clients
        Bluetooth,       // Bluetooth PAN
        WifiDirect,      // Wi-Fi Direct / hosted network virtual adapters
        Other            // Anything else: tunnels, mobile broadband, unidentified adapters
    }

    // Sorts adapters into categories so the dropdowns can show real Ethernet / Wi-Fi hardware
    // by default and let each kind of extra adapter be switched on separately.
    //
    // Windows lists lots of software adapters alongside the real ones, and their Windows type
    // is often "Ethernet" or "Wireless", so the type alone isn't enough. What does tell them
    // apart is the device's Plug and Play ID, which starts with the bus it's attached to:
    // real hardware sits on PCI\, USB\, SD\, VMBUS\ (a VM's own NIC) and so on, while software
    // adapters are created under ROOT\, SWD\, BTH\ or a {GUID}\ enumerator, or have no ID at all.
    // Software adapters are then sorted by bus and driver name.
    internal static class AdapterFilter
    {
        private const string NetworkClassKey = @"SYSTEM\CurrentControlSet\Control\Network\{4D36E972-E325-11CE-BFC1-08002BE10318}";
        private const string WifiDirectEnumerator = "{5d624f94-8850-40c3-a3fa-a4fd2080baf3}";

        private static readonly string[] SoftwareBusPrefixes = { @"ROOT\", @"SWD\", @"BTH\", @"BTHENUM\", "{" };

        private static readonly string[] VirtualMachineKeywords =
        {
            "hyper-v", "vethernet", "vmware", "virtualbox", "vbox", "parallels", "docker", "wsl"
        };

        private static readonly string[] VpnKeywords =
        {
            "vpn", "wireguard", "wintun", "tap-windows", "tap adapter", "openvpn", "nordlynx",
            "tailscale", "zerotier", "anyconnect", "fortinet", "forticlient", "globalprotect",
            "pangp", "sonicwall", "hamachi", "mullvad", "softether"
        };

        public static AdapterCategory Classify(NetworkInterface ni)
        {
            string pnpId = GetPnpInstanceId(ni.Id) ?? "";
            bool isHardware = pnpId.Length > 0 && !SoftwareBusPrefixes.Any(p => pnpId.StartsWith(p, StringComparison.OrdinalIgnoreCase));

            // Hardware is decided first, so a VM guest's own NIC (VMBUS\, "Hyper-V Network
            // Adapter") still counts as real Ethernet inside that VM.
            if (isHardware && IsEthernetType(ni))
            {
                return AdapterCategory.Ethernet;
            }
            if (isHardware && ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            {
                return AdapterCategory.WiFi;
            }

            string text = $"{ni.Name} {ni.Description}".ToLowerInvariant();
            if (pnpId.StartsWith(@"BTH\", StringComparison.OrdinalIgnoreCase)
                || pnpId.StartsWith(@"BTHENUM\", StringComparison.OrdinalIgnoreCase)
                || text.Contains("bluetooth"))
            {
                return AdapterCategory.Bluetooth;
            }
            if (pnpId.StartsWith(WifiDirectEnumerator, StringComparison.OrdinalIgnoreCase) || text.Contains("wi-fi direct"))
            {
                return AdapterCategory.WifiDirect;
            }
            if (VirtualMachineKeywords.Any(text.Contains))
            {
                return AdapterCategory.VirtualMachine;
            }
            if (pnpId.StartsWith(@"SWD\", StringComparison.OrdinalIgnoreCase) || VpnKeywords.Any(text.Contains))
            {
                return AdapterCategory.Vpn;
            }
            return AdapterCategory.Other;
        }

        private static bool IsEthernetType(NetworkInterface ni) => ni.NetworkInterfaceType
            is NetworkInterfaceType.Ethernet
            or NetworkInterfaceType.Ethernet3Megabit
            or NetworkInterfaceType.FastEthernetT
            or NetworkInterfaceType.FastEthernetFx
            or NetworkInterfaceType.GigabitEthernet;

        // Unknown or unreadable IDs return null, which counts as a software adapter, so a broken
        // lookup hides adapters rather than flooding the list. The "Other" option shows them.
        private static string? GetPnpInstanceId(string adapterId)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey($@"{NetworkClassKey}\{adapterId}\Connection");
                return key?.GetValue("PnPInstanceId") as string;
            }
            catch
            {
                return null;
            }
        }
    }
}
