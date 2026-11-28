<p align="center"><img src="Logo.png" alt="NetPulse" width="280"></p>

# 🚀 NetPulse

**NetPulse** is a lightweight Windows application built with C# and .NET 9.0 that keeps your gaming connection on its best link. It tests your connections (Ethernet, Wi-Fi, a USB-tethered phone, up to four of them) against a game server, moves your traffic to a backup when the primary becomes unstable, and goes back to the primary once it's stable again, ensuring that your network is as reliable as possible for competitive gaming!

---

## ✨ Features

- 📡 **Real-Time Ping Monitoring**: Tests every connection against one or more game servers, as often as four times a second.
- 🔀 **Ranked Connections**: List two to four connections in order of preference, each with a name of your own. The first is the primary.
- 🔄 **Automatic Switching**: Moves off a connection after a set number of bad checks (straight away if its adapter goes down), but only to one that's actually doing better. If every connection is struggling, NetPulse stays put and tells you.
- 🔙 **Smart Revert**: A higher-ranked connection takes back over after a set number of good checks in a row, optionally with a margin under the threshold so a link hovering at the limit doesn't flip back and forth.
- 🎯 **Steadier Decisions**: Send several pings per check and NetPulse uses the median, so one stray spike or drop doesn't trigger a switch. Packet loss is measured too.
- 🧪 **Different Ways to Test**: ICMP ping, or TCP connect time to a port for servers that ignore pings. IPv6 servers work too.
- ✋ **Manual Control**: Right-click a connection's card (or use the tray menu, or **Ctrl+Alt+N**) to switch to it now. NetPulse holds it until you resume automatic switching, or until it stops working.
- 📊 **Live Dashboard**: A large live ping readout, a ping graph with a line per connection, and a card per connection showing its role, whether it's active, its latest ping and any packet loss.
- 📈 **Session Stats**: Average, best, worst and 95th-percentile ping, jitter, packet loss and time active for each connection, plus every switch and why it happened. Export the checks or the switches as CSV.
- 🪟 **Mini Mode**: A small always-on-top strip for over your game: the active connection's ping (or every connection's), a mini graph and start/stop. It never takes focus from the game, and can be made see-through, locked in place or click-through.
- 🔔 **Tray Icon & Notifications**: The NetPulse pin in the tray carries a coloured dot showing the current state, and Windows notifications tell you when NetPulse switches. The tray menu can start and stop monitoring, switch connections and open the stats.
- ⌨️ **Keyboard Shortcuts**: Toggle the mini strip, start or stop, switch connections and more without leaving your game.
- 🎮 **Game Awareness**: Optionally start monitoring when one of your games launches and stop when it closes. Server presets cover Epic Games' regional ping servers and public DNS, and you can add your own.
- 🖥️ **Start With Windows**: Optionally start at sign-in (in the tray, the mini strip or the dashboard) and start monitoring straight away.
- 🎨 **Quiet, Colour-Coded Log**: Shows what changed plus a one-line summary each minute, or every check if you prefer. It can also be saved to a file each day.
- 🧹 **Clean Adapter Lists**: Only real Ethernet and Wi-Fi hardware is offered by default, and each other kind of adapter (virtual machine, VPN, Bluetooth, Wi-Fi Direct, other) can be switched on separately.
- 💾 **Remembers Your Settings**: Everything is saved to `%AppData%\NetPulse\settings.json`.
- ⚙️ **Windows Integration**: Switches by changing adapter route priority (interface metrics) directly through Windows' networking API, which takes milliseconds. Every connection stays up and keeps being tested, and automatic metrics are restored when monitoring stops, even after a crash.
- 📦 **Single-File Executable**: Publish one self-contained `NetPulse.exe` for easy sharing.

---

## 🎮 Usage

1. **Launch NetPulse**:

   - Run `NetPulse.exe` as administrator to allow network adapter control. Only one copy runs at a time; starting it again brings the running one forward.

