# 🚀 NetPulse

**NetPulse** is a lightweight Windows application built with C# and .NET 9.0 that optimizes your network connection for gaming. It monitors ping to a game server over your primary connection (Ethernet by default, or Wi-Fi if you prefer), automatically switches to the other one if the connection becomes unstable, displays the backup's ping, and reverts to the primary when it's stable again, ensuring that your network is as reliable as possible for competitive gaming!

---

## ✨ Features

- 📡 **Real-Time Ping Monitoring**: Continuously pings a user-specified game server to check latency.
- 🔀 **Choose Your Primary**: Use Ethernet as primary with Wi-Fi as backup, or Wi-Fi as primary with Ethernet as backup.
- 🔄 **Automatic Network Switching**: Switches to the backup if the primary's ping exceeds the threshold for a set number of failures, as long as the backup is actually doing better. If the backup stops working while you're on it, NetPulse goes back to the primary.
- 📊 **Live Dashboard**: A dark-themed window with a large live ping readout, a ping graph for both connections, and a card per connection showing its role, whether it's active, and its latest ping.
- 🔙 **Smart Revert**: Reverts to the primary after three consecutive stable pings.
- 🪟 **Mini Mode**: Collapse to a small always-on-top strip (active link, ping, mini graph, start/stop) that sits over your game.
- 🔔 **Tray Icon & Notifications**: A coloured tray dot shows the current state, and Windows notifications tell you when NetPulse switches connections. Minimizing hides to the tray.
- 🎨 **Colour-Coded Log**: Green for good pings, amber for issues, red for switches and errors.
- 🧹 **Clean Adapter Lists**: Only real Ethernet and Wi-Fi hardware appears in the dropdowns by default, and each other kind of adapter (virtual machine, VPN, Bluetooth, Wi-Fi Direct, other) can be switched on separately.
- 💾 **Remembers Your Settings**: Server, thresholds, adapters, primary choice, the "Also show" adapter types and the mini strip's position are saved to `%AppData%\NetPulse\settings.json`.
- ⚙️ **Windows Integration**: Switches by changing adapter route priority (interface metrics), so both adapters stay connected and the primary keeps being tested while you're on the backup. Automatic metrics are restored when monitoring stops.
- 📦 **Single-File Executable**: Distribute as a single, self-contained executable for easy sharing.

---

## 🎮 Usage

1. **Launch NetPulse**:

   - Run `NetPulse.exe` as administrator to allow network adapter control.

2. **Configure Settings**:

   - **Game Server IP**: Enter the server’s IP address (e.g., `1.1.1.1` for testing).
   - **Ping Threshold (ms)**: Set the maximum acceptable ping (e.g., `50`).
   - **Check Interval (s)**: Define how often to ping (e.g., `1` second).
   - **Max Failures**: Set the number of failed pings before switching to the backup (e.g., `3`).
   - **Ethernet/Wi-Fi Adapters**: Select your network adapters from the dropdowns. Only real Ethernet and Wi-Fi hardware is listed, with connected adapters first; virtual, VPN, Bluetooth and Wi-Fi Direct adapters are hidden.
   - **Also show**: Tick any adapter type to add it to both dropdowns, for setups like a VPN or virtual switch as one of the links. Each option shows how many adapters of that type were found.
     - **Virtual machine**: Hyper-V/WSL `vEthernet`, VMware, VirtualBox, Parallels, Docker. With a Hyper-V external switch, your connection's IP lives on the `vEthernet` adapter, not the physical one, so tick this.
     - **VPN**: WireGuard/Wintun, OpenVPN/TAP, Tailscale, ZeroTier and other VPN clients.
     - **Bluetooth**: Bluetooth network (PAN) connections.
     - **Wi-Fi Direct**: Windows' virtual Wi-Fi Direct / hotspot adapters.
     - **Other**: Anything NetPulse can't place, such as tunnels, mobile broadband or unrecognised adapters.
   - **Primary Connection**: Pick Ethernet or Wi-Fi as the primary; the other becomes the backup.

   - Settings live in the collapsible **Settings** section and are locked while monitoring.

3. **Start Monitoring**:

   - Click **Start monitoring** to begin pinging the server.
   - The app will:
     - Monitor the primary connection's ping.
     - Switch to the backup if ping exceeds the threshold for the set number of failures, but only if the backup is replying faster (otherwise it stays put and lets you know both connections are struggling).
     - Display the backup's ping when active.
     - Revert to the primary after three stable pings, or straight away if the backup stops working while the primary is still replying.

4. **Stop Monitoring**:

   - Click **Stop monitoring** to pause the process.

5. **View Status**:

   - The dashboard shows the live ping, a graph of recent pings for both connections, and which one is active.
   - The log shows real-time updates (e.g., `Using Ethernet: 20ms`, `Using Wi-Fi: Ping 45ms`).

6. **Mini Mode & Tray**:

   - Click **⤡ Mini** to switch to the always-on-top strip. Drag it anywhere, and click **⤢** to return to the dashboard.
   - Minimize to hide NetPulse in the system tray. Double-click the tray icon to bring it back, or right-click it for Show, Mini mode, Start/Stop and Exit.
   - Closing the window exits NetPulse and restores automatic adapter priority.

