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
        private const int MaxLogLines = 500;

        private enum LogLevel { Info, Good, Warn, Switch, Error }

        private readonly TrayIcon trayIcon;
        private readonly MiniWidgetForm miniWidget;
        private AppSettings settings = new();
        private CancellationTokenSource? cancellationTokenSource;
        private Task? monitorTask;
        private Task? leftoverRestoreTask;
        private bool startPending;
        private bool closeAfterStop;
        private bool inMiniMode;
        private bool settingsExpanded = true;
        private bool shownTrayHint;
        private bool loading = true;
        private int logLineCount;

        public Form1()
        {
            InitializeComponent();

            trayIcon = new TrayIcon();
            trayIcon.ShowRequested += (_, _) => ShowDashboard();
            trayIcon.MiniRequested += (_, _) => EnterMiniMode();
            trayIcon.ToggleRequested += (_, _) => ToggleMonitoring();
            trayIcon.ExitRequested += (_, _) => Close();

            miniWidget = new MiniWidgetForm();
            miniWidget.RestoreRequested += (_, _) => ShowDashboard();
            miniWidget.ToggleRequested += (_, _) => ToggleMonitoring();

            foreach (var graph in new[] { pingGraph, miniWidget.Graph })
            {
                graph.AddSeries("Ethernet", Theme.Accent);
                graph.AddSeries("Wi-Fi", Theme.Secondary);
            }
            ethernetCard.LinkName = "Ethernet";
            wifiCard.LinkName = "Wi-Fi";

            ApplyTheme();
            FormClosing += Form1_FormClosing;
            Resize += Form1_Resize;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseDarkTitleBar(Handle);
        }

        private async void Form1_Load(object? sender, EventArgs e)
        {
            LoadSettings();
            PopulateNetworkAdapters(settings.EthernetAdapter, settings.WifiAdapter);
            loading = false;
            SetInputsEnabled(true);
            ResetDashboard();
            Log("Ready. Check the settings, then press Start monitoring.");

            if (settings.AdaptersToRestore is { Length: > 0 } leftovers)
            {
                leftoverRestoreTask = RestoreLeftoverMetricsAsync(leftovers);
                await leftoverRestoreTask;
            }
        }

        // ---------------------------------------------------------------- Theme & layout

        private void ApplyTheme()
        {
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Theme.Apply(this);

            titleLabel.Font = Theme.Heading;
            titleLabel.ForeColor = Theme.Text;
            statePill.Font = Theme.SmallBold;
            heroValueLabel.Font = Theme.Hero;
            heroValueLabel.ForeColor = Theme.Muted;
            heroSubLabel.ForeColor = Theme.Muted;

            settingsToggleButton.Font = Theme.Bold;
            settingsToggleButton.ForeColor = Theme.Text;
            settingsToggleButton.BackColor = Theme.Background;
            settingsToggleButton.FlatAppearance.BorderSize = 0;
            settingsToggleButton.FlatAppearance.MouseOverBackColor = Theme.Surface;

            startStopButton.Font = Theme.Bold;
            logBox.Font = Theme.Log;

            SetStatePill("IDLE", Theme.Muted);
            SetStartStopAppearance(false);
        }

        private void SetStatePill(string text, Color color)
        {
            statePill.Text = text;
            statePill.ForeColor = color;
            // A 20% tint of the state colour over the window background.
            var bg = Theme.Background;
            statePill.BackColor = Color.FromArgb(
                (color.R * 51 + bg.R * 204) / 255,
                (color.G * 51 + bg.G * 204) / 255,
                (color.B * 51 + bg.B * 204) / 255);
        }

        private void SetStartStopAppearance(bool monitoring)
        {
            startStopButton.Text = monitoring ? "Stop monitoring" : "Start monitoring";
            Theme.StyleAccentButton(startStopButton, monitoring ? Theme.Bad : Theme.Accent);
            trayIcon.SetMonitoring(monitoring);
        }

        private void SetSettingsExpanded(bool expanded)
        {
            settingsExpanded = expanded;
            settingsLayout.Visible = expanded;
            settingsToggleButton.Text = expanded ? "▾  Settings" : "▸  Settings";
        }

        private void SettingsToggleButton_Click(object? sender, EventArgs e) => SetSettingsExpanded(!settingsExpanded);

        private void SelectionChanged(object? sender, EventArgs e)
        {
            if (!loading && monitorTask == null)
            {
                ResetDashboard();
            }
        }

        // Settings are read once at start, so lock them while monitoring to avoid implying live changes.
        // The game server only matters outside VPN mode; the VPN server and margin only inside it.
        private void SetInputsEnabled(bool enabled)
        {
            bool vpnMode = vpnModeCheckBox.Checked;
            serverTextBox.Enabled = enabled && !vpnMode;
            thresholdNumeric.Enabled = enabled;
            intervalNumeric.Enabled = enabled;
            failuresNumeric.Enabled = enabled;
            ethernetComboBox.Enabled = enabled;
            wifiComboBox.Enabled = enabled;
            primaryComboBox.Enabled = enabled;
            adapterTypesFlow.Enabled = enabled;
            vpnModeCheckBox.Enabled = enabled;
            testAddressTextBox.Enabled = enabled && vpnMode;
            marginNumeric.Enabled = enabled && vpnMode;

            // In VPN mode "Max failures" is how many faster checks in a row it takes to switch.
            failuresLabel.Text = vpnMode ? "Checks to switch" : "Max failures";
        }

        private void VpnModeCheckBox_CheckedChanged(object? sender, EventArgs e)
        {
            if (!loading)
            {
                SetInputsEnabled(monitorTask == null);
            }
        }

        private void AdapterTypeCheckBox_CheckedChanged(object? sender, EventArgs e)
        {
            if (loading)
            {
                return;
            }
            PopulateNetworkAdapters(
                (ethernetComboBox.SelectedItem as AdapterItem)?.Name,
                (wifiComboBox.SelectedItem as AdapterItem)?.Name);
            ResetDashboard();
        }

        // ---------------------------------------------------------------- Adapters & settings

        // The optional adapter types, each with its "Also show" checkbox and label.
        private (AdapterCategory Category, CheckBox CheckBox, string Label)[] AdapterTypeOptions => new[]
        {
            (AdapterCategory.VirtualMachine, showVirtualMachineCheckBox, "Virtual machine"),
            (AdapterCategory.Vpn, showVpnCheckBox, "VPN"),
            (AdapterCategory.Bluetooth, showBluetoothCheckBox, "Bluetooth"),
            (AdapterCategory.WifiDirect, showWifiDirectCheckBox, "Wi-Fi Direct"),
            (AdapterCategory.Other, showOtherCheckBox, "Other")
        };

        // Fills both dropdowns, keeping the given adapters selected when they're still listed.
        // Real Ethernet / Wi-Fi hardware always goes in its own dropdown (see AdapterFilter).
        // Each "Also show" type that's ticked is added to both dropdowns, after the hardware.
        private void PopulateNetworkAdapters(string? preferredEthernet, string? preferredWifi)
        {
            try
            {
                // Connected adapters first, then alphabetical. Loopback can never reach a server.
                var adapters = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(ni => ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .OrderByDescending(ni => ni.OperationalStatus == OperationalStatus.Up)
                    .ThenBy(ni => ni.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(ni => (Adapter: ni, Category: AdapterFilter.Classify(ni)))
                    .ToList();

                var shownTypes = AdapterTypeOptions.Where(o => o.CheckBox.Checked).Select(o => o.Category).ToHashSet();
                var extras = adapters.Where(a => shownTypes.Contains(a.Category)).ToList();
                var ethernet = adapters.Where(a => a.Category == AdapterCategory.Ethernet).Concat(extras).ToList();
                var wifi = adapters.Where(a => a.Category == AdapterCategory.WiFi).Concat(extras).ToList();

                FillAdapterComboBox(ethernetComboBox, ethernet, preferredEthernet);
                FillAdapterComboBox(wifiComboBox, wifi, preferredWifi);

                // Show how many adapters each option would add, so it's clear which ones matter here.
                foreach (var option in AdapterTypeOptions)
                {
                    int count = adapters.Count(a => a.Category == option.Category);
                    option.CheckBox.Text = $"{option.Label} ({count})";
                }

                if (ethernet.Count == 0)
                {
                    Log("No Ethernet adapter found. If yours isn't listed, try the \"Also show\" options.", LogLevel.Warn);
                }
                if (wifi.Count == 0)
                {
                    Log("No Wi-Fi adapter found. If yours isn't listed, try the \"Also show\" options.", LogLevel.Warn);
                }
            }
            catch (Exception ex)
            {
                Log($"Error loading adapters: {ex.Message}", LogLevel.Error);
            }
        }

        private static void FillAdapterComboBox(ComboBox comboBox, List<(NetworkInterface Adapter, AdapterCategory Category)> adapters, string? preferred)
        {
            comboBox.BeginUpdate();
            try
            {
                comboBox.Items.Clear();
                comboBox.DisplayMember = nameof(AdapterItem.Display);
                foreach (var (ni, category) in adapters)
                {
                    // Extra adapters get their driver description, which is what tells similar names apart.
                    bool isHardware = category is AdapterCategory.Ethernet or AdapterCategory.WiFi;
                    string display = isHardware
                        ? $"{ni.Name} ({ni.OperationalStatus})"
                        : $"{ni.Name} ({ni.OperationalStatus}) · {ni.Description}";
                    comboBox.Items.Add(new AdapterItem(ni.Name, display));
                }
            }
            finally
            {
                comboBox.EndUpdate();
            }

            if (!SelectAdapter(comboBox, preferred) && comboBox.Items.Count > 0)
            {
                comboBox.SelectedIndex = 0;
            }
        }

        private void LoadSettings()
        {
            settings = SettingsStore.Load(out string? error);
            if (error != null)
            {
                Log($"Couldn't read saved settings, using defaults: {error}", LogLevel.Warn);
            }

            serverTextBox.Text = settings.Server;
            thresholdNumeric.Value = ClampTo(thresholdNumeric, settings.Threshold);
            intervalNumeric.Value = ClampTo(intervalNumeric, settings.Interval);
            failuresNumeric.Value = ClampTo(failuresNumeric, settings.MaxFailures);
            showVirtualMachineCheckBox.Checked = settings.ShowVirtualMachineAdapters;
            showVpnCheckBox.Checked = settings.ShowVpnAdapters;
            showBluetoothCheckBox.Checked = settings.ShowBluetoothAdapters;
            showWifiDirectCheckBox.Checked = settings.ShowWifiDirectAdapters;
            showOtherCheckBox.Checked = settings.ShowOtherAdapters;
            vpnModeCheckBox.Checked = settings.VpnMode;
            testAddressTextBox.Text = settings.TestAddress;
            marginNumeric.Value = ClampTo(marginNumeric, settings.SwitchMarginMs);
            primaryComboBox.SelectedIndex = settings.WifiIsPrimary ? 1 : 0;
            SetSettingsExpanded(settings.SettingsExpanded);
        }

        private void SaveSettings()
        {
            if (inMiniMode)
            {
                RememberMiniPosition();
            }
            settings = settings with
            {
                Server = serverTextBox.Text.Trim(),
                Threshold = (int)thresholdNumeric.Value,
                Interval = (int)intervalNumeric.Value,
                MaxFailures = (int)failuresNumeric.Value,
                EthernetAdapter = (ethernetComboBox.SelectedItem as AdapterItem)?.Name ?? settings.EthernetAdapter,
                WifiAdapter = (wifiComboBox.SelectedItem as AdapterItem)?.Name ?? settings.WifiAdapter,
                WifiIsPrimary = primaryComboBox.SelectedIndex == 1,
                ShowVirtualMachineAdapters = showVirtualMachineCheckBox.Checked,
                ShowVpnAdapters = showVpnCheckBox.Checked,
                ShowBluetoothAdapters = showBluetoothCheckBox.Checked,
                ShowWifiDirectAdapters = showWifiDirectCheckBox.Checked,
                ShowOtherAdapters = showOtherCheckBox.Checked,
                VpnMode = vpnModeCheckBox.Checked,
                TestAddress = TestAddressOrDefault(),
                SwitchMarginMs = (int)marginNumeric.Value,
                SettingsExpanded = settingsExpanded
            };
            if (!SettingsStore.Save(settings, out string? error))
            {
                Log($"Couldn't save settings: {error}", LogLevel.Warn);
            }
        }

        private static decimal ClampTo(NumericUpDown numeric, int value) => Math.Clamp(value, numeric.Minimum, numeric.Maximum);

        private static bool SelectAdapter(ComboBox comboBox, string? adapterName)
        {
            if (adapterName == null)
            {
                return false;
            }
            for (int i = 0; i < comboBox.Items.Count; i++)
            {
                if (comboBox.Items[i] is AdapterItem item && item.Name.Equals(adapterName, StringComparison.OrdinalIgnoreCase))
                {
                    comboBox.SelectedIndex = i;
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- Dashboard, mini mode & tray

        // Idle view: no live pings, cards show roles and whether each adapter is up.
        private void ResetDashboard()
        {
            heroValueLabel.Text = "— ms";
            heroValueLabel.ForeColor = Theme.Muted;
            heroSubLabel.Text = "Not monitoring";
            SetStatePill("IDLE", Theme.Muted);

            bool wifiIsPrimary = primaryComboBox.SelectedIndex == 1;
            int threshold = (int)thresholdNumeric.Value;
            string ethernetName = (ethernetComboBox.SelectedItem as AdapterItem)?.Name ?? "";
            string wifiName = (wifiComboBox.SelectedItem as AdapterItem)?.Name ?? "";
            ethernetCard.SetState(new LinkState(ethernetName, !wifiIsPrimary, false, IsAdapterUp(ethernetName), null, threshold));
            wifiCard.SetState(new LinkState(wifiName, wifiIsPrimary, false, IsAdapterUp(wifiName), null, threshold));

            trayIcon.SetStatus(Theme.Muted, "NetPulse: Idle");
            miniWidget.SetStatus("Idle", Theme.Muted, monitoring: false);
        }

        private void ApplySnapshot(MonitorSnapshot s)
        {
            if (IsDisposed)
            {
                return;
            }

            var active = s.OnPrimary ? s.Primary : s.Backup;
            var activePing = s.OnPrimary ? s.PrimaryPing : s.BackupPing;
            string pingText = Describe(activePing);

            heroValueLabel.Text = pingText;
            heroValueLabel.ForeColor = Theme.ForPing(activePing, s.Threshold);
            if (s.VpnMode)
            {
                // In VPN mode the numbers are each link's own ping outside the VPN, and neither link is a fallback.
                heroSubLabel.Text = $"VPN on {active.Label} · ping outside the VPN";
                SetStatePill($"VPN · {active.Label.ToUpperInvariant()}", Theme.Good);
            }
            else
            {
                heroSubLabel.Text = s.OnPrimary
                    ? $"on {active.Label}"
                    : $"on {active.Label} (backup) · {s.Primary.Label} {(s.PrimaryUp ? Format(s.PrimaryPing) : "down")}";
                SetStatePill(s.OnPrimary ? "MONITORING" : "ON BACKUP", s.OnPrimary ? Theme.Good : Theme.Warn);
            }

            foreach (var graph in new[] { pingGraph, miniWidget.Graph })
            {
                graph.Threshold = s.Threshold;
                graph.Push(s.Primary.Label, s.PrimaryPing.Success ? s.PrimaryPing.RoundtripTime : null);
                graph.Push(s.Backup.Label, s.BackupPing.Success ? s.BackupPing.RoundtripTime : null);
            }

            CardFor(s.Primary).SetState(new LinkState(s.Primary.Adapter, true, s.OnPrimary, s.PrimaryUp, s.PrimaryPing, s.Threshold));
            CardFor(s.Backup).SetState(new LinkState(s.Backup.Adapter, false, !s.OnPrimary, s.BackupUp, s.BackupPing, s.Threshold));

            bool bothFailing = !s.PrimaryPing.Success && !s.BackupPing.Success;
            Color statusColor = bothFailing ? Theme.Bad : s.OnPrimary || s.VpnMode ? Theme.Good : Theme.Warn;
            trayIcon.SetStatus(statusColor, $"NetPulse: {active.Label} {pingText}");
            miniWidget.SetStatus($"{active.Label}  {pingText}", statusColor, monitoring: true);
        }

        private LinkCard CardFor(Link link) => link.Label == "Ethernet" ? ethernetCard : wifiCard;

        private void MiniButton_Click(object? sender, EventArgs e) => EnterMiniMode();

        private void EnterMiniMode()
        {
            if (inMiniMode)
            {
                return;
            }
            inMiniMode = true;
            miniWidget.Location = GetMiniLocation();
            miniWidget.Show();
            Hide();
        }

        private void ShowDashboard()
        {
            if (inMiniMode)
            {
                RememberMiniPosition();
                miniWidget.Hide();
                inMiniMode = false;
            }
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
        }

        private void RememberMiniPosition() =>
            settings = settings with { MiniX = miniWidget.Left, MiniY = miniWidget.Top };

        private Point GetMiniLocation()
        {
            if (settings.MiniX is int x && settings.MiniY is int y)
            {
                var saved = new Rectangle(x, y, miniWidget.Width, miniWidget.Height);
                if (Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(saved)))
                {
                    return new Point(x, y);
                }
            }
            // First time (or the saved spot is off-screen): top-right of the current screen.
            var area = Screen.FromControl(this).WorkingArea;
            return new Point(area.Right - miniWidget.Width - 16, area.Top + 16);
        }

        // Minimizing hides to the tray instead of the taskbar.
        private void Form1_Resize(object? sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized && !inMiniMode)
            {
                Hide();
                if (!shownTrayHint)
                {
                    shownTrayHint = true;
                    trayIcon.Notify("NetPulse is still running", "Double-click the tray icon to bring it back.");
                }
            }
        }

        // ---------------------------------------------------------------- Start / stop

        private void StartStopButton_Click(object? sender, EventArgs e) => ToggleMonitoring();

        // Start / stop can come from the button, the tray menu or the mini strip.
        private async void ToggleMonitoring()
        {
            if (monitorTask != null)
            {
                StopMonitoring();
                return;
            }
            if (startPending)
            {
                return;
            }

            // A start that comes in while last session's metrics are still being restored waits for
            // that to finish; otherwise the restore could undo the priority monitoring just set.
            if (leftoverRestoreTask is { IsCompleted: false } restore)
            {
                startPending = true;
                try
                {
                    Log("Starting once last session's adapter priority has been restored...");
                    await restore;
                }
                finally
                {
                    startPending = false;
                }
                if (IsDisposed || monitorTask != null)
                {
                    return;
                }
            }
            await StartMonitoringAsync();
        }

        private async Task StartMonitoringAsync()
        {
            AdapterSnapshot.Invalidate();
            bool vpnMode = vpnModeCheckBox.Checked;
            if ((!vpnMode && string.IsNullOrWhiteSpace(serverTextBox.Text))
                || ethernetComboBox.SelectedItem is not AdapterItem ethernet
                || wifiComboBox.SelectedItem is not AdapterItem wifi)
            {
                Log(vpnMode ? "Pick both adapters first." : "Enter a game server and pick both adapters first.", LogLevel.Warn);
                ShowDashboard();
                return;
            }
            if (ethernet.Name.Equals(wifi.Name, StringComparison.OrdinalIgnoreCase))
            {
                Log("Pick two different adapters.", LogLevel.Warn);
                ShowDashboard();
                return;
            }
            if (vpnMode && FindVpnTunnelAdapter(ethernet.Name, wifi.Name) is { } tunnel)
            {
                // VPN mode moves the tunnel between two real links, so the tunnel itself can't be one.
                Log($"In VPN mode, pick the real connections the VPN runs over, not the VPN tunnel \"{tunnel}\". " +
                    "For example, your Wi-Fi adapter and your USB tether.", LogLevel.Warn);
                ShowDashboard();
                return;
            }

            var ethernetLink = new Link(ethernet.Name, "Ethernet");
            var wifiLink = new Link(wifi.Name, "Wi-Fi");
            bool wifiIsPrimary = primaryComboBox.SelectedIndex == 1;
            var primary = wifiIsPrimary ? wifiLink : ethernetLink;
            var backup = wifiIsPrimary ? ethernetLink : wifiLink;

            SaveSettings();
            SetInputsEnabled(false);
            SetStartStopAppearance(true);
            pingGraph.Clear();
            miniWidget.Graph.Clear();
            var cts = new CancellationTokenSource();
            cancellationTokenSource = cts;

            try
            {
                monitorTask = vpnMode
                    ? MonitorVpnModeAsync(
                        TestAddressOrDefault(),
                        (int)thresholdNumeric.Value,
                        (int)intervalNumeric.Value,
                        (int)failuresNumeric.Value,
                        (int)marginNumeric.Value,
                        primary,
                        backup,
                        cts.Token)
                    : MonitorNetworkAsync(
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
                Log($"Error: {ex.Message}", LogLevel.Error);
            }
            finally
            {
                cts.Dispose();
                cancellationTokenSource = null;
                monitorTask = null;
                SetInputsEnabled(true);
                startStopButton.Enabled = true;
                SetStartStopAppearance(false);
                ResetDashboard();
                Log("Monitoring stopped.");
            }

            if (closeAfterStop)
            {
                Close();
            }
        }

        private void StopMonitoring()
        {
            if (cancellationTokenSource is { IsCancellationRequested: false } cts)
            {
                startStopButton.Enabled = false;
                startStopButton.Text = "Stopping…";
                SetStatePill("STOPPING", Theme.Muted);
                Log("Stopping...");
                cts.Cancel();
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
                return;
            }
            SaveSettings();
        }

        // ---------------------------------------------------------------- Monitoring loop

        // Game-server mode: ping the game server from each link, fail over from the primary after
        // maxFailures bad checks, come back after MaxStableChecks good ones.
        private async Task MonitorNetworkAsync(string server, int threshold, int interval, int maxFailures, Link primary, Link backup, CancellationToken token)
        {
            int timeout = Math.Max(1000, threshold * 2);
            int failureCount = 0;
            int primaryStableCount = 0;
            int backupFailureCount = 0;
            bool warnedBlocked = false;
            bool warnedNoBetterLink = false;
            var resolver = new TargetResolver(server, message => Log(message, LogLevel.Warn));

            bool onPrimary = IsAdapterUp(primary.Adapter);
            // Remember which adapters are about to get manual metrics, so a crash or a killed
            // process still gets them restored on the next launch.
            SetRestoreMarker(primary.Adapter, backup.Adapter);
            await ApplyPreferredLinkAsync(onPrimary ? primary : backup, onPrimary ? backup : primary);
            SetStatePill(onPrimary ? "MONITORING" : "ON BACKUP", onPrimary ? Theme.Good : Theme.Warn);
            Log($"Monitoring started on {(onPrimary ? primary : backup).Label} (primary: {primary.Label}, backup: {backup.Label}).");

            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        var target = await resolver.GetAsync(token);

                        // Both links are probed from their own addresses every check, so the
                        // dashboard shows live numbers for each and the primary can be re-tested
                        // while the backup carries the traffic.
                        bool isPrimaryUp = IsAdapterUp(primary.Adapter);
                        bool isBackupUp = IsAdapterUp(backup.Adapter);
                        var primaryTask = isPrimaryUp ? PingFromAdapterAsync(target, primary.Adapter, timeout) : Task.FromResult(PingResult.Failed);
                        var backupTask = isBackupUp ? PingFromAdapterAsync(target, backup.Adapter, timeout) : Task.FromResult(PingResult.Failed);
                        var primaryPing = await primaryTask;
                        var backupPing = await backupTask;
                        bool isPrimaryGood = primaryPing.Success && primaryPing.RoundtripTime <= threshold;

                        if ((primaryPing.Blocked || backupPing.Blocked) && !warnedBlocked)
                        {
                            warnedBlocked = true;
                            WarnPingsBlocked();
                        }

                        if (onPrimary)
                        {
                            if (isPrimaryGood)
                            {
                                failureCount = 0;
                                warnedNoBetterLink = false;
                                Log($"Using {primary.Label}: {primaryPing.RoundtripTime}ms", LogLevel.Good);
                            }
                            else if (primaryPing.Blocked)
                            {
                                // A blocked test says nothing about the link, so it never counts toward a switch.
                                Log($"Couldn't test {primary.Label}: the test ping was blocked on this PC.", LogLevel.Warn);
                            }
                            else
                            {
                                // A downed adapter switches right away; a bad ping counts toward maxFailures.
                                // The count stops at maxFailures, so once the backup recovers it switches at once.
                                failureCount = isPrimaryUp ? Math.Min(failureCount + 1, maxFailures) : maxFailures;
                                Log(isPrimaryUp
                                    ? $"{primary.Label} Issue ({failureCount}/{maxFailures}): {Format(primaryPing)}"
                                    : $"{primary.Label} adapter is down.", LogLevel.Warn);

                                if (failureCount >= maxFailures && !IsBetterThan(backupPing, primaryPing))
                                {
                                    // Switching to a backup that's down or slower would only make things worse.
                                    Log($"Staying on {primary.Label}: {backup.Label} isn't doing any better ({(isBackupUp ? Format(backupPing) : "down")}).", LogLevel.Warn);
                                    if (!warnedNoBetterLink)
                                    {
                                        warnedNoBetterLink = true;
                                        trayIcon.Notify("Both connections are struggling",
                                            $"{primary.Label} is failing, but {backup.Label} isn't any better, so NetPulse is staying on {primary.Label}.", ToolTipIcon.Warning);
                                    }
                                }
                                else if (failureCount >= maxFailures)
                                {
                                    onPrimary = false;
                                    failureCount = 0;
                                    primaryStableCount = 0;
                                    backupFailureCount = 0;
                                    warnedNoBetterLink = false;
                                    await ApplyPreferredLinkAsync(backup, primary);
                                    Log($"Switched to {backup.Label}", LogLevel.Switch);
                                    string reason = !isPrimaryUp
                                        ? $"{primary.Label} adapter went down."
                                        : primaryPing.Success
                                            ? $"{primary.Label} ping was {primaryPing.RoundtripTime} ms, over the {threshold} ms limit."
                                            : $"{primary.Label} stopped replying.";
                                    trayIcon.Notify($"Switched to {backup.Label}", reason, ToolTipIcon.Warning);
                                }
                            }
                        }
                        else
                        {
                            // Track the backup too, so NetPulse doesn't sit on a backup that has died
                            // while the primary still works, just not well enough to count as stable.
                            if (backupPing.Success)
                            {
                                backupFailureCount = 0;
                            }
                            else if (!backupPing.Blocked)
                            {
                                backupFailureCount = isBackupUp ? Math.Min(backupFailureCount + 1, maxFailures) : maxFailures;
                            }
                            Log($"Using {backup.Label}: Ping {Format(backupPing)}", backupPing.Success ? LogLevel.Info : LogLevel.Warn);

                            if (isPrimaryGood)
                            {
                                primaryStableCount++;
                                Log($"{primary.Label} Check ({primaryStableCount}/{MaxStableChecks}): {primaryPing.RoundtripTime}ms");
                                if (primaryStableCount >= MaxStableChecks)
                                {
                                    onPrimary = true;
                                    primaryStableCount = 0;
                                    failureCount = 0;
                                    backupFailureCount = 0;
                                    await ApplyPreferredLinkAsync(primary, backup);
                                    Log($"Switched to {primary.Label}", LogLevel.Switch);
                                    trayIcon.Notify($"Back on {primary.Label}", $"{primary.Label} was stable for {MaxStableChecks} checks in a row.");
                                }
                            }
                            else
                            {
                                primaryStableCount = 0;
                                Log(isPrimaryUp ? $"{primary.Label} is: {Format(primaryPing)}" : $"{primary.Label} adapter is down.", LogLevel.Warn);
                            }

                            // The backup has stopped working: go back to the primary if it's at least replying.
                            if (!onPrimary && backupFailureCount >= maxFailures && IsBetterThan(primaryPing, backupPing))
                            {
                                onPrimary = true;
                                primaryStableCount = 0;
                                failureCount = 0;
                                backupFailureCount = 0;
                                await ApplyPreferredLinkAsync(primary, backup);
                                Log($"Switched to {primary.Label}: {backup.Label} stopped working", LogLevel.Switch);
                                trayIcon.Notify($"Back on {primary.Label}",
                                    $"{backup.Label} {(isBackupUp ? "stopped replying" : "adapter went down")}, and {primary.Label} is replying ({Format(primaryPing)}).",
                                    ToolTipIcon.Warning);
                            }
                        }

                        ApplySnapshot(new MonitorSnapshot(primary, backup, onPrimary, primaryPing, isPrimaryUp, backupPing, isBackupUp, threshold));
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Log($"Error: {ex.Message}", LogLevel.Error);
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
                SetRestoreMarker();
            }
        }

        private void WarnPingsBlocked(bool vpnMode = false)
        {
            string exe = Environment.ProcessPath ?? "NetPulse.exe";
            Log("NetPulse's tests are being blocked on this PC, so it can't tell whether a connection works. " +
                "A VPN's firewall or kill switch does this. Exclude NetPulse from the VPN, then restart monitoring. " +
                $"In ProtonVPN: Settings → Split tunneling → Standard mode → add {exe}." +
                (vpnMode ? "" : " ProtonVPN blocks these pings even for excluded apps, so with ProtonVPN use VPN mode instead."), LogLevel.Warn);
            trayIcon.Notify("NetPulse can't test your connections",
                "Its tests are blocked, probably by your VPN. The NetPulse log says how to fix it.", ToolTipIcon.Warning);
        }

        // ---------------------------------------------------------------- VPN mode

        private const int VpnDetectionSeconds = 10;
        private const int FollowVpnGraceSeconds = 30;

        // VPN mode: every check pings a test address from both links, outside the VPN, and keeps the
        // VPN on whichever link is faster. VPN firewalls block everything outside the tunnel, even for
        // apps excluded from it (ProtonVPN blocks their pings), but traffic to an IP address excluded
        // in the VPN's split tunnelling is let through for any app and over either link, so that's
        // what NetPulse tests. The tunnel moves once the other link has been at least `margin` ms
        // faster for `checksToSwitch` checks in a row, which includes the current link not replying.
        private async Task MonitorVpnModeAsync(string testAddress, int threshold, int interval, int checksToSwitch, int margin, Link primary, Link backup, CancellationToken token)
        {
            int timeout = Math.Max(1000, threshold * 2);
            int fasterCount = 0;
            bool warnedBlocked = false;
            var resolver = new TargetResolver(testAddress, message => Log(message, LogLevel.Warn));
            var nextDetection = DateTime.MinValue;
            var followVpnAfter = DateTime.MinValue;

            var tunnelLink = await ReadTunnelLinkAsync(primary, backup);
            var active = tunnelLink ?? (IsAdapterUp(primary.Adapter) ? primary : backup);
            SetRestoreMarker(primary.Adapter, backup.Adapter);
            await ApplyPreferredLinkAsync(active, OtherLink(active, primary, backup));
            SetStatePill($"VPN · {active.Label.ToUpperInvariant()}", Theme.Good);
            Log($"VPN mode started. The VPN is {(tunnelLink != null ? "on" : "assumed to be on")} {active.Label}. " +
                $"Both links ping {testAddress} outside the VPN; the VPN moves after {checksToSwitch} checks in a row " +
                $"where the other link is at least {Math.Max(margin, 1)} ms faster.");

            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        // Detection lists every process and connection, so it only runs every few seconds.
                        if (DateTime.UtcNow >= nextDetection)
                        {
                            nextDetection = DateTime.UtcNow.AddSeconds(VpnDetectionSeconds);

                            // The VPN can also move by itself, e.g. when it reconnects after a drop. Follow it,
                            // except just after a switch while the VPN is still reconnecting.
                            if (await ReadTunnelLinkAsync(primary, backup) is { } movedTo && movedTo != active && DateTime.UtcNow >= followVpnAfter)
                            {
                                active = movedTo;
                                fasterCount = 0;
                                await ApplyPreferredLinkAsync(active, OtherLink(active, primary, backup));
                                Log($"The VPN is now running over {active.Label}; following it.");
                            }
                        }

                        var target = await resolver.GetAsync(token);
                        bool isPrimaryUp = IsAdapterUp(primary.Adapter);
                        bool isBackupUp = IsAdapterUp(backup.Adapter);
                        var primaryTask = isPrimaryUp ? PingFromAdapterAsync(target, primary.Adapter, timeout) : Task.FromResult(PingResult.Failed);
                        var backupTask = isBackupUp ? PingFromAdapterAsync(target, backup.Adapter, timeout) : Task.FromResult(PingResult.Failed);
                        var primaryPing = await primaryTask;
                        var backupPing = await backupTask;

                        if ((primaryPing.Blocked || backupPing.Blocked) && !warnedBlocked)
                        {
                            warnedBlocked = true;
                            WarnTestAddressBlocked(testAddress);
                        }

                        var other = OtherLink(active, primary, backup);
                        var activePing = active == primary ? primaryPing : backupPing;
                        var otherPing = active == primary ? backupPing : primaryPing;

                        // A blocked test says nothing about the link, so it never counts either way.
                        bool otherIsFaster = otherPing.Success && !activePing.Blocked
                            && (!activePing.Success || activePing.RoundtripTime - otherPing.RoundtripTime >= Math.Max(margin, 1));
                        if (otherIsFaster)
                        {
                            fasterCount++;
                            Log($"{other.Label} is faster ({fasterCount}/{checksToSwitch}): {Format(otherPing)} vs {Format(activePing)} on {active.Label}", LogLevel.Warn);
                        }
                        else
                        {
                            fasterCount = 0;
                            Log($"VPN on {active.Label}: {Format(activePing)} · {other.Label}: {Format(otherPing)}",
                                activePing.Success ? LogLevel.Good : LogLevel.Warn);
                        }

                        if (fasterCount >= checksToSwitch)
                        {
                            var from = active;
                            string reason = activePing.Success
                                ? $"{other.Label} pinged in {otherPing.RoundtripTime} ms, {from.Label} took {activePing.RoundtripTime} ms."
                                : $"{from.Label} stopped replying.";
                            active = other;
                            fasterCount = 0;
                            await MoveTunnelAsync(from, active);
                            followVpnAfter = DateTime.UtcNow.AddSeconds(FollowVpnGraceSeconds);
                            nextDetection = DateTime.UtcNow.AddSeconds(5);
                            Log($"Switched the VPN to {active.Label}", LogLevel.Switch);
                            trayIcon.Notify($"VPN moved to {active.Label}", reason);
                        }

                        ApplySnapshot(new MonitorSnapshot(primary, backup, active == primary, primaryPing, isPrimaryUp, backupPing, isBackupUp, threshold, VpnMode: true));
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Log($"Error: {ex.Message}", LogLevel.Error);
                    }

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
                SetRestoreMarker();
            }
        }

        private static Link OtherLink(Link link, Link a, Link b) => link == a ? b : a;

        // Whether switching to the candidate link would help: it has to reply, and reply faster
        // than the current link (any reply beats none). A blocked test says nothing, so it never helps.
        private static bool IsBetterThan(PingResult candidate, PingResult current) =>
            candidate.Success && (!current.Success || candidate.RoundtripTime < current.RoundtripTime);

        private string TestAddressOrDefault() =>
            testAddressTextBox.Text.Trim() is { Length: > 0 } address ? address : "1.1.1.1";

        private void WarnTestAddressBlocked(string testAddress)
        {
            Log($"Pings to {testAddress} are being blocked outside the VPN, so NetPulse can't compare your connections. " +
                $"Exclude that address from the VPN, then restart monitoring. In ProtonVPN: Settings → Split tunneling → " +
                $"Standard mode → IP addresses → add {testAddress}.", LogLevel.Warn);
            trayIcon.Notify("NetPulse can't test your connections",
                $"Exclude {testAddress} from your VPN (split tunnelling IP addresses). The NetPulse log has details.", ToolTipIcon.Warning);
        }

        // Which link the VPN tunnel runs over: the link whose address the VPN client's TCP connection
        // to its (public) server starts from. Null when no VPN connection is found on either link.
        // Runs every few seconds, so it reads Windows' tables natively instead of starting PowerShell.
        private async Task<Link?> ReadTunnelLinkAsync(Link a, Link b)
        {
            try
            {
                return await Task.Run(() =>
                {
                    var vpnProcesses = GetVpnProcesses();
                    if (vpnProcesses.Count == 0)
                    {
                        return null;
                    }

                    var aAddress = GetAdapterIPv4(a.Adapter);
                    var bAddress = GetAdapterIPv4(b.Adapter);
                    foreach (var tcp in SocketTable.EstablishedTcp())
                    {
                        if (!vpnProcesses.ContainsKey(tcp.Pid) || IsPrivateAddress(tcp.Remote))
                        {
                            continue;
                        }
                        if (tcp.Local.Equals(aAddress))
                        {
                            return a;
                        }
                        if (tcp.Local.Equals(bAddress))
                        {
                            return b;
                        }
                    }
                    return (Link?)null;
                });
            }
            catch (Exception ex)
            {
                Log($"Failed to read the VPN's connection: {ex.Message}", LogLevel.Error);
                return null;
            }
        }

        // Running VPN client processes, by process ID.
        private static Dictionary<int, string> GetVpnProcesses()
        {
            var vpnProcesses = new Dictionary<int, string>();
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        if (IsVpnProcess(process.ProcessName))
                        {
                            vpnProcesses[process.Id] = process.ProcessName;
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        // The process exited while the list was being read.
                    }
                }
            }
            return vpnProcesses;
        }

        private static bool IsPrivateAddress(IPAddress address)
        {
            if (IPAddress.IsLoopback(address) || address.AddressFamily != AddressFamily.InterNetwork)
            {
                return true;
            }
            byte[] b = address.GetAddressBytes();
            return b[0] == 10
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
                || b[0] == 0;
        }

        // Returns the selected adapter that is a VPN tunnel, if either is.
        private static string? FindVpnTunnelAdapter(params string[] adapterNames)
        {
            foreach (var name in adapterNames)
            {
                if (FindAdapter(name) is { } adapter && AdapterFilter.Classify(adapter) == AdapterCategory.Vpn)
                {
                    return name;
                }
            }
            return null;
        }

        // Moves the VPN tunnel from one link to the other, as fast as possible, since the game is cut
        // off until the VPN has reconnected. VPN clients such as ProtonVPN pin their server's address
        // (a /32 route) to the gateway of the link they connected over, and pin split-tunnelled IPs
        // the same way. Those specific routes win over any metric, so one PowerShell run sets the
        // route priority and moves the pinned routes to the new link. Then the VPN client's own TCP
        // connections from the old link to those addresses are reset (and only those: excluded apps
        // keep theirs), so the client reconnects over the new link straight away.
        private async Task MoveTunnelAsync(Link from, Link to)
        {
            string script =
                "$failed = $false; " +
                TryEach(PreferLinkCommands(to, from)) + "; " +
                $"$from = {Quote(from.Adapter)}; $to = {Quote(to.Adapter)}; " +
                "$gwFrom = Get-NetRoute -InterfaceAlias $from -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Sort-Object RouteMetric | Select-Object -First 1 -ExpandProperty NextHop; " +
                "$gwTo = Get-NetRoute -InterfaceAlias $to -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Sort-Object RouteMetric | Select-Object -First 1 -ExpandProperty NextHop; " +
                "if (-not $gwFrom) { Write-Output 'NOGATEWAY-FROM'; exit ([int]$failed) }; " +
                "if (-not $gwTo) { Write-Output 'NOGATEWAY-TO'; exit ([int]$failed) }; " +
                "@(Get-NetRoute -InterfaceAlias $from -AddressFamily IPv4 -ErrorAction SilentlyContinue) | " +
                "Where-Object { $_.DestinationPrefix -like '*/32' -and $_.NextHop -eq $gwFrom } | ForEach-Object { " +
                "$prefix = $_.DestinationPrefix; $metric = $_.RouteMetric; $_ | Remove-NetRoute -Confirm:$false; " +
                "if (-not (Get-NetRoute -InterfaceAlias $to -DestinationPrefix $prefix -ErrorAction SilentlyContinue)) { " +
                "New-NetRoute -InterfaceAlias $to -DestinationPrefix $prefix -NextHop $gwTo -RouteMetric $metric -PolicyStore ActiveStore | Out-Null }; " +
                "Write-Output \"MOVED $prefix\" }; " +
                "if ($failed) { exit 1 }";

            string output = await RunPowerShellAsync(script, $"move the VPN to {to.Label}");
            var lines = output.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
            if (lines.Contains("NOGATEWAY-FROM"))
            {
                // The old link dropped out completely, taking its routes with it; the VPN client
                // re-pins to the remaining link by itself.
                Log($"{from.Label} has no gateway (disconnected), so the VPN will reconnect over {to.Label} on its own.");
                return;
            }
            if (lines.Contains("NOGATEWAY-TO"))
            {
                Log($"Couldn't move the VPN connection: {to.Label} has no gateway.", LogLevel.Warn);
                return;
            }

            var moved = new HashSet<IPAddress>();
            foreach (var line in lines.Where(entry => entry.StartsWith("MOVED ", StringComparison.Ordinal)))
            {
                string prefix = line["MOVED ".Length..];
                if (IPAddress.TryParse(prefix.Split('/')[0], out var address))
                {
                    moved.Add(address);
                }
                Log($"Moved pinned route {prefix} from {from.Label} to {to.Label}.");
            }
            if (moved.Count == 0)
            {
                Log($"No VPN server route was pinned to {from.Label}, so there was nothing to move.");
                return;
            }

            var (reset, names) = await Task.Run(() => ResetVpnConnections(from, moved));
            Log(reset > 0
                ? $"Reset {reset} connection(s) of {names} on {from.Label} so the VPN reconnects over {to.Label}."
                : $"Found no VPN connection on {from.Label} to reset. Is the VPN using a TCP protocol?",
                reset > 0 ? LogLevel.Info : LogLevel.Warn);
        }

        // Resets the VPN client's TCP connections from `from`'s address to the given servers.
        private static (int Reset, string Names) ResetVpnConnections(Link from, HashSet<IPAddress> servers)
        {
            if (GetAdapterIPv4(from.Adapter) is not { } fromAddress)
            {
                return (0, "");
            }
            var vpnProcesses = GetVpnProcesses();
            var connections = SocketTable.EstablishedTcp()
                .Where(tcp => vpnProcesses.ContainsKey(tcp.Pid) && tcp.Local.Equals(fromAddress) && servers.Contains(tcp.Remote))
                .ToList();

            int reset = TcpConnectionReset.Reset(connections.Select(tcp =>
                (new IPEndPoint(tcp.Local, tcp.LocalPort), new IPEndPoint(tcp.Remote, tcp.RemotePort))));
            string names = string.Join(", ", connections.Select(tcp => vpnProcesses[tcp.Pid]).Distinct(StringComparer.OrdinalIgnoreCase));
            return (reset, names);
        }

        private static readonly string[] VpnProcessKeywords =
        {
            "vpn", "wireguard", "wintun", "tailscale", "zerotier", "mullvad", "openconnect", "pangp", "forti", "nordlynx"
        };

        private static bool IsVpnProcess(string processName) =>
            VpnProcessKeywords.Any(keyword => processName.Contains(keyword, StringComparison.OrdinalIgnoreCase));

        private void SetRestoreMarker(params string[] adapters)
        {
            settings = settings with { AdaptersToRestore = adapters.Length > 0 ? adapters : null };
            if (!SettingsStore.Save(settings, out string? error))
            {
                Log($"Couldn't save settings: {error}", LogLevel.Warn);
            }
        }

        // A previous run that was killed or crashed can leave adapters on manual metrics.
        private async Task RestoreLeftoverMetricsAsync(string[] adapters)
        {
            Log("NetPulse didn't shut down cleanly last time. Restoring automatic adapter priority...", LogLevel.Warn);
            startStopButton.Enabled = false;
            try
            {
                await RestoreAutomaticMetricsAsync(adapters);
                SetRestoreMarker();
            }
            finally
            {
                startStopButton.Enabled = true;
            }
        }

        // ---------------------------------------------------------------- Networking helpers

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
            AdapterSnapshot.Get()
                .FirstOrDefault(ni => ni.Name.Equals(adapterName, StringComparison.OrdinalIgnoreCase));

        // Steers traffic by route priority instead of disabling adapters, so the idle link
        // stays connected and can still be probed.
        private Task ApplyPreferredLinkAsync(Link preferred, Link fallback) =>
            RunPowerShellAsync(EachIndependently(PreferLinkCommands(preferred, fallback)), "set adapter priority");

        private static string[] PreferLinkCommands(Link preferred, Link fallback) => new[]
        {
            $"Set-NetIPInterface -InterfaceAlias {Quote(preferred.Adapter)} -InterfaceMetric {PreferredMetric}",
            $"Set-NetIPInterface -InterfaceAlias {Quote(fallback.Adapter)} -InterfaceMetric {FallbackMetric}"
        };

        private Task RestoreAutomaticMetricsAsync(params string[] adapters) =>
            RunPowerShellAsync(
                EachIndependently(adapters.Select(adapter => $"Set-NetIPInterface -InterfaceAlias {Quote(adapter)} -AutomaticMetric Enabled")),
                "restore automatic adapter priority");

        // Runs every command even if an earlier one fails (say, the tether was unplugged), so one
        // missing adapter can't leave the other stuck on a manual metric; then reports the failure.
        private static string EachIndependently(IEnumerable<string> commands) =>
            "$failed = $false; " + TryEach(commands) + "; if ($failed) { exit 1 }";

        // Each command in its own try/catch; a failure is reported and sets $failed.
        private static string TryEach(IEnumerable<string> commands) =>
            string.Join("; ", commands.Select(command =>
                $"try {{ {command} }} catch {{ [Console]::Error.WriteLine($_.Exception.Message); $failed = $true }}"));

        private static string Quote(string value) => "'" + value.Replace("'", "''") + "'";

        // Runs a PowerShell script elevated (NetPulse itself runs as admin) and returns its output.
        // Failures are logged and return an empty string.
        private async Task<string> RunPowerShellAsync(string script, string action)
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
                string output = await stdout;
                string error = (await stderr).Trim();

                if (process.ExitCode != 0)
                {
                    string firstLine = error.Split('\n').FirstOrDefault()?.Trim() ?? "";
                    Log($"Failed to {action}: {(firstLine.Length > 0 ? firstLine : $"exit code {process.ExitCode}")}", LogLevel.Error);
                }
                return output;
            }
            catch (Exception ex)
            {
                Log($"Failed to {action}: {ex.Message}", LogLevel.Error);
                return "";
            }
        }

        private static string Format(PingResult ping) => ping.Success ? $"{ping.RoundtripTime}ms" : ping.Blocked ? "blocked" : "N/A";

        private static string Describe(PingResult ping) => ping.Success ? $"{ping.RoundtripTime} ms" : ping.Blocked ? "Blocked" : "No reply";

        // ---------------------------------------------------------------- Log

        private void Log(string message, LogLevel level = LogLevel.Info)
        {
            if (IsDisposed || logBox.IsDisposed)
            {
                return;
            }
            if (logBox.InvokeRequired)
            {
                logBox.BeginInvoke(new Action(() => Log(message, level)));
                return;
            }

            if (logLineCount >= MaxLogLines)
            {
                TrimLog(100);
            }

            logBox.SelectionStart = logBox.TextLength;
            logBox.SelectionLength = 0;
            logBox.SelectionColor = Theme.Muted;
            logBox.AppendText($"{DateTime.Now:HH:mm:ss}  ");
            logBox.SelectionColor = level switch
            {
                LogLevel.Good => Theme.Good,
                LogLevel.Warn => Theme.Warn,
                LogLevel.Switch or LogLevel.Error => Theme.Bad,
                _ => Theme.Text
            };
            logBox.AppendText(message + "\n");
            logLineCount++;
            logBox.SelectionStart = logBox.TextLength;
            logBox.ScrollToCaret();
        }

        // Drops the oldest lines so the log can run all day without growing forever.
        private void TrimLog(int lines)
        {
            string text = logBox.Text;
            int cut = 0;
            for (int i = 0; i < lines; i++)
            {
                int next = text.IndexOf('\n', cut);
                if (next < 0)
                {
                    break;
                }
                cut = next + 1;
            }
            if (cut > 0)
            {
                logBox.Select(0, cut);
                logBox.SelectedText = "";
                logLineCount = Math.Max(0, logLineCount - lines);
            }
        }
    }

    // One connection's role in monitoring: the Windows adapter name plus the label shown in the UI.
    internal sealed record Link(string Adapter, string Label);

    // Everything the UI needs from one monitoring check.
    internal sealed record MonitorSnapshot(
        Link Primary,
        Link Backup,
        bool OnPrimary,
        PingResult PrimaryPing,
        bool PrimaryUp,
        PingResult BackupPing,
        bool BackupUp,
        int Threshold,
        bool VpnMode = false);

    internal sealed record AdapterItem(string Name, string Display)
    {
        public override string ToString() => Display;
    }

    // Blocked means Windows refused to send the ping at all ("General failure"), which is what a
    // VPN kill switch does. That says nothing about the link itself, so it never counts as an outage.
    internal readonly record struct PingResult(bool Success, long RoundtripTime, bool Blocked = false)
    {
        public static PingResult Failed => new(false, 0);
        public static PingResult BlockedByFirewall => new(false, 0, true);
    }

    // Resets (deletes) IPv4 TCP connections, which makes the owning app see the connection drop at
    // once. Used to make a VPN client reconnect over the new link right after a switch. Needs admin.
    internal static class TcpConnectionReset
    {
        private const uint DeleteTcb = 12; // MIB_TCP_STATE_DELETE_TCB

        public static int Reset(IEnumerable<(IPEndPoint Local, IPEndPoint Remote)> connections)
        {
            int count = 0;
            foreach (var (local, remote) in connections)
            {
                if (local.AddressFamily != AddressFamily.InterNetwork || remote.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }

                var row = new MibTcpRow
                {
                    State = DeleteTcb,
                    LocalAddr = ToIpAddr(local.Address),
                    LocalPort = ToNetworkPort(local.Port),
                    RemoteAddr = ToIpAddr(remote.Address),
                    RemotePort = ToNetworkPort(remote.Port)
                };
                if (SetTcpEntry(ref row) == 0)
                {
                    count++;
                }
            }
            return count;
        }

        // Addresses in network byte order (the byte layout GetAddressBytes returns).
        private static uint ToIpAddr(IPAddress address) => BitConverter.ToUInt32(address.GetAddressBytes(), 0);

        // Ports go in the low 16 bits, in network byte order.
        private static uint ToNetworkPort(int port) => (uint)(((port & 0xFF) << 8) | ((port >> 8) & 0xFF));

        [StructLayout(LayoutKind.Sequential)]
        private struct MibTcpRow
        {
            public uint State;
            public uint LocalAddr;
            public uint LocalPort;
            public uint RemoteAddr;
            public uint RemotePort;
        }

        [DllImport("iphlpapi.dll")]
        private static extern uint SetTcpEntry(ref MibTcpRow row);
    }

    // System.Net.NetworkInformation.Ping can't pick a source address, so it would follow whichever
    // route Windows prefers. IcmpSendEcho2Ex sends from a specific local IP, which ties the ping
    // to that adapter (Windows uses the strong host model for sends).
    internal static class IcmpPing
    {
        private const int PayloadSize = 32;
        private const int ReplyBufferSize = 256 + PayloadSize; // reply header + echoed data + room for an ICMP error
        private const int IpGeneralFailure = 11050; // IP_GENERAL_FAILURE: the send was refused locally (e.g. by a firewall)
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
                    return Marshal.GetLastWin32Error() == IpGeneralFailure ? PingResult.BlockedByFirewall : PingResult.Failed;
                }

                // Status and RoundTripTime are the 2nd and 3rd ULONGs of the reply on both 32- and 64-bit.
                uint status = (uint)Marshal.ReadInt32(reply, 4);
                uint roundTrip = (uint)Marshal.ReadInt32(reply, 8);
                return status switch
                {
                    0 => new PingResult(true, roundTrip),
                    IpGeneralFailure => PingResult.BlockedByFirewall,
                    _ => PingResult.Failed
                };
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
