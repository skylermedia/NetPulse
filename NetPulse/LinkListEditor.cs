using System.Net.NetworkInformation;

namespace NetPulse
{
    // An adapter that can be picked for a connection.
    internal sealed record AdapterChoice(string Name, string Display, AdapterCategory? Category)
    {
        public override string ToString() => Display;
    }

    internal static class AdapterCatalog
    {
        // The adapters to offer: real Ethernet / Wi-Fi hardware (see AdapterFilter), then each
        // extra type in `shownTypes`; connected ones first, then alphabetical. Also returns how many
        // adapters there are of each type, so the "show" options can say which ones matter here.
        public static (List<AdapterChoice> Choices, Dictionary<AdapterCategory, int> Counts) Load(IReadOnlySet<AdapterCategory> shownTypes)
        {
            // Loopback can never reach a server.
            var adapters = NetworkInterface.GetAllNetworkInterfaces()
                .Where(ni => ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .OrderByDescending(ni => ni.OperationalStatus == OperationalStatus.Up)
                .ThenBy(ni => ni.Name, StringComparer.OrdinalIgnoreCase)
                .Select(ni => (Adapter: ni, Category: AdapterFilter.Classify(ni)))
                .ToList();

            static bool IsHardware(AdapterCategory category) => category is AdapterCategory.Ethernet or AdapterCategory.WiFi;

            var choices = new List<AdapterChoice>();
            foreach (var (ni, category) in adapters.Where(a => IsHardware(a.Category)).Concat(adapters.Where(a => shownTypes.Contains(a.Category))))
            {
                // Extra adapters get their driver description, which is what tells similar names apart.
                string display = IsHardware(category)
                    ? T("Connections.AdapterChoice", ("name", ni.Name), ("status", StatusText(ni.OperationalStatus)))
                    : T("Connections.AdapterChoiceDetail", ("name", ni.Name), ("status", StatusText(ni.OperationalStatus)), ("description", ni.Description));
                choices.Add(new AdapterChoice(ni.Name, display, category));
            }
            var counts = adapters.GroupBy(a => a.Category).ToDictionary(g => g.Key, g => g.Count());
            return (choices, counts);
        }

        private static string StatusText(OperationalStatus status) => status switch
        {
            OperationalStatus.Up => T("Connections.StatusUp"),
            OperationalStatus.Down => T("Connections.StatusDown"),
            _ => status.ToString()
        };
    }

    // The ranked list of connections: one row each with its rank, adapter, an optional name of
    // your own, and buttons to move it up or down or remove it. The first row is the primary.
    internal sealed class LinkListEditor : TableLayoutPanel
    {
        public const int MinLinks = 2;
        public const int MaxLinks = 4;

        private sealed class Row
        {
            public required Label Rank { get; init; }
            public required ComboBox Adapter { get; init; }
            public required TextBox Name { get; init; }
            public required Button Up { get; init; }
            public required Button Down { get; init; }
            public required Button Remove { get; init; }
        }

        private readonly List<Row> rows = new();
        private readonly RoundButton addButton;
        private readonly ToolTip toolTip = new();
        private List<AdapterChoice> choices = new();
        private bool editable = true;
        private bool updating;

        public event EventHandler? LinksChanged;

        public LinkListEditor()
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            ColumnCount = 6;
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Margin = new Padding(0, 2, 0, 4);

            addButton = new RoundButton
            {
                Text = T("Connections.Add"),
                AutoSize = true,
                Margin = new Padding(0, 6, 0, 0)
            };
            addButton.Click += (_, _) =>
            {
                AddRow(NextUnusedAdapter(), null);
                Rebuild();
                OnLinksChanged();
            };
        }

        // The adapters on offer. Rows keep their selection; an adapter that has gone (unplugged,
        // or filtered out) stays selected and is marked as missing, so nothing changes by surprise.
        public void SetChoices(List<AdapterChoice> newChoices)
        {
            choices = newChoices;
            updating = true;
            try
            {
                foreach (var row in rows)
                {
                    FillCombo(row.Adapter, SelectedAdapter(row));
                }
            }
            finally
            {
                updating = false;
            }
        }

        public void SetLinks(IEnumerable<LinkSetting> links)
        {
            updating = true;
            try
            {
                foreach (var row in rows)
                {
                    DisposeRow(row);
                }
                rows.Clear();
                foreach (var link in links.Take(MaxLinks))
                {
                    AddRow(link.Adapter, link.Name);
                }
                while (rows.Count < MinLinks)
                {
                    AddRow(NextUnusedAdapter(), null);
                }
            }
            finally
            {
                updating = false;
            }
            Rebuild();
        }

        public List<LinkSetting> GetLinks() => rows
            .Select(row => SelectedAdapter(row) is { } adapter
                ? new LinkSetting(adapter, string.IsNullOrWhiteSpace(row.Name.Text) ? null : row.Name.Text.Trim())
                : null)
            .OfType<LinkSetting>()
            .ToList();

        public void SetEditable(bool value)
        {
            editable = value;
            UpdateButtons();
        }

