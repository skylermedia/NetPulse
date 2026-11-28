#nullable disable

namespace NetPulse
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        // Layout containers
        private System.Windows.Forms.TableLayoutPanel rootLayout;
        private System.Windows.Forms.TableLayoutPanel headerLayout;
        private CardLayout heroCard;
        private System.Windows.Forms.FlowLayoutPanel heroSubFlow;
        private System.Windows.Forms.TableLayoutPanel cardsLayout;
        private CardLayout setupCard;
        private RoundedPanel logCard;

        // Header
        private LogoTitle logoTitle;
        private PillLabel statePill;
        private RoundButton statsButton;
        private RoundButton settingsButton;
        private RoundButton miniButton;

        // Live status
        private System.Windows.Forms.Label heroCaptionLabel;
        private System.Windows.Forms.Label heroValueLabel;
        private System.Windows.Forms.Label heroSubLabel;
        private System.Windows.Forms.LinkLabel resumeLink;
        private PingGraph pingGraph;

        // Setup summary
        private System.Windows.Forms.Label setupTitleLabel;
        private System.Windows.Forms.Label setupDetailLabel;
        private RoundButton editSetupButton;

        // Actions + log
        private RoundButton startStopButton;
        private System.Windows.Forms.Label activityLabel;
        private System.Windows.Forms.RichTextBox logBox;
        private System.Windows.Forms.ToolTip toolTip;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                components?.Dispose();
                trayIcon?.Dispose();
                miniWidget?.Dispose();
                logFile?.Dispose();
                statsForm?.Dispose();
                gameTimer?.Dispose();
                cardMenu?.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.rootLayout = new System.Windows.Forms.TableLayoutPanel();
            this.headerLayout = new System.Windows.Forms.TableLayoutPanel();
            this.heroCard = new CardLayout();
            this.heroSubFlow = new System.Windows.Forms.FlowLayoutPanel();
            this.cardsLayout = new System.Windows.Forms.TableLayoutPanel();
            this.setupCard = new CardLayout();
            this.logCard = new RoundedPanel();
            this.logoTitle = new LogoTitle();
            this.statePill = new PillLabel();
            this.statsButton = new RoundButton();
            this.settingsButton = new RoundButton();
            this.miniButton = new RoundButton();
            this.heroCaptionLabel = new System.Windows.Forms.Label();
            this.heroValueLabel = new System.Windows.Forms.Label();
            this.heroSubLabel = new System.Windows.Forms.Label();
            this.resumeLink = new System.Windows.Forms.LinkLabel();
            this.pingGraph = new PingGraph();
            this.setupTitleLabel = new System.Windows.Forms.Label();
            this.setupDetailLabel = new System.Windows.Forms.Label();
            this.editSetupButton = new RoundButton();
            this.startStopButton = new RoundButton();
            this.activityLabel = new System.Windows.Forms.Label();
            this.logBox = new System.Windows.Forms.RichTextBox();
            this.toolTip = new System.Windows.Forms.ToolTip(this.components);
            this.rootLayout.SuspendLayout();
            this.headerLayout.SuspendLayout();
            this.heroCard.SuspendLayout();
            this.heroSubFlow.SuspendLayout();
            this.setupCard.SuspendLayout();
            this.logCard.SuspendLayout();
            this.SuspendLayout();
            //
            // rootLayout: one column, one row per section; the log row takes the leftover height.
            // It scrolls if the window is shorter than everything above the log.
            //
            this.rootLayout.AutoScroll = true;
            this.rootLayout.ColumnCount = 1;
            this.rootLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.rootLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            this.rootLayout.Padding = new System.Windows.Forms.Padding(18, 14, 18, 18);
            this.rootLayout.Name = "rootLayout";
            this.rootLayout.RowCount = 7;
            for (int i = 0; i < 6; i++)
            {
                this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            }
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.rootLayout.Controls.Add(this.headerLayout, 0, 0);
            this.rootLayout.Controls.Add(this.heroCard, 0, 1);
            this.rootLayout.Controls.Add(this.cardsLayout, 0, 2);
            this.rootLayout.Controls.Add(this.setupCard, 0, 3);
            this.rootLayout.Controls.Add(this.startStopButton, 0, 4);
            this.rootLayout.Controls.Add(this.activityLabel, 0, 5);
            this.rootLayout.Controls.Add(this.logCard, 0, 6);
            //
            // headerLayout: logo | state pill | stats | settings | mini
            //
            this.headerLayout.AutoSize = true;
            this.headerLayout.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.headerLayout.ColumnCount = 5;
            this.headerLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            for (int i = 0; i < 4; i++)
            {
                this.headerLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            }
            this.headerLayout.RowCount = 1;
            this.headerLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.headerLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            this.headerLayout.Margin = new System.Windows.Forms.Padding(0, 0, 0, 14);
            this.headerLayout.Name = "headerLayout";
            this.headerLayout.Controls.Add(this.logoTitle, 0, 0);
            this.headerLayout.Controls.Add(this.statePill, 1, 0);
            this.headerLayout.Controls.Add(this.statsButton, 2, 0);
            this.headerLayout.Controls.Add(this.settingsButton, 3, 0);
            this.headerLayout.Controls.Add(this.miniButton, 4, 0);
            this.logoTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.logoTitle.Margin = new System.Windows.Forms.Padding(0);
            this.logoTitle.Name = "logoTitle";
            this.statePill.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this.statePill.Margin = new System.Windows.Forms.Padding(0, 0, 10, 0);
            this.statePill.Name = "statePill";
            foreach (var (button, name, text, handler) in new (RoundButton, string, string, System.EventHandler)[]
            {
                (this.statsButton, "statsButton", T("Dashboard.Stats"), this.StatsButton_Click),
                (this.settingsButton, "settingsButton", T("Dashboard.Settings"), this.SettingsButton_Click),
                (this.miniButton, "miniButton", T("Dashboard.Mini"), this.MiniButton_Click)
            })
            {
                button.Anchor = System.Windows.Forms.AnchorStyles.Right;
                button.AutoSize = true;
                button.Margin = new System.Windows.Forms.Padding(6, 0, 0, 0);
                button.Name = name;
                button.Text = text;
                button.Click += handler;
            }
            //
            // heroCard: the active link's ping, a line about where traffic goes (and a way to
            // resume automatic switching after a manual pick), then the ping graph.
            //
            this.heroCard.ColumnCount = 1;
            this.heroCard.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.heroCard.RowCount = 4;
            for (int i = 0; i < 4; i++)
            {
                this.heroCard.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            }
            this.heroCard.Margin = new System.Windows.Forms.Padding(0, 0, 0, 10);
            this.heroCard.Padding = new System.Windows.Forms.Padding(18, 14, 18, 12);
            this.heroCard.Name = "heroCard";
            this.heroCard.Controls.Add(this.heroCaptionLabel, 0, 0);
            this.heroCard.Controls.Add(this.heroValueLabel, 0, 1);
            this.heroCard.Controls.Add(this.heroSubFlow, 0, 2);
            this.heroCard.Controls.Add(this.pingGraph, 0, 3);
            this.heroCaptionLabel.AutoSize = true;
            this.heroCaptionLabel.Margin = new System.Windows.Forms.Padding(2, 0, 0, 0);
            this.heroCaptionLabel.Name = "heroCaptionLabel";
            this.heroCaptionLabel.Text = T("Dashboard.CurrentPing");
            this.heroValueLabel.AutoSize = true;
            this.heroValueLabel.Margin = new System.Windows.Forms.Padding(0);
            this.heroValueLabel.Name = "heroValueLabel";
            this.heroValueLabel.Text = T("Ping.ValueNone");
            this.heroSubFlow.AutoSize = true;
            this.heroSubFlow.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.heroSubFlow.Margin = new System.Windows.Forms.Padding(3, 0, 0, 8);
            this.heroSubFlow.Name = "heroSubFlow";
            this.heroSubFlow.WrapContents = true;
            this.heroSubFlow.Controls.Add(this.heroSubLabel);
            this.heroSubFlow.Controls.Add(this.resumeLink);
            this.heroSubLabel.AutoSize = true;
            this.heroSubLabel.Margin = new System.Windows.Forms.Padding(0, 0, 10, 0);
            this.heroSubLabel.Name = "heroSubLabel";
            this.heroSubLabel.Text = T("Dashboard.NotMonitoring");
            this.resumeLink.AutoSize = true;
            this.resumeLink.Margin = new System.Windows.Forms.Padding(0);
            this.resumeLink.Name = "resumeLink";
            this.resumeLink.Text = T("Dashboard.Resume");
            this.resumeLink.Visible = false;
            this.resumeLink.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.ResumeLink_LinkClicked);
            this.pingGraph.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right | System.Windows.Forms.AnchorStyles.Top;
            this.pingGraph.Margin = new System.Windows.Forms.Padding(0);
            this.pingGraph.Name = "pingGraph";
            this.pingGraph.Size = new System.Drawing.Size(528, 120);
            //
            // cardsLayout: one card per connection, filled in by code.
            //
            this.cardsLayout.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right | System.Windows.Forms.AnchorStyles.Top;
            this.cardsLayout.Margin = new System.Windows.Forms.Padding(0, 0, 0, 10);
            this.cardsLayout.Name = "cardsLayout";
            this.cardsLayout.Size = new System.Drawing.Size(528, 92);
            //
            // setupCard: what NetPulse watches and when it switches, with a button to change it.
            //
            this.setupCard.ColumnCount = 2;
            this.setupCard.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.setupCard.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.setupCard.RowCount = 2;
            this.setupCard.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.setupCard.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.setupCard.Margin = new System.Windows.Forms.Padding(0, 0, 0, 12);
            this.setupCard.Padding = new System.Windows.Forms.Padding(16, 10, 12, 10);
            this.setupCard.Name = "setupCard";
            this.setupCard.Cursor = System.Windows.Forms.Cursors.Hand;
            this.setupCard.Controls.Add(this.setupTitleLabel, 0, 0);
            this.setupCard.Controls.Add(this.setupDetailLabel, 0, 1);
            this.setupCard.Controls.Add(this.editSetupButton, 1, 0);
            this.setupCard.SetRowSpan(this.editSetupButton, 2);
            this.setupCard.Click += new System.EventHandler(this.SettingsButton_Click);
            this.setupTitleLabel.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.setupTitleLabel.AutoEllipsis = true;
            this.setupTitleLabel.Height = 22;
            this.setupTitleLabel.Margin = new System.Windows.Forms.Padding(0, 0, 10, 0);
            this.setupTitleLabel.Name = "setupTitleLabel";
            this.setupTitleLabel.Click += new System.EventHandler(this.SettingsButton_Click);
            this.setupDetailLabel.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.setupDetailLabel.AutoSize = true;
            this.setupDetailLabel.Margin = new System.Windows.Forms.Padding(0, 0, 10, 0);
            this.setupDetailLabel.Name = "setupDetailLabel";
            this.setupDetailLabel.Click += new System.EventHandler(this.SettingsButton_Click);
            this.editSetupButton.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this.editSetupButton.AutoSize = true;
            this.editSetupButton.Margin = new System.Windows.Forms.Padding(0);
            this.editSetupButton.Name = "editSetupButton";
            this.editSetupButton.Text = T("Dashboard.Change");
            this.editSetupButton.Click += new System.EventHandler(this.SettingsButton_Click);
            //
            // startStopButton
            //
            this.startStopButton.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right | System.Windows.Forms.AnchorStyles.Top;
            this.startStopButton.Margin = new System.Windows.Forms.Padding(0, 0, 0, 14);
            this.startStopButton.Name = "startStopButton";
            this.startStopButton.Size = new System.Drawing.Size(528, 46);
            this.startStopButton.Text = T("Dashboard.Start");
            this.startStopButton.Click += new System.EventHandler(this.StartStopButton_Click);
            //
            // Activity log
            //
            this.activityLabel.AutoSize = true;
            this.activityLabel.Margin = new System.Windows.Forms.Padding(2, 0, 0, 6);
            this.activityLabel.Name = "activityLabel";
            this.activityLabel.Text = T("Dashboard.Activity");
            this.logCard.Dock = System.Windows.Forms.DockStyle.Fill;
            this.logCard.Margin = new System.Windows.Forms.Padding(0);
            this.logCard.MinimumSize = new System.Drawing.Size(0, 100);
            this.logCard.Padding = new System.Windows.Forms.Padding(14, 10, 4, 10);
            this.logCard.Name = "logCard";
            this.logCard.Controls.Add(this.logBox);
            this.logBox.Dock = System.Windows.Forms.DockStyle.Fill;
            this.logBox.Margin = new System.Windows.Forms.Padding(0);
            this.logBox.Name = "logBox";
            this.logBox.ReadOnly = true;
            this.logBox.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
            this.logBox.TabStop = false;
            this.logBox.Text = "";
            //
            // Form1
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.ClientSize = new System.Drawing.Size(600, 800);
            this.MinimumSize = new System.Drawing.Size(520, 600);
            this.Controls.Add(this.rootLayout);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;
            this.Name = "Form1";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = T("Dashboard.WindowTitle");
            this.Load += new System.EventHandler(this.Form1_Load);
            this.logCard.ResumeLayout(false);
            this.setupCard.ResumeLayout(false);
            this.setupCard.PerformLayout();
            this.heroSubFlow.ResumeLayout(false);
            this.heroSubFlow.PerformLayout();
            this.heroCard.ResumeLayout(false);
            this.heroCard.PerformLayout();
            this.headerLayout.ResumeLayout(false);
            this.headerLayout.PerformLayout();
            this.rootLayout.ResumeLayout(false);
            this.rootLayout.PerformLayout();
            this.ResumeLayout(false);
        }
    }
}
