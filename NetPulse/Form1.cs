using System.Net.NetworkInformation;

namespace NetPulse
{
    public partial class Form1 : Form
    {
        private const int MaxLogLines = 500;
        private const int CardHeight = 92;
        private const int CardGap = 8;
        private static readonly TimeSpan SummaryInterval = TimeSpan.FromMinutes(1);

        private readonly TrayIcon trayIcon;
        private readonly MiniWidgetForm miniWidget;
        private readonly LogFile logFile = new();
        private readonly SessionStats stats = new();
        private readonly Dictionary<string, LinkCard> cards = new(StringComparer.OrdinalIgnoreCase);
        private readonly ContextMenuStrip cardMenu = new() { ShowImageMargin = false };
        private readonly ContextMenuStrip presetsMenu = new() { ShowImageMargin = false };
        private readonly bool startedWithWindows;
        private readonly string? settingsLoadError;
        private AppSettings settings;
        private StatsForm? statsForm;
        private CancellationTokenSource? cancellationTokenSource;
        private Task? monitorTask;
        private LinkMonitor? monitor;
        private Task? leftoverRestoreTask;
        private bool startPending;
        private bool closeAfterStop;
        private bool inMiniMode;
        private bool settingsExpanded = true;
        private bool shownTrayHint;
        private bool loading = true;
        private bool initialized;
        private bool startHidden;
        private int logLineCount;
        private DateTime nextSummary;
        private string cardsSignature = "";

        public Form1() : this(false)
        {
        }

        public Form1(bool startedWithWindows)
        {
            InitializeComponent();
            this.startedWithWindows = startedWithWindows;

            // Read early: whether the window opens at all depends on them.
            settings = SettingsStore.Load(out settingsLoadError);
            startHidden = startedWithWindows && settings.AutostartView != LaunchView.Dashboard;

            trayIcon = new TrayIcon();
            trayIcon.ShowRequested += (_, _) => ShowDashboard();
            trayIcon.MiniRequested += (_, _) => EnterMiniMode();
            trayIcon.ToggleRequested += (_, _) => ToggleMonitoring();
            trayIcon.StatsRequested += (_, _) => ShowStats();
            trayIcon.ResumeRequested += (_, _) => monitor?.ResumeAutomatic();
            trayIcon.SwitchRequested += (_, link) => RequestManualSwitch(link);
            trayIcon.ClickThroughToggled += (_, _) => ToggleClickThrough();
            trayIcon.ExitRequested += (_, _) => Close();

            miniWidget = new MiniWidgetForm();
            miniWidget.RestoreRequested += (_, _) => ShowDashboard();
            miniWidget.ToggleRequested += (_, _) => ToggleMonitoring();

            ApplyTheme();
            FormClosing += Form1_FormClosing;
            Resize += Form1_Resize;
            gameTimer.Tick += GameTimer_Tick;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseDarkTitleBar(Handle);
        }

        // When Windows starts NetPulse at sign-in and the tray or mini strip was chosen, the window
        // is never shown: its handle is created so everything works, and setup runs from here.
        protected override void SetVisibleCore(bool value)
        {
            if (value && startHidden)
            {
                startHidden = false;
                if (!IsHandleCreated)
                {
                    CreateHandle();
                }
                base.SetVisibleCore(false);
                BeginInvoke(new Action(async () =>
                {
                    await InitializeOnceAsync();
                    if (settings.AutostartView == LaunchView.Mini)
                    {
                        EnterMiniMode();
                    }
                }));
                return;
            }
            base.SetVisibleCore(value);
        }

        private async void Form1_Load(object? sender, EventArgs e)
        {
            // Never open taller than the screen; the dashboard scrolls instead.
            var area = Screen.FromControl(this).WorkingArea;
            if (Height > area.Height)
            {
                Height = area.Height;
                Top = area.Top;
            }
            await InitializeOnceAsync();
        }

        private async Task InitializeOnceAsync()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;

