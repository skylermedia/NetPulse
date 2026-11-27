using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace NetPulse
{
    // Decides which adapters belong in the Ethernet / Wi-Fi dropdowns by default.
    //
    // Windows lists lots of software adapters alongside the real ones (Hyper-V/WSL, VMware,
    // VirtualBox, VPNs, Bluetooth PAN, Wi-Fi Direct). Their Windows type is often "Ethernet" or
    // "Wireless", so the type alone isn't enough. What does tell them apart is the device's
    // Plug and Play ID, which starts with the bus it's attached to:
    // real hardware sits on PCI\, USB\, SD\, VMBUS\ (a VM's own NIC) and so on, while
    // software adapters are created under ROOT\, SWD\, BTH\ or a {GUID}\ enumerator.
    internal static class AdapterFilter
    {
        private const string NetworkClassKey = @"SYSTEM\CurrentControlSet\Control\Network\{4D36E972-E325-11CE-BFC1-08002BE10318}";

        private static readonly string[] SoftwareBusPrefixes =
        {
            @"ROOT\",     // Hyper-V/WSL vEthernet, VMware, VirtualBox, TAP-based VPNs
            @"SWD\",      // Software devices: Wintun/WireGuard VPNs, RAS
            @"BTH\",      // Bluetooth PAN
            @"BTHENUM\",  // Bluetooth PAN (older drivers)
            "{"           // Wi-Fi Direct and other GUID-enumerated virtual adapters
        };

        public static bool IsEthernetCandidate(NetworkInterface ni) => IsEthernetType(ni) && IsHardware(ni);

        public static bool IsWifiCandidate(NetworkInterface ni) =>
            ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && IsHardware(ni);

        private static bool IsEthernetType(NetworkInterface ni) => ni.NetworkInterfaceType
            is NetworkInterfaceType.Ethernet
            or NetworkInterfaceType.Ethernet3Megabit
            or NetworkInterfaceType.FastEthernetT
            or NetworkInterfaceType.FastEthernetFx
            or NetworkInterfaceType.GigabitEthernet;

        // Unknown or unreadable IDs count as software, so a broken lookup hides adapters
        // rather than flooding the list; "Show all adapters" is the way around that.
        private static bool IsHardware(NetworkInterface ni)
        {
            string? pnpId = GetPnpInstanceId(ni.Id);
            if (string.IsNullOrEmpty(pnpId))
            {
                return false;
            }
            string id = pnpId;
            return !SoftwareBusPrefixes.Any(prefix => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        }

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
