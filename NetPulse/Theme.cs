using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // The always-dark palette and fonts, plus helpers that style standard WinForms controls to match.
    internal static class Theme
    {
        public static readonly Color Background = ColorTranslator.FromHtml("#14161A");
        public static readonly Color Surface = ColorTranslator.FromHtml("#1E2127");
        public static readonly Color Input = ColorTranslator.FromHtml("#262A31");
        public static readonly Color Border = ColorTranslator.FromHtml("#2C313A");
        public static readonly Color Text = ColorTranslator.FromHtml("#E6E8EB");
        public static readonly Color Muted = ColorTranslator.FromHtml("#8B929C");
        public static readonly Color Accent = ColorTranslator.FromHtml("#4C8DFF");
        public static readonly Color AccentHover = ColorTranslator.FromHtml("#6A9FFF");
        public static readonly Color Secondary = ColorTranslator.FromHtml("#A371F7");
        public static readonly Color Good = ColorTranslator.FromHtml("#3FB950");
        public static readonly Color Warn = ColorTranslator.FromHtml("#D29922");
        public static readonly Color Bad = ColorTranslator.FromHtml("#F85149");

        // One colour per connection, in rank order, used by the graph, the cards and the legend.
        public static readonly Color[] LinkColors =
        {
            Accent, Secondary, ColorTranslator.FromHtml("#39C5CF"), ColorTranslator.FromHtml("#F778BA")
        };

        public static Color LinkColor(int rank) => LinkColors[Math.Clamp(rank, 0, LinkColors.Length - 1)];

        // A 20% tint of a colour over the window background, for pills and badges.
        public static Color Tint(Color color) => Color.FromArgb(
            (color.R * 51 + Background.R * 204) / 255,
            (color.G * 51 + Background.G * 204) / 255,
            (color.B * 51 + Background.B * 204) / 255);

        private const string FontName = "Segoe UI";
        public static readonly Font Body = new(FontName,9.5f);
        public static readonly Font Small = new(FontName,8.5f);
        public static readonly Font SmallBold = new(FontName,7.5f, FontStyle.Bold);
        public static readonly Font Bold = new(FontName,10f, FontStyle.Bold);
        public static readonly Font Heading = new(FontName,14f, FontStyle.Bold);
        public static readonly Font CardValue = new(FontName,18f, FontStyle.Bold);
        public static readonly Font Hero = new(FontName,32f, FontStyle.Bold);
        public static readonly Font Log = new("Consolas", 9f);

        // Colour for a ping value: green within the threshold, amber over it or when the test
        // was blocked on this PC, red for no reply.
        public static Color ForPing(PingResult ping, int threshold) =>
            ping.Blocked ? Warn : !ping.Success ? Bad : ping.RoundtripTime > threshold ? Warn : Good;

        public static void Apply(Control root)
        {
            Style(root);
            foreach (Control child in root.Controls)
            {
                Apply(child);
            }
        }

        private static void Style(Control control)
        {
            switch (control)
            {
                case Button button:
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderColor = Border;
                    button.FlatAppearance.MouseOverBackColor = Input;
                    button.FlatAppearance.MouseDownBackColor = Border;
                    button.BackColor = Surface;
                    button.ForeColor = Text;
                    button.Cursor = Cursors.Hand;
                    button.UseVisualStyleBackColor = false;
                    break;
                case CheckBox checkBox:
                    checkBox.FlatStyle = FlatStyle.Flat;
                    checkBox.FlatAppearance.BorderColor = Border;
                    checkBox.FlatAppearance.CheckedBackColor = Accent;
                    checkBox.FlatAppearance.MouseOverBackColor = Input;
                    checkBox.BackColor = Background;
                    checkBox.ForeColor = Muted;
                    checkBox.Cursor = Cursors.Hand;
                    break;
                case ComboBox comboBox:
                    comboBox.FlatStyle = FlatStyle.Flat;
                    comboBox.BackColor = Input;
                    comboBox.ForeColor = Text;
                    break;
                case NumericUpDown numeric:
                    numeric.BackColor = Input;
                    numeric.ForeColor = Text;
                    numeric.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case RichTextBox richTextBox:
                    richTextBox.BackColor = Surface;
                    richTextBox.ForeColor = Text;
                    richTextBox.BorderStyle = BorderStyle.None;
                    break;
                case TextBox textBox:
                    textBox.BackColor = Input;
                    textBox.ForeColor = Text;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case LinkLabel linkLabel:
                    linkLabel.LinkColor = Accent;
                    linkLabel.ActiveLinkColor = AccentHover;
                    linkLabel.LinkBehavior = LinkBehavior.HoverUnderline;
                    break;
                case Label label:
                    label.ForeColor = Muted;
                    break;
                case Form or Panel:
                    control.BackColor = Background;
                    control.ForeColor = Text;
                    break;
            }
        }

        public static void StyleMenu(ToolStrip menu)
        {
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors());
            menu.BackColor = Surface;
            menu.ForeColor = Text;
            menu.Font = Body;
        }

        private sealed class DarkMenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Surface;
            public override Color MenuBorder => Border;
            public override Color MenuItemBorder => Input;
            public override Color MenuItemSelected => Input;
            public override Color SeparatorDark => Border;
            public override Color SeparatorLight => Border;
            public override Color ImageMarginGradientBegin => Surface;
            public override Color ImageMarginGradientMiddle => Surface;
            public override Color ImageMarginGradientEnd => Surface;
            public override Color CheckBackground => Input;
            public override Color CheckSelectedBackground => Border;
            public override Color CheckPressedBackground => Border;
        }

        // Details-view list with a dark header (the standard header can't be recoloured).
        public static void StyleListView(ListView list)
        {
            list.View = View.Details;
            list.FullRowSelect = true;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Surface;
            list.ForeColor = Text;
            list.Font = Body;
            list.OwnerDraw = true;
            list.DrawItem += (_, e) => e.DrawDefault = true;
            list.DrawSubItem += (_, e) => e.DrawDefault = true;
            list.Resize += (_, _) => FillLastColumn(list);
            list.HandleCreated += (_, _) => FillLastColumn(list);
            list.DrawColumnHeader += (_, e) =>
            {
                using (var fill = new SolidBrush(Input))
                {
                    e.Graphics.FillRectangle(fill, e.Bounds);
                }
                var textBounds = Rectangle.Inflate(e.Bounds, -6, 0);
                TextRenderer.DrawText(e.Graphics, e.Header?.Text, SmallBold, textBounds, Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
        }

        // Stretches the last column to the list's width, so the light header background never shows
        // past the columns and there's no sideways scrolling. Call again after adding rows, since
        // a vertical scrollbar appearing narrows the list.
        public static void FillLastColumn(ListView list)
        {
            if (list.Columns.Count == 0 || !list.IsHandleCreated)
            {
                return;
            }
            int others = list.Columns.Cast<ColumnHeader>().Take(list.Columns.Count - 1).Sum(c => c.Width);
            int width = Math.Max(60, list.ClientSize.Width - others);
            if (list.Columns[^1].Width != width)
            {
                list.Columns[^1].Width = width;
            }
        }

        // Marks a button as the main call to action (filled accent colour).
        public static void StyleAccentButton(Button button, Color fill)
        {
            button.BackColor = fill;
            button.ForeColor = Color.White;
            button.FlatAppearance.BorderColor = fill;
            button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(fill, 0.25f);
            button.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(fill, 0.1f);
        }

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // Dark title bar on Windows 10 20H1+ / 11. Older builds use attribute 19; failures are harmless.
        public static void UseDarkTitleBar(IntPtr hwnd)
        {
            int enabled = 1;
            if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeLegacy, ref enabled, sizeof(int));
            }
        }

        // Rounded window corners on Windows 11; ignored elsewhere.
        public static void UseRoundedCorners(IntPtr hwnd)
        {
            int preference = DwmwcpRound;
            DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref preference, sizeof(int));
        }

        private const int DwmwaUseImmersiveDarkModeLegacy = 19;
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwcpRound = 2;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