            LogFile.DeleteOldFiles();
            logFile.Enabled = settings.WriteLogFile;
            ShowSettings();
            loading = false;
            SetInputsEnabled(true);
            ResetDashboard();
            ApplyAppOptions();
            Log("Ready. Check the settings, then press Start monitoring.");
            if (settingsLoadError != null)
            {
                Log($"Couldn't read saved settings, using defaults: {settingsLoadError}", LogLevel.Warn);
            }

            if (settings.AdaptersToRestore is { Length: > 0 } leftovers)
            {
                leftoverRestoreTask = RestoreLeftoverMetricsAsync(leftovers);
                await leftoverRestoreTask;
            }
            if (settings.StartMonitoringOnLaunch)
            {
                ToggleMonitoring();
            }
        }

        // ---------------------------------------------------------------- Theme & layout

        private void ApplyTheme()
        {
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Theme.Apply(this);
            Theme.StyleMenu(cardMenu);
            Theme.StyleMenu(presetsMenu);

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

            toolTip.SetToolTip(serverTextBox, "The server to test. List several, separated by commas, and each check uses their median.");
            toolTip.SetToolTip(intervalNumeric, "Seconds between checks, as often as every 0.25 s.");
            toolTip.SetToolTip(marginNumeric, "How much faster another connection must be before NetPulse moves to it " +
                "(in VPN mode always; otherwise when no connection is under the threshold).");
            toolTip.SetToolTip(testAddressTextBox, "An IP address excluded from your VPN. List several, separated by commas.");
            toolTip.SetToolTip(linkEditor, "Your connections in order of preference. The first is the primary.");

            SetStatePill("IDLE", Theme.Muted);
            SetStartStopAppearance(false);
        }

