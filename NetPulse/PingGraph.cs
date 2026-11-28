using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace NetPulse
{
    // Live line chart of recent pings, one series per connection. Missed pings leave a gap
    // and a red tick on the baseline. Compact mode drops the axis labels and legend.
    internal sealed class PingGraph : Control
    {
        private sealed class Series
        {
            public Series(string key, string name, Color color)
            {
                Key = key;
                Name = name;
                Color = color;
            }

            public string Key { get; }
            public string Name { get; }
            public Color Color { get; }
            public List<long?> Samples { get; } = new();
        }

        private readonly List<Series> series = new();
        private int threshold;
        private bool compact;

        public PingGraph()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            ForeColor = Theme.Muted;
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Capacity { get; set; } = 60;

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Threshold
        {
            get => threshold;
            set { threshold = value; Invalidate(); }
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Compact
        {
            get => compact;
            set { compact = value; Invalidate(); }
        }

        // Replaces the series (one per connection), keeping the history of any whose key and name
        // haven't changed.
        public void SetSeries(IEnumerable<(string Key, string Name, Color Color)> wanted)
        {
            var old = series.ToList();
            series.Clear();
            foreach (var (key, name, color) in wanted)
            {
                var replacement = new Series(key, name, color);
                if (old.FirstOrDefault(s => s.Key == key && s.Name == name) is { } kept)
                {
                    replacement.Samples.AddRange(kept.Samples);
                }
                series.Add(replacement);
            }
            Invalidate();
        }

        // Adds the latest sample for a series; null means no reply.
        public void Push(string key, long? value)
        {
            var target = series.FirstOrDefault(s => s.Key == key);
            if (target == null)
            {
                return;
            }
            target.Samples.Add(value);
            if (target.Samples.Count > Capacity)
            {
                target.Samples.RemoveAt(0);
            }
            // Hidden graphs (the mini strip while the dashboard is up, or vice versa) skip the repaint.
            if (Visible)
            {
                Invalidate();
            }
        }

        public void Clear()
        {
            foreach (var s in series)
            {
                s.Samples.Clear();
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            float scale = DeviceDpi / 96f;
            var plot = compact
                ? new RectangleF(2 * scale, 3 * scale, Width - 4 * scale, Height - 6 * scale)
                : new RectangleF(40 * scale, 22 * scale, Width - 52 * scale, Height - 34 * scale);
            if (plot.Width < 10 || plot.Height < 10)
            {
                return;
            }

            long highest = series.SelectMany(s => s.Samples).Where(v => v.HasValue).Select(v => v!.Value).DefaultIfEmpty(0).Max();
            float maxY = Math.Max(10, Math.Max(threshold * 1.5f, highest * 1.15f));

            if (!compact)
            {
                DrawGridAndLegend(g, plot, maxY, scale);
            }

            if (threshold > 0 && threshold <= maxY)
            {
                float y = plot.Bottom - threshold / maxY * plot.Height;
                using var thresholdPen = new Pen(Color.FromArgb(160, Theme.Warn), 1f * scale) { DashStyle = DashStyle.Dash };
                g.DrawLine(thresholdPen, plot.Left, y, plot.Right, y);
            }

            float step = plot.Width / Math.Max(1, Capacity - 1);
            using var oldClip = g.Clip;
            g.SetClip(RectangleF.Inflate(plot, 0, 2 * scale));
            foreach (var s in series)
            {
                DrawSeries(g, s, plot, maxY, step, scale);
            }
            g.Clip = oldClip;

            if (series.All(s => s.Samples.Count == 0))
            {
                string hint = compact ? "" : "Ping history appears here once monitoring starts";
                TextRenderer.DrawText(g, hint, Theme.Small, Rectangle.Round(plot), Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private void DrawGridAndLegend(Graphics g, RectangleF plot, float maxY, float scale)
        {
            using var gridPen = new Pen(Theme.Border, 1f);
            for (int i = 0; i <= 2; i++)
            {
                float value = maxY * i / 2f;
                float y = plot.Bottom - value / maxY * plot.Height;
                g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                var labelBounds = new Rectangle(0, (int)(y - 8 * scale), (int)(plot.Left - 6 * scale), (int)(16 * scale));
                TextRenderer.DrawText(g, $"{value:0}", Theme.Small, labelBounds, Theme.Muted,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
            TextRenderer.DrawText(g, "ms", Theme.Small, new Point((int)(6 * scale), (int)(2 * scale)), Theme.Muted);

            // Legend, right-aligned along the top edge.
            float x = plot.Right;
            for (int i = series.Count - 1; i >= 0; i--)
            {
                var s = series[i];
                var textSize = TextRenderer.MeasureText(g, s.Name, Theme.Small);
                x -= textSize.Width;
                TextRenderer.DrawText(g, s.Name, Theme.Small, new Point((int)x, (int)(3 * scale)), Theme.Text);
                x -= 12 * scale;
                using var swatch = new SolidBrush(s.Color);
                g.FillEllipse(swatch, x, 3 * scale + (textSize.Height - 8 * scale) / 2, 8 * scale, 8 * scale);
                x -= 14 * scale;
            }
        }

        private void DrawSeries(Graphics g, Series s, RectangleF plot, float maxY, float step, float scale)
        {
            int count = s.Samples.Count;
            if (count == 0)
            {
                return;
            }

            using var linePen = new Pen(s.Color, (compact ? 1.5f : 2f) * scale) { LineJoin = LineJoin.Round };
            using var missBrush = new SolidBrush(Theme.Bad);
            var run = new List<PointF>();

            void FlushRun()
            {
                if (run.Count >= 2)
                {
                    g.DrawCurve(linePen, run.ToArray(), 0.3f);
                }
                else if (run.Count == 1)
                {
                    float r = 2f * scale;
                    using var dot = new SolidBrush(s.Color);
                    g.FillEllipse(dot, run[0].X - r, run[0].Y - r, r * 2, r * 2);
                }
                run.Clear();
            }

            for (int i = 0; i < count; i++)
            {
                // Newest sample sits on the right edge.
                float x = plot.Right - (count - 1 - i) * step;
                var value = s.Samples[i];
                if (value.HasValue)
                {
                    float y = plot.Bottom - Math.Min(value.Value, maxY) / maxY * plot.Height;
                    run.Add(new PointF(x, y));
                }
                else
                {
                    FlushRun();
                    g.FillRectangle(missBrush, x - 1 * scale, plot.Bottom - 3 * scale, 2 * scale, 3 * scale);
                }
            }
            FlushRun();
        }
    }
}
