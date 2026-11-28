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
        private bool restartAfterStop;
        private bool inMiniMode;
        private bool shownTrayHint;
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
            trayIcon.SettingsRequested += (_, _) => OpenSettings();
            trayIcon.ResumeRequested += (_, _) => monitor?.ResumeAutomatic();
            trayIcon.SwitchRequested += (_, link) => RequestManualSwitch(link);
            trayIcon.ClickThroughToggled += (_, _) => ToggleClickThrough();
            trayIcon.ExitRequested += (_, _) => Close();

            miniWidget = new MiniWidgetForm();
            miniWidget.RestoreRequested += (_, _) => ShowDashboard();
            miniWidget.ToggleRequested += (_, _) => ToggleMonitoring();

            Brand.ApplyTo(this);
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
            EnsureLinks();
            ResetDashboard();
            ApplyAppOptions();
            Log(T("Log.Ready"));
            if (settingsLoadError != null)
            {
                Log(T("Log.SettingsUnreadable", ("error", settingsLoadError)), LogLevel.Warn);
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

            heroCaptionLabel.Font = Theme.SmallBold;
            heroCaptionLabel.ForeColor = Theme.Muted;
            heroValueLabel.Font = Theme.Hero;
            heroValueLabel.ForeColor = Theme.Muted;
            heroSubLabel.ForeColor = Theme.Muted;
            setupTitleLabel.Font = Theme.Bold;
            setupTitleLabel.ForeColor = Theme.Text;
            setupDetailLabel.Font = Theme.Small;
            activityLabel.Font = Theme.SmallBold;
            activityLabel.ForeColor = Theme.Muted;
            startStopButton.Font = Theme.Bold;
            logBox.Font = Theme.Log;

            toolTip.SetToolTip(settingsButton, T("Dashboard.SettingsTip"));
            toolTip.SetToolTip(statsButton, T("Dashboard.StatsTip"));
            toolTip.SetToolTip(miniButton, T("Dashboard.MiniTip"));
            toolTip.SetToolTip(editSetupButton, T("Dashboard.ChangeTip"));

            SetStatePill(T("Status.Idle"), Theme.Muted);
            SetStartStopAppearance(false);
        }

        private void SetStatePill(string text, Color color) => statePill.SetPill(text, color);

        private void SetStartStopAppearance(bool monitoring)
        {
            startStopButton.Text = monitoring ? T("Dashboard.Stop") : T("Dashboard.Start");
            startStopButton.Kind = monitoring ? ButtonKind.Danger : ButtonKind.Primary;
            trayIcon.SetMonitoring(monitoring);
        }

        // The setup card: what NetPulse watches and when it switches, in one glance.
        private void UpdateSetupSummary()
        {
            var links = BuildLinks();
            string connections = links.Count == 0
                ? T("Setup.NoConnections")
                : string.Join($" {T("Common.OrderArrow")} ", links.Select(l => l.Label));
            string interval = settings.Interval.ToString("0.##");
            if (settings.VpnMode)
            {
                setupTitleLabel.Text = T("Setup.VpnTitle", ("address", settings.TestAddress));
                setupDetailLabel.Text = T("Setup.VpnDetail", ("connections", connections), ("margin", Math.Max(1, settings.SwitchMarginMs)),
                    ("checks", settings.MaxFailures), ("interval", interval));
            }
            else
            {
                var targets = ParseTargets(settings.Server);
                setupTitleLabel.Text = targets.Count == 0 ? T("Setup.GameTitleEmpty") : T("Setup.GameTitle", ("server", string.Join(", ", targets)));
                setupDetailLabel.Text = T("Setup.GameDetail", ("connections", connections), ("checks", settings.MaxFailures),
                    ("threshold", settings.Threshold), ("interval", interval));
            }
            bool incomplete = links.Count < LinkListEditor.MinLinks || (!settings.VpnMode && ParseTargets(settings.Server).Count == 0);
            setupDetailLabel.ForeColor = incomplete ? Theme.Warn : Theme.Muted;
            toolTip.SetToolTip(setupTitleLabel, setupTitleLabel.Text);
        }

        // ---------------------------------------------------------------- Adapters & settings

        // On first run nothing is picked yet: wired first, wireless as the backup.
        private void EnsureLinks()
        {
            if (settings.RankedLinks().Length > 0)
            {
                return;
            }
            try
            {
                var defaults = SettingsForm.DefaultLinks(AdapterCatalog.Load(settings.ShownAdapterTypes()).Choices);
                if (defaults.Length > 0)
                {
                    settings = settings with { Links = defaults };
                    SaveSettings();
                }
                if (defaults.Length < LinkListEditor.MinLinks)
                {
                    Log(T("Log.FewAdapters"), LogLevel.Warn);
                }
            }
            catch (Exception ex)
            {
                Log(T("Log.AdaptersFailed", ("error", ex.Message)), LogLevel.Error);
            }
        }

        private void SaveSettings()
        {
            if (inMiniMode)
            {
                RememberMiniPosition();
            }
            if (!SettingsStore.Save(settings, out string? error))
            {
                Log(T("Log.SaveFailed", ("error", error)), LogLevel.Warn);
            }
        }

        private static List<string> ParseTargets(string text) => text
            .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // The connections from the settings, ranked, each with a name that's unique on screen.
        private List<Link> BuildLinks()
        {
            var links = new List<Link>();
            var usedLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var setting in settings.RankedLinks())
            {
                string label = setting.Name ?? setting.Adapter;
                string unique = label;
                for (int n = 2; !usedLabels.Add(unique); n++)
                {
                    unique = T("Dashboard.DuplicateName", ("name", label), ("number", n));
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
                toolTip.SetToolTip(card, T("Dashboard.CardTip"));
                cards[links[i].Adapter] = card;
                cardsLayout.Controls.Add(card, column, row);
            }
            cardsLayout.ResumeLayout(true);
        }

        // Idle view: no live pings, cards show roles and whether each adapter is up.
        private void ResetDashboard()
        {
            heroValueLabel.Text = T("Ping.ValueNone");
            heroValueLabel.ForeColor = Theme.Muted;
            heroSubLabel.Text = T("Dashboard.NotMonitoring");
            resumeLink.Visible = false;
            SetStatePill(T("Status.Idle"), Theme.Muted);

            var links = BuildLinks();
            RebuildCards(links);
            UpdateSetupSummary();
            int threshold = settings.Threshold;
            foreach (var link in links)
            {
                if (cards.TryGetValue(link.Adapter, out var card))
                {
                    card.SetState(new LinkState(link.Label, link.Adapter, link.Rank, false, AdapterSnapshot.IsUp(link.Adapter), null, threshold));
                }
            }

            trayIcon.SetStatus(Theme.Muted, T("Tray.TipIdle"));
            miniWidget.SetStatus(T("Mini.Idle"), Theme.Muted, monitoring: false);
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
                sub = T("Dashboard.SubVpn", ("link", label));
                SetStatePill(T(held ? "Status.Held" : "Status.Vpn", ("link", label.ToUpperInvariant())), held ? Theme.Secondary : Theme.Good);
            }
            else
            {
                bool onPrimary = s.Active.Rank == 0;
                var primary = s.Links[0];
                sub = onPrimary
                    ? T("Dashboard.SubPrimary", ("link", label))
                    : T("Dashboard.SubBackup", ("link", label), ("primary", primary.Link.Label),
                        ("primaryPing", primary.Up ? primary.Ping.Format() : T("Ping.Down")));
                if (held)
                {
                    SetStatePill(T("Status.Held", ("link", label.ToUpperInvariant())), Theme.Secondary);
                }
                else
                {
                    SetStatePill(onPrimary ? T("Status.Monitoring") : T("Status.OnBackup"), onPrimary ? Theme.Good : Theme.Warn);
                }
            }
            heroSubLabel.Text = held ? T("Dashboard.SubHeld", ("status", sub)) : sub;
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
            trayIcon.SetStatus(statusColor, T("Tray.Tip", ("link", label), ("ping", pingText)));
            trayIcon.SetLinks(s.Links.Select(l => l.Link).ToList(), s.Active, held);
            string allLinks = string.Join("   ", s.Links.Select(l =>
                T("Mini.LinkPing", ("link", ShortName(l.Link.Label)),
                    ("ping", !l.Up ? T("Ping.Down") : l.Ping.Success ? l.Ping.RoundtripTime.ToString() : T("Mini.NoReply")))));
            miniWidget.SetStatus(T("Mini.Active", ("link", label), ("ping", pingText)), statusColor, monitoring: true, allLinks);

            stats.Add(s);
            if (!settings.VerboseLog && DateTime.Now >= nextSummary)
            {
                nextSummary = DateTime.Now + SummaryInterval;
                Log(T("Log.LastMinute", ("summary", stats.OneLineSummary(SummaryInterval))));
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
            var use = new ToolStripMenuItem(T(isActive ? "Dashboard.CardStay" : "Dashboard.CardUse", ("link", link.Label)), null, (_, _) => RequestManualSwitch(link))
            {
                ForeColor = Theme.Text,
                Enabled = !(isActive && monitor.Held == link)
            };
            cardMenu.Items.Add(use);
            if (monitor.Held != null)
            {
                cardMenu.Items.Add(new ToolStripMenuItem(T("Dashboard.Resume"), null, (_, _) => monitor?.ResumeAutomatic()) { ForeColor = Theme.Text });
            }
            cardMenu.Show(card, e.Location);
        }

        private void RequestManualSwitch(Link link)
        {
            if (monitor == null)
            {
                return;
            }
            Log(T("Log.ManualSwitch", ("link", link.Label)));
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
                    trayIcon.Notify(T("Notifications.StillRunningTitle"), T("Notifications.StillRunningText"));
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
                    Log(T("Log.WaitingForRestore"));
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
            bool vpnMode = settings.VpnMode;
            var links = BuildLinks();
            var targets = ParseTargets(vpnMode ? settings.TestAddress : settings.Server);
            if (!vpnMode && targets.Count == 0)
            {
                CantStart(T("Log.NeedServer"), SettingsPage.Mode);
                return;
            }
            if (links.Count < LinkListEditor.MinLinks)
            {
                CantStart(T("Log.NeedTwoConnections"), SettingsPage.Connections);
                return;
            }
            if (links.Select(l => l.Adapter).Distinct(StringComparer.OrdinalIgnoreCase).Count() != links.Count)
            {
                CantStart(T("Log.DuplicateAdapter"), SettingsPage.Connections);
                return;
            }
            if (vpnMode && FindVpnTunnelAdapter(links.Select(l => l.Adapter)) is { } tunnel)
            {
                // VPN mode moves the tunnel between real links, so the tunnel itself can't be one.
                CantStart(T("Log.TunnelPicked", ("tunnel", tunnel)), SettingsPage.Connections);
                return;
            }

            SaveSettings();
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
                Threshold = settings.Threshold,
                IntervalSeconds = Math.Max(0.25, settings.Interval),
                MaxFailures = Math.Max(1, settings.MaxFailures),
                SwitchMarginMs = settings.SwitchMarginMs,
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
                Log(T("Common.Error", ("error", ex.Message)), LogLevel.Error);
            }
            finally
            {
                SetRestoreMarker();
                stats.Stop();
                cts.Dispose();
                cancellationTokenSource = null;
                monitorTask = null;
                monitor = null;
                startStopButton.Enabled = true;
                SetStartStopAppearance(false);
                ResetDashboard();
                Log(T("Log.Stopped"));
            }

            if (closeAfterStop)
            {
                Close();
            }
            else if (restartAfterStop)
            {
                restartAfterStop = false;
                Log(T("Log.StartingAgain"));
                ToggleMonitoring();
            }
        }

        // Explains why monitoring didn't start and opens the settings page that fixes it.
        private void CantStart(string message, SettingsPage page)
        {
            Log(message, LogLevel.Warn);
            ShowDashboard();
            BeginInvoke(new Action(() => OpenSettings(page)));
        }

        private void StopMonitoring(bool restart = false)
        {
            if (cancellationTokenSource is { IsCancellationRequested: false } cts)
            {
                if (restart)
                {
                    restartAfterStop = true;
                }
                else
                {
                    OnUserStoppedMonitoring();
                }
                startStopButton.Enabled = false;
                startStopButton.Text = restart ? T("Dashboard.Restarting") : T("Dashboard.Stopping");
                SetStatePill(restart ? T("Status.Restarting") : T("Status.Stopping"), Theme.Muted);
                Log(restart ? T("Log.Restarting") : T("Log.Stopping"));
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
                Log(T("Log.SaveFailed", ("error", error)), LogLevel.Warn);
            }
        }

        // A previous run that was killed or crashed can leave adapters on manual metrics.
        private async Task RestoreLeftoverMetricsAsync(string[] adapters)
        {
            Log(T("Log.LeftoverRestore"), LogLevel.Warn);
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
                LogLevel.Switch => Theme.Secondary,
                LogLevel.Error => Theme.Bad,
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
