using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // Compact always-on-top strip for use while gaming: status dot, active link + ping (or every
    // link's ping), a mini graph, and start/stop + restore buttons. Drag anywhere on it to move it,
    // unless it's locked. It never takes focus, so clicking it doesn't pull you out of a game, and
    // in click-through mode clicks go straight to whatever is underneath.
    internal sealed class MiniWidgetForm : Form
    {
        private const int NarrowLabelWidth = 130;
        private const int WideLabelWidth = 250;

        private readonly StatusDot statusDot = new();
        private readonly Label statusLabel = new();
        private readonly Button toggleButton = new();
        private readonly Button restoreButton = new();
        private readonly ToolTip toolTip = new();
        private bool showAllLinks;
        private bool locked;
        private bool clickThrough;
        private double opacity = 1;
        private bool scaled;
        private string summaryText = T("Mini.Idle");
        private string allLinksText = T("Mini.Idle");

        public event EventHandler? RestoreRequested;
        public event EventHandler? ToggleRequested;

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PingGraph Graph { get; } = new();

        public MiniWidgetForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Text = T("Dashboard.WindowTitle");

            statusLabel.AutoSize = false;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.Font = Theme.Bold;
            statusLabel.ForeColor = Theme.Text;
            statusLabel.Text = T("Mini.Idle");
            statusLabel.AutoEllipsis = true;

            Graph.Compact = true;
            Graph.Capacity = 30;
            Graph.BackColor = Theme.Surface;

            ConfigureButton(toggleButton, "▶", T("Mini.Start"));
            ConfigureButton(restoreButton, "⤢", T("Mini.Restore"));
            toggleButton.Click += (_, _) => ToggleRequested?.Invoke(this, EventArgs.Empty);
            restoreButton.Click += (_, _) => RestoreRequested?.Invoke(this, EventArgs.Empty);

            Controls.AddRange(new Control[] { statusDot, statusLabel, Graph, toggleButton, restoreButton });

            // Dragging from anything but the buttons moves the window.
            foreach (Control draggable in new Control[] { this, statusDot, statusLabel, Graph })
            {
                draggable.MouseDown += BeginDrag;
            }

            Relayout();
            ResumeLayout(false);
        }

        public void ApplyOptions(int opacityPercent, bool showAll, bool lockPosition, bool passClicksThrough)
        {
            opacity = Math.Clamp(opacityPercent, 20, 100) / 100.0;
            locked = lockPosition;
            Cursor = locked ? Cursors.Default : Cursors.SizeAll;

            if (showAll != showAllLinks)
            {
                showAllLinks = showAll;
                Relayout();
                statusLabel.Text = showAllLinks ? allLinksText : summaryText;
            }
            if (passClicksThrough != clickThrough)
            {
                clickThrough = passClicksThrough;
                if (IsHandleCreated)
                {
                    RecreateHandle();
                }
            }
            // A click-through window has to be layered, which WinForms only does below full opacity.
            Opacity = clickThrough ? Math.Min(opacity, 0.99) : opacity;
        }

        // `text` is the active link and its ping; `allLinks` every link's ping, for the wide layout.
        public void SetStatus(string text, Color color, bool monitoring, string? allLinks = null)
        {
            summaryText = text;
            allLinksText = allLinks ?? text;
            statusLabel.Text = showAllLinks ? allLinksText : summaryText;
            statusDot.DotColor = color;
            toggleButton.Text = monitoring ? "■" : "▶";
            toolTip.SetToolTip(toggleButton, monitoring ? T("Mini.Stop") : T("Mini.Start"));
            toolTip.SetToolTip(statusLabel, allLinksText);
        }

        // Positions everything for the current width. Before the first show the sizes are at 96 DPI
        // and WinForms scales them; after that they're scaled here.
        private void Relayout()
        {
            float s = scaled ? DeviceDpi / 96f : 1f;
            int S(int value) => (int)Math.Round(value * s);
            int labelWidth = showAllLinks ? WideLabelWidth : NarrowLabelWidth;

            statusDot.Bounds = new Rectangle(S(12), S(16), S(12), S(12));
            statusLabel.Bounds = new Rectangle(S(30), 0, S(labelWidth), S(44));
            int x = 30 + labelWidth + 4;
            Graph.Bounds = new Rectangle(S(x), S(9), S(90), S(26));
            x += 96;
            toggleButton.Bounds = new Rectangle(S(x), S(8), S(28), S(28));
            x += 32;
            restoreButton.Bounds = new Rectangle(S(x), S(8), S(28), S(28));
            x += 38;
            ClientSize = new Size(S(x), S(44));
            Invalidate();
        }

        private void ConfigureButton(Button button, string glyph, string tip)
        {
            button.Text = glyph;
            button.Font = new Font("Segoe UI Symbol", 10f);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Theme.Input;
            button.FlatAppearance.MouseDownBackColor = Theme.Border;
            button.BackColor = Theme.Surface;
            button.ForeColor = Theme.Text;
            button.Cursor = Cursors.Hand;
            button.TabStop = false;
            toolTip.SetToolTip(button, tip);
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WsExNoActivate | WsExToolWindow;
                if (clickThrough)
                {
                    cp.ExStyle |= WsExTransparent | WsExLayered;
                }
                return cp;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            scaled = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseRoundedCorners(Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var border = new Pen(clickThrough ? Theme.Secondary : Theme.Border);
            e.Graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Alt+F4 on the strip goes back to the dashboard instead of leaving NetPulse windowless.
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                RestoreRequested?.Invoke(this, EventArgs.Empty);
            }
            base.OnFormClosing(e);
        }

        private void BeginDrag(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !locked)
            {
                ReleaseCapture();
                SendMessage(Handle, WmNcLButtonDown, HtCaption, IntPtr.Zero);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                toolTip.Dispose();
                toggleButton.Font.Dispose();
                restoreButton.Font.Dispose();
            }
            base.Dispose(disposing);
        }

        private const int WmNcLButtonDown = 0xA1;
        private const int WsExLayered = 0x00080000;
        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExNoActivate = 0x08000000;
        private static readonly IntPtr HtCaption = new(2);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
    }

    // A filled circle in a given colour.
    internal sealed class StatusDot : Control
    {
        private Color dotColor = Theme.Muted;

        public StatusDot()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color DotColor
        {
            get => dotColor;
            set { dotColor = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent?.BackColor ?? Theme.Surface);
            using var brush = new SolidBrush(dotColor);
            e.Graphics.FillEllipse(brush, 0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        }
    }
}