        private void SetStatePill(string text, Color color)
        {
            statePill.Text = text;
            statePill.ForeColor = color;
            statePill.BackColor = Theme.Tint(color);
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

        private void LinkEditor_LinksChanged(object? sender, EventArgs e)
        {
            if (!loading && monitorTask == null)
            {
                ResetDashboard();
            }
        }

        // Settings are read once at start, so lock them while monitoring to avoid implying live changes.
        // The game server only matters outside VPN mode; the test address only inside it.
        private void SetInputsEnabled(bool enabled)
        {
            bool vpnMode = vpnModeCheckBox.Checked;
            serverTextBox.Enabled = enabled && !vpnMode;
            presetsButton.Enabled = enabled && !vpnMode;
            thresholdNumeric.Enabled = enabled;
            intervalNumeric.Enabled = enabled;
            failuresNumeric.Enabled = enabled;
            marginNumeric.Enabled = enabled;
            linkEditor.SetEditable(enabled);
            adapterTypesFlow.Enabled = enabled;
            vpnModeCheckBox.Enabled = enabled;
            testAddressTextBox.Enabled = enabled && vpnMode;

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
            PopulateNetworkAdapters();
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

        // Offers real Ethernet / Wi-Fi hardware (see AdapterFilter), then each "Also show" type
        // that's ticked. Connected adapters first, then alphabetical.
        private List<AdapterChoice> PopulateNetworkAdapters()
        {
            var choices = new List<AdapterChoice>();
            try
            {
                // Loopback can never reach a server.
                var adapters = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(ni => ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .OrderByDescending(ni => ni.OperationalStatus == OperationalStatus.Up)
                    .ThenBy(ni => ni.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(ni => (Adapter: ni, Category: AdapterFilter.Classify(ni)))
                    .ToList();

                var shownTypes = AdapterTypeOptions.Where(o => o.CheckBox.Checked).Select(o => o.Category).ToHashSet();
                bool IsHardware(AdapterCategory category) => category is AdapterCategory.Ethernet or AdapterCategory.WiFi;

                foreach (var (ni, category) in adapters.Where(a => IsHardware(a.Category)).Concat(adapters.Where(a => shownTypes.Contains(a.Category))))
                {
                    // Extra adapters get their driver description, which is what tells similar names apart.
                    string display = IsHardware(category)
                        ? $"{ni.Name} ({ni.OperationalStatus})"
                        : $"{ni.Name} ({ni.OperationalStatus}) · {ni.Description}";
                    choices.Add(new AdapterChoice(ni.Name, display, category));
                }
                linkEditor.SetChoices(choices);

                // Show how many adapters each option would add, so it's clear which ones matter here.
                foreach (var option in AdapterTypeOptions)
                {
                    option.CheckBox.Text = $"{option.Label} ({adapters.Count(a => a.Category == option.Category)})";
                }

                if (choices.Count < LinkListEditor.MinLinks)
                {
                    Log("Fewer than two network adapters found. If yours isn't listed, try the \"Also show\" options.", LogLevel.Warn);
                }
            }
            catch (Exception ex)
            {
                Log($"Error loading adapters: {ex.Message}", LogLevel.Error);
            }
            return choices;
        }

        // Puts the saved settings into the controls.
        private void ShowSettings()
        {
            serverTextBox.Text = settings.Server;
            thresholdNumeric.Value = ClampTo(thresholdNumeric, settings.Threshold);
            intervalNumeric.Value = Math.Clamp((decimal)settings.Interval, intervalNumeric.Minimum, intervalNumeric.Maximum);
            failuresNumeric.Value = ClampTo(failuresNumeric, settings.MaxFailures);
            showVirtualMachineCheckBox.Checked = settings.ShowVirtualMachineAdapters;
            showVpnCheckBox.Checked = settings.ShowVpnAdapters;
            showBluetoothCheckBox.Checked = settings.ShowBluetoothAdapters;
            showWifiDirectCheckBox.Checked = settings.ShowWifiDirectAdapters;
            showOtherCheckBox.Checked = settings.ShowOtherAdapters;
            vpnModeCheckBox.Checked = settings.VpnMode;
            testAddressTextBox.Text = settings.TestAddress;
            marginNumeric.Value = ClampTo(marginNumeric, settings.SwitchMarginMs);
            SetSettingsExpanded(settings.SettingsExpanded);

            var choices = PopulateNetworkAdapters();
            var links = settings.RankedLinks();
            if (links.Length == 0)
            {
                // First run: wired first, wireless as the backup.
                links = new[] { AdapterCategory.Ethernet, AdapterCategory.WiFi }
                    .Select(category => choices.FirstOrDefault(c => c.Category == category))
                    .OfType<AdapterChoice>()
                    .Select(c => new LinkSetting(c.Name, null))
                    .ToArray();
            }
            linkEditor.SetLinks(links);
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
                Interval = (double)intervalNumeric.Value,
                MaxFailures = (int)failuresNumeric.Value,
                Links = linkEditor.GetLinks().ToArray(),
                EthernetAdapter = null,
                WifiAdapter = null,
                WifiIsPrimary = false,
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

        private string TestAddressOrDefault() =>
            testAddressTextBox.Text.Trim() is { Length: > 0 } address ? address : "1.1.1.1";

        private static List<string> ParseTargets(string text) => text
            .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // The connections from the editor, ranked, each with a name that's unique on screen.
        private List<Link> BuildLinks()
        {
            var links = new List<Link>();
            var usedLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var setting in linkEditor.GetLinks())
            {
                string label = setting.Name ?? setting.Adapter;
                string unique = label;
                for (int n = 2; !usedLabels.Add(unique); n++)
                {
                    unique = $"{label} ({n})";
                }
                links.Add(new Link(setting.Adapter, unique, links.Count));
            }
            return links;
        }

        // ---------------------------------------------------------------- Dashboard, mini mode & tray

        // One card per connection: up to three in a row, four as a 2×2 grid.
        private void RebuildCards(IReadOnlyList<Link> links)
        {
            string signature = string.Join("|", links.Select(l => $"{l.Adapter}/{l.Label}/{l.Rank}"));
            foreach (var graph in new[] { pingGraph, miniWidget.Graph })
            {
                graph.SetSeries(links.Select(l => (l.Adapter, l.Label, Theme.LinkColor(l.Rank))));
            }
            if (signature == cardsSignature)
            {
                return;
            }
            cardsSignature = signature;

            cardsLayout.SuspendLayout();
            foreach (var card in cards.Values)
            {
                card.Dispose();
            }
            cards.Clear();
            cardsLayout.Controls.Clear();
            cardsLayout.ColumnStyles.Clear();
            cardsLayout.RowStyles.Clear();

            int count = Math.Max(1, links.Count);
            int columns = count == 4 ? 2 : count;
            int rows = (count + columns - 1) / columns;
            cardsLayout.ColumnCount = columns;
            cardsLayout.RowCount = rows;
            for (int c = 0; c < columns; c++)
            {
                cardsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / columns));
            }
            for (int r = 0; r < rows; r++)
            {
                cardsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / rows));
            }
            cardsLayout.Height = LogicalToDeviceUnits(rows * CardHeight + (rows - 1) * CardGap);

            for (int i = 0; i < links.Count; i++)
            {
                int column = i % columns;
                int row = i / columns;
                var card = new LinkCard
                {
                    Dock = DockStyle.Fill,
                    AdapterKey = links[i].Adapter,
                    Margin = new Padding(
                        column == 0 ? 0 : LogicalToDeviceUnits(CardGap / 2),
                        row == 0 ? 0 : LogicalToDeviceUnits(CardGap / 2),
                        column == columns - 1 ? 0 : LogicalToDeviceUnits(CardGap / 2),
                        row == rows - 1 ? 0 : LogicalToDeviceUnits(CardGap / 2))
                };
                card.MouseUp += Card_MouseUp;
                toolTip.SetToolTip(card, "Right-click while monitoring to switch to this connection.");
                cards[links[i].Adapter] = card;
                cardsLayout.Controls.Add(card, column, row);
            }
            cardsLayout.ResumeLayout(true);
        }

