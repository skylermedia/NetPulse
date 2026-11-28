using System.Diagnostics;

namespace NetPulse
{
    internal enum SettingsPage { Mode, Connections, Switching, Startup, MiniStrip, Log }

    // Every setting in one place, one page per topic: what to watch, which connections to use,
    // when to switch, startup and games, the mini strip and shortcuts, and the log. Save returns
    // the new settings in Result. While monitoring, the first three pages only take effect once
    // monitoring restarts, which "Save & restart" does straight away.
    internal sealed class SettingsForm : Form
    {
        private static readonly SettingsPage[] AppliesOnRestart = { SettingsPage.Mode, SettingsPage.Connections, SettingsPage.Switching };

        private readonly AppSettings original;
        private readonly bool monitoring;
        private readonly bool startupWasEnabled;
        private ServerPreset[]? presets;
        private bool loading = true;

        private readonly NavList nav = new();
        private readonly Label pageTitle = new();
        private readonly RoundedPanel banner = new();
        private readonly Panel pageHost = new();
        private readonly List<Panel> pages = new();

        // Mode & server
        private readonly ChoiceCard gameModeCard = new()
        {
            Title = T("Mode.GameTitle"),
            Description = T("Mode.GameDescription")
        };
        private readonly ChoiceCard vpnModeCard = new()
        {
            Title = T("Mode.VpnTitle"),
            Description = T("Mode.VpnDescription")
        };
        private readonly TextBox serverTextBox = new();
        private readonly RoundButton presetsButton = new() { Text = T("Mode.Presets"), AutoSize = true };
        private readonly TextBox testAddressTextBox = new() { PlaceholderText = "1.1.1.1" };
        private Control[] serverSection = Array.Empty<Control>();
        private Control[] vpnSection = Array.Empty<Control>();

        // Connections
        private readonly LinkListEditor linkEditor = new();
        private readonly List<(AdapterCategory Category, string Name, ToggleSwitch Toggle, Label Title)> adapterTypes = new();

        // Switching
        private readonly NumericUpDown thresholdNumeric = Numeric(1, 1000);
        private readonly NumericUpDown failuresNumeric = Numeric(1, 10);
        private readonly NumericUpDown marginNumeric = Numeric(0, 500);
        private readonly NumericUpDown stableNumeric = Numeric(1, 30);
        private readonly NumericUpDown returnMarginNumeric = Numeric(0, 500);
        private readonly NumericUpDown intervalNumeric = Numeric(0, 60);
        private readonly NumericUpDown pingsNumeric = Numeric(1, 5);
        private readonly ComboBox methodCombo = Combo(T("Switching.MethodIcmp"), T("Switching.MethodTcp"));
        private readonly NumericUpDown portNumeric = Numeric(1, 65535);
        private (Label Title, Label? Description) thresholdRow, failuresRow, marginRow;
        private Control[] switchBackSection = Array.Empty<Control>();

        // Startup & games
        private readonly ToggleSwitch startupToggle = new();
        private readonly ComboBox startupViewCombo = Combo(T("Startup.OpenDashboard"), T("Startup.OpenTray"), T("Startup.OpenMini"));
        private readonly ToggleSwitch monitorOnLaunchToggle = new();
        private readonly ToggleSwitch gamesToggle = new();
        private readonly TextBox gamesTextBox = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 84 };
        private readonly RoundButton addGameButton = new() { Text = T("Startup.AddRunningApp"), AutoSize = true };

        // Mini strip & shortcuts
        private readonly NumericUpDown opacityNumeric = Numeric(20, 100);
        private readonly ToggleSwitch showAllToggle = new();
        private readonly ToggleSwitch lockToggle = new();
        private readonly ToggleSwitch clickThroughToggle = new();
        private readonly ToggleSwitch hotkeysToggle = new();

        // Log
        private readonly ToggleSwitch verboseToggle = new();
        private readonly ToggleSwitch logFileToggle = new();

        private readonly ContextMenuStrip presetsMenu = new() { ShowImageMargin = false };
        private readonly ContextMenuStrip runningAppsMenu = new() { ShowImageMargin = false };