        private void AddRow(string? adapter, string? name)
        {
            var row = new Row
            {
                Rank = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 10, 4) },
                Adapter = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Anchor = AnchorStyles.Left | AnchorStyles.Right,
                    DropDownWidth = 340,
                    Margin = new Padding(0, 3, 6, 3)
                },
                Name = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 3, 4, 3) },
                Up = GlyphButton("▲", T("Connections.MoveUp")),
                Down = GlyphButton("▼", T("Connections.MoveDown")),
                Remove = GlyphButton("✕", T("Connections.Remove"))
            };
            foreach (Control control in new Control[] { row.Rank, row.Adapter, row.Name })
            {
                Theme.Apply(control);
            }
            toolTip.SetToolTip(row.Name, T("Connections.NameTip"));

            FillCombo(row.Adapter, adapter);
            row.Name.Text = name ?? "";
            UpdatePlaceholder(row);

            row.Adapter.SelectedIndexChanged += (_, _) =>
            {
                UpdatePlaceholder(row);
                if (!updating)
                {
                    OnLinksChanged();
                }
            };
            row.Name.TextChanged += (_, _) =>
            {
                if (!updating)
                {
                    OnLinksChanged();
                }
            };
            row.Up.Click += (_, _) => MoveRow(row, -1);
            row.Down.Click += (_, _) => MoveRow(row, +1);
            row.Remove.Click += (_, _) =>
            {
                if (rows.Count > MinLinks)
                {
                    rows.Remove(row);
                    DisposeRow(row);
                    Rebuild();
                    OnLinksChanged();
                }
            };
            rows.Add(row);
        }

        private Button GlyphButton(string glyph, string tip)
        {
            var button = new Button
            {
                Text = glyph,
                Font = new Font("Segoe UI Symbol", 8f),
                Size = new Size(26, 24),
                Margin = new Padding(2, 3, 0, 3),
                Anchor = AnchorStyles.Left,
                TabStop = false
            };
            Theme.Apply(button);
            button.FlatAppearance.BorderSize = 0;
            // Takes on whatever it sits on (the settings card), like the other controls in the row.
            button.BackColor = Color.Transparent;
            toolTip.SetToolTip(button, tip);
            return button;
        }

        private void MoveRow(Row row, int offset)
        {
            int index = rows.IndexOf(row);
            int target = index + offset;
            if (index < 0 || target < 0 || target >= rows.Count)
            {
                return;
            }
            (rows[index], rows[target]) = (rows[target], rows[index]);
            Rebuild();
            OnLinksChanged();
        }

        // Lays the rows out again in their current order.
        private void Rebuild()
        {
            SuspendLayout();
            Controls.Clear();
            RowStyles.Clear();
            RowCount = rows.Count + 1;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                RowStyles.Add(new RowStyle(SizeType.AutoSize));
                row.Rank.Text = i == 0 ? T("Connections.Primary") : rows.Count > 2 ? T("Connections.BackupN", ("number", i)) : T("Connections.Backup");
                row.Rank.ForeColor = Theme.LinkColor(i);
                row.Rank.Font = Theme.Bold;
                Controls.Add(row.Rank, 0, i);
                Controls.Add(row.Adapter, 1, i);
                Controls.Add(row.Name, 2, i);
                Controls.Add(row.Up, 3, i);
                Controls.Add(row.Down, 4, i);
                Controls.Add(row.Remove, 5, i);
            }
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(addButton, 1, rows.Count);
            UpdateButtons();
            ResumeLayout(true);
        }

        private void UpdateButtons()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.Adapter.Enabled = editable;
                row.Name.Enabled = editable;
                row.Up.Enabled = editable && i > 0;
                row.Down.Enabled = editable && i < rows.Count - 1;
                row.Remove.Enabled = editable && rows.Count > MinLinks;
            }
            addButton.Enabled = editable && rows.Count < MaxLinks;
            addButton.Visible = rows.Count < MaxLinks;
        }

        private void FillCombo(ComboBox combo, string? selected)
        {
            combo.BeginUpdate();
            try
            {
                combo.Items.Clear();
                foreach (var choice in choices)
                {
                    combo.Items.Add(choice);
                }
                if (selected != null && !choices.Any(c => c.Name.Equals(selected, StringComparison.OrdinalIgnoreCase)))
                {
                    combo.Items.Add(new AdapterChoice(selected, T("Connections.NotFound", ("name", selected)), null));
                }
            }
            finally
            {
                combo.EndUpdate();
            }

            int index = -1;
            for (int i = 0; i < combo.Items.Count; i++)
            {
                if (combo.Items[i] is AdapterChoice choice && choice.Name.Equals(selected, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
            combo.SelectedIndex = index >= 0 ? index : (combo.Items.Count > 0 ? 0 : -1);
        }

        private static string? SelectedAdapter(Row row) => (row.Adapter.SelectedItem as AdapterChoice)?.Name;

        private static void UpdatePlaceholder(Row row) => row.Name.PlaceholderText = SelectedAdapter(row) ?? T("Connections.NamePlaceholder");

        // The first adapter no row uses yet, preferring the kinds a new row most likely wants.
        private string? NextUnusedAdapter()
        {
            var used = rows.Select(SelectedAdapter).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
            return choices.FirstOrDefault(c => !used.Contains(c.Name))?.Name ?? choices.FirstOrDefault()?.Name;
        }

        private void OnLinksChanged() => LinksChanged?.Invoke(this, EventArgs.Empty);

        private static void DisposeRow(Row row)
        {
            row.Rank.Dispose();
            row.Adapter.Dispose();
            row.Name.Dispose();
            row.Up.Font.Dispose();
            row.Up.Dispose();
            row.Down.Font.Dispose();
            row.Down.Dispose();
            row.Remove.Font.Dispose();
            row.Remove.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