---

## 🔒 Using NetPulse with a VPN (e.g. ProtonVPN)

If all your traffic goes through a VPN, **VPN mode** keeps the VPN on whichever connection underneath it is faster, for example Wi-Fi or a USB-tethered phone. It works even if your Wi-Fi blocks the game server directly, because NetPulse tests a different address.

**How it works**

- A VPN's firewall blocks everything outside the tunnel, even pings from apps you exclude from it. But it lets traffic to an **IP address you exclude** through, for any app and over either connection. So every check, NetPulse pings that **Test address** (default `1.1.1.1`) from Wi-Fi and from the other connection, outside the VPN.
- When the other connection has been faster by at least **Margin (ms)** for **Checks to switch** checks in a row (a connection that stops replying counts as slower), NetPulse moves the VPN over.
- If the VPN moves by itself (say it reconnects after a drop), NetPulse notices within about 10 seconds and follows it.

**Moving the VPN**

- NetPulse needs the VPN to use a **TCP protocol**. In ProtonVPN, set the protocol to **WireGuard (TCP)**. UDP tunnels can't be moved without turning an adapter off, so NetPulse doesn't support them.
- On a switch, NetPulse sets the new connection as preferred and moves the VPN's pinned server routes to it, all in one step. It then resets the tunnel's TCP connection, so the VPN reconnects over the new link within seconds. Your game is cut off until the VPN has reconnected.

**Setup**

1. **Exclude the test address from the VPN.** In ProtonVPN, open **Settings → Split tunneling**, use **Standard** mode, and under **IP addresses** add `1.1.1.1` (or whatever you set as **Test address**). Only traffic to that one address skips the VPN, and NetPulse's pings are the only thing that normally goes there. Excluding the NetPulse app isn't needed.
2. **Use a TCP protocol** in the VPN: in ProtonVPN, **WireGuard (TCP)**.
3. In NetPulse, pick the **real** connections in the Ethernet and Wi-Fi dropdowns (e.g. your Wi-Fi adapter and the USB tether, which appears as Ethernet), not the VPN tunnel adapter, and tick **VPN mode**.
4. Set **Margin (ms)** and **Checks to switch** to taste. Each switch makes the VPN reconnect for a few seconds, so a margin stops back-and-forth switching when both connections are similar.

The numbers NetPulse shows in VPN mode are each connection's own ping to the test address, which shows how good each connection is right now.

---

## 🛠️ Prerequisites

To run or build NetPulse, you’ll need:

- **Windows 10 or later** 🪟: Required for Windows Forms and `netsh` commands.
- **.NET 9.0 SDK** 💻: Download from dotnet.microsoft.com.
- **Administrative Privileges** 🔑: Needed to change adapter metrics. The app asks for elevation when it starts.

---

## 📥 Building From Source

1. **Clone the Repository**:

   ```bash
   git clone https://github.com/skylermedia/NetPulse.git
   cd NetPulse/NetPulse
   ```

2. **Restore Dependencies**:

   ```bash
   dotnet restore
   ```

3. **Build the Project**:

   ```bash
   dotnet build
   ```

4. **Run the Application**:

   ```bash
   dotnet run
   ```

   - Alternatively, publish and run the executable:

     ```bash
     dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
     ```
     - Find `NetPulse.exe` in `bin/Release/net9.0-windows/win-x64/publish`.
     - Right-click `NetPulse.exe` and select **Run as administrator**.

---

## 📦 Building as a Single File

To distribute NetPulse as a single executable:

1. **Publish**:

   ```bash
   dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
   ```

2. **Locate the Executable**:

   - Find `NetPulse.exe` in `bin/Release/net9.0-windows/win-x64/publish`.

3. **Distribute**:

   - Share `NetPulse.exe` (60-100 MB) via USB, email, or cloud storage.
   - Instruct users to run it as administrator on Windows 10/11.

---

## 🐛 Troubleshooting

- **Build Errors**:

  - Clear build artifacts and restore:

    ```bash
    rmdir /s /q bin obj
    dotnet restore
    dotnet build
    ```

- **Adapter Switching Failures**:

  - Ensure `NetPulse.exe` is run as administrator.
  - Verify adapter names and metrics:

    ```powershell
    Get-NetIPInterface -AddressFamily IPv4 | Select-Object InterfaceAlias, InterfaceMetric, AutomaticMetric
    ```

  - If an older NetPulse version left an adapter disabled, re-enable it (it won't appear in the dropdowns otherwise):

    ```cmd
    netsh interface set interface "Wi-Fi" enable
    ```

- **Window Too Tall or Cramped**

  - Collapse the **Settings** section, or resize the window; the log takes up the leftover space.
  - To change the default size, adjust `ClientSize` in `Form1.Designer.cs`:

    ```csharp
    this.ClientSize = new System.Drawing.Size(560, 760);
    ```

- **Reset Saved Settings**

  - Close NetPulse and delete `%AppData%\NetPulse\settings.json`.

- **Ping Issues**:

  - Ensure the server IP is reachable (e.g., `ping 8.8.8.8` in Command Prompt).
  - Check firewall settings for ICMP.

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