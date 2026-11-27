using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NetPulse
{
    // Compact always-on-top strip for use while gaming: status dot, active link + ping,
    // a mini graph, and start/stop + restore buttons. Drag anywhere on it to move it.
    internal sealed class MiniWidgetForm : Form
    {
        private readonly StatusDot statusDot = new();
        private readonly Label statusLabel = new();
        private readonly Button toggleButton = new();
        private readonly Button restoreButton = new();
        private readonly ToolTip toolTip = new();

        public event EventHandler? RestoreRequested;
        public event EventHandler? ToggleRequested;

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
            ClientSize = new Size(330, 44);
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Text = "NetPulse";

            statusDot.Bounds = new Rectangle(12, 16, 12, 12);

            statusLabel.AutoSize = false;
            statusLabel.Bounds = new Rectangle(30, 0, 130, 44);
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.Font = Theme.Bold;
            statusLabel.ForeColor = Theme.Text;
            statusLabel.Text = "Idle";
            statusLabel.AutoEllipsis = true;

            Graph.Compact = true;
            Graph.Capacity = 30;
            Graph.Bounds = new Rectangle(164, 9, 90, 26);
            Graph.BackColor = Theme.Surface;

            ConfigureButton(toggleButton, new Rectangle(260, 8, 28, 28), "▶", "Start monitoring");
            ConfigureButton(restoreButton, new Rectangle(292, 8, 28, 28), "⤢", "Back to the dashboard");
            toggleButton.Click += (_, _) => ToggleRequested?.Invoke(this, EventArgs.Empty);
            restoreButton.Click += (_, _) => RestoreRequested?.Invoke(this, EventArgs.Empty);

            Controls.AddRange(new Control[] { statusDot, statusLabel, Graph, toggleButton, restoreButton });

            // Dragging from anything but the buttons moves the window.
            foreach (Control draggable in new Control[] { this, statusDot, statusLabel, Graph })
            {
                draggable.MouseDown += BeginDrag;
            }

            ResumeLayout(false);
        }

        private void ConfigureButton(Button button, Rectangle bounds, string glyph, string tip)
        {
            button.Bounds = bounds;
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

        public void SetStatus(string text, Color color, bool monitoring)
        {
            statusLabel.Text = text;
            statusDot.DotColor = color;
            toggleButton.Text = monitoring ? "■" : "▶";
            toolTip.SetToolTip(toggleButton, monitoring ? "Stop monitoring" : "Start monitoring");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseRoundedCorners(Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var border = new Pen(Theme.Border);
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
            if (e.Button == MouseButtons.Left)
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
            }
            base.Dispose(disposing);
        }

        private const int WmNcLButtonDown = 0xA1;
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
