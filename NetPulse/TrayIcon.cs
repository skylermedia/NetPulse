using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // System tray icon: the NetPulse mark with a coloured status dot, a right-click menu, and
    // balloon notifications for connection switches.
    internal sealed class TrayIcon : IDisposable
    {
        private readonly NotifyIcon notifyIcon;
        private readonly ContextMenuStrip menu;
        private readonly ToolStripMenuItem toggleItem;
        private readonly ToolStripMenuItem switchItem;
        private readonly ToolStripMenuItem resumeItem;
        private readonly ToolStripMenuItem clickThroughItem;
        private Icon? currentIcon;
        private IntPtr currentIconHandle;
        private Color currentColor = Color.Empty;
        private string linksSignature = "";

        public event EventHandler? ShowRequested;
        public event EventHandler? MiniRequested;
        public event EventHandler? ToggleRequested;
        public event EventHandler? StatsRequested;
        public event EventHandler? SettingsRequested;
        public event EventHandler? ResumeRequested;
        public event EventHandler? ClickThroughToggled;
        public event EventHandler? ExitRequested;
        public event EventHandler<Link>? SwitchRequested;

        public TrayIcon()
        {
            menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
            Theme.StyleMenu(menu);
            var showItem = new ToolStripMenuItem(T("Tray.Show"), null, (_, _) => ShowRequested?.Invoke(this, EventArgs.Empty));
            var miniItem = new ToolStripMenuItem(T("Tray.Mini"), null, (_, _) => MiniRequested?.Invoke(this, EventArgs.Empty));
            var statsItem = new ToolStripMenuItem(T("Tray.Stats"), null, (_, _) => StatsRequested?.Invoke(this, EventArgs.Empty));
            var settingsItem = new ToolStripMenuItem(T("Tray.Settings"), null, (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty));
            toggleItem = new ToolStripMenuItem(T("Tray.Start"), null, (_, _) => ToggleRequested?.Invoke(this, EventArgs.Empty));
            switchItem = new ToolStripMenuItem(T("Tray.SwitchTo")) { Enabled = false };
            resumeItem = new ToolStripMenuItem(T("Tray.Resume"), null, (_, _) => ResumeRequested?.Invoke(this, EventArgs.Empty)) { Visible = false };
            clickThroughItem = new ToolStripMenuItem(T("Tray.ClickThrough"), null, (_, _) => ClickThroughToggled?.Invoke(this, EventArgs.Empty));
            var exitItem = new ToolStripMenuItem(T("Tray.Exit"), null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));
            switchItem.DropDown.BackColor = Theme.Surface;
            if (switchItem.DropDown is ToolStripDropDownMenu dropDown)
            {
                dropDown.ShowImageMargin = false;
                dropDown.ShowCheckMargin = true;
            }
            foreach (var item in new[] { showItem, miniItem, statsItem, settingsItem, toggleItem, switchItem, resumeItem, clickThroughItem, exitItem })
            {
                item.ForeColor = Theme.Text;
            }
            menu.Items.AddRange(new ToolStripItem[]
            {
                showItem, miniItem, statsItem, settingsItem, new ToolStripSeparator(),
                toggleItem, switchItem, resumeItem, new ToolStripSeparator(),
                clickThroughItem, new ToolStripSeparator(), exitItem
            });

            notifyIcon = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Text = T("Dashboard.WindowTitle"),
                Visible = true
            };
            notifyIcon.MouseDoubleClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ShowRequested?.Invoke(this, EventArgs.Empty);
                }
            };

            SetStatus(Theme.Muted, T("Tray.TipIdle"));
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

            // The logo mark, with a status dot in the corner while monitoring (none when idle).
            var size = SystemInformation.SmallIconSize;
            using var bitmap = Brand.TrayImage(size.Width, color == Theme.Muted ? null : color);
            IntPtr handle = bitmap.GetHicon();
            var icon = Icon.FromHandle(handle);
            notifyIcon.Icon = icon;
            ReleaseIcon();
            currentIcon = icon;
            currentIconHandle = handle;
        }

        public void SetMonitoring(bool monitoring)
        {
            toggleItem.Text = monitoring ? T("Tray.Stop") : T("Tray.Start");
            if (!monitoring)
            {
                SetLinks(Array.Empty<Link>(), null, false);
            }
        }

        // The "Switch to" submenu: one item per link, the active one ticked. Only rebuilt when
        // something in it changed, since it's updated every check.
        public void SetLinks(IReadOnlyList<Link> links, Link? active, bool held)
        {
            string signature = string.Join("|", links.Select(l => l.Adapter + "/" + l.Label)) + "#" + active?.Adapter + "#" + held;
            if (signature == linksSignature)
            {
                return;
            }
            linksSignature = signature;

            var oldItems = switchItem.DropDownItems.Cast<ToolStripItem>().ToList();
            switchItem.DropDownItems.Clear();
            foreach (var old in oldItems)
            {
                old.Dispose();
            }
            foreach (var link in links)
            {
                var item = new ToolStripMenuItem(link.Label, null, (_, _) => SwitchRequested?.Invoke(this, link))
                {
                    Checked = link == active,
                    ForeColor = Theme.Text
                };
                switchItem.DropDownItems.Add(item);
            }
            switchItem.Enabled = links.Count > 0;
            resumeItem.Visible = held;
        }

        public void SetClickThrough(bool enabled) => clickThroughItem.Checked = enabled;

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
    }
}