        public AppSettings Result { get; private set; }
        public bool RestartRequested { get; private set; }

        public SettingsForm(AppSettings settings, bool monitoring, SettingsPage startPage = SettingsPage.Mode)
        {
            original = settings;
            Result = settings;
            this.monitoring = monitoring;
            presets = settings.ServerPresets;
            startupWasEnabled = Autostart.IsEnabled();

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = T("SettingsWindow.Title");
            ClientSize = new Size(800, 620);
            MinimumSize = new Size(700, 480);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Brand.ApplyTo(this);

            foreach (var control in new Control[] { serverTextBox, testAddressTextBox, gamesTextBox, thresholdNumeric, failuresNumeric, marginNumeric,
                         stableNumeric, returnMarginNumeric, intervalNumeric, pingsNumeric, methodCombo, portNumeric, startupViewCombo, opacityNumeric })
            {
                Theme.Apply(control);
            }
            intervalNumeric.DecimalPlaces = 2;
            intervalNumeric.Increment = 0.25m;
            intervalNumeric.Minimum = 0.25m;
            Theme.StyleMenu(presetsMenu);
            Theme.StyleMenu(runningAppsMenu);
            linkEditor.BackColor = Theme.Surface;

            BuildPages();
            BuildChrome();
            ShowSettings(settings);
            loading = false;

            gameModeCard.CheckedChanged += (_, _) => UpdateModeDependent();
            methodCombo.SelectedIndexChanged += (_, _) => portNumeric.Enabled = methodCombo.SelectedIndex == 1;
            startupToggle.CheckedChanged += (_, _) => startupViewCombo.Enabled = startupToggle.Checked;
            gamesToggle.CheckedChanged += (_, _) => UpdateGameControls();
            presetsButton.Click += (_, _) => ShowPresets();
            addGameButton.Click += (_, _) => ShowRunningApps();

            nav.SelectedIndexChanged += (_, _) => ShowPage((SettingsPage)nav.SelectedIndex);
            nav.SelectedIndex = (int)startPage;
            ShowPage(startPage);
            ActiveControl = nav;
            ResumeLayout(true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseDarkTitleBar(Handle);
        }

        // ---------------------------------------------------------------- Window layout

        private void BuildChrome()
        {
            // Sidebar: the logo, then the list of pages.
            var sidebar = new Panel { Dock = DockStyle.Left, Width = 210, BackColor = Theme.Surface, Padding = new Padding(12, 16, 12, 12) };
            nav.Dock = DockStyle.Fill;
            nav.BackColor = Theme.Surface;
            nav.Add(T("SettingsWindow.NavMode"), "");
            nav.Add(T("SettingsWindow.NavConnections"), "");
            nav.Add(T("SettingsWindow.NavSwitching"), "");
            nav.Add(T("SettingsWindow.NavStartup"), "");
            nav.Add(T("SettingsWindow.NavMini"), "");
            nav.Add(T("SettingsWindow.NavLog"), "");
            var logo = new LogoTitle { Dock = DockStyle.Top, Mark = 24, Height = 34, Margin = new Padding(0) };
            var logoGap = new Panel { Dock = DockStyle.Top, Height = 14, BackColor = Theme.Surface };
            sidebar.Controls.Add(nav);
            sidebar.Controls.Add(logoGap);
            sidebar.Controls.Add(logo);

            // Footer: Cancel, Save and (while monitoring) Save & restart.
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Theme.Background,
                Padding = new Padding(16, 10, 16, 12),
                WrapContents = false
            };
            var cancelButton = new RoundButton { Text = T("Common.Cancel"), AutoSize = true, MinimumSize = new Size(90, 34), DialogResult = DialogResult.Cancel, Margin = new Padding(8, 0, 0, 0) };
            var saveButton = new RoundButton { Text = T("Common.Save"), AutoSize = true, MinimumSize = new Size(90, 34), Margin = new Padding(8, 0, 0, 0) };
            saveButton.Click += (_, _) => Accept(restart: false);
            if (monitoring)
            {
                var restartButton = new RoundButton { Text = T("SettingsWindow.SaveRestart"), AutoSize = true, MinimumSize = new Size(90, 34), Kind = ButtonKind.Primary, Margin = new Padding(8, 0, 0, 0) };
                restartButton.Click += (_, _) => Accept(restart: true);
                footer.Controls.Add(restartButton);
                AcceptButton = restartButton;
            }
            else
            {
                saveButton.Kind = ButtonKind.Primary;
                AcceptButton = saveButton;
            }
            footer.Controls.Add(saveButton);
            footer.Controls.Add(cancelButton);
            CancelButton = cancelButton;
            var footerLine = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Border };

