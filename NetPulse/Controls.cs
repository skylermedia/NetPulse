using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace NetPulse
{
    // The custom-drawn building blocks of the NetPulse look: rounded cards, pill buttons, toggle
    // switches, the status pill, the logo title, the settings sidebar and the mode choice cards.
    // Each paints itself in the Theme colours, so Theme.Apply leaves them alone.

    // A container drawn as a card; Theme.Apply gives controls inside it the card's fill.
    internal interface ICard
    {
        Color FillColor { get; }
    }

    // A table layout drawn as a rounded card, sized to fit what's in it.
    internal class CardLayout : TableLayoutPanel, ICard
    {
        public CardLayout()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = FillColor;
            ForeColor = Theme.Text;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Dock = DockStyle.Fill;
            Padding = new Padding(16, 12, 16, 12);
        }

        public Color FillColor => Theme.Surface;

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? Theme.Background);
            float scale = DeviceDpi / 96f;
            var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = Theme.RoundedRect(bounds, 10 * scale);
            using var fill = new SolidBrush(FillColor);
            g.FillPath(fill, path);
        }
    }

    // A rounded card that lays out settings: each setting is a title and an optional line of
    // explanation on the left with its control on the right (or underneath, for wide controls),
    // separated from the next by a thin divider.
    internal sealed class CardTable : CardLayout
    {
        private readonly List<int> settingStarts = new();

        public CardTable()
        {
            Padding = new Padding(16, 4, 16, 4);
            Margin = new Padding(0, 0, 0, 4);
            ColumnCount = 2;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        }

        // Adds one setting. The returned labels let the caller change their text later.
        public (Label Title, Label? Description) AddSetting(string title, string? description, Control? control, bool stacked = false)
        {
            int first = Controls.Count == 0 ? 0 : RowCount;
            settingStarts.Add(first);

            var titleLabel = new Label
            {
                Text = title,
                AutoSize = true,
                UseMnemonic = false,
                ForeColor = Theme.Text,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 12, 12, description == null && !stacked ? 12 : 2)
            };
            Label? descriptionLabel = description == null ? null : new Label
            {
                Text = description,
                AutoSize = true,
                UseMnemonic = false,
                Font = Theme.Small,
                ForeColor = Theme.Muted,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 0, 12, stacked ? 6 : 12)
            };

            int row = first;
            AddRowStyle(row);
            Controls.Add(titleLabel, 0, row);
            if (stacked)
            {
                SetColumnSpan(titleLabel, 2);
            }
            if (descriptionLabel != null)
            {
                row++;
                AddRowStyle(row);
                Controls.Add(descriptionLabel, 0, row);
                if (stacked)
                {
                    SetColumnSpan(descriptionLabel, 2);
                }
            }
            if (control != null)
            {
                if (stacked)
                {
                    row++;
                    AddRowStyle(row);
                    control.Margin = new Padding(0, 2, 0, 12);
                    Controls.Add(control, 0, row);
                    SetColumnSpan(control, 2);
                }
                else
                {
                    control.Anchor = AnchorStyles.Right;
                    control.Margin = new Padding(0, 8, 0, 8);
                    Controls.Add(control, 1, first);
                    SetRowSpan(control, row - first + 1);
                }
                if (control is ToggleSwitch toggle)
                {
                    titleLabel.Cursor = Cursors.Hand;
                    titleLabel.Click += (_, _) => { if (toggle.Enabled) toggle.Checked = !toggle.Checked; };
                }
            }
            RowCount = row + 1;
            return (titleLabel, descriptionLabel);
        }

        // Adds a control across the full width of the card, with no title.
        public void AddControl(Control control)
        {
            int row = Controls.Count == 0 ? 0 : RowCount;
            settingStarts.Add(row);
            AddRowStyle(row);
            control.Margin = new Padding(0, 12, 0, 12);
            Controls.Add(control, 0, row);
            SetColumnSpan(control, 2);
            RowCount = row + 1;
        }

        private void AddRowStyle(int row)
        {
            while (RowStyles.Count <= row)
            {
                RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;

            // A divider above every setting but the first, skipping hidden rows.
            int[] heights = GetRowHeights();
            using var pen = new Pen(Theme.Border, 1f);
            int y = Padding.Top;
            for (int row = 0; row < heights.Length; row++)
            {
                if (row > 0 && settingStarts.Contains(row) && heights[row] > 0)
                {
                    g.DrawLine(pen, Padding.Left, y, Width - Padding.Right, y);
                }
                y += heights[row];
            }
        }
    }

    // A rounded card. Controls placed in it get its fill as their background (see Theme.Apply).
    internal class RoundedPanel : Panel, ICard
    {
        private Color fillColor = Theme.Surface;
        private Color borderColor = Color.Empty;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = fillColor;
            Padding = new Padding(14, 12, 14, 12);
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color FillColor
        {
            get => fillColor;
            set { fillColor = value; BackColor = value; Invalidate(); }
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor
        {
            get => borderColor;
            set { borderColor = value; Invalidate(); }
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Radius { get; set; } = 10;

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? Theme.Background);
            float scale = DeviceDpi / 96f;
            var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = Theme.RoundedRect(bounds, Radius * scale);
            using (var fill = new SolidBrush(fillColor))
            {
                g.FillPath(fill, path);
            }
            if (!borderColor.IsEmpty)
            {
                using var pen = new Pen(borderColor, Math.Max(1f, scale));
                g.DrawPath(pen, path);
            }
        }
    }

    internal enum ButtonKind { Secondary, Primary, Danger, Ghost }

    // A rounded, flat button. Primary is the filled violet call to action; Secondary a quiet fill;
    // Ghost has no fill until hovered.
    internal sealed class RoundButton : Button
    {
        private ButtonKind kind;
        private bool hover;
        private bool pressed;

        public RoundButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            Font = Theme.Body;
            ForeColor = Theme.Text;
            Padding = new Padding(10, 3, 10, 3);
            MinimumSize = new Size(0, 32);
            // An "&" in the text (from AppText.txt) is shown as is, not as a keyboard accelerator.
            UseMnemonic = false;
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ButtonKind Kind
        {
            get => kind;
            set { kind = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color back = Parent?.BackColor ?? Theme.Background;
            g.Clear(back);

            Color fill;
            Color text = Theme.Text;
            switch (kind)
            {
                case ButtonKind.Primary:
                    fill = !Enabled ? Theme.Input : pressed ? Theme.AccentPressed : hover ? Theme.AccentHover : Theme.Accent;
                    text = Enabled ? Color.White : Theme.Muted;
                    break;
                case ButtonKind.Danger:
                    fill = !Enabled ? Theme.Input : pressed ? ControlPaint.Dark(Theme.Bad, 0.1f) : hover ? ControlPaint.Light(Theme.Bad, 0.2f) : Theme.Bad;
                    text = Enabled ? Color.White : Theme.Muted;
                    break;
                case ButtonKind.Ghost:
                    fill = pressed ? Theme.Border : hover ? Theme.Input : back;
                    break;
                default:
                    fill = pressed ? Theme.Border : hover ? Lighten(Theme.Input, 0.08f) : Theme.Input;
                    break;
            }
            if (!Enabled && kind is ButtonKind.Secondary or ButtonKind.Ghost)
            {
                text = Theme.Muted;
            }

            float scale = DeviceDpi / 96f;
            var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.RoundedRect(bounds, 8 * scale))
            {
                using (var brush = new SolidBrush(fill))
                {
                    g.FillPath(brush, path);
                }
                if (Focused && ShowFocusCues)
                {
                    using var ring = new Pen(Theme.Secondary, Math.Max(1f, scale));
                    g.DrawPath(ring, path);
                }
            }
            var textBounds = Rectangle.Inflate(ClientRectangle, -(int)(4 * scale), 0);
            TextRenderer.DrawText(g, Text, Font, textBounds, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static Color Lighten(Color color, float amount) => Color.FromArgb(
            (int)(color.R + (255 - color.R) * amount), (int)(color.G + (255 - color.G) * amount), (int)(color.B + (255 - color.B) * amount));
    }

    // An on/off switch with optional text to its right.
    internal sealed class ToggleSwitch : CheckBox
    {
        private const int TrackWidth = 38;
        private const int TrackHeight = 20;
        private const int TextGap = 10;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            AutoSize = true;
            Cursor = Cursors.Hand;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Margin = new Padding(0, 4, 0, 4);
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            float scale = DeviceDpi / 96f;
            int width = (int)(TrackWidth * scale) + 2;
            int height = (int)(TrackHeight * scale) + 4;
            if (!string.IsNullOrEmpty(Text))
            {
                var text = TextRenderer.MeasureText(Text, Font);
                width += (int)(TextGap * scale) + text.Width;
                height = Math.Max(height, text.Height + 2);
            }
            return new Size(width, height);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (AutoSize)
            {
                Size = GetPreferredSize(Size.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? Theme.Background);

            float scale = DeviceDpi / 96f;
            float w = TrackWidth * scale, h = TrackHeight * scale;
            var track = new RectangleF(1, (Height - h) / 2f, w, h);
            Color fill = Checked ? (Enabled ? Theme.Accent : Theme.Border) : Theme.Input;
            using (var path = Theme.RoundedRect(track, h / 2))
            {
                using (var brush = new SolidBrush(fill))
                {
                    g.FillPath(brush, path);
                }
                if (!Checked)
                {
                    using var pen = new Pen(Theme.Border, Math.Max(1f, scale));
                    g.DrawPath(pen, path);
                }
                if (Focused && ShowFocusCues)
                {
                    using var ring = new Pen(Theme.Secondary, Math.Max(1f, scale));
                    g.DrawPath(ring, path);
                }
            }
            float knob = h - 6 * scale;
            float knobX = Checked ? track.Right - knob - 3 * scale : track.Left + 3 * scale;
            using (var brush = new SolidBrush(Checked ? Color.White : Enabled ? Theme.Muted : Theme.Border))
            {
                g.FillEllipse(brush, knobX, track.Top + 3 * scale, knob, knob);
            }

            if (!string.IsNullOrEmpty(Text))
            {
                int x = (int)(track.Right + TextGap * scale);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, Width - x, Height), Enabled ? ForeColor : Theme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }

    // The rounded status pill in the header: a dot and a word in the state's colour.
    internal sealed class PillLabel : Control
    {
        private Color pillColor = Theme.Muted;

        public PillLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            Font = Theme.SmallBold;
            AutoSize = true;
        }

        public void SetPill(string text, Color color)
        {
            pillColor = color;
            Text = text;
            Size = GetPreferredSize(Size.Empty);
            Invalidate();
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            float scale = DeviceDpi / 96f;
            var text = TextRenderer.MeasureText(Text, Font);
            return new Size(text.Width + (int)(30 * scale), Math.Max(text.Height, 0) + (int)(10 * scale));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color back = Parent?.BackColor ?? Theme.Background;
            g.Clear(back);
            float scale = DeviceDpi / 96f;
            var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.RoundedRect(bounds, bounds.Height / 2))
            using (var fill = new SolidBrush(Theme.Tint(pillColor, back)))
            {
                g.FillPath(fill, path);
            }
            float dot = 7 * scale;
            using (var brush = new SolidBrush(pillColor))
            {
                g.FillEllipse(brush, 10 * scale, (Height - dot) / 2f, dot, dot);
            }
            int x = (int)(21 * scale);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, Width - x, Height), pillColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    // The logo mark followed by the letter-spaced NETPULSE wordmark, as in the logo.
    internal sealed class LogoTitle : Control
    {
        private const int MarkSize = 30;
        private const float LetterSpacing = 2.5f;
        private Bitmap? markImage;
        private int markImageSize;

        public LogoTitle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            Font = Theme.Wordmark;
            Text = T("Dashboard.Wordmark");
            AutoSize = true;
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Mark { get; set; } = MarkSize;

        public override Size GetPreferredSize(Size proposedSize)
        {
            float scale = DeviceDpi / 96f;
            int mark = (int)(Mark * scale);
            return new Size(mark + (int)(10 * scale) + WordmarkWidth(scale), mark + 2);
        }

        private int WordmarkWidth(float scale)
        {
            int width = 0;
            foreach (char c in Text)
            {
                width += TextRenderer.MeasureText(c.ToString(), Font, Size.Empty, TextFormatFlags.NoPadding).Width;
            }
            return width + (int)(LetterSpacing * scale * Math.Max(0, Text.Length - 1));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Theme.Background);
            float scale = DeviceDpi / 96f;
            int mark = (int)(Mark * scale);
            if (markImage == null || markImageSize != mark)
            {
                markImage?.Dispose();
                markImage = Brand.MarkAt(mark);
                markImageSize = mark;
            }
            if (markImage != null)
            {
                g.DrawImage(markImage, 0, (Height - mark) / 2, mark, mark);
            }

            float x = mark + 10 * scale;
            var height = TextRenderer.MeasureText("N", Font, Size.Empty, TextFormatFlags.NoPadding).Height;
            int y = (Height - height) / 2;
            foreach (char c in Text)
            {
                string s = c.ToString();
                TextRenderer.DrawText(g, s, Font, new Point((int)x, y), Theme.Text, TextFormatFlags.NoPadding);
                x += TextRenderer.MeasureText(s, Font, Size.Empty, TextFormatFlags.NoPadding).Width + LetterSpacing * scale;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                markImage?.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // The settings window's sidebar: a vertical list of pages, each with an icon.
    internal sealed class NavList : Control
    {
        private const int ItemHeight = 40;
        private readonly List<(string Text, string Icon)> items = new();
        private readonly Font iconFont = new("Segoe MDL2 Assets", 11f);
        private int selected;
        private int hover = -1;

        public event EventHandler? SelectedIndexChanged;

        public NavList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Font = Theme.Body;
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public void Add(string text, string icon)
        {
            items.Add((text, icon));
            Invalidate();
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SelectedIndex
        {
            get => selected;
            set
            {
                value = Math.Clamp(value, 0, Math.Max(0, items.Count - 1));
                if (value != selected)
                {
                    selected = value;
                    Invalidate();
                    SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        private int Row(int y) => y / (int)(ItemHeight * DeviceDpi / 96f);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int row = Row(e.Y);
            int newHover = row < items.Count ? row : -1;
            if (newHover != hover)
            {
                hover = newHover;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int row = Row(e.Y);
            if (row < items.Count)
            {
                SelectedIndex = row;
            }
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) SelectedIndex--;
            if (e.KeyCode == Keys.Down) SelectedIndex++;
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float scale = DeviceDpi / 96f;
            int height = (int)(ItemHeight * scale);
            for (int i = 0; i < items.Count; i++)
            {
                var row = new RectangleF(0, i * height + 2 * scale, Width - 1, height - 4 * scale);
                bool isSelected = i == selected;
                if (isSelected || i == hover)
                {
                    using var path = Theme.RoundedRect(row, 8 * scale);
                    using var fill = new SolidBrush(isSelected ? Theme.Input : Theme.Tint(Theme.Input, BackColor));
                    g.FillPath(fill, path);
                }
                if (isSelected)
                {
                    using var bar = new SolidBrush(Theme.Accent);
                    float barHeight = row.Height * 0.5f;
                    using var barPath = Theme.RoundedRect(new RectangleF(row.Left, row.Top + (row.Height - barHeight) / 2, 3 * scale, barHeight), 1.5f * scale);
                    g.FillPath(bar, barPath);
                    if (Focused && ShowFocusCues)
                    {
                        using var ring = new Pen(Theme.Border, Math.Max(1f, scale));
                        using var ringPath = Theme.RoundedRect(row, 8 * scale);
                        g.DrawPath(ring, ringPath);
                    }
                }
                var color = isSelected ? Theme.Text : Theme.Muted;
                var iconBounds = new Rectangle((int)(12 * scale), (int)row.Top, (int)(24 * scale), (int)row.Height);
                TextRenderer.DrawText(g, items[i].Icon, iconFont, iconBounds, isSelected ? Theme.Secondary : Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                var textBounds = new Rectangle((int)(44 * scale), (int)row.Top, Width - (int)(48 * scale), (int)row.Height);
                TextRenderer.DrawText(g, items[i].Text, isSelected ? Theme.Bold : Font, textBounds, color,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                iconFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // A large radio option: a rounded card with a title and a line of explanation. Cards that
    // share a parent act as one group.
    internal sealed class ChoiceCard : Control
    {
        private bool isChecked;
        private bool hover;

        public event EventHandler? CheckedChanged;

        public ChoiceCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Font = Theme.Body;
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Title { get; set; } = "";

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Description { get; set; } = "";

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => isChecked;
            set
            {
                if (value == isChecked)
                {
                    return;
                }
                isChecked = value;
                if (value && Parent != null)
                {
                    foreach (var other in Parent.Controls.OfType<ChoiceCard>().Where(c => c != this))
                    {
                        other.Checked = false;
                    }
                }
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled && e.Button == MouseButtons.Left)
            {
                Focus();
                Checked = true;
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Space or Keys.Enter)
            {
                Checked = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? Theme.Background);
            float scale = DeviceDpi / 96f;

            var bounds = new RectangleF(1, 1, Width - 2.5f, Height - 2.5f);
            using (var path = Theme.RoundedRect(bounds, 10 * scale))
            {
                using (var fill = new SolidBrush(isChecked ? Theme.Tint(Theme.Accent, Theme.Surface) : hover && Enabled ? Theme.Input : Theme.Surface))
                {
                    g.FillPath(fill, path);
                }
                using var border = new Pen(isChecked ? Theme.Accent : Focused && ShowFocusCues ? Theme.Secondary : Theme.Border,
                    (isChecked ? 2f : 1f) * scale);
                g.DrawPath(border, path);
            }

            // Radio circle.
            float r = 9 * scale;
            float cx = 18 * scale, cy = 20 * scale;
            using (var ring = new Pen(isChecked ? Theme.Accent : Theme.Muted, 1.5f * scale))
            {
                g.DrawEllipse(ring, cx - r, cy - r, r * 2, r * 2);
            }
            if (isChecked)
            {
                using var dot = new SolidBrush(Theme.Accent);
                float d = r * 0.55f;
                g.FillEllipse(dot, cx - d, cy - d, d * 2, d * 2);
            }

            int x = (int)(36 * scale);
            Color titleColor = Enabled ? Theme.Text : Theme.Muted;
            TextRenderer.DrawText(g, Title, Theme.Bold, new Rectangle(x, (int)(9 * scale), Width - x - (int)(10 * scale), (int)(22 * scale)),
                titleColor, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, Description, Theme.Small,
                new Rectangle(x, (int)(32 * scale), Width - x - (int)(12 * scale), Height - (int)(36 * scale)),
                Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }
    }
}