        // Idle view: no live pings, cards show roles and whether each adapter is up.
        private void ResetDashboard()
        {
            heroValueLabel.Text = "— ms";
            heroValueLabel.ForeColor = Theme.Muted;
            heroSubLabel.Text = "Not monitoring";
            resumeLink.Visible = false;
            SetStatePill("IDLE", Theme.Muted);

            var links = BuildLinks();
            RebuildCards(links);
            int threshold = (int)thresholdNumeric.Value;
            foreach (var link in links)
            {
                if (cards.TryGetValue(link.Adapter, out var card))
                {
                    card.SetState(new LinkState(link.Label, link.Adapter, link.Rank, false, AdapterSnapshot.IsUp(link.Adapter), null, threshold));
                }
            }

            trayIcon.SetStatus(Theme.Muted, "NetPulse: Idle");
            miniWidget.SetStatus("Idle", Theme.Muted, monitoring: false);
        }

        private void ApplySnapshot(MonitorSnapshot s)
        {
            if (IsDisposed)
            {
                return;
            }

            var active = s.ActiveStatus;
            string label = s.Active.Label;
            string pingText = active.Ping.Describe();
            bool held = s.Held != null;

            heroValueLabel.Text = pingText;
            heroValueLabel.ForeColor = Theme.ForPing(active.Ping, s.Threshold);
            string sub;
            if (s.Mode == MonitorMode.Vpn)
            {
                // In VPN mode the numbers are each link's own ping outside the VPN, and no link is a fallback.
                sub = $"VPN on {label} · ping outside the VPN";
                SetStatePill(held ? $"HELD · {label.ToUpperInvariant()}" : $"VPN · {label.ToUpperInvariant()}", held ? Theme.Secondary : Theme.Good);
            }
            else
            {
                bool onPrimary = s.Active.Rank == 0;
                var primary = s.Links[0];
                sub = onPrimary
                    ? $"on {label}"
                    : $"on {label} (backup) · {primary.Link.Label} {(primary.Up ? primary.Ping.Format() : "down")}";
                if (held)
                {
                    SetStatePill($"HELD · {label.ToUpperInvariant()}", Theme.Secondary);
                }
                else
                {
                    SetStatePill(onPrimary ? "MONITORING" : "ON BACKUP", onPrimary ? Theme.Good : Theme.Warn);
                }
            }
            heroSubLabel.Text = held ? sub + " · your pick" : sub;
            resumeLink.Visible = held;

            foreach (var graph in new[] { pingGraph, miniWidget.Graph })
            {
                graph.Threshold = s.Threshold;
                foreach (var status in s.Links)
                {
                    graph.Push(status.Link.Adapter, status.Ping.Success ? status.Ping.RoundtripTime : null);
                }
            }

            foreach (var status in s.Links)
            {
                if (cards.TryGetValue(status.Link.Adapter, out var card))
                {
                    bool isActive = status.Link == s.Active;
                    card.SetState(new LinkState(status.Link.Label, status.Link.Adapter, status.Link.Rank, isActive,
                        status.Up, status.Ping, s.Threshold, held && isActive));
                }
            }

            bool allFailing = s.Links.All(l => !l.Ping.Success);
            Color statusColor = allFailing ? Theme.Bad : s.Active.Rank == 0 || s.Mode == MonitorMode.Vpn ? Theme.Good : Theme.Warn;
            trayIcon.SetStatus(statusColor, $"NetPulse: {label} {pingText}");
            trayIcon.SetLinks(s.Links.Select(l => l.Link).ToList(), s.Active, held);
            string allLinks = string.Join("   ", s.Links.Select(l =>
                $"{ShortName(l.Link.Label)} {(!l.Up ? "down" : l.Ping.Success ? l.Ping.RoundtripTime.ToString() : "—")}"));
            miniWidget.SetStatus($"{label}  {pingText}", statusColor, monitoring: true, allLinks);

            stats.Add(s);
            if (!settings.VerboseLog && DateTime.Now >= nextSummary)
            {
                nextSummary = DateTime.Now + SummaryInterval;
                Log($"Last minute: {stats.OneLineSummary(SummaryInterval)}");
            }
        }

