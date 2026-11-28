using System.Diagnostics;

namespace NetPulse
{
    // The less-used settings, out of the way of the main window: how checks test a link, the
    // log, starting with Windows, games, the mini strip and keyboard shortcuts. OK returns the
    // updated settings in Result; Start with Windows is applied straight away.
    internal sealed class OptionsForm : Form
    {
        private readonly AppSettings original;
        private readonly bool startupWasEnabled;

        private readonly NumericUpDown pingsNumeric = Numeric(1, 5);
        private readonly ComboBox methodCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly NumericUpDown portNumeric = Numeric(1, 65535);
        private readonly NumericUpDown stableNumeric = Numeric(1, 30);
        private readonly NumericUpDown returnMarginNumeric = Numeric(0, 500);
        private readonly CheckBox verboseCheck = Check("Log every check (otherwise: changes, plus a summary each minute)");
        private readonly CheckBox logFileCheck = Check("Also save the log to a file each day (kept for two weeks)");
        private readonly CheckBox startupCheck = Check("Start NetPulse when I sign in to Windows");
        private readonly ComboBox startupViewCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckBox monitorOnLaunchCheck = Check("Start monitoring as soon as NetPulse opens");
        private readonly CheckBox gamesCheck = Check("Monitor while one of these games is running (stops when it closes)");
        private readonly TextBox gamesTextBox = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 70 };
        private readonly Button addGameButton = new() { Text = "Add a running app ▾", AutoSize = true };
        private readonly NumericUpDown opacityNumeric = Numeric(20, 100);
        private readonly CheckBox showAllCheck = Check("Show every connection's ping, not just the active one");
        private readonly CheckBox lockCheck = Check("Lock its position");
        private readonly CheckBox clickThroughCheck = Check("Click-through: clicks go to the game underneath");
        private readonly CheckBox hotkeysCheck = Check("Enable keyboard shortcuts");
        private readonly ContextMenuStrip runningAppsMenu = new();

        public AppSettings Result { get; private set; }

        public OptionsForm(AppSettings settings, bool monitoring)
        {
            original = settings;
            Result = settings;
            startupWasEnabled = Autostart.IsEnabled();

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "NetPulse · Options";
            ClientSize = new Size(540, 640);
            MinimumSize = new Size(460, 400);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = Theme.Body;

            methodCombo.Items.AddRange(new object[] { "ICMP ping", "TCP connect" });
            startupViewCombo.Items.AddRange(new object[] { "the dashboard", "the tray only", "the mini strip" });

            var body = new TableLayoutPanel
            {
                ColumnCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Padding = new Padding(16, 8, 16, 8)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            Section(body, "Checks", monitoring ? "These apply the next time monitoring starts." : null);
            Row(body, "Pings per check", pingsNumeric, "Several pings per check use the median, so one stray spike or drop doesn't count.");
            Row(body, "Test with", methodCombo);
            Row(body, "TCP port", portNumeric, "TCP connect times a connection to this port; for servers that ignore pings.");
            Row(body, "Checks to switch back", stableNumeric, "Good checks in a row before a higher-ranked connection takes back over.");
            Row(body, "Switch-back margin (ms)", returnMarginNumeric, "How far under the threshold those checks must be, so a link hovering at the limit doesn't flip back and forth.");

            Section(body, "Log");
            Full(body, verboseCheck);
            var logFolderLink = new LinkLabel { Text = "Open the log folder", AutoSize = true, Margin = new Padding(20, 0, 0, 4) };
            logFolderLink.LinkClicked += (_, _) => StatsForm.OpenLogFolder();
            Full(body, logFileCheck);
            Full(body, logFolderLink);

            Section(body, "Startup");
            Full(body, startupCheck);
            Row(body, "When started with Windows, open", startupViewCombo);
            Full(body, monitorOnLaunchCheck);

            Section(body, "Games");
            Full(body, gamesCheck);
            var gamesHint = new Label
            {
                Text = "One program name per line, without .exe (for example FortniteClient-Win64-Shipping).",
                AutoSize = true,
                MaximumSize = new Size(480, 0),
                Margin = new Padding(0, 0, 0, 4)
            };
            Full(body, gamesHint);
            gamesTextBox.Dock = DockStyle.Fill;
            Full(body, gamesTextBox);
            addGameButton.Click += (_, _) => ShowRunningApps();
            addGameButton.Margin = new Padding(0, 4, 0, 4);
            Full(body, addGameButton);

            Section(body, "Mini strip");
            Row(body, "Opacity (%)", opacityNumeric);
            Full(body, showAllCheck);
            Full(body, lockCheck);
            Full(body, clickThroughCheck);
            Full(body, new Label
            {
                Text = "While click-through is on, turn it off from the tray menu or with Ctrl+Alt+T.",
                AutoSize = true,
                MaximumSize = new Size(480, 0),
                Margin = new Padding(20, 0, 0, 4)
            });

            Section(body, "Keyboard shortcuts");
            Full(body, hotkeysCheck);
            Full(body, new Label
            {
                Text = "Ctrl+Alt+M  mini strip / dashboard\nCtrl+Alt+S  start or stop monitoring\nCtrl+Alt+N  switch to the next connection\n" +
                       "Ctrl+Alt+A  resume automatic switching\nCtrl+Alt+T  mini strip click-through",
                AutoSize = true,
                Font = Theme.Log,
                Margin = new Padding(20, 2, 0, 8)
            });

            var scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            scroller.Controls.Add(body);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                Padding = new Padding(16, 8, 16, 12)
            };
            var cancelButton = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel, Margin = new Padding(8, 0, 0, 0) };
            var okButton = new Button { Text = "OK", AutoSize = true, Margin = new Padding(8, 0, 0, 0) };
            okButton.Click += (_, _) => Accept();
            buttons.Controls.Add(cancelButton);
            buttons.Controls.Add(okButton);
            AcceptButton = okButton;
            CancelButton = cancelButton;

