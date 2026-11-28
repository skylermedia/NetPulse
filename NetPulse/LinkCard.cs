using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace NetPulse
{
    // What one connection card shows. Ping is null when there's nothing to show yet (idle).
    internal readonly record struct LinkState(string AdapterName, bool IsPrimary, bool IsActive, bool AdapterUp, PingResult? Ping, int Threshold);

    // A rounded card for one connection: status dot, name, role tag, ACTIVE badge and latest ping.
    internal sealed class LinkCard : Control
    {
        private LinkState state;
        private string linkName = "Link";

        public LinkCard()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Background;
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string LinkName
        {
            get => linkName;
            set { linkName = value; Invalidate(); }
        }

        public void SetState(LinkState newState)
        {
            state = newState;
            Invalidate();
        }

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
            TextRenderer.DrawText(g, linkName, Theme.Bold, new Point(nameX, pad - (int)(1 * scale)), Theme.Text);

            // Role tag under the name, with the adapter name.
            string role = state.IsPrimary ? "PRIMARY" : "BACKUP";
            string adapter = string.IsNullOrEmpty(state.AdapterName) ? "No adapter selected" : state.AdapterName;
            var roleRect = new Rectangle(nameX, pad + (int)(20 * scale), Width - nameX - pad, (int)(16 * scale));
            TextRenderer.DrawText(g, $"{role} · {adapter}", Theme.Small, roleRect, Theme.Muted,
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

            // ACTIVE badge in the top-right corner.
            if (state.IsActive)
            {
                const string badge = "ACTIVE";
                var size = TextRenderer.MeasureText(g, badge, Theme.SmallBold);
                var badgeRect = new RectangleF(Width - pad - size.Width - 10 * scale, pad, size.Width + 10 * scale, size.Height + 2 * scale);
                using var badgePath = Theme.RoundedRect(badgeRect, badgeRect.Height / 2);
                using var badgeFill = new SolidBrush(Theme.Accent);
                g.FillPath(badgeFill, badgePath);
                TextRenderer.DrawText(g, badge, Theme.SmallBold, Rectangle.Round(badgeRect), Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            // Latest ping along the bottom.
            string value;
            Color valueColor;
            if (!state.AdapterUp)
            {
                value = "Down";
                valueColor = Theme.Bad;
            }
            else if (state.Ping is { } last)
            {
                value = last.Success ? $"{last.RoundtripTime} ms" : last.Blocked ? "Blocked" : "No reply";
                valueColor = Theme.ForPing(last, state.Threshold);
            }
            else
            {
                value = "— ms";
                valueColor = Theme.Muted;
            }
            var valueSize = TextRenderer.MeasureText(g, value, Theme.CardValue);
            TextRenderer.DrawText(g, value, Theme.CardValue, new Point(pad - (int)(2 * scale), Height - pad - valueSize.Height + (int)(4 * scale)), valueColor);
        }
    }
}