        // A short form of a connection's name for the mini strip: "Wi-Fi", "Ethernet", "Phone".
        private static string ShortName(string label) => label.Length <= 9 ? label : label[..8] + "…";

        private void Card_MouseUp(object? sender, MouseEventArgs e)
        {
            if (sender is not LinkCard card || monitor == null || e.Button is not (MouseButtons.Right or MouseButtons.Left))
            {
                return;
            }
            var link = monitor.Links.FirstOrDefault(l => l.Adapter.Equals(card.AdapterKey, StringComparison.OrdinalIgnoreCase));
            if (link == null)
            {
                return;
            }

            foreach (var old in cardMenu.Items.Cast<ToolStripItem>().ToList())
            {
                old.Dispose();
            }
            cardMenu.Items.Clear();
            bool isActive = link == monitor.Active;
            var use = new ToolStripMenuItem(isActive ? $"Stay on {link.Label}" : $"Use {link.Label} now", null, (_, _) => RequestManualSwitch(link))
            {
                ForeColor = Theme.Text,
                Enabled = !(isActive && monitor.Held == link)
            };
            cardMenu.Items.Add(use);
            if (monitor.Held != null)
            {
                cardMenu.Items.Add(new ToolStripMenuItem("Resume automatic switching", null, (_, _) => monitor?.ResumeAutomatic()) { ForeColor = Theme.Text });
            }
            cardMenu.Show(card, e.Location);
        }

        private void RequestManualSwitch(Link link)
        {
            if (monitor == null)
            {
                return;
            }
            Log($"Switching to {link.Label} as you asked...");
            monitor.RequestSwitch(link);
        }

