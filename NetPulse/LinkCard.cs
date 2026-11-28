using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace NetPulse
{
    // What one connection card shows. Ping is null when there's nothing to show yet (idle).
    internal readonly record struct LinkState(
        string LinkName,
        string AdapterName,
        int Rank,
        bool IsActive,
        bool AdapterUp,
        PingResult? Ping,
        int Threshold,
        bool Held = false);

    // A rounded card for one connection: colour bar (matching the graph), status dot, name, role
    // tag, ACTIVE / HELD badge and latest ping. Right-clicking it (while monitoring) offers a manual switch.
    internal sealed class LinkCard : Control
    {
        private LinkState state = new("Link", "", 0, false, false, null, 50);

        public LinkCard()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Background;
            Cursor = Cursors.Hand;
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string AdapterKey { get; set; } = "";

        public void SetState(LinkState newState)
        {
            if (newState != state)
            {
                state = newState;
                Invalidate();
            }
        }

        private static string RoleFor(int rank) => rank switch
        {
            0 => T("Cards.Primary"),
            1 => T("Cards.Backup"),
            _ => T("Cards.BackupN", ("number", rank))
        };

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            float scale = DeviceDpi / 96f;
            var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.RoundedRect(bounds, 8 * scale))
            using (var fill = new SolidBrush(Theme.Surface))
            using (var border = new Pen(state.IsActive ? Theme.Accent : Theme.Border, state.IsActive ? 1.5f * scale : 1f))
            {
                g.FillPath(fill, path);
                // The colour bar along the left edge ties the card to its line on the graph.
                using (var oldClip = g.Clip)
                using (var bar = new SolidBrush(Theme.LinkColor(state.Rank)))
                {
                    g.SetClip(path);
                    g.FillRectangle(bar, bounds.X, bounds.Y, 4 * scale, bounds.Height);
                    g.Clip = oldClip;
                }
                g.DrawPath(border, path);
            }

            int pad = (int)(12 * scale);

            // Status dot + name.
            Color dotColor = state.Ping is { } ping
                ? (state.AdapterUp ? Theme.ForPing(ping, state.Threshold) : Theme.Bad)
                : (state.AdapterUp ? Theme.Muted : Theme.Bad);
            float dot = 9 * scale;
            using (var dotBrush = new SolidBrush(dotColor))
            {
                g.FillEllipse(dotBrush, pad, pad + 4 * scale, dot, dot);
            }
            int nameX = pad + (int)(dot + 8 * scale);

            // ACTIVE / HELD badge in the top-right corner.
            int badgeLeft = Width - pad;
            if (state.IsActive)
            {
                string badge = state.Held ? T("Cards.Held") : T("Cards.Active");
                var size = TextRenderer.MeasureText(g, badge, Theme.SmallBold);
                var badgeRect = new RectangleF(Width - pad - size.Width - 10 * scale, pad, size.Width + 10 * scale, size.Height + 2 * scale);
                using var badgePath = Theme.RoundedRect(badgeRect, badgeRect.Height / 2);
                Color badgeColor = state.Held ? Theme.Secondary : Theme.Accent;
                using var badgeFill = new SolidBrush(badgeColor);
                g.FillPath(badgeFill, badgePath);
                TextRenderer.DrawText(g, badge, Theme.SmallBold, Rectangle.Round(badgeRect), Theme.TextOn(badgeColor),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                badgeLeft = (int)badgeRect.Left - (int)(6 * scale);
            }

            var nameRect = new Rectangle(nameX, pad - (int)(1 * scale), Math.Max(0, badgeLeft - nameX), (int)(20 * scale));
            TextRenderer.DrawText(g, state.LinkName, Theme.Bold, nameRect, Theme.Text,
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

            // Role tag under the name, with the adapter name.
            string adapter = string.IsNullOrEmpty(state.AdapterName) ? T("Cards.NoAdapter") : state.AdapterName;
            string role = RoleFor(state.Rank);
            string tag = adapter.Equals(state.LinkName, StringComparison.OrdinalIgnoreCase) ? role : T("Cards.RoleAndAdapter", ("role", role), ("adapter", adapter));
            var roleRect = new Rectangle(nameX, pad + (int)(20 * scale), Width - nameX - pad, (int)(16 * scale));
            TextRenderer.DrawText(g, tag, Theme.Small, roleRect, Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

            // Latest ping along the bottom.
            string value;
            Color valueColor;
            if (!state.AdapterUp)
            {
                value = T("Ping.ValueDown");
                valueColor = Theme.Bad;
            }
            else if (state.Ping is { } last)
            {
                value = last.Describe();
                valueColor = Theme.ForPing(last, state.Threshold);
            }
            else
            {
                value = T("Ping.ValueNone");
                valueColor = Theme.Muted;
            }
            var valueSize = TextRenderer.MeasureText(g, value, Theme.CardValue);
            TextRenderer.DrawText(g, value, Theme.CardValue, new Point(pad - (int)(2 * scale), Height - pad - valueSize.Height + (int)(4 * scale)), valueColor);

            // Packet loss next to the value, when there was any.
            if (state.AdapterUp && state.Ping is { Lost: > 0, Sent: > 1 } lossy)
            {
                string loss = T("Ping.Loss", ("loss", lossy.LossPercent.ToString("0")));
                var lossSize = TextRenderer.MeasureText(g, loss, Theme.Small);
                TextRenderer.DrawText(g, loss, Theme.Small,
                    new Point(pad + valueSize.Width, Height - pad - lossSize.Height), Theme.Warn);
            }
        }
    }
}
