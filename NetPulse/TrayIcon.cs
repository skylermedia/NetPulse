using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // System tray icon: a coloured status dot (drawn at runtime, so no .ico asset is needed),
    // a right-click menu, and balloon notifications for connection switches.
    internal sealed class TrayIcon : IDisposable
    {
        private readonly NotifyIcon notifyIcon;
        private readonly ContextMenuStrip menu;
        private readonly ToolStripMenuItem toggleItem;
        private Icon? currentIcon;
        private IntPtr currentIconHandle;
        private Color currentColor = Color.Empty;

        public event EventHandler? ShowRequested;
        public event EventHandler? MiniRequested;
        public event EventHandler? ToggleRequested;
        public event EventHandler? ExitRequested;

        public TrayIcon()
        {
            menu = new ContextMenuStrip
            {
                Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()),
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                ShowImageMargin = false
            };
            var showItem = new ToolStripMenuItem("Show NetPulse", null, (_, _) => ShowRequested?.Invoke(this, EventArgs.Empty));
            var miniItem = new ToolStripMenuItem("Mini mode", null, (_, _) => MiniRequested?.Invoke(this, EventArgs.Empty));
            toggleItem = new ToolStripMenuItem("Start monitoring", null, (_, _) => ToggleRequested?.Invoke(this, EventArgs.Empty));
            var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));
            foreach (var item in new[] { showItem, miniItem, toggleItem, exitItem })
            {
                item.ForeColor = Theme.Text;
            }
            menu.Items.AddRange(new ToolStripItem[] { showItem, miniItem, toggleItem, new ToolStripSeparator(), exitItem });

            notifyIcon = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Text = "NetPulse",
                Visible = true
            };
            notifyIcon.MouseDoubleClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ShowRequested?.Invoke(this, EventArgs.Empty);
                }
            };

            SetStatus(Theme.Muted, "NetPulse: Idle");
        }

        public void SetStatus(Color color, string tooltip)
        {
            // NotifyIcon tooltips are limited in length; keep well inside the limit.
            notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
            if (color == currentColor)
            {
                return;
            }
            currentColor = color;

            var size = SystemInformation.SmallIconSize;
            using var bitmap = new Bitmap(size.Width, size.Height);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float inset = size.Width * 0.12f;
                var circle = new RectangleF(inset, inset, size.Width - inset * 2, size.Height - inset * 2);
                using var fill = new SolidBrush(color);
                using var outline = new Pen(ControlPaint.Dark(color, 0.3f), Math.Max(1f, size.Width / 16f));
                g.FillEllipse(fill, circle);
                g.DrawEllipse(outline, circle);
            }

            IntPtr handle = bitmap.GetHicon();
            var icon = Icon.FromHandle(handle);
            notifyIcon.Icon = icon;
            ReleaseIcon();
            currentIcon = icon;
            currentIconHandle = handle;
        }

        public void SetMonitoring(bool monitoring) =>
            toggleItem.Text = monitoring ? "Stop monitoring" : "Start monitoring";

        public void Notify(string title, string text, ToolTipIcon icon = ToolTipIcon.Info) =>
            notifyIcon.ShowBalloonTip(4000, title, text, icon);

        private void ReleaseIcon()
        {
            // Icon.FromHandle doesn't own the handle, so it has to be destroyed explicitly.
            currentIcon?.Dispose();
            if (currentIconHandle != IntPtr.Zero)
            {
                DestroyIcon(currentIconHandle);
            }
            currentIcon = null;
            currentIconHandle = IntPtr.Zero;
        }

        public void Dispose()
        {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            menu.Dispose();
            ReleaseIcon();
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr handle);

        private sealed class DarkMenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Theme.Surface;
            public override Color MenuBorder => Theme.Border;
            public override Color MenuItemBorder => Theme.Input;
            public override Color MenuItemSelected => Theme.Input;
            public override Color SeparatorDark => Theme.Border;
            public override Color SeparatorLight => Theme.Border;
            public override Color ImageMarginGradientBegin => Theme.Surface;
            public override Color ImageMarginGradientMiddle => Theme.Surface;
            public override Color ImageMarginGradientEnd => Theme.Surface;
        }
    }
}
