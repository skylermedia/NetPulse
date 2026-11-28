#nullable disable

namespace NetPulse
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        // Layout containers
        private System.Windows.Forms.TableLayoutPanel rootLayout;
        private System.Windows.Forms.TableLayoutPanel headerLayout;
        private System.Windows.Forms.TableLayoutPanel cardsLayout;
        private System.Windows.Forms.TableLayoutPanel settingsLayout;

        // Header
        private System.Windows.Forms.Label titleLabel;
        private System.Windows.Forms.Label statePill;
        private System.Windows.Forms.Button miniButton;

        // Live status
        private System.Windows.Forms.Label heroValueLabel;
        private System.Windows.Forms.Label heroSubLabel;
        private PingGraph pingGraph;
        private LinkCard ethernetCard;
        private LinkCard wifiCard;

        // Settings
        private System.Windows.Forms.Button settingsToggleButton;
        private System.Windows.Forms.Label serverLabel;
        private System.Windows.Forms.TextBox serverTextBox;
        private System.Windows.Forms.Label thresholdLabel;
        private System.Windows.Forms.NumericUpDown thresholdNumeric;
        private System.Windows.Forms.Label intervalLabel;
        private System.Windows.Forms.NumericUpDown intervalNumeric;
        private System.Windows.Forms.Label failuresLabel;
        private System.Windows.Forms.NumericUpDown failuresNumeric;
        private System.Windows.Forms.Label primaryLabel;
        private System.Windows.Forms.ComboBox primaryComboBox;
        private System.Windows.Forms.Label ethernetLabel;
        private System.Windows.Forms.ComboBox ethernetComboBox;
        private System.Windows.Forms.Label wifiLabel;
        private System.Windows.Forms.ComboBox wifiComboBox;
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
        private System.Windows.Forms.Label marginLabel;
        private System.Windows.Forms.NumericUpDown marginNumeric;

        // Actions + log
        private System.Windows.Forms.Button startStopButton;
        private System.Windows.Forms.RichTextBox logBox;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                components?.Dispose();
                trayIcon?.Dispose();
                miniWidget?.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.rootLayout = new System.Windows.Forms.TableLayoutPanel();
            this.headerLayout = new System.Windows.Forms.TableLayoutPanel();
            this.cardsLayout = new System.Windows.Forms.TableLayoutPanel();
            this.settingsLayout = new System.Windows.Forms.TableLayoutPanel();
            this.titleLabel = new System.Windows.Forms.Label();
            this.statePill = new System.Windows.Forms.Label();
            this.miniButton = new System.Windows.Forms.Button();
            this.heroValueLabel = new System.Windows.Forms.Label();
            this.heroSubLabel = new System.Windows.Forms.Label();
            this.pingGraph = new PingGraph();
            this.ethernetCard = new LinkCard();
            this.wifiCard = new LinkCard();
            this.settingsToggleButton = new System.Windows.Forms.Button();
            this.serverLabel = new System.Windows.Forms.Label();
            this.serverTextBox = new System.Windows.Forms.TextBox();
            this.thresholdLabel = new System.Windows.Forms.Label();
            this.thresholdNumeric = new System.Windows.Forms.NumericUpDown();
            this.intervalLabel = new System.Windows.Forms.Label();
            this.intervalNumeric = new System.Windows.Forms.NumericUpDown();
            this.failuresLabel = new System.Windows.Forms.Label();
            this.failuresNumeric = new System.Windows.Forms.NumericUpDown();
            this.primaryLabel = new System.Windows.Forms.Label();
            this.primaryComboBox = new System.Windows.Forms.ComboBox();
            this.ethernetLabel = new System.Windows.Forms.Label();
            this.ethernetComboBox = new System.Windows.Forms.ComboBox();
            this.wifiLabel = new System.Windows.Forms.Label();
            this.wifiComboBox = new System.Windows.Forms.ComboBox();
            this.adapterTypesLabel = new System.Windows.Forms.Label();
            this.adapterTypesFlow = new System.Windows.Forms.FlowLayoutPanel();
            this.showVirtualMachineCheckBox = new System.Windows.Forms.CheckBox();
            this.showVpnCheckBox = new System.Windows.Forms.CheckBox();
            this.showBluetoothCheckBox = new System.Windows.Forms.CheckBox();
            this.showWifiDirectCheckBox = new System.Windows.Forms.CheckBox();
            this.showOtherCheckBox = new System.Windows.Forms.CheckBox();
            this.vpnLabel = new System.Windows.Forms.Label();
            this.vpnModeCheckBox = new System.Windows.Forms.CheckBox();
            this.testAddressLabel = new System.Windows.Forms.Label();
            this.testAddressTextBox = new System.Windows.Forms.TextBox();
            this.marginLabel = new System.Windows.Forms.Label();
            this.marginNumeric = new System.Windows.Forms.NumericUpDown();
            this.startStopButton = new System.Windows.Forms.Button();
            this.logBox = new System.Windows.Forms.RichTextBox();
            ((System.ComponentModel.ISupportInitialize)(this.thresholdNumeric)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.intervalNumeric)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.failuresNumeric)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.marginNumeric)).BeginInit();
            this.rootLayout.SuspendLayout();
            this.headerLayout.SuspendLayout();
            this.cardsLayout.SuspendLayout();
            this.settingsLayout.SuspendLayout();
            this.adapterTypesFlow.SuspendLayout();
            this.SuspendLayout();
            //
            // rootLayout: one column, one row per section; the log row takes the leftover height.
            //
            this.rootLayout.ColumnCount = 1;
            this.rootLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.rootLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            this.rootLayout.Padding = new System.Windows.Forms.Padding(16, 12, 16, 16);
            this.rootLayout.Name = "rootLayout";
            this.rootLayout.RowCount = 9;
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.rootLayout.Controls.Add(this.headerLayout, 0, 0);
            this.rootLayout.Controls.Add(this.heroValueLabel, 0, 1);
            this.rootLayout.Controls.Add(this.heroSubLabel, 0, 2);
            this.rootLayout.Controls.Add(this.pingGraph, 0, 3);
            this.rootLayout.Controls.Add(this.cardsLayout, 0, 4);
            this.rootLayout.Controls.Add(this.settingsToggleButton, 0, 5);
            this.rootLayout.Controls.Add(this.settingsLayout, 0, 6);
            this.rootLayout.Controls.Add(this.startStopButton, 0, 7);
            this.rootLayout.Controls.Add(this.logBox, 0, 8);
            //
            // headerLayout: title | state pill | mini button
            //
            this.headerLayout.AutoSize = true;
            this.headerLayout.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.headerLayout.ColumnCount = 3;
            this.headerLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.headerLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.headerLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
            this.headerLayout.RowCount = 1;
            this.headerLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.headerLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            this.headerLayout.Margin = new System.Windows.Forms.Padding(0, 0, 0, 4);
            this.headerLayout.Name = "headerLayout";
            this.headerLayout.Controls.Add(this.titleLabel, 0, 0);
            this.headerLayout.Controls.Add(this.statePill, 1, 0);
            this.headerLayout.Controls.Add(this.miniButton, 2, 0);
            //
            // titleLabel
            //
            this.titleLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.titleLabel.AutoSize = true;
            this.titleLabel.Margin = new System.Windows.Forms.Padding(0);
            this.titleLabel.Name = "titleLabel";
            this.titleLabel.Text = "NetPulse";
            //
            // statePill
            //
            this.statePill.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this.statePill.AutoSize = true;
            this.statePill.Margin = new System.Windows.Forms.Padding(0, 0, 8, 0);
            this.statePill.Name = "statePill";
            this.statePill.Padding = new System.Windows.Forms.Padding(8, 3, 8, 3);
            this.statePill.Text = "IDLE";
            //
            // miniButton
            //
            this.miniButton.Anchor = System.Windows.Forms.AnchorStyles.Right;
            this.miniButton.AutoSize = true;
            this.miniButton.Margin = new System.Windows.Forms.Padding(0);
            this.miniButton.Name = "miniButton";
            this.miniButton.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.miniButton.Text = "⤡  Mini";
            this.miniButton.TabIndex = 0;
            this.miniButton.Click += new System.EventHandler(this.MiniButton_Click);
            //
            // heroValueLabel
            //
            this.heroValueLabel.AutoSize = true;
            this.heroValueLabel.Margin = new System.Windows.Forms.Padding(0, 6, 0, 0);
            this.heroValueLabel.Name = "heroValueLabel";
            this.heroValueLabel.Text = "— ms";
            //
            // heroSubLabel
            //
            this.heroSubLabel.AutoSize = true;
            this.heroSubLabel.Margin = new System.Windows.Forms.Padding(3, 0, 0, 10);
            this.heroSubLabel.Name = "heroSubLabel";
            this.heroSubLabel.Text = "Not monitoring";
            //
            // pingGraph
            //
            this.pingGraph.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right | System.Windows.Forms.AnchorStyles.Top;
            this.pingGraph.Margin = new System.Windows.Forms.Padding(0, 0, 0, 12);
            this.pingGraph.Name = "pingGraph";
            this.pingGraph.Size = new System.Drawing.Size(528, 120);
            //
            // cardsLayout: Ethernet card | Wi-Fi card
            //
            this.cardsLayout.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right | System.Windows.Forms.AnchorStyles.Top;
            this.cardsLayout.ColumnCount = 2;
            this.cardsLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.cardsLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.cardsLayout.RowCount = 1;
            this.cardsLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.cardsLayout.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            this.cardsLayout.Name = "cardsLayout";
            this.cardsLayout.Size = new System.Drawing.Size(528, 92);
            this.cardsLayout.Controls.Add(this.ethernetCard, 0, 0);
            this.cardsLayout.Controls.Add(this.wifiCard, 1, 0);
            //
            // ethernetCard / wifiCard
            //
            this.ethernetCard.Dock = System.Windows.Forms.DockStyle.Fill;
            this.ethernetCard.Margin = new System.Windows.Forms.Padding(0, 0, 6, 0);
            this.ethernetCard.Name = "ethernetCard";
            this.wifiCard.Dock = System.Windows.Forms.DockStyle.Fill;
            this.wifiCard.Margin = new System.Windows.Forms.Padding(6, 0, 0, 0);
            this.wifiCard.Name = "wifiCard";
            //
            // settingsToggleButton
            //
            this.settingsToggleButton.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.settingsToggleButton.AutoSize = true;
            this.settingsToggleButton.Margin = new System.Windows.Forms.Padding(0, 0, 0, 4);
            this.settingsToggleButton.Name = "settingsToggleButton";
            this.settingsToggleButton.TabIndex = 1;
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
            this.settingsLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.settingsLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.settingsLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.settingsLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.settingsLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.settingsLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.settingsLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.settingsLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            this.settingsLayout.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
            this.settingsLayout.Name = "settingsLayout";
            this.settingsLayout.Controls.Add(this.serverLabel, 0, 0);
            this.settingsLayout.Controls.Add(this.serverTextBox, 1, 0);
            this.settingsLayout.SetColumnSpan(this.serverTextBox, 3);
            this.settingsLayout.Controls.Add(this.thresholdLabel, 0, 1);
            this.settingsLayout.Controls.Add(this.thresholdNumeric, 1, 1);
            this.settingsLayout.Controls.Add(this.intervalLabel, 2, 1);
            this.settingsLayout.Controls.Add(this.intervalNumeric, 3, 1);
            this.settingsLayout.Controls.Add(this.failuresLabel, 0, 2);
            this.settingsLayout.Controls.Add(this.failuresNumeric, 1, 2);
            this.settingsLayout.Controls.Add(this.primaryLabel, 2, 2);
            this.settingsLayout.Controls.Add(this.primaryComboBox, 3, 2);
            this.settingsLayout.Controls.Add(this.ethernetLabel, 0, 3);
            this.settingsLayout.Controls.Add(this.ethernetComboBox, 1, 3);
            this.settingsLayout.Controls.Add(this.wifiLabel, 2, 3);
            this.settingsLayout.Controls.Add(this.wifiComboBox, 3, 3);
            this.settingsLayout.Controls.Add(this.adapterTypesLabel, 0, 4);
            this.settingsLayout.Controls.Add(this.adapterTypesFlow, 1, 4);
            this.settingsLayout.SetColumnSpan(this.adapterTypesFlow, 3);
            this.settingsLayout.Controls.Add(this.vpnLabel, 0, 5);
            this.settingsLayout.Controls.Add(this.vpnModeCheckBox, 1, 5);
            this.settingsLayout.SetColumnSpan(this.vpnModeCheckBox, 3);
            this.settingsLayout.Controls.Add(this.testAddressLabel, 0, 6);
            this.settingsLayout.Controls.Add(this.testAddressTextBox, 1, 6);
            this.settingsLayout.Controls.Add(this.marginLabel, 2, 6);
            this.settingsLayout.Controls.Add(this.marginNumeric, 3, 6);
            //
            // Settings labels
            //
            this.serverLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.serverLabel.AutoSize = true;
            this.serverLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.serverLabel.Name = "serverLabel";
            this.serverLabel.Text = "Game server";
            this.thresholdLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.thresholdLabel.AutoSize = true;
            this.thresholdLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.thresholdLabel.Name = "thresholdLabel";
            this.thresholdLabel.Text = "Threshold (ms)";
            this.intervalLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.intervalLabel.AutoSize = true;
            this.intervalLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.intervalLabel.Name = "intervalLabel";
            this.intervalLabel.Text = "Interval (s)";
            this.failuresLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.failuresLabel.AutoSize = true;
            this.failuresLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.failuresLabel.Name = "failuresLabel";
            this.failuresLabel.Text = "Max failures";
            this.primaryLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.primaryLabel.AutoSize = true;
            this.primaryLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.primaryLabel.Name = "primaryLabel";
            this.primaryLabel.Text = "Primary link";
            this.ethernetLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.ethernetLabel.AutoSize = true;
            this.ethernetLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.ethernetLabel.Name = "ethernetLabel";
            this.ethernetLabel.Text = "Ethernet";
            this.wifiLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.wifiLabel.AutoSize = true;
            this.wifiLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.wifiLabel.Name = "wifiLabel";
            this.wifiLabel.Text = "Wi-Fi";
            //
            // serverTextBox
            //
            this.serverTextBox.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.serverTextBox.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.serverTextBox.Name = "serverTextBox";
            this.serverTextBox.TabIndex = 2;
            this.serverTextBox.Text = "ping-naw.ds.on.epicgames.com";
            //
            // thresholdNumeric
            //
            this.thresholdNumeric.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.thresholdNumeric.Margin = new System.Windows.Forms.Padding(0, 4, 16, 4);
            this.thresholdNumeric.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
            this.thresholdNumeric.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.thresholdNumeric.Name = "thresholdNumeric";
            this.thresholdNumeric.TabIndex = 3;
            this.thresholdNumeric.Value = new decimal(new int[] { 50, 0, 0, 0 });
            //
            // intervalNumeric
            //
            this.intervalNumeric.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.intervalNumeric.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.intervalNumeric.Maximum = new decimal(new int[] { 60, 0, 0, 0 });
            this.intervalNumeric.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.intervalNumeric.Name = "intervalNumeric";
            this.intervalNumeric.TabIndex = 4;
            this.intervalNumeric.Value = new decimal(new int[] { 1, 0, 0, 0 });
            //
            // failuresNumeric
            //
            this.failuresNumeric.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.failuresNumeric.Margin = new System.Windows.Forms.Padding(0, 4, 16, 4);
            this.failuresNumeric.Maximum = new decimal(new int[] { 10, 0, 0, 0 });
            this.failuresNumeric.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.failuresNumeric.Name = "failuresNumeric";
            this.failuresNumeric.TabIndex = 5;
            this.failuresNumeric.Value = new decimal(new int[] { 3, 0, 0, 0 });
            //
            // primaryComboBox
            //
            this.primaryComboBox.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.primaryComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.primaryComboBox.Items.AddRange(new object[] { "Ethernet", "Wi-Fi" });
            this.primaryComboBox.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.primaryComboBox.Name = "primaryComboBox";
            this.primaryComboBox.SelectedIndex = 0;
            this.primaryComboBox.TabIndex = 6;
            this.primaryComboBox.SelectedIndexChanged += new System.EventHandler(this.SelectionChanged);
            //
            // ethernetComboBox
            //
            this.ethernetComboBox.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.ethernetComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.ethernetComboBox.DropDownWidth = 320;
            this.ethernetComboBox.Margin = new System.Windows.Forms.Padding(0, 4, 16, 4);
            this.ethernetComboBox.Name = "ethernetComboBox";
            this.ethernetComboBox.TabIndex = 7;
            this.ethernetComboBox.SelectedIndexChanged += new System.EventHandler(this.SelectionChanged);
            //
            // wifiComboBox
            //
            this.wifiComboBox.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.wifiComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.wifiComboBox.DropDownWidth = 320;
            this.wifiComboBox.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.wifiComboBox.Name = "wifiComboBox";
            this.wifiComboBox.TabIndex = 8;
            this.wifiComboBox.SelectedIndexChanged += new System.EventHandler(this.SelectionChanged);
            //
            // adapterTypesLabel
            //
            this.adapterTypesLabel.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Top;
            this.adapterTypesLabel.AutoSize = true;
            this.adapterTypesLabel.Margin = new System.Windows.Forms.Padding(0, 6, 10, 4);
            this.adapterTypesLabel.Name = "adapterTypesLabel";
            this.adapterTypesLabel.Text = "Also show";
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
            this.adapterTypesFlow.TabIndex = 9;
            this.adapterTypesFlow.WrapContents = true;
            //
            // showVirtualMachineCheckBox
            //
            this.showVirtualMachineCheckBox.AutoSize = true;
            this.showVirtualMachineCheckBox.Margin = new System.Windows.Forms.Padding(0, 2, 14, 2);
            this.showVirtualMachineCheckBox.Name = "showVirtualMachineCheckBox";
            this.showVirtualMachineCheckBox.TabIndex = 0;
            this.showVirtualMachineCheckBox.Text = "Virtual machine";
            this.showVirtualMachineCheckBox.CheckedChanged += new System.EventHandler(this.AdapterTypeCheckBox_CheckedChanged);
            //
            // showVpnCheckBox
            //
            this.showVpnCheckBox.AutoSize = true;
            this.showVpnCheckBox.Margin = new System.Windows.Forms.Padding(0, 2, 14, 2);
            this.showVpnCheckBox.Name = "showVpnCheckBox";
            this.showVpnCheckBox.TabIndex = 1;
            this.showVpnCheckBox.Text = "VPN";
            this.showVpnCheckBox.CheckedChanged += new System.EventHandler(this.AdapterTypeCheckBox_CheckedChanged);
            //
            // showBluetoothCheckBox
            //
            this.showBluetoothCheckBox.AutoSize = true;
            this.showBluetoothCheckBox.Margin = new System.Windows.Forms.Padding(0, 2, 14, 2);
            this.showBluetoothCheckBox.Name = "showBluetoothCheckBox";
            this.showBluetoothCheckBox.TabIndex = 2;
            this.showBluetoothCheckBox.Text = "Bluetooth";
            this.showBluetoothCheckBox.CheckedChanged += new System.EventHandler(this.AdapterTypeCheckBox_CheckedChanged);
            //
            // showWifiDirectCheckBox
            //
            this.showWifiDirectCheckBox.AutoSize = true;
            this.showWifiDirectCheckBox.Margin = new System.Windows.Forms.Padding(0, 2, 14, 2);
            this.showWifiDirectCheckBox.Name = "showWifiDirectCheckBox";
            this.showWifiDirectCheckBox.TabIndex = 3;
            this.showWifiDirectCheckBox.Text = "Wi-Fi Direct";
            this.showWifiDirectCheckBox.CheckedChanged += new System.EventHandler(this.AdapterTypeCheckBox_CheckedChanged);
            //
            // showOtherCheckBox
            //
            this.showOtherCheckBox.AutoSize = true;
            this.showOtherCheckBox.Margin = new System.Windows.Forms.Padding(0, 2, 0, 2);
            this.showOtherCheckBox.Name = "showOtherCheckBox";
            this.showOtherCheckBox.TabIndex = 4;
            this.showOtherCheckBox.Text = "Other";
            this.showOtherCheckBox.CheckedChanged += new System.EventHandler(this.AdapterTypeCheckBox_CheckedChanged);
            //
            // vpnLabel
            //
            this.vpnLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.vpnLabel.AutoSize = true;
            this.vpnLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.vpnLabel.Name = "vpnLabel";
            this.vpnLabel.Text = "VPN";
            //
            // vpnModeCheckBox
            //
            this.vpnModeCheckBox.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.vpnModeCheckBox.AutoSize = true;
            this.vpnModeCheckBox.Margin = new System.Windows.Forms.Padding(0, 2, 0, 4);
            this.vpnModeCheckBox.Name = "vpnModeCheckBox";
            this.vpnModeCheckBox.TabIndex = 10;
            this.vpnModeCheckBox.Text = "VPN mode: keep the VPN on whichever link is faster";
            this.vpnModeCheckBox.CheckedChanged += new System.EventHandler(this.VpnModeCheckBox_CheckedChanged);
            //
            // testAddressLabel
            //
            this.testAddressLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.testAddressLabel.AutoSize = true;
            this.testAddressLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.testAddressLabel.Name = "testAddressLabel";
            this.testAddressLabel.Text = "Test address";
            //
            // testAddressTextBox
            //
            this.testAddressTextBox.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.testAddressTextBox.Margin = new System.Windows.Forms.Padding(0, 4, 16, 4);
            this.testAddressTextBox.Name = "testAddressTextBox";
            this.testAddressTextBox.PlaceholderText = "1.1.1.1";
            this.testAddressTextBox.TabIndex = 11;
            //
            // marginLabel
            //
            this.marginLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.marginLabel.AutoSize = true;
            this.marginLabel.Margin = new System.Windows.Forms.Padding(0, 4, 10, 4);
            this.marginLabel.Name = "marginLabel";
            this.marginLabel.Text = "Margin (ms)";
            //
            // marginNumeric
            //
            this.marginNumeric.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.marginNumeric.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.marginNumeric.Maximum = new decimal(new int[] { 500, 0, 0, 0 });
            this.marginNumeric.Name = "marginNumeric";
            this.marginNumeric.TabIndex = 12;
            this.marginNumeric.Value = new decimal(new int[] { 10, 0, 0, 0 });
            //
            // startStopButton
            //
            this.startStopButton.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right | System.Windows.Forms.AnchorStyles.Top;
            this.startStopButton.Margin = new System.Windows.Forms.Padding(0, 0, 0, 12);
            this.startStopButton.Name = "startStopButton";
            this.startStopButton.Size = new System.Drawing.Size(528, 40);
            this.startStopButton.TabIndex = 13;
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
            this.logBox.TabIndex = 14;
            this.logBox.TabStop = false;
            this.logBox.Text = "";
            //
            // Form1
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.ClientSize = new System.Drawing.Size(560, 760);
            this.MinimumSize = new System.Drawing.Size(500, 560);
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
            this.settingsLayout.ResumeLayout(false);
            this.settingsLayout.PerformLayout();
            this.cardsLayout.ResumeLayout(false);
            this.headerLayout.ResumeLayout(false);
            this.headerLayout.PerformLayout();
            this.rootLayout.ResumeLayout(false);
            this.rootLayout.PerformLayout();
            this.ResumeLayout(false);
        }
    }
}