2. **Check the Setup**:

   - The **setup card** on the dashboard sums up what NetPulse watches, your connections in order, and when it switches. Click **Change** (or **Settings** at the top) to adjust anything. All settings live in one **Settings** window, described [below](#️-settings). On first run NetPulse picks your Ethernet adapter as the primary and Wi-Fi as the backup.

3. **Start Monitoring**:

   - Click **Start monitoring**. Every check tests all your connections at once, each from its own address. NetPulse:
     - Stays on the active connection while it's under the threshold.
     - Moves away after the set number of bad checks in a row (straight away if its adapter goes down), to the highest-ranked connection that's under the threshold, or failing that the fastest one that's clearly better. If none is, it stays and lets you know all connections are struggling.
     - Moves back to a higher-ranked connection once it has been good for a few checks in a row (3 by default).

4. **Switch Manually**:

   - Right-click a connection's card and choose **Use … now**, pick one from the tray menu's **Switch to**, or press **Ctrl+Alt+N** for the next one. NetPulse holds your pick (the pill says **HELD**) until you click **Resume automatic switching**, or until that connection stops working.

5. **Stop Monitoring**:

   - Click **Stop monitoring**. Automatic adapter priority is restored.

6. **View Status**:

   - The dashboard shows the live ping, a graph of recent pings with a coloured line per connection, and a card per connection.
   - **Stats** opens the session stats: per connection, the average, best, worst and 95th-percentile ping, jitter, packet loss and time active, over the whole session or the last few minutes, plus every switch and its reason. **Export** saves the raw checks or the switches as CSV.
   - The log shows what changed, plus a one-line summary each minute (e.g. `Last minute: Ethernet avg 21 ms, jitter 2 ms, 0% loss · Wi-Fi avg 38 ms, jitter 6 ms, 1.7% loss`).

7. **Mini Mode & Tray**:

   - Click **Mini** (or press **Ctrl+Alt+M**) for the always-on-top strip. Drag it anywhere, and click **⤢** to return to the dashboard. It never takes focus, so clicking it doesn't pull you out of your game.
   - Minimize to hide NetPulse in the system tray. Double-click the tray icon to bring it back, or right-click it for the dashboard, mini mode, stats, settings, start/stop, **Switch to**, click-through and exit.
   - Closing the window exits NetPulse and restores automatic adapter priority.

### ⚙️ Settings

Everything is in one window, with a page per topic. While monitoring, changes on the first three pages apply once monitoring restarts: **Save & restart monitoring** does that straight away. The other pages apply as soon as you save.

- **Mode & server**: Choose what NetPulse does:
  - **Game server**: Use your primary connection, and switch to a backup when the ping to your game server gets too high. Enter the server to ping, such as `ping-naw.ds.on.epicgames.com`, or pick one from **Presets ▾** (Epic Games' regional ping servers and public DNS, and you can save your own). You can list several servers separated by commas; each check uses their median.
  - **VPN**: Keep your VPN on whichever connection is faster (see [Using NetPulse with a VPN](#-using-netpulse-with-a-vpn-eg-protonvpn)). Enter the test address excluded from your VPN.
- **Connections**: Your connections in order of preference. The first row is the **primary**; the rest are backups, tried in order. Use **▲ ▼** to reorder, **✕** to remove, **+ Add a backup connection** for up to four, and type a name of your own next to each one (otherwise the Windows adapter name is shown). Only real Ethernet and Wi-Fi hardware is listed, with connected adapters first. Under **Show additional adapters**, turn on any other kind to list it too; each shows how many adapters of that type this PC has:
  - **Virtual machine**: Hyper-V/WSL `vEthernet`, VMware, VirtualBox, Parallels, Docker. With a Hyper-V external switch, your connection's IP lives on the `vEthernet` adapter, not the physical one, so turn this on.
  - **VPN**: WireGuard/Wintun, OpenVPN/TAP, Tailscale, ZeroTier and other VPN clients.
  - **Bluetooth**: Bluetooth network (PAN) connections.
  - **Wi-Fi Direct**: Windows' virtual Wi-Fi Direct / hotspot adapters.
  - **Other**: Anything NetPulse can't place, such as tunnels, mobile broadband or unrecognised adapters.
- **Switching**:
  - **Ping threshold (ms)**: The highest ping you'll accept (e.g. `50`).
  - **Bad checks before switching**: How many bad checks in a row before switching away (e.g. `3`). In VPN mode this is **Faster checks before moving the VPN**.
  - **Margin (ms)**: How much faster another connection has to be before NetPulse moves to it when no connection is under the threshold (and, in VPN mode, always).
  - **Good checks before switching back** and **Switch-back margin (ms)**: How long, and how far under the threshold, a higher-ranked connection has to be good before it takes back over.
  - Under **Switching logic**: **Check every (seconds)**, from every `0.25` seconds up. **Pings per check** (1–5, NetPulse uses the median). **Test method**: **ICMP** (ping) or **TCP** (connect time to a **TCP port**, `443` by default), for game servers that don't accept pings.
- **Startup & games**: Start NetPulse when you sign in to Windows (opening in the tray, the mini strip or the dashboard), and start monitoring as soon as it opens. **Monitor while a game is running**: list each game's program name (**Add a running app ▾** lists the ones open right now). Monitoring starts when one launches and stops when it closes, unless you started it yourself; if you stop it while the game runs, it stays off until the game closes.
- **Mini strip & keys**: Opacity, show all connections (not just the active one), lock position, and click-through (clicks go to the game underneath; turn it off from the tray menu or with **Ctrl+Alt+T**). Keyboard shortcuts can be turned off here:

  | Shortcut | Does |
  | --- | --- |
  | Ctrl+Alt+M | Mini strip / dashboard |
  | Ctrl+Alt+S | Start or stop monitoring |
  | Ctrl+Alt+N | Switch to the next connection |
  | Ctrl+Alt+A | Resume automatic switching |
  | Ctrl+Alt+T | Mini strip click-through on/off |

- **Log**: Log every check instead of just changes, and save the log to a file each day in `%AppData%\NetPulse\logs` (kept for two weeks).

> **A note on switching mid-game:** Windows keeps a connection that's already open on the address it started from. Changing the priority moves new connections straight away, but a game's existing session may stay on the old link until it reconnects.

---

## 🔒 Using NetPulse with a VPN (e.g. ProtonVPN)

If all your traffic goes through a VPN, **VPN mode** keeps the VPN on whichever connection underneath it is fastest, for example Wi-Fi or a USB-tethered phone. It works even if your Wi-Fi blocks the game server directly, because NetPulse tests a different address.

**How it works**

- A VPN's firewall blocks everything outside the tunnel, even pings from apps you exclude from it. But it lets traffic to an **IP address you exclude** through, for any app and over any connection. So every check, NetPulse pings that **Test address** (default `1.1.1.1`) from each of your connections, outside the VPN.
- When another connection has been faster by at least **Margin (ms)** for **Faster checks before moving the VPN** checks in a row (a connection that stops replying counts as slower), NetPulse moves the VPN over.
- If the VPN moves by itself (say it reconnects after a drop), NetPulse notices within about 10 seconds and follows it.

**Moving the VPN**

- NetPulse needs the VPN to use a **TCP protocol**. In ProtonVPN, set the protocol to **WireGuard (TCP)**. UDP tunnels can't be moved without turning an adapter off, so NetPulse doesn't support them.
- On a switch, NetPulse sets the new connection as preferred and moves the VPN's pinned server routes to it. It then resets the tunnel's TCP connection, so the VPN reconnects over the new link within seconds. Your game is cut off until the VPN has reconnected.

**Setup**

1. **Exclude the test address from the VPN.** In ProtonVPN, open **Settings → Split tunneling**, use **Standard** mode, and under **IP addresses** add `1.1.1.1` (or whatever you set as **Test address**). Only traffic to that one address skips the VPN, and NetPulse's pings are the only thing that normally goes there. Excluding the NetPulse app isn't needed.
2. **Use a TCP protocol** in the VPN: in ProtonVPN, **WireGuard (TCP)**.
3. In NetPulse's **Settings**, choose **VPN** under **Mode & server**, and on **Connections** pick the **real** connections (e.g. your Wi-Fi adapter and the USB tether), not the VPN tunnel adapter.
4. On **Switching**, set **Margin (ms)** and **Faster checks before moving the VPN** to taste. Each switch makes the VPN reconnect for a few seconds, so a margin stops back-and-forth switching when connections are similar.

The numbers NetPulse shows in VPN mode are each connection's own ping to the test address, which shows how good each connection is right now.

---

## 🛠️ Prerequisites

To run or build NetPulse, you’ll need:

- **Windows 10 or later** 🪟
- **.NET 9.0 SDK** 💻 (or newer): Download from dotnet.microsoft.com.
- **Administrative Privileges** 🔑: Needed to change adapter priority. The app asks for elevation when it starts.

---

## 📥 Building From Source

1. **Clone the Repository**:

   ```bash
   git clone https://github.com/skylermedia/NetPulse.git
   cd NetPulse/NetPulse
   ```

2. **Build the Project**:

   ```bash
   dotnet build
   ```

3. **Run the Application** (from an administrator terminal):

   ```bash
   dotnet run
   ```

---

## ✏️ Editing the App's Text

Every word NetPulse shows (labels, buttons, tips, log lines, notifications and error messages) lives in one plain text file, [`NetPulse/AppText.txt`](NetPulse/AppText.txt), grouped by screen. It's built into the app, so rebuild after changing it.

```ini
[Dashboard]
Start = Start monitoring
SubBackup = on {link} (backup) · {primary} {primaryPing}
```

- Change the text after the `=`, and keep the key before it. Code asks for a line by key: `T("Dashboard.Start")`.
- Words in `{braces}` are filled in by the code. Keep them, though you can move them around in the sentence.
- `{checks|check|checks}` picks the first word when the number is 1 and the second otherwise.
- `\n` starts a new line, and lines starting with `#` are notes.
- A key the code asks for that's missing from the file shows on screen as `[Section.Key]`. When you add text to the code, add its line to the file too.

---

## 📦 Building as a Single File

To distribute NetPulse as a single executable that runs without installing .NET:

1. **Publish** with the included profile (self-contained, single file, precompiled for a faster start):

   ```bash
   dotnet publish -p:PublishProfile=SingleFile
   ```

2. **Locate the Executable**: `bin/Release/publish/NetPulse.exe`.

3. **Distribute**: Share `NetPulse.exe` and run it as administrator on 64-bit Windows 10/11.

---

## 🐛 Troubleshooting

- **Build Errors**:

  - Clear build artifacts and rebuild:

    ```bash
    rmdir /s /q bin obj
    dotnet build
    ```

- **Adapter Switching Failures**:

  - Ensure `NetPulse.exe` is run as administrator.
  - If the log says NetPulse is using PowerShell instead, it couldn't change the settings directly; switching still works, just more slowly. Please open an issue with the message.
  - Verify adapter names and metrics:

    ```powershell
    Get-NetIPInterface -AddressFamily IPv4 | Select-Object InterfaceAlias, InterfaceMetric, AutomaticMetric
    ```

  - If an older NetPulse version left an adapter disabled, re-enable it (it won't be listed otherwise):

    ```cmd
    netsh interface set interface "Wi-Fi" enable
    ```

- **Window Too Tall or Cramped**

  - Resize the window; the log takes up the leftover space and the dashboard scrolls if needed.

- **A Keyboard Shortcut Doesn't Work**

  - Another app already uses it; the log says which. Turn shortcuts off under **Settings → Mini strip & keys** if they clash with a game.

- **Build Says It Can't Make the Icon**

  - The app icon and logo mark are made from `Logo.png` during the build by `NetPulse/Branding/MakeBrandAssets.ps1`, using Windows PowerShell. Make sure `Logo.png` is at the repository root. To rebrand, replace `Logo.png`; the next build picks it up.

- **Reset Saved Settings**

  - Close NetPulse and delete `%AppData%\NetPulse\settings.json`.

- **Ping Issues**:

  - Ensure the server is reachable (e.g. `ping 8.8.8.8` in Command Prompt).
  - Some servers ignore pings: switch **Settings → Switching → Test method** to **TCP** and pick a port the server answers on (e.g. `443`).

---

## 🤝 Contributing

We welcome contributions to make NetPulse even better! 🌟

1. **Fork the Repository**:

   - Click the "Fork" button on GitHub.

2. **Create a Branch**:

   ```bash
   git checkout -b feature/your-feature
   ```

3. **Make Changes**:

   - Add features, fix bugs, or improve documentation.

4. **Commit and Push**:

   ```bash
   git commit -m "Add your feature"
   git push origin feature/your-feature
   ```

5. **Open a Pull Request**:

   - Submit a pull request with a clear description of your changes.

---

## 📜 License

This project is licensed under the **MIT License**. See the LICENSE file for details.

---

## 🙌 Acknowledgments

- Built with ❤️ using .NET 9.0 and C# by Skyler Szijjarto.
