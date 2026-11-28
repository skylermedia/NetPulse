#nullable disable

namespace NetPulse
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        // Layout containers
        private System.Windows.Forms.TableLayoutPanel rootLayout;
        private System.Windows.Forms.TableLayoutPanel headerLayout;
        private System.Windows.Forms.FlowLayoutPanel heroSubFlow;
        private System.Windows.Forms.TableLayoutPanel cardsLayout;
        private System.Windows.Forms.TableLayoutPanel settingsLayout;
        private System.Windows.Forms.TableLayoutPanel serverRow;

        // Header
        private System.Windows.Forms.Label titleLabel;
        private System.Windows.Forms.Label statePill;
        private System.Windows.Forms.Button statsButton;
        private System.Windows.Forms.Button optionsButton;
        private System.Windows.Forms.Button miniButton;

        // Live status
        private System.Windows.Forms.Label heroValueLabel;
        private System.Windows.Forms.Label heroSubLabel;
        private System.Windows.Forms.LinkLabel resumeLink;
        private PingGraph pingGraph;

        // Settings
        private System.Windows.Forms.Button settingsToggleButton;
        private System.Windows.Forms.Label serverLabel;
        private System.Windows.Forms.TextBox serverTextBox;
        private System.Windows.Forms.Button presetsButton;
        private System.Windows.Forms.Label thresholdLabel;
        private System.Windows.Forms.NumericUpDown thresholdNumeric;
        private System.Windows.Forms.Label intervalLabel;
        private System.Windows.Forms.NumericUpDown intervalNumeric;
        private System.Windows.Forms.Label failuresLabel;
        private System.Windows.Forms.NumericUpDown failuresNumeric;
        private System.Windows.Forms.Label marginLabel;
        private System.Windows.Forms.NumericUpDown marginNumeric;
        private System.Windows.Forms.Label linksLabel;
        private LinkListEditor linkEditor;
        private System.Windows.Forms.Label adapterTypesLabel;
        private System.Windows.Forms.FlowLayoutPanel adapterTypesFlow;
        private System.Windows.Forms.CheckBox showVirtualMachineCheckBox;
        private System.Windows.Forms.CheckBox showVpnCheckBox;
        private System.Windows.Forms.CheckBox showBluetoothCheckBox;
        private System.Windows.Forms.CheckBox showWifiDirectCheckBox;
        private System.Windows.Forms.CheckBox showOtherCheckBox;
        private System.Windows.Forms.Label vpnLabel;
        private System.Windows.Forms.CheckBox vpnModeCheckBox;
        private System.Windows.Forms.Label testAddressLabel;
        private System.Windows.Forms.TextBox testAddressTextBox;

        // Actions + log
        private System.Windows.Forms.Button startStopButton;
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
                presetsMenu?.Dispose();
            }
            base.Dispose(disposing);
        }

        private static System.Windows.Forms.Label SettingLabel(string name, string text) => new System.Windows.Forms.Label
        {
            Anchor = System.Windows.Forms.AnchorStyles.Left,
            AutoSize = true,
            Margin = new System.Windows.Forms.Padding(0, 4, 10, 4),
            Name = name,
            Text = text
        };

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.rootLayout = new System.Windows.Forms.TableLayoutPanel();
            this.headerLayout = new System.Windows.Forms.TableLayoutPanel();
            this.heroSubFlow = new System.Windows.Forms.FlowLayoutPanel();
            this.cardsLayout = new System.Windows.Forms.TableLayoutPanel();
            this.settingsLayout = new System.Windows.Forms.TableLayoutPanel();
            this.serverRow = new System.Windows.Forms.TableLayoutPanel();
            this.titleLabel = new System.Windows.Forms.Label();
            this.statePill = new System.Windows.Forms.Label();
            this.statsButton = new System.Windows.Forms.Button();
            this.optionsButton = new System.Windows.Forms.Button();
            this.miniButton = new System.Windows.Forms.Button();
            this.heroValueLabel = new System.Windows.Forms.Label();
            this.heroSubLabel = new System.Windows.Forms.Label();
            this.resumeLink = new System.Windows.Forms.LinkLabel();
            this.pingGraph = new PingGraph();
            this.settingsToggleButton = new System.Windows.Forms.Button();
            this.serverLabel = SettingLabel("serverLabel", "Game server");
            this.serverTextBox = new System.Windows.Forms.TextBox();
            this.presetsButton = new System.Windows.Forms.Button();
            this.thresholdLabel = SettingLabel("thresholdLabel", "Threshold (ms)");
            this.thresholdNumeric = new System.Windows.Forms.NumericUpDown();
            this.intervalLabel = SettingLabel("intervalLabel", "Interval (s)");
            this.intervalNumeric = new System.Windows.Forms.NumericUpDown();
            this.failuresLabel = SettingLabel("failuresLabel", "Max failures");
            this.failuresNumeric = new System.Windows.Forms.NumericUpDown();
            this.marginLabel = SettingLabel("marginLabel", "Margin (ms)");
            this.marginNumeric = new System.Windows.Forms.NumericUpDown();
            this.linksLabel = SettingLabel("linksLabel", "Connections");
            this.linkEditor = new LinkListEditor();
            this.adapterTypesLabel = SettingLabel("adapterTypesLabel", "Also show");
            this.adapterTypesFlow = new System.Windows.Forms.FlowLayoutPanel();
            this.showVirtualMachineCheckBox = new System.Windows.Forms.CheckBox();
            this.showVpnCheckBox = new System.Windows.Forms.CheckBox();
            this.showBluetoothCheckBox = new System.Windows.Forms.CheckBox();
            this.showWifiDirectCheckBox = new System.Windows.Forms.CheckBox();
            this.showOtherCheckBox = new System.Windows.Forms.CheckBox();
            this.vpnLabel = SettingLabel("vpnLabel", "VPN");
            this.vpnModeCheckBox = new System.Windows.Forms.CheckBox();
            this.testAddressLabel = SettingLabel("testAddressLabel", "Test address");
            this.testAddressTextBox = new System.Windows.Forms.TextBox();
            this.startStopButton = new System.Windows.Forms.Button();
            this.logBox = new System.Windows.Forms.RichTextBox();
            this.toolTip = new System.Windows.Forms.ToolTip(this.components);
            ((System.ComponentModel.ISupportInitialize)(this.thresholdNumeric)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.intervalNumeric)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.failuresNumeric)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.marginNumeric)).BeginInit();
            this.rootLayout.SuspendLayout();
            this.headerLayout.SuspendLayout();
            this.heroSubFlow.SuspendLayout();
            this.settingsLayout.SuspendLayout();
            this.serverRow.SuspendLayout();
            this.adapterTypesFlow.SuspendLayout();
            this.SuspendLayout();
            //
            // rootLayout: one column, one row per section; the log row takes the leftover height.
            // It scrolls if the window is shorter than everything above the log.
            //
            this.rootLayout.AutoScroll = true;
            this.rootLayout.ColumnCount = 1;
            this.rootLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.rootLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            this.rootLayout.Padding = new System.Windows.Forms.Padding(16, 12, 16, 16);
            this.rootLayout.Name = "rootLayout";
            this.rootLayout.RowCount = 9;
            for (int i = 0; i < 8; i++)
            {
                this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            }
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.rootLayout.Controls.Add(this.headerLayout, 0, 0);
            this.rootLayout.Controls.Add(this.heroValueLabel, 0, 1);
            this.rootLayout.Controls.Add(this.heroSubFlow, 0, 2);
            this.rootLayout.Controls.Add(this.pingGraph, 0, 3);
            this.rootLayout.Controls.Add(this.cardsLayout, 0, 4);
            this.rootLayout.Controls.Add(this.settingsToggleButton, 0, 5);
            this.rootLayout.Controls.Add(this.settingsLayout, 0, 6);
            this.rootLayout.Controls.Add(this.startStopButton, 0, 7);
            this.rootLayout.Controls.Add(this.logBox, 0, 8);
            //
            // headerLayout: title | state pill | stats | options | mini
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
            this.headerLayout.Margin = new System.Windows.Forms.Padding(0, 0, 0, 4);
            this.headerLayout.Name = "headerLayout";
            this.headerLayout.Controls.Add(this.titleLabel, 0, 0);
            this.headerLayout.Controls.Add(this.statePill, 1, 0);
            this.headerLayout.Controls.Add(this.statsButton, 2, 0);
            this.headerLayout.Controls.Add(this.optionsButton, 3, 0);
            this.headerLayout.Controls.Add(this.miniButton, 4, 0);
            this.titleLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.titleLabel.AutoSize = true;
            this.titleLabel.Margin = new System.Windows.Forms.Padding(0);
            this.titleLabel.Name = "titleLabel";
            this.titleLabel.Text = "NetPulse";
            this.statePill.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this.statePill.AutoSize = true;
            this.statePill.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            this.statePill.Name = "statePill";
            this.statePill.Padding = new System.Windows.Forms.Padding(8, 3, 8, 3);
            this.statePill.Text = "IDLE";
            this.statsButton.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this.statsButton.AutoSize = true;
            this.statsButton.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            this.statsButton.Name = "statsButton";
            this.statsButton.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.statsButton.Text = "Stats";
            this.statsButton.Click += new System.EventHandler(this.StatsButton_Click);
            this.optionsButton.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this.optionsButton.AutoSize = true;
            this.optionsButton.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            this.optionsButton.Name = "optionsButton";
            this.optionsButton.Padding = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.optionsButton.Text = "Options";
            this.optionsButton.Click += new System.EventHandler(this.OptionsButton_Click);
            this.miniButton.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this.miniButton.AutoSize = true;
            this.miniButton.Margin = new System.Windows.Forms.Padding(0);
            this.miniButton.Name = "miniButton";
            this.miniButton.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.miniButton.Text = "⤡  Mini";
            this.miniButton.Click += new System.EventHandler(this.MiniButton_Click);
            //
            // Hero: the active link's ping, then a line about where traffic goes (and a way to
            // resume automatic switching after a manual pick).
            //
            this.heroValueLabel.AutoSize = true;
            this.heroValueLabel.Margin = new System.Windows.Forms.Padding(0, 6, 0, 0);
            this.heroValueLabel.Name = "heroValueLabel";
            this.heroValueLabel.Text = "— ms";
            this.heroSubFlow.AutoSize = true;
            this.heroSubFlow.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.heroSubFlow.Margin = new System.Windows.Forms.Padding(3, 0, 0, 10);
            this.heroSubFlow.Name = "heroSubFlow";
            this.heroSubFlow.WrapContents = true;
            this.heroSubFlow.Controls.Add(this.heroSubLabel);
            this.heroSubFlow.Controls.Add(this.resumeLink);
            this.heroSubLabel.AutoSize = true;
            this.heroSubLabel.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            this.heroSubLabel.Name = "heroSubLabel";
            this.heroSubLabel.Text = "Not monitoring";
            this.resumeLink.AutoSize = true;
            this.resumeLink.Margin = new System.Windows.Forms.Padding(0);
            this.resumeLink.Name = "resumeLink";
            this.resumeLink.Text = "Resume automatic switching";
            this.resumeLink.Visible = false;
            this.resumeLink.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.ResumeLink_LinkClicked);
            //
            // pingGraph
            //
            this.pingGraph.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right | System.Windows.Forms.AnchorStyles.Top;
            this.pingGraph.Margin = new System.Windows.Forms.Padding(0, 0, 0, 12);
            this.pingGraph.Name = "pingGraph";
            this.pingGraph.Size = new System.Drawing.Size(528, 120);
            //
            // cardsLayout: one card per connection, filled in by code.
            //
            this.cardsLayout.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right | System.Windows.Forms.AnchorStyles.Top;
            this.cardsLayout.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            this.cardsLayout.Name = "cardsLayout";
            this.cardsLayout.Size = new System.Drawing.Size(528, 92);
            //
            // settingsToggleButton
            //
            this.settingsToggleButton.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.settingsToggleButton.AutoSize = true;
            this.settingsToggleButton.Margin = new System.Windows.Forms.Padding(0, 0, 0, 4);
            this.settingsToggleButton.Name = "settingsToggleButton";
            this.settingsToggleButton.Text = "▾  Settings";
            this.settingsToggleButton.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.settingsToggleButton.Click += new System.EventHandler(this.SettingsToggleButton_Click);
            //
            // settingsLayout: label | input | label | input
            //
            this.settingsLayout.AutoSize = true;
            this.settingsLayout.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.settingsLayout.ColumnCount = 4;
            this.settingsLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.settingsLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.settingsLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.settingsLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.settingsLayout.RowCount = 7;
            for (int i = 0; i < 7; i++)
            {
                this.settingsLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            }
            this.settingsLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            this.settingsLayout.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            this.settingsLayout.Name = "settingsLayout";
            this.settingsLayout.Controls.Add(this.serverLabel, 0, 0);
            this.settingsLayout.Controls.Add(this.serverRow, 1, 0);
            this.settingsLayout.SetColumnSpan(this.serverRow, 3);
            this.settingsLayout.Controls.Add(this.thresholdLabel, 0, 1);
            this.settingsLayout.Controls.Add(this.thresholdNumeric, 1, 1);
            this.settingsLayout.Controls.Add(this.intervalLabel, 2, 1);
            this.settingsLayout.Controls.Add(this.intervalNumeric, 3, 1);
            this.settingsLayout.Controls.Add(this.failuresLabel, 0, 2);
            this.settingsLayout.Controls.Add(this.failuresNumeric, 1, 2);
            this.settingsLayout.Controls.Add(this.marginLabel, 2, 2);
            this.settingsLayout.Controls.Add(this.marginNumeric, 3, 2);
            this.settingsLayout.Controls.Add(this.linksLabel, 0, 3);
            this.settingsLayout.Controls.Add(this.linkEditor, 1, 3);
            this.settingsLayout.SetColumnSpan(this.linkEditor, 3);
            this.settingsLayout.Controls.Add(this.adapterTypesLabel, 0, 4);
            this.settingsLayout.Controls.Add(this.adapterTypesFlow, 1, 4);
            this.settingsLayout.SetColumnSpan(this.adapterTypesFlow, 3);
            this.settingsLayout.Controls.Add(this.vpnLabel, 0, 5);
            this.settingsLayout.Controls.Add(this.vpnModeCheckBox, 1, 5);
            this.settingsLayout.SetColumnSpan(this.vpnModeCheckBox, 3);
            this.settingsLayout.Controls.Add(this.testAddressLabel, 0, 6);
            this.settingsLayout.Controls.Add(this.testAddressTextBox, 1, 6);
            this.settingsLayout.SetColumnSpan(this.testAddressTextBox, 3);
            this.linksLabel.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Top;
            this.linksLabel.Margin = new System.Windows.Forms.Padding(0, 8, 10, 4);
            this.adapterTypesLabel.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Top;
            this.adapterTypesLabel.Margin = new System.Windows.Forms.Padding(0, 6, 10, 4);
            //
            // serverRow: server text box | presets button
            //
            this.serverRow.AutoSize = true;
            this.serverRow.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.serverRow.ColumnCount = 2;
            this.serverRow.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.serverRow.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.serverRow.RowCount = 1;
            this.serverRow.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.serverRow.Dock = System.Windows.Forms.DockStyle.Fill;
            this.serverRow.Margin = new System.Windows.Forms.Padding(0);
            this.serverRow.Name = "serverRow";
            this.serverRow.Controls.Add(this.serverTextBox, 0, 0);
            this.serverRow.Controls.Add(this.presetsButton, 1, 0);
            this.serverTextBox.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.serverTextBox.Margin = new System.Windows.Forms.Padding(0, 4, 6, 4);
            this.serverTextBox.Name = "serverTextBox";
            this.serverTextBox.Text = "ping-naw.ds.on.epicgames.com";
            this.presetsButton.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.presetsButton.AutoSize = true;
            this.presetsButton.Margin = new System.Windows.Forms.Padding(0, 3, 0, 3);
            this.presetsButton.Name = "presetsButton";
            this.presetsButton.Text = "Presets ▾";
            this.presetsButton.Click += new System.EventHandler(this.PresetsButton_Click);
            //
            // Numbers
            //
            this.thresholdNumeric.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.thresholdNumeric.Margin = new System.Windows.Forms.Padding(0, 4, 16, 4);
            this.thresholdNumeric.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
            this.thresholdNumeric.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.thresholdNumeric.Name = "thresholdNumeric";
            this.thresholdNumeric.Value = new decimal(new int[] { 50, 0, 0, 0 });
            this.intervalNumeric.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.intervalNumeric.DecimalPlaces = 2;
            this.intervalNumeric.Increment = new decimal(new int[] { 25, 0, 0, 131072 });
            this.intervalNumeric.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.intervalNumeric.Maximum = new decimal(new int[] { 60, 0, 0, 0 });
            this.intervalNumeric.Minimum = new decimal(new int[] { 25, 0, 0, 131072 });
            this.intervalNumeric.Name = "intervalNumeric";
            this.intervalNumeric.Value = new decimal(new int[] { 1, 0, 0, 0 });
            this.failuresNumeric.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.failuresNumeric.Margin = new System.Windows.Forms.Padding(0, 4, 16, 4);
            this.failuresNumeric.Maximum = new decimal(new int[] { 10, 0, 0, 0 });
            this.failuresNumeric.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.failuresNumeric.Name = "failuresNumeric";
            this.failuresNumeric.Value = new decimal(new int[] { 3, 0, 0, 0 });
            this.marginNumeric.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.marginNumeric.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.marginNumeric.Maximum = new decimal(new int[] { 500, 0, 0, 0 });
            this.marginNumeric.Name = "marginNumeric";
            this.marginNumeric.Value = new decimal(new int[] { 10, 0, 0, 0 });
            //
            // linkEditor
            //
            this.linkEditor.Dock = System.Windows.Forms.DockStyle.Fill;
            this.linkEditor.Name = "linkEditor";
            this.linkEditor.LinksChanged += new System.EventHandler(this.LinkEditor_LinksChanged);
            //
            // adapterTypesFlow: one checkbox per kind of non-hardware adapter
            //
            this.adapterTypesFlow.AutoSize = true;
            this.adapterTypesFlow.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.adapterTypesFlow.Controls.Add(this.showVirtualMachineCheckBox);
            this.adapterTypesFlow.Controls.Add(this.showVpnCheckBox);
            this.adapterTypesFlow.Controls.Add(this.showBluetoothCheckBox);
            this.adapterTypesFlow.Controls.Add(this.showWifiDirectCheckBox);
            this.adapterTypesFlow.Controls.Add(this.showOtherCheckBox);
            this.adapterTypesFlow.Dock = System.Windows.Forms.DockStyle.Fill;
            this.adapterTypesFlow.Margin = new System.Windows.Forms.Padding(0, 2, 0, 4);
            this.adapterTypesFlow.Name = "adapterTypesFlow";
            this.adapterTypesFlow.WrapContents = true;
            foreach (var (checkBox, name, text) in new[]
            {
                (this.showVirtualMachineCheckBox, "showVirtualMachineCheckBox", "Virtual machine"),
                (this.showVpnCheckBox, "showVpnCheckBox", "VPN"),
                (this.showBluetoothCheckBox, "showBluetoothCheckBox", "Bluetooth"),
                (this.showWifiDirectCheckBox, "showWifiDirectCheckBox", "Wi-Fi Direct"),
                (this.showOtherCheckBox, "showOtherCheckBox", "Other")
            })
            {
                checkBox.AutoSize = true;
                checkBox.Margin = new System.Windows.Forms.Padding(0, 2, 14, 2);
                checkBox.Name = name;
                checkBox.Text = text;
                checkBox.CheckedChanged += new System.EventHandler(this.AdapterTypeCheckBox_CheckedChanged);
            }
            //
            // VPN mode
            //
            this.vpnModeCheckBox.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.vpnModeCheckBox.AutoSize = true;
            this.vpnModeCheckBox.Margin = new System.Windows.Forms.Padding(0, 2, 0, 4);
            this.vpnModeCheckBox.Name = "vpnModeCheckBox";
            this.vpnModeCheckBox.Text = "VPN mode: keep the VPN on whichever connection is faster";
            this.vpnModeCheckBox.CheckedChanged += new System.EventHandler(this.VpnModeCheckBox_CheckedChanged);
            this.testAddressTextBox.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.testAddressTextBox.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.testAddressTextBox.Name = "testAddressTextBox";
            this.testAddressTextBox.PlaceholderText = "1.1.1.1";
            //
            // startStopButton
            //
            this.startStopButton.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right | System.Windows.Forms.AnchorStyles.Top;
            this.startStopButton.Margin = new System.Windows.Forms.Padding(0, 0, 0, 12);
            this.startStopButton.Name = "startStopButton";
            this.startStopButton.Size = new System.Drawing.Size(528, 40);
            this.startStopButton.Text = "Start monitoring";
            this.startStopButton.Click += new System.EventHandler(this.StartStopButton_Click);
            //
            // logBox
            //
            this.logBox.Dock = System.Windows.Forms.DockStyle.Fill;
            this.logBox.Margin = new System.Windows.Forms.Padding(0);
            this.logBox.MinimumSize = new System.Drawing.Size(0, 80);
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
            this.ClientSize = new System.Drawing.Size(600, 820);
            this.MinimumSize = new System.Drawing.Size(520, 560);
            this.Controls.Add(this.rootLayout);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;
            this.Name = "Form1";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "NetPulse";
            this.Load += new System.EventHandler(this.Form1_Load);
            ((System.ComponentModel.ISupportInitialize)(this.thresholdNumeric)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.intervalNumeric)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.failuresNumeric)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.marginNumeric)).EndInit();
            this.adapterTypesFlow.ResumeLayout(false);
            this.adapterTypesFlow.PerformLayout();
            this.serverRow.ResumeLayout(false);
            this.serverRow.PerformLayout();
            this.settingsLayout.ResumeLayout(false);
            this.settingsLayout.PerformLayout();
            this.heroSubFlow.ResumeLayout(false);
            this.heroSubFlow.PerformLayout();
            this.headerLayout.ResumeLayout(false);
            this.headerLayout.PerformLayout();
            this.rootLayout.ResumeLayout(false);
            this.rootLayout.PerformLayout();
            this.ResumeLayout(false);
        }
    }
}
