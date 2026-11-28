using System.Diagnostics;

namespace NetPulse
{
    // Session stats: per connection the average, best, worst and 95th-percentile ping, jitter,
    // packet loss and how long it carried the traffic; then every switch with its reason. Updates
    // every second while open, and can export the raw checks or the switches as CSV.
    internal sealed class StatsForm : Form
    {
        private readonly SessionStats stats;
        private readonly Label headerLabel = new();
        private readonly ComboBox windowCombo = new();
        private readonly ListView linksList = new();
        private readonly ListView switchesList = new();
        private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 1000 };
        private int shownSwitches = -1;
        private DateTime? shownStart;

        private static readonly (string Label, TimeSpan? Window)[] Windows =
        {
            (T("Stats.WholeSession"), null),
            (T("Stats.Last15"), TimeSpan.FromMinutes(15)),
            (T("Stats.Last5"), TimeSpan.FromMinutes(5)),
            (T("Stats.Last1"), TimeSpan.FromMinutes(1))
        };

        public StatsForm(SessionStats stats)
        {
            this.stats = stats;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = T("Stats.WindowTitle");
            Brand.ApplyTo(this);
            ClientSize = new Size(720, 500);
            MinimumSize = new Size(520, 360);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = Theme.Body;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(16, 14, 16, 14)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var header = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 8) };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            headerLabel.AutoSize = true;
            headerLabel.Anchor = AnchorStyles.Left;
            windowCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            windowCombo.Width = 150;
            windowCombo.Anchor = AnchorStyles.Right;
            foreach (var (label, _) in Windows)
            {
                windowCombo.Items.Add(label);
            }
            windowCombo.SelectedIndex = 0;
            windowCombo.SelectedIndexChanged += (_, _) => RefreshStats();
            header.Controls.Add(headerLabel, 0, 0);
            header.Controls.Add(windowCombo, 1, 0);

            Theme.StyleListView(linksList);
            linksList.Dock = DockStyle.Fill;
            linksList.Margin = new Padding(0, 0, 0, 10);
            foreach (var (name, width) in new[]
                     {
                         (T("Stats.ColumnConnection"), 120), (T("Stats.ColumnAverage"), 70), (T("Stats.ColumnBest"), 55),
                         (T("Stats.ColumnWorst"), 60), (T("Stats.Column95"), 55), (T("Stats.ColumnJitter"), 60),
                         (T("Stats.ColumnLoss"), 55), (T("Stats.ColumnActive"), 90), (T("Stats.ColumnChecks"), 60)
                     })
            {
                linksList.Columns.Add(name, width);
            }

            var switchesLabel = new Label { Text = T("Stats.Switches"), AutoSize = true, Font = Theme.Bold, Margin = new Padding(0, 0, 0, 4) };

            Theme.StyleListView(switchesList);
            switchesList.Dock = DockStyle.Fill;
            switchesList.Margin = new Padding(0, 0, 0, 10);
            foreach (var (name, width) in new[] { (T("Stats.ColumnTime"), 75), (T("Stats.ColumnFrom"), 100), (T("Stats.ColumnTo"), 100), (T("Stats.ColumnReason"), 400) })
            {
                switchesList.Columns.Add(name, width);
            }

            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0), WrapContents = true };
            buttons.Controls.Add(MakeButton(T("Stats.ExportChecks"), (_, _) => Export("checks", stats.ExportChecks)));
            buttons.Controls.Add(MakeButton(T("Stats.ExportSwitches"), (_, _) => Export("switches", stats.ExportSwitches)));
            buttons.Controls.Add(MakeButton(T("Stats.OpenLogFolder"), (_, _) => OpenLogFolder()));
            var closeButton = MakeButton(T("Stats.Close"), (_, _) => Close());
            buttons.Controls.Add(closeButton);
            CancelButton = closeButton;

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(linksList, 0, 1);
            root.Controls.Add(switchesLabel, 0, 2);
            root.Controls.Add(switchesList, 0, 3);
            root.Controls.Add(buttons, 0, 4);
            Controls.Add(root);

            Theme.Apply(this);
            headerLabel.ForeColor = Theme.Text;
            headerLabel.Font = Theme.Bold;
            switchesLabel.ForeColor = Theme.Text;

            ActiveControl = linksList;
            refreshTimer.Tick += (_, _) => RefreshStats();
            RefreshStats();
        }

        private static RoundButton MakeButton(string text, EventHandler onClick)
        {
            var button = new RoundButton { Text = text, AutoSize = true, Margin = new Padding(0, 0, 8, 0) };
            button.Click += onClick;
            return button;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseDarkTitleBar(Handle);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            refreshTimer.Enabled = Visible;
            if (Visible)
            {
                RefreshStats();
            }
        }

        private void RefreshStats()
        {
            if (stats.IsEmpty)
            {
                headerLabel.Text = T("Stats.Empty");
                linksList.Items.Clear();
                switchesList.Items.Clear();
                return;
            }

            var started = stats.Started!.Value;
            var duration = (stats.Stopped ?? DateTime.Now) - started;
            headerLabel.Text = stats.Stopped is { } stopped
                ? T("Stats.HeaderStopped", ("start", started.ToString("HH:mm")), ("end", stopped.ToString("HH:mm")),
                    ("duration", FormatSpan(duration)), ("switches", stats.Switches.Count(s => s.From != null)))
                : T("Stats.HeaderRunning", ("start", started.ToString("HH:mm")),
                    ("duration", FormatSpan(duration)), ("switches", stats.Switches.Count(s => s.From != null)));

            var window = Windows[Math.Max(0, windowCombo.SelectedIndex)].Window;
            linksList.BeginUpdate();
            try
            {
                linksList.Items.Clear();
                foreach (var history in stats.Links)
                {
                    var s = stats.Summarize(history, window);
                    var item = new ListViewItem(s.Link.Label) { ForeColor = Theme.LinkColor(s.Link.Rank) };
                    string none = T("Stats.None");
                    string Ms(object value) => T("Stats.Ms", ("value", value));
                    item.SubItems.Add(s.Average is { } avg ? Ms(avg.ToString("0")) : none);
                    item.SubItems.Add(s.Min is { } min ? Ms(min) : none);
                    item.SubItems.Add(s.Max is { } max ? Ms(max) : none);
                    item.SubItems.Add(s.P95 is { } p95 ? Ms(p95) : none);
                    item.SubItems.Add(s.Jitter is { } jitter ? Ms(jitter.ToString("0.#")) : none);
                    item.SubItems.Add(T("Stats.Percent", ("value", s.LossPercent.ToString("0.#"))));
                    item.SubItems.Add(FormatSpan(s.ActiveTime));
                    item.SubItems.Add(s.Checks.ToString());
                    linksList.Items.Add(item);
                }
            }
            finally
            {
                linksList.EndUpdate();
            }

            // The switch list only grows during a session, so it's only rebuilt when it changed.
            if (stats.Switches.Count != shownSwitches || stats.Started != shownStart)
            {
                shownSwitches = stats.Switches.Count;
                shownStart = stats.Started;
                switchesList.BeginUpdate();
                try
                {
                    switchesList.Items.Clear();
                    foreach (var change in stats.Switches.Reverse())
                    {
                        var item = new ListViewItem(change.Time.ToString("HH:mm:ss"));
                        item.SubItems.Add(change.From?.Label ?? T("Stats.None"));
                        item.SubItems.Add(change.To.Label);
                        item.SubItems.Add(change.Manual ? T("Reasons.ManualPrefix", ("reason", change.Reason)) : change.Reason);
                        switchesList.Items.Add(item);
                    }
                }
                finally
                {
                    switchesList.EndUpdate();
                }
                Theme.FillLastColumn(switchesList);
            }
        }

        private static string FormatSpan(TimeSpan span) =>
            span.TotalHours >= 1 ? T("Stats.Hours", ("hours", (int)span.TotalHours), ("minutes", span.Minutes))
            : span.TotalMinutes >= 1 ? T("Stats.Minutes", ("minutes", span.Minutes), ("seconds", span.Seconds))
            : T("Stats.Seconds", ("seconds", span.Seconds));

        private void Export(string what, Action<string> write)
        {
            if (stats.IsEmpty)
            {
                return;
            }
            using var dialog = new SaveFileDialog
            {
                Filter = T("Stats.CsvFilter") + "|*.csv",
                FileName = $"NetPulse-{what}-{stats.Started:yyyy-MM-dd-HHmm}.csv"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            try
            {
                write(dialog.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, T("Stats.SaveFailed", ("error", ex.Message)), T("Dashboard.WindowTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static void OpenLogFolder()
        {
            try
            {
                Directory.CreateDirectory(LogFile.Folder);
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{LogFile.Folder}\"") { UseShellExecute = true });
            }
            catch
            {
                // Nothing useful to do if Explorer can't open.
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                refreshTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