        private void ResumeLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e) => monitor?.ResumeAutomatic();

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

        // Starting NetPulse again while it runs brings this window forward.
        public void ShowFromAnotherInstance()
        {
            ShowDashboard();
            BringToFront();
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

        // Start / stop can come from the button, the tray menu, the mini strip, a hotkey or a game starting.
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
            var links = BuildLinks();
            var targets = ParseTargets(vpnMode ? TestAddressOrDefault() : serverTextBox.Text);
            if ((!vpnMode && targets.Count == 0) || links.Count < LinkListEditor.MinLinks)
            {
                Log(vpnMode ? "Pick at least two connections first." : "Enter a game server and pick at least two connections first.", LogLevel.Warn);
                ShowDashboard();
                return;
            }
            if (links.Select(l => l.Adapter).Distinct(StringComparer.OrdinalIgnoreCase).Count() != links.Count)
            {
                Log("Each connection needs a different adapter.", LogLevel.Warn);
                ShowDashboard();
                return;
            }
            if (vpnMode && FindVpnTunnelAdapter(links.Select(l => l.Adapter)) is { } tunnel)
            {
                // VPN mode moves the tunnel between real links, so the tunnel itself can't be one.
                Log($"In VPN mode, pick the real connections the VPN runs over, not the VPN tunnel \"{tunnel}\". " +
                    "For example, your Wi-Fi adapter and your USB tether.", LogLevel.Warn);
                ShowDashboard();
                return;
            }

            SaveSettings();
            SetInputsEnabled(false);
            SetStartStopAppearance(true);
            RebuildCards(links);
            pingGraph.Clear();
            miniWidget.Graph.Clear();
            var cts = new CancellationTokenSource();
            cancellationTokenSource = cts;

            var options = new MonitorOptions
            {
                Mode = vpnMode ? MonitorMode.Vpn : MonitorMode.GameServer,
                Targets = targets,
                Links = links,
                Threshold = (int)thresholdNumeric.Value,
                IntervalSeconds = (double)intervalNumeric.Value,
                MaxFailures = (int)failuresNumeric.Value,
                SwitchMarginMs = (int)marginNumeric.Value,
                StableChecks = settings.StableChecks,
                ReturnMarginMs = settings.ReturnMarginMs,
                PingsPerCheck = settings.PingsPerCheck,
                Method = settings.ProbeMethod,
                TcpPort = settings.TcpPort
            };
            var session = new LinkMonitor(options);
            session.Logged += (message, level, verbose) => Log(message, level, verbose);
            session.Checked += ApplySnapshot;
            session.Notified += (title, text, icon) => trayIcon.Notify(title, text, icon);
            session.Switched += change => stats.AddSwitch(change);
            monitor = session;
            stats.Start(links);
            nextSummary = DateTime.Now + SummaryInterval;
            // Remember which adapters are about to get manual metrics, so a crash or a killed
            // process still gets them restored on the next launch.
            SetRestoreMarker(links.Select(l => l.Adapter).ToArray());

            try
            {
                monitorTask = session.RunAsync(cts.Token);
                await monitorTask;
            }
            catch (Exception ex)
            {
                Log($"Error: {ex.Message}", LogLevel.Error);
            }
            finally
            {
                SetRestoreMarker();
                stats.Stop();
                cts.Dispose();
                cancellationTokenSource = null;
                monitorTask = null;
                monitor = null;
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
                OnUserStoppedMonitoring();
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

        // ---------------------------------------------------------------- Monitoring helpers

        // Returns the selected adapter that is a VPN tunnel, if any is.
        private static string? FindVpnTunnelAdapter(IEnumerable<string> adapterNames)
        {
            foreach (var name in adapterNames)
            {
                if (AdapterSnapshot.Find(name) is { } adapter && AdapterFilter.Classify(adapter) == AdapterCategory.Vpn)
                {
                    return name;
                }
            }
            return null;
        }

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
                await new LinkSwitcher((message, level) => Log(message, level)).RestoreAutomaticAsync(adapters);
                SetRestoreMarker();
            }
            finally
            {
                startStopButton.Enabled = true;
            }
        }

        // ---------------------------------------------------------------- Log

        // Verbose lines are every-check details, shown only when "Log every check" is on.
        private void Log(string message, LogLevel level = LogLevel.Info, bool verbose = false)
        {
            if (verbose && !settings.VerboseLog)
            {
                return;
            }
            if (IsDisposed || logBox.IsDisposed)
            {
                return;
            }
            if (logBox.InvokeRequired)
            {
                logBox.BeginInvoke(new Action(() => Log(message, level, verbose)));
                return;
            }

            var now = DateTime.Now;
            logFile.Write(now, level, message);

            if (logLineCount >= MaxLogLines)
            {
                TrimLog(100);
            }

            logBox.SelectionStart = logBox.TextLength;
            logBox.SelectionLength = 0;
            logBox.SelectionColor = Theme.Muted;
            logBox.AppendText($"{now:HH:mm:ss}  ");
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
}