            // Content: page title, the "applies on restart" note, then the page itself.
            var content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(28, 18, 12, 0) };
            pageTitle.Dock = DockStyle.Top;
            pageTitle.Font = Theme.PageTitle;
            pageTitle.UseMnemonic = false;
            pageTitle.ForeColor = Theme.Text;
            pageTitle.AutoSize = false;
            pageTitle.Height = 40;
            banner.Dock = DockStyle.Top;
            banner.Height = 40;
            banner.FillColor = Theme.Tint(Theme.Warn);
            banner.Padding = new Padding(12, 0, 12, 0);
            banner.Controls.Add(new Label
            {
                Text = T("SettingsWindow.RestartBanner"),
                UseMnemonic = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Theme.Warn,
                AutoEllipsis = true
            });
            var bannerGap = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Theme.Background };
            banner.VisibleChanged += (_, _) => bannerGap.Visible = banner.Visible;
            pageHost.Dock = DockStyle.Fill;
            pageHost.BackColor = Theme.Background;
            foreach (var page in pages)
            {
                pageHost.Controls.Add(page);
            }
            content.Controls.Add(pageHost);
            content.Controls.Add(bannerGap);
            content.Controls.Add(banner);
            content.Controls.Add(pageTitle);

            Controls.Add(content);
            Controls.Add(sidebar);
            Controls.Add(footerLine);
            Controls.Add(footer);
        }

        private void ShowPage(SettingsPage page)
        {
            pageTitle.Text = page switch
            {
                SettingsPage.Mode => T("SettingsWindow.TitleMode"),
                SettingsPage.Connections => T("SettingsWindow.TitleConnections"),
                SettingsPage.Switching => T("SettingsWindow.TitleSwitching"),
                SettingsPage.Startup => T("SettingsWindow.TitleStartup"),
                SettingsPage.MiniStrip => T("SettingsWindow.TitleMini"),
                _ => T("SettingsWindow.TitleLog")
            };
            banner.Visible = monitoring && AppliesOnRestart.Contains(page);
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].Visible = i == (int)page;
            }
            pages[(int)page].AutoScrollPosition = Point.Empty;
        }

        // ---------------------------------------------------------------- Pages

        private void BuildPages()
        {
            // Mode & server
            var mode = NewPage();
            Heading(mode, T("Mode.Heading"), first: true);
            var choices = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.Background,
                Margin = new Padding(0, 0, 0, 4)
            };
            choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            choices.RowStyles.Add(new RowStyle(SizeType.Absolute, 92F));
            gameModeCard.Dock = DockStyle.Fill;
            gameModeCard.Margin = new Padding(0, 0, 6, 0);
            vpnModeCard.Dock = DockStyle.Fill;
            vpnModeCard.Margin = new Padding(6, 0, 0, 0);
            choices.Controls.Add(gameModeCard, 0, 0);
            choices.Controls.Add(vpnModeCard, 1, 0);
            mode.Controls.Add(choices);

            var serverHeading = Heading(mode, T("Mode.ServerHeading"));
            var serverCard = Card(mode);
            var serverRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, BackColor = Theme.Surface, Margin = new Padding(0) };
            serverRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            serverRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            serverTextBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            serverTextBox.Margin = new Padding(0, 2, 8, 2);
            presetsButton.Anchor = AnchorStyles.Left;
            presetsButton.Margin = new Padding(0);
            serverRow.Controls.Add(serverTextBox, 0, 0);
            serverRow.Controls.Add(presetsButton, 1, 0);
            serverCard.AddSetting(T("Mode.ServerTitle"), T("Mode.ServerDescription"), serverRow, stacked: true);
            serverSection = new Control[] { serverHeading, serverCard };

            var vpnHeading = Heading(mode, T("Mode.VpnHeading"));
            var vpnCard = Card(mode);
            testAddressTextBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            vpnCard.AddSetting(T("Mode.VpnAddressTitle"), T("Mode.VpnAddressDescription"), testAddressTextBox, stacked: true);
            vpnSection = new Control[] { vpnHeading, vpnCard };

            // Connections
            var connections = NewPage();
            Heading(connections, T("Connections.Heading"), first: true);
            var linksCard = Card(connections);
            linkEditor.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            linksCard.AddSetting(T("Connections.ListTitle"), T("Connections.ListDescription"), linkEditor, stacked: true);

            Heading(connections, T("Connections.TypesHeading"));
            var typesCard = Card(connections);
            foreach (var (category, label) in new[]
                     {
                         (AdapterCategory.VirtualMachine, T("Connections.TypeVirtualMachine")),
                         (AdapterCategory.Vpn, T("Connections.TypeVpn")),
                         (AdapterCategory.Bluetooth, T("Connections.TypeBluetooth")),
                         (AdapterCategory.WifiDirect, T("Connections.TypeWifiDirect")),
                         (AdapterCategory.Other, T("Connections.TypeOther"))
                     })
            {
                var toggle = new ToggleSwitch();
                toggle.CheckedChanged += (_, _) => { if (!loading) RefreshAdapters(); };
                var (title, _) = typesCard.AddSetting(label, null, toggle);
                adapterTypes.Add((category, label, toggle, title));
            }
            Note(connections, T("Connections.TypesNote"));

            // Switching
            var switching = NewPage();
            Heading(switching, T("Switching.WhenHeading"), first: true);
            var whenCard = Card(switching);
            thresholdRow = whenCard.AddSetting(T("Switching.ThresholdTitle"), "", thresholdNumeric);
            failuresRow = whenCard.AddSetting(T("Switching.FailuresTitle"), "", failuresNumeric);
            marginRow = whenCard.AddSetting(T("Switching.MarginTitle"), "", marginNumeric);

            var backHeading = Heading(switching, T("Switching.BackHeading"));
            var backCard = Card(switching);
            backCard.AddSetting(T("Switching.StableTitle"), T("Switching.StableDescription"), stableNumeric);
            backCard.AddSetting(T("Switching.ReturnMarginTitle"), T("Switching.ReturnMarginDescription"), returnMarginNumeric);
            switchBackSection = new Control[] { backHeading, backCard };

            Heading(switching, T("Switching.CheckHeading"));
            var checkCard = Card(switching);
            checkCard.AddSetting(T("Switching.IntervalTitle"), T("Switching.IntervalDescription"), intervalNumeric);
            checkCard.AddSetting(T("Switching.PingsTitle"), T("Switching.PingsDescription"), pingsNumeric);
            checkCard.AddSetting(T("Switching.MethodTitle"), T("Switching.MethodDescription"), methodCombo);
            checkCard.AddSetting(T("Switching.PortTitle"), T("Switching.PortDescription"), portNumeric);

            // Startup & games
            var startup = NewPage();
            Heading(startup, T("Startup.Heading"), first: true);
            var startCard = Card(startup);
            startCard.AddSetting(T("Startup.WithWindowsTitle"), T("Startup.WithWindowsDescription"), startupToggle);
            startCard.AddSetting(T("Startup.OpenTitle"), null, startupViewCombo);
            startCard.AddSetting(T("Startup.MonitorOnLaunchTitle"), null, monitorOnLaunchToggle);

            Heading(startup, T("Startup.GamesHeading"));
            var gamesCard = Card(startup);
            gamesCard.AddSetting(T("Startup.GamesToggleTitle"), T("Startup.GamesToggleDescription"), gamesToggle);
            var gamesPanel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, BackColor = Theme.Surface, Margin = new Padding(0) };
            gamesPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            gamesTextBox.Dock = DockStyle.Fill;
            gamesTextBox.Margin = new Padding(0, 0, 0, 6);
            addGameButton.Anchor = AnchorStyles.Left;
            addGameButton.Margin = new Padding(0);
            gamesPanel.Controls.Add(gamesTextBox, 0, 0);
            gamesPanel.Controls.Add(addGameButton, 0, 1);
            gamesCard.AddSetting(T("Startup.GamesListTitle"), T("Startup.GamesListDescription"), gamesPanel, stacked: true);

            // Mini strip & shortcuts
            var mini = NewPage();
            Heading(mini, T("MiniStrip.Heading"), first: true);
            var miniCard = Card(mini);
            miniCard.AddSetting(T("MiniStrip.OpacityTitle"), null, opacityNumeric);
            miniCard.AddSetting(T("MiniStrip.ShowAllTitle"), T("MiniStrip.ShowAllDescription"), showAllToggle);
            miniCard.AddSetting(T("MiniStrip.LockTitle"), null, lockToggle);
            miniCard.AddSetting(T("MiniStrip.ClickThroughTitle"), T("MiniStrip.ClickThroughDescription"), clickThroughToggle);

            Heading(mini, T("MiniStrip.KeysHeading"));
            var keysCard = Card(mini);
            keysCard.AddSetting(T("MiniStrip.KeysTitle"), T("MiniStrip.KeysDescription"), hotkeysToggle);
            foreach (var (keys, action) in new[]
                     {
                         ("Ctrl+Alt+M", T("MiniStrip.KeyMini")),
                         ("Ctrl+Alt+S", T("MiniStrip.KeyStartStop")),
                         ("Ctrl+Alt+N", T("MiniStrip.KeyNext")),
                         ("Ctrl+Alt+A", T("MiniStrip.KeyResume")),
                         ("Ctrl+Alt+T", T("MiniStrip.KeyClickThrough"))
                     })
            {
                keysCard.AddSetting(action, null, KeyChip(keys));
            }

            // Log
            var log = NewPage();
            Heading(log, T("LogPage.Heading"), first: true);
            var logCard = Card(log);
            logCard.AddSetting(T("LogPage.VerboseTitle"), T("LogPage.VerboseDescription"), verboseToggle);
            logCard.AddSetting(T("LogPage.FileTitle"), T("LogPage.FileDescription"), logFileToggle);
            var folderButton = new RoundButton { Text = T("LogPage.OpenFolder"), AutoSize = true };
            folderButton.Click += (_, _) => StatsForm.OpenLogFolder();
            logCard.AddSetting(T("LogPage.FilesTitle"), LogFile.Folder, folderButton);
        }

        private TableLayoutPanel NewPage()
        {
            var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Background, Visible = false, Padding = new Padding(0, 0, 16, 16) };
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = Theme.Background,
                Margin = new Padding(0)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            page.Controls.Add(body);
            Theme.UseDarkNative(page);
            pages.Add(page);
            return body;
        }

        private static Label Heading(TableLayoutPanel page, string text, bool first = false)
        {
            var label = new Label
            {
                Text = text,
                AutoSize = true,
                UseMnemonic = false,
                Font = Theme.Bold,
                ForeColor = Theme.Text,
                Margin = new Padding(2, first ? 4 : 18, 0, 8)
            };
            page.Controls.Add(label);
            return label;
        }

        private static CardTable Card(TableLayoutPanel page)
        {
            var card = new CardTable();
            page.Controls.Add(card);
            return card;
        }

        private static void Note(TableLayoutPanel page, string text) => page.Controls.Add(new Label
        {
            Text = text,
            AutoSize = true,
            Font = Theme.Small,
            ForeColor = Theme.Muted,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(2, 4, 0, 0)
        });

        private static Label KeyChip(string keys) => new()
        {
            Text = keys,
            AutoSize = true,
            Font = Theme.Log,
            ForeColor = Theme.Secondary,
            BackColor = Theme.Input,
            Padding = new Padding(6, 3, 6, 3)
        };

        private static NumericUpDown Numeric(int min, int max) => new() { Minimum = min, Maximum = max, Width = 90, TextAlign = HorizontalAlignment.Right };

        private static ComboBox Combo(params string[] items)
        {
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            combo.Items.AddRange(items);
            return combo;
        }

        // ---------------------------------------------------------------- Values

        private void ShowSettings(AppSettings s)
        {
            gameModeCard.Checked = !s.VpnMode;
            vpnModeCard.Checked = s.VpnMode;
            serverTextBox.Text = s.Server;
            testAddressTextBox.Text = s.TestAddress;

            var shown = s.ShownAdapterTypes();
            foreach (var (category, _, toggle, _) in adapterTypes)
            {
                toggle.Checked = shown.Contains(category);
            }
            RefreshAdapters();
            var links = s.RankedLinks();
            if (links.Length == 0)
            {
                links = DefaultLinks(AdapterCatalog.Load(shown).Choices);
            }
            linkEditor.SetLinks(links);

            thresholdNumeric.Value = Clamp(thresholdNumeric, s.Threshold);
            failuresNumeric.Value = Clamp(failuresNumeric, s.MaxFailures);
            marginNumeric.Value = Clamp(marginNumeric, s.SwitchMarginMs);
            stableNumeric.Value = Clamp(stableNumeric, s.StableChecks);
            returnMarginNumeric.Value = Clamp(returnMarginNumeric, s.ReturnMarginMs);
            intervalNumeric.Value = Math.Clamp((decimal)s.Interval, intervalNumeric.Minimum, intervalNumeric.Maximum);
            pingsNumeric.Value = Clamp(pingsNumeric, s.PingsPerCheck);
            methodCombo.SelectedIndex = s.ProbeMethod == ProbeMethod.Tcp ? 1 : 0;
            portNumeric.Value = Clamp(portNumeric, s.TcpPort);
            portNumeric.Enabled = s.ProbeMethod == ProbeMethod.Tcp;

            startupToggle.Checked = startupWasEnabled;
            startupViewCombo.SelectedIndex = (int)s.AutostartView;
            startupViewCombo.Enabled = startupWasEnabled;
            monitorOnLaunchToggle.Checked = s.StartMonitoringOnLaunch;
            gamesToggle.Checked = s.AutoMonitorGames;
            gamesTextBox.Text = string.Join(Environment.NewLine, s.GameProcesses);
            UpdateGameControls();

            opacityNumeric.Value = Clamp(opacityNumeric, s.MiniOpacity);
            showAllToggle.Checked = s.MiniShowAllLinks;
            lockToggle.Checked = s.MiniLocked;
            clickThroughToggle.Checked = s.MiniClickThrough;
            hotkeysToggle.Checked = s.HotkeysEnabled;
            verboseToggle.Checked = s.VerboseLog;
            logFileToggle.Checked = s.WriteLogFile;

            UpdateModeDependent();
        }

        // On first run: wired first, wireless as the backup.
        public static LinkSetting[] DefaultLinks(List<AdapterChoice> choices) => new[] { AdapterCategory.Ethernet, AdapterCategory.WiFi }
            .Select(category => choices.FirstOrDefault(c => c.Category == category))
            .OfType<AdapterChoice>()
            .Select(c => new LinkSetting(c.Name, null))
            .ToArray();

        private static decimal Clamp(NumericUpDown numeric, int value) => Math.Clamp(value, numeric.Minimum, numeric.Maximum);

        private HashSet<AdapterCategory> ShownTypes() =>
            adapterTypes.Where(t => t.Toggle.Checked).Select(t => t.Category).ToHashSet();

        private void RefreshAdapters()
        {
            try
            {
                var (choices, counts) = AdapterCatalog.Load(ShownTypes());
                linkEditor.SetChoices(choices);
                foreach (var (category, name, _, title) in adapterTypes)
                {
                    title.Text = T("Connections.TypeCount", ("type", name), ("count", counts.GetValueOrDefault(category)));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, T("Connections.ListFailed", ("error", ex.Message)), T("Dashboard.WindowTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // Some settings mean something different in VPN mode, and some only apply to one mode.
        private void UpdateModeDependent()
        {
            bool vpn = vpnModeCard.Checked;
            foreach (var control in serverSection)
            {
                control.Visible = !vpn;
            }
            foreach (var control in vpnSection)
            {
                control.Visible = vpn;
            }
            foreach (var control in switchBackSection)
            {
                control.Visible = !vpn;
            }

            SetRow(thresholdRow, T("Switching.ThresholdTitle"), T(vpn ? "Switching.ThresholdDescriptionVpn" : "Switching.ThresholdDescription"));
            SetRow(failuresRow, T(vpn ? "Switching.FailuresTitleVpn" : "Switching.FailuresTitle"),
                T(vpn ? "Switching.FailuresDescriptionVpn" : "Switching.FailuresDescription"));
            SetRow(marginRow, T("Switching.MarginTitle"), T(vpn ? "Switching.MarginDescriptionVpn" : "Switching.MarginDescription"));
        }

        private static void SetRow((Label Title, Label? Description) row, string title, string description)
        {
            row.Title.Text = title;
            if (row.Description != null)
            {
                row.Description.Text = description;
            }
        }

        private void UpdateGameControls()
        {
            gamesTextBox.Enabled = gamesToggle.Checked;
            addGameButton.Enabled = gamesToggle.Checked;
        }

        private void Accept(bool restart)
        {
            var games = gamesTextBox.Lines
                .Select(line => line.Trim())
                .Select(line => line.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? line[..^4] : line)
                .Where(line => line.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var shown = ShownTypes();

            Result = original with
            {
                VpnMode = vpnModeCard.Checked,
                Server = serverTextBox.Text.Trim(),
                TestAddress = testAddressTextBox.Text.Trim() is { Length: > 0 } address ? address : "1.1.1.1",
                ServerPresets = presets,
                Links = linkEditor.GetLinks().ToArray(),
                EthernetAdapter = null,
                WifiAdapter = null,
                WifiIsPrimary = false,
                ShowVirtualMachineAdapters = shown.Contains(AdapterCategory.VirtualMachine),
                ShowVpnAdapters = shown.Contains(AdapterCategory.Vpn),
                ShowBluetoothAdapters = shown.Contains(AdapterCategory.Bluetooth),
                ShowWifiDirectAdapters = shown.Contains(AdapterCategory.WifiDirect),
                ShowOtherAdapters = shown.Contains(AdapterCategory.Other),
                Threshold = (int)thresholdNumeric.Value,
                MaxFailures = (int)failuresNumeric.Value,
                SwitchMarginMs = (int)marginNumeric.Value,
                StableChecks = (int)stableNumeric.Value,
                ReturnMarginMs = (int)returnMarginNumeric.Value,
                Interval = (double)intervalNumeric.Value,
                PingsPerCheck = (int)pingsNumeric.Value,
                ProbeMethod = methodCombo.SelectedIndex == 1 ? ProbeMethod.Tcp : ProbeMethod.Icmp,
                TcpPort = (int)portNumeric.Value,
                AutostartView = (LaunchView)Math.Max(0, startupViewCombo.SelectedIndex),
                StartMonitoringOnLaunch = monitorOnLaunchToggle.Checked,
                AutoMonitorGames = gamesToggle.Checked,
                GameProcesses = games,
                MiniOpacity = (int)opacityNumeric.Value,
                MiniShowAllLinks = showAllToggle.Checked,
                MiniLocked = lockToggle.Checked,
                MiniClickThrough = clickThroughToggle.Checked,
                HotkeysEnabled = hotkeysToggle.Checked,
                VerboseLog = verboseToggle.Checked,
                WriteLogFile = logFileToggle.Checked
            };

            if (startupToggle.Checked != startupWasEnabled)
            {
                string? error = startupToggle.Checked ? Autostart.Enable() : Autostart.Disable();
                if (error != null)
                {
                    MessageBox.Show(this, T(startupToggle.Checked ? "Startup.EnableFailed" : "Startup.DisableFailed", ("error", error)),
                        T("Dashboard.WindowTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    nav.SelectedIndex = (int)SettingsPage.Startup;
                    return;
                }
            }
            RestartRequested = restart;
            DialogResult = DialogResult.OK;
            Close();
        }

        // ---------------------------------------------------------------- Menus

        private void ShowPresets()
        {
            ClearMenu(presetsMenu);
            var list = presets ?? AppSettings.DefaultPresets;
            string current = serverTextBox.Text.Trim();
            foreach (var preset in list)
            {
                presetsMenu.Items.Add(new ToolStripMenuItem(T("Presets.Item", ("name", preset.Name), ("address", preset.Address)), null, (_, _) => serverTextBox.Text = preset.Address)
                {
                    ForeColor = Theme.Text,
                    Font = preset.Address.Equals(current, StringComparison.OrdinalIgnoreCase) ? Theme.Bold : Theme.Body
                });
            }

            presetsMenu.Items.Add(new ToolStripSeparator());
            presetsMenu.Items.Add(new ToolStripMenuItem(T("Presets.Save"), null, (_, _) => AddPreset())
            {
                ForeColor = Theme.Text,
                Enabled = current.Length > 0
            });
            var removeItem = new ToolStripMenuItem(T("Presets.Remove")) { ForeColor = Theme.Text, Enabled = list.Length > 0 };
            foreach (var preset in list)
            {
                removeItem.DropDownItems.Add(new ToolStripMenuItem(preset.Name, null, (_, _) =>
                    presets = (presets ?? AppSettings.DefaultPresets).Where(p => p != preset).ToArray()) { ForeColor = Theme.Text });
            }
            Theme.StyleMenu(removeItem.DropDown);
            presetsMenu.Items.Add(removeItem);
            presetsMenu.Items.Add(new ToolStripMenuItem(T("Presets.RestoreDefaults"), null, (_, _) => presets = null)
            {
                ForeColor = Theme.Text,
                Enabled = presets != null
            });
            presetsMenu.Show(presetsButton, new Point(0, presetsButton.Height));
        }

        private void AddPreset()
        {
            string server = serverTextBox.Text.Trim();
            if (InputDialog.Ask(this, T("Presets.SaveTitle"), T("Presets.SavePrompt", ("server", server))) is { } name)
            {
                presets = (presets ?? AppSettings.DefaultPresets)
                    .Where(p => !p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    .Append(new ServerPreset(name, server))
                    .ToArray();
            }
        }

        // Lists programs that have a window open right now, so a game's process name doesn't
        // have to be looked up by hand.
        private void ShowRunningApps()
        {
            ClearMenu(runningAppsMenu);
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        if (process.MainWindowHandle != IntPtr.Zero && process.Id != Environment.ProcessId)
                        {
                            names.Add(process.ProcessName);
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        // Exited while the list was being read.
                    }
                }
            }
            foreach (var name in names)
            {
                runningAppsMenu.Items.Add(new ToolStripMenuItem(name, null, (_, _) =>
                {
                    var lines = gamesTextBox.Lines.Where(l => l.Trim().Length > 0).ToList();
                    if (!lines.Contains(name, StringComparer.OrdinalIgnoreCase))
                    {
                        lines.Add(name);
                        gamesTextBox.Lines = lines.ToArray();
                    }
                }) { ForeColor = Theme.Text });
            }
            if (names.Count == 0)
            {
                runningAppsMenu.Items.Add(new ToolStripMenuItem(T("Startup.NoRunningApps")) { Enabled = false });
            }
            runningAppsMenu.Show(addGameButton, new Point(0, addGameButton.Height));
        }

        private static void ClearMenu(ContextMenuStrip menu)
        {
            foreach (var old in menu.Items.Cast<ToolStripItem>().ToList())
            {
                old.Dispose();
            }
            menu.Items.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                presetsMenu.Dispose();
                runningAppsMenu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
