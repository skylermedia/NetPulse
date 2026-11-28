namespace NetPulse
{
    // An adapter that can be picked for a connection.
    internal sealed record AdapterChoice(string Name, string Display, AdapterCategory? Category)
    {
        public override string ToString() => Display;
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
        private readonly Button addButton;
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

            addButton = new Button
            {
                Text = "+  Add connection",
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 0),
                Padding = new Padding(6, 0, 6, 0)
            };
            addButton.Click += (_, _) =>
            {
                AddRow(NextUnusedAdapter(), null);
                Rebuild();
                OnLinksChanged();
            };
            Theme.Apply(addButton);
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
                Up = GlyphButton("▲", "Move up (higher priority)"),
                Down = GlyphButton("▼", "Move down (lower priority)"),
                Remove = GlyphButton("✕", "Remove this connection")
            };
            foreach (Control control in new Control[] { row.Rank, row.Adapter, row.Name })
            {
                Theme.Apply(control);
            }
            toolTip.SetToolTip(row.Name, "Your own name for this connection (optional)");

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
                row.Rank.Text = i == 0 ? "Primary" : rows.Count > 2 ? $"Backup {i}" : "Backup";
                row.Rank.ForeColor = Theme.LinkColor(i);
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
                    combo.Items.Add(new AdapterChoice(selected, $"{selected} (not found)", null));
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

        private static void UpdatePlaceholder(Row row) => row.Name.PlaceholderText = SelectedAdapter(row) ?? "Name";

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