            Controls.Add(scroller);
            Controls.Add(buttons);

            Theme.Apply(this);
            Theme.StyleAccentButton(okButton, Theme.Accent);
            foreach (var check in new[] { verboseCheck, logFileCheck, startupCheck, monitorOnLaunchCheck, gamesCheck, showAllCheck, lockCheck, clickThroughCheck, hotkeysCheck })
            {
                check.ForeColor = Theme.Text;
            }

            // Theme.Apply mutes every label; headings and notes get their colours back.
            foreach (Control control in body.Controls)
            {
                if (control is Label { Tag: "heading" })
                {
                    control.ForeColor = Theme.Text;
                }
                else if (control is Label { Tag: "note" })
                {
                    control.ForeColor = Theme.Warn;
                }
            }
            Theme.StyleMenu(runningAppsMenu);

            ShowSettings(settings);
            methodCombo.SelectedIndexChanged += (_, _) => portNumeric.Enabled = methodCombo.SelectedIndex == 1;
            gamesCheck.CheckedChanged += (_, _) => UpdateGameControls();
            startupCheck.CheckedChanged += (_, _) => startupViewCombo.Enabled = startupCheck.Checked;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseDarkTitleBar(Handle);
        }

        private void ShowSettings(AppSettings s)
        {
            pingsNumeric.Value = Math.Clamp(s.PingsPerCheck, (int)pingsNumeric.Minimum, (int)pingsNumeric.Maximum);
            methodCombo.SelectedIndex = s.ProbeMethod == ProbeMethod.Tcp ? 1 : 0;
            portNumeric.Value = Math.Clamp(s.TcpPort, 1, 65535);
            portNumeric.Enabled = s.ProbeMethod == ProbeMethod.Tcp;
            stableNumeric.Value = Math.Clamp(s.StableChecks, (int)stableNumeric.Minimum, (int)stableNumeric.Maximum);
            returnMarginNumeric.Value = Math.Clamp(s.ReturnMarginMs, 0, 500);
            verboseCheck.Checked = s.VerboseLog;
            logFileCheck.Checked = s.WriteLogFile;
            startupCheck.Checked = startupWasEnabled;
            startupViewCombo.SelectedIndex = (int)s.AutostartView;
            startupViewCombo.Enabled = startupWasEnabled;
            monitorOnLaunchCheck.Checked = s.StartMonitoringOnLaunch;
            gamesCheck.Checked = s.AutoMonitorGames;
            gamesTextBox.Text = string.Join(Environment.NewLine, s.GameProcesses);
            opacityNumeric.Value = Math.Clamp(s.MiniOpacity, 20, 100);
            showAllCheck.Checked = s.MiniShowAllLinks;
            lockCheck.Checked = s.MiniLocked;
            clickThroughCheck.Checked = s.MiniClickThrough;
            hotkeysCheck.Checked = s.HotkeysEnabled;
            UpdateGameControls();
        }

        private void UpdateGameControls()
        {
            gamesTextBox.Enabled = gamesCheck.Checked;
            addGameButton.Enabled = gamesCheck.Checked;
        }

        private void Accept()
        {
            var games = gamesTextBox.Lines
                .Select(line => line.Trim())
                .Select(line => line.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? line[..^4] : line)
                .Where(line => line.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            Result = original with
            {
                PingsPerCheck = (int)pingsNumeric.Value,
                ProbeMethod = methodCombo.SelectedIndex == 1 ? ProbeMethod.Tcp : ProbeMethod.Icmp,
                TcpPort = (int)portNumeric.Value,
                StableChecks = (int)stableNumeric.Value,
                ReturnMarginMs = (int)returnMarginNumeric.Value,
                VerboseLog = verboseCheck.Checked,
                WriteLogFile = logFileCheck.Checked,
                AutostartView = (LaunchView)Math.Max(0, startupViewCombo.SelectedIndex),
                StartMonitoringOnLaunch = monitorOnLaunchCheck.Checked,
                AutoMonitorGames = gamesCheck.Checked,
                GameProcesses = games,
                MiniOpacity = (int)opacityNumeric.Value,
                MiniShowAllLinks = showAllCheck.Checked,
                MiniLocked = lockCheck.Checked,
                MiniClickThrough = clickThroughCheck.Checked,
                HotkeysEnabled = hotkeysCheck.Checked
            };

            if (startupCheck.Checked != startupWasEnabled)
            {
                string? error = startupCheck.Checked ? Autostart.Enable() : Autostart.Disable();
                if (error != null)
                {
                    MessageBox.Show(this, $"Couldn't {(startupCheck.Checked ? "set up" : "remove")} starting with Windows: {error}",
                        "NetPulse", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        // Lists programs that have a window open right now, so a game's process name doesn't
        // have to be looked up by hand.
        private void ShowRunningApps()
        {
            foreach (var old in runningAppsMenu.Items.Cast<ToolStripItem>().ToList())
            {
                old.Dispose();
            }
            runningAppsMenu.Items.Clear();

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
                runningAppsMenu.Items.Add(name, null, (_, _) =>
                {
                    var lines = gamesTextBox.Lines.Where(l => l.Trim().Length > 0).ToList();
                    if (!lines.Contains(name, StringComparer.OrdinalIgnoreCase))
                    {
                        lines.Add(name);
                        gamesTextBox.Lines = lines.ToArray();
                    }
                });
            }
            if (names.Count == 0)
            {
                runningAppsMenu.Items.Add("(no apps with a window found)").Enabled = false;
            }
            runningAppsMenu.Show(addGameButton, new Point(0, addGameButton.Height));
        }

        private static NumericUpDown Numeric(int min, int max) => new() { Minimum = min, Maximum = max, Width = 90 };

        private static CheckBox Check(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(0, 3, 0, 3) };

        private static void Section(TableLayoutPanel body, string title, string? note = null)
        {
            var heading = new Label { Text = title, Tag = "heading", AutoSize = true, Font = Theme.Bold, Margin = new Padding(0, 14, 0, note == null ? 6 : 0) };
            body.Controls.Add(heading);
            body.SetColumnSpan(heading, 2);
            if (note != null)
            {
                var noteLabel = new Label { Text = note, Tag = "note", AutoSize = true, Margin = new Padding(0, 2, 0, 6) };
                body.Controls.Add(noteLabel);
                body.SetColumnSpan(noteLabel, 2);
            }
        }

        private static void Row(TableLayoutPanel body, string label, Control input, string? hint = null)
        {
            var caption = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 12, 4) };
            input.Anchor = AnchorStyles.Left;
            input.Margin = new Padding(0, 3, 0, 3);
            body.Controls.Add(caption);
            body.Controls.Add(input);
            if (hint != null)
            {
                var hintLabel = new Label { Text = hint, AutoSize = true, Font = Theme.Small, MaximumSize = new Size(480, 0), Margin = new Padding(0, 0, 0, 6) };
                body.Controls.Add(hintLabel);
                body.SetColumnSpan(hintLabel, 2);
            }
        }

        private static void Full(TableLayoutPanel body, Control control)
        {
            body.Controls.Add(control);
            body.SetColumnSpan(control, 2);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                runningAppsMenu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
