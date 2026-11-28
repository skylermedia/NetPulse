using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // The palette and fonts, taken from the NetPulse logo (deep purple background, a vivid violet
    // and lavender highlights), plus helpers that style standard WinForms controls to match.
    internal static class Theme
    {
        public static readonly Color Background = ColorTranslator.FromHtml("#150A28");
        public static readonly Color Surface = ColorTranslator.FromHtml("#20123A");
        public static readonly Color Input = ColorTranslator.FromHtml("#2B1A4A");
        public static readonly Color Border = ColorTranslator.FromHtml("#3D2A62");
        public static readonly Color Text = ColorTranslator.FromHtml("#F4ECFF");
        public static readonly Color Muted = ColorTranslator.FromHtml("#A898C6");
        public static readonly Color Accent = ColorTranslator.FromHtml("#9027E2");
        public static readonly Color AccentHover = ColorTranslator.FromHtml("#A548F0");
        public static readonly Color AccentPressed = ColorTranslator.FromHtml("#7A1BC4");
        public static readonly Color Secondary = ColorTranslator.FromHtml("#C788F1");
        public static readonly Color Highlight = ColorTranslator.FromHtml("#EFDDFB");
        public static readonly Color Good = ColorTranslator.FromHtml("#3DD68C");
        public static readonly Color Warn = ColorTranslator.FromHtml("#F2B33D");
        public static readonly Color Bad = ColorTranslator.FromHtml("#FF5D73");

        // One colour per connection, in rank order, used by the graph, the cards and the legend.
        public static readonly Color[] LinkColors =
        {
            ColorTranslator.FromHtml("#B57CF5"), ColorTranslator.FromHtml("#4FD1E8"),
            ColorTranslator.FromHtml("#F28BC8"), ColorTranslator.FromHtml("#FFB38A")
        };

        public static Color LinkColor(int rank) => LinkColors[Math.Clamp(rank, 0, LinkColors.Length - 1)];

        // A 20% tint of a colour over the window background, for pills and badges.
        public static Color Tint(Color color, Color? over = null)
        {
            var b = over ?? Background;
            return Color.FromArgb(
                (color.R * 51 + b.R * 204) / 255,
                (color.G * 51 + b.G * 204) / 255,
                (color.B * 51 + b.B * 204) / 255);
        }

        // Readable text on a filled colour: dark on light fills, white on dark ones.
        public static Color TextOn(Color fill) =>
            fill.R * 0.299 + fill.G * 0.587 + fill.B * 0.114 > 160 ? Background : Color.White;

        private const string FontName = "Segoe UI";
        public static readonly Font Body = new(FontName, 9.5f);
        public static readonly Font Small = new(FontName, 8.5f);
        public static readonly Font SmallBold = new(FontName, 7.5f, FontStyle.Bold);
        public static readonly Font Bold = new(FontName, 10f, FontStyle.Bold);
        public static readonly Font Heading = new(FontName, 14f, FontStyle.Bold);
        public static readonly Font PageTitle = new(FontName, 16f, FontStyle.Bold);
        public static readonly Font CardValue = new(FontName, 18f, FontStyle.Bold);
        public static readonly Font Hero = new(FontName, 34f, FontStyle.Bold);
        public static readonly Font Log = new("Consolas", 9f);
        // The wordmark: the heaviest Segoe weight, like the logo's lettering.
        public static readonly Font Wordmark = FontFamily.Families.Any(f => f.Name == "Segoe UI Black")
            ? new Font("Segoe UI Black", 12f)
            : new Font(FontName, 12f, FontStyle.Bold);

        // Colour for a ping value: green within the threshold, amber over it or when the test
        // was blocked on this PC, red for no reply.
        public static Color ForPing(PingResult ping, int threshold) =>
            ping.Blocked ? Warn : !ping.Success ? Bad : ping.RoundtripTime > threshold ? Warn : Good;

        // Styles a control and everything in it. Controls inside a RoundedPanel get that panel's
        // fill as their background, so they sit on the card rather than on the window.
        public static void Apply(Control root) => Apply(root, SurfaceBehind(root));

        private static void Apply(Control control, Color surface)
        {
            if (control is ICard card)
            {
                surface = card.FillColor;
            }
            Style(control, surface);
            foreach (Control child in control.Controls)
            {
                Apply(child, surface);
            }
        }

        private static Color SurfaceBehind(Control control)
        {
            for (var parent = control.Parent; parent != null; parent = parent.Parent)
            {
                if (parent is ICard card)
                {
                    return card.FillColor;
                }
            }
            return Background;
        }

        private static void Style(Control control, Color surface)
        {
            if (control is ScrollableControl { AutoScroll: true } or RichTextBox or ListView or TextBox { Multiline: true })
            {
                UseDarkNative(control);
            }
            switch (control)
            {
                case RoundButton or ToggleSwitch or ChoiceCard or NavList or PillLabel or LogoTitle:
                    // Paint themselves.
                    break;
                case ICard card:
                    control.BackColor = card.FillColor;
                    control.ForeColor = Text;
                    break;
                case Button button:
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderColor = Border;
                    button.FlatAppearance.MouseOverBackColor = Input;
                    button.FlatAppearance.MouseDownBackColor = Border;
                    button.BackColor = surface;
                    button.ForeColor = Text;
                    button.Cursor = Cursors.Hand;
                    button.UseVisualStyleBackColor = false;
                    break;
                case CheckBox checkBox:
                    checkBox.FlatStyle = FlatStyle.Flat;
                    checkBox.FlatAppearance.BorderColor = Border;
                    checkBox.FlatAppearance.CheckedBackColor = Accent;
                    checkBox.FlatAppearance.MouseOverBackColor = Input;
                    checkBox.BackColor = surface;
                    checkBox.ForeColor = Text;
                    checkBox.Cursor = Cursors.Hand;
                    break;
                case ComboBox comboBox:
                    // The system's dark combo box (as in Explorer) draws the arrow dark too.
                    comboBox.FlatStyle = FlatStyle.Standard;
                    comboBox.BackColor = Input;
                    comboBox.ForeColor = Text;
                    UseDarkNative(comboBox, "DarkMode_CFD");
                    break;
                case NumericUpDown numeric:
                    numeric.BackColor = Input;
                    numeric.ForeColor = Text;
                    numeric.BorderStyle = BorderStyle.FixedSingle;
                    UseDarkNative(numeric);
                    break;
                case RichTextBox richTextBox:
                    richTextBox.BackColor = surface;
                    richTextBox.ForeColor = Text;
                    richTextBox.BorderStyle = BorderStyle.None;
                    break;
                case TextBox textBox:
                    textBox.BackColor = Input;
                    textBox.ForeColor = Text;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case LinkLabel linkLabel:
                    linkLabel.LinkColor = Secondary;
                    linkLabel.ActiveLinkColor = Highlight;
                    linkLabel.LinkBehavior = LinkBehavior.HoverUnderline;
                    break;
                case Label label:
                    label.ForeColor = Muted;
                    label.UseMnemonic = false;
                    break;
                case Form:
                    control.BackColor = Background;
                    control.ForeColor = Text;
                    break;
                case Panel:
                    control.BackColor = surface;
                    control.ForeColor = Text;
                    break;
            }
        }

        public static void StyleMenu(ToolStrip menu)
        {
            menu.Renderer = new ToolStripProfessionalRenderer(new MenuColors());
            menu.BackColor = Surface;
            menu.ForeColor = Text;
            menu.Font = Body;
        }

        private sealed class MenuColors : ProfessionalColorTable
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
            public override Color CheckBackground => Accent;
            public override Color CheckSelectedBackground => AccentHover;
            public override Color CheckPressedBackground => AccentPressed;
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
            UseDarkNative(list);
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
                TextRenderer.DrawText(e.Graphics, e.Header?.Text?.ToUpperInvariant(), SmallBold, textBounds, Muted,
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

        // Dark title bar on Windows 10 20H1+ / 11, and on Windows 11 a title bar in the window's
        // own background colour so it blends in. Older builds use attribute 19; failures are harmless.
        public static void UseDarkTitleBar(IntPtr hwnd)
        {
            int enabled = 1;
            if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeLegacy, ref enabled, sizeof(int));
            }
            int caption = ColorTranslator.ToWin32(Background);
            int text = ColorTranslator.ToWin32(Text);
            int border = ColorTranslator.ToWin32(Border);
            DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref caption, sizeof(int));
            DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref text, sizeof(int));
            DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref border, sizeof(int));
        }

        // Dark scrollbars, drop-downs and spin buttons for the standard Windows controls
        // (Windows 10 1809 and later). Child windows, like a NumericUpDown's buttons, get it too.
        public static void UseDarkNative(Control control, string theme = "DarkMode_Explorer")
        {
            void Set(Control target)
            {
                if (target.IsHandleCreated)
                {
                    SetWindowTheme(target.Handle, theme, null);
                }
            }
            control.HandleCreated += (_, _) => Set(control);
            Set(control);
            if (control is NumericUpDown)
            {
                foreach (Control child in control.Controls)
                {
                    child.HandleCreated += (_, _) => Set(child);
                    Set(child);
                }
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

        // Rounded window corners on Windows 11; ignored elsewhere.
        public static void UseRoundedCorners(IntPtr hwnd)
        {
            int preference = DwmwcpRound;
            DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref preference, sizeof(int));
        }

        private const int DwmwaUseImmersiveDarkModeLegacy = 19;
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwaBorderColor = 34;
        private const int DwmwaCaptionColor = 35;
        private const int DwmwaTextColor = 36;
        private const int DwmwcpRound = 2;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
