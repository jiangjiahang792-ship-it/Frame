namespace TDJS_Vision.Node._3_Detection.QRScan
{
    partial class NodeParamFormQRScan
    {
        /// <summary>设计器组件容器。</summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>释放窗体及识别资源。</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing) { ReleaseImageResources(); components?.Dispose(); }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>初始化窗体控件。</summary>
        private void InitializeComponent()
        {
            this.panelSettings = new System.Windows.Forms.Panel();
            this.groupBoxRecognition = new System.Windows.Forms.GroupBox();
            this.numericUpDownTimeout = new System.Windows.Forms.NumericUpDown();
            this.labelTimeout = new System.Windows.Forms.Label();
            this.comboBoxCodeType = new System.Windows.Forms.ComboBox();
            this.labelCodeType = new System.Windows.Forms.Label();
            this.groupBoxRegion = new System.Windows.Forms.GroupBox();
            this.buttonConfirmRoi = new System.Windows.Forms.Button();
            this.buttonDrawRoi = new System.Windows.Forms.Button();
            this.nodeSubscriptionPositionCorrection = new TDJS_Vision.Node.NodeSubscription();
            this.checkBoxUsePositionCorrection = new System.Windows.Forms.CheckBox();
            this.checkBoxEnableDetectionRegion = new System.Windows.Forms.CheckBox();
            this.groupBoxInput = new System.Windows.Forms.GroupBox();
            this.nodeSubscription1 = new TDJS_Vision.Node.NodeSubscription();
            this.panelCommands = new System.Windows.Forms.Panel();
            this.buttonSave = new System.Windows.Forms.Button();
            this.buttonRun = new System.Windows.Forms.Button();
            this.buttonRefresh = new System.Windows.Forms.Button();
            this.showImageControl1 = new TDJS_Vision.Forms.DispShowImage.ShowImageControl();
            this.panelSettings.SuspendLayout();
            this.groupBoxRecognition.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDownTimeout)).BeginInit();
            this.groupBoxRegion.SuspendLayout();
            this.groupBoxInput.SuspendLayout();
            this.panelCommands.SuspendLayout();
            this.SuspendLayout();
            // panelSettings
            this.panelSettings.Controls.Add(this.groupBoxRecognition);
            this.panelSettings.Controls.Add(this.groupBoxRegion);
            this.panelSettings.Controls.Add(this.groupBoxInput);
            this.panelSettings.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
            this.panelSettings.Location = new System.Drawing.Point(2, 32);
            this.panelSettings.Name = "panelSettings";
            this.panelSettings.Padding = new System.Windows.Forms.Padding(12);
            this.panelSettings.Size = new System.Drawing.Size(310, 616);
            this.panelSettings.TabIndex = 0;
            // groupBoxRecognition
            this.groupBoxRecognition.Controls.Add(this.numericUpDownTimeout);
            this.groupBoxRecognition.Controls.Add(this.labelTimeout);
            this.groupBoxRecognition.Controls.Add(this.comboBoxCodeType);
            this.groupBoxRecognition.Controls.Add(this.labelCodeType);
            this.groupBoxRecognition.Location = new System.Drawing.Point(12, 366);
            this.groupBoxRecognition.Name = "groupBoxRecognition";
            this.groupBoxRecognition.Size = new System.Drawing.Size(286, 116);
            this.groupBoxRecognition.TabIndex = 2;
            this.groupBoxRecognition.TabStop = false;
            this.groupBoxRecognition.Text = "识别设置";
            // numericUpDownTimeout
            this.numericUpDownTimeout.Location = new System.Drawing.Point(104, 72);
            this.numericUpDownTimeout.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
            this.numericUpDownTimeout.Minimum = new decimal(new int[] { 100, 0, 0, 0 });
            this.numericUpDownTimeout.Name = "numericUpDownTimeout";
            this.numericUpDownTimeout.Size = new System.Drawing.Size(160, 25);
            this.numericUpDownTimeout.TabIndex = 3;
            this.numericUpDownTimeout.Value = new decimal(new int[] { 1000, 0, 0, 0 });
            // labelTimeout
            this.labelTimeout.AutoSize = true;
            this.labelTimeout.Location = new System.Drawing.Point(16, 76);
            this.labelTimeout.Name = "labelTimeout";
            this.labelTimeout.Size = new System.Drawing.Size(82, 15);
            this.labelTimeout.TabIndex = 2;
            this.labelTimeout.Text = "超时(毫秒)";
            // comboBoxCodeType
            this.comboBoxCodeType.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBoxCodeType.FormattingEnabled = true;
            this.comboBoxCodeType.Location = new System.Drawing.Point(104, 30);
            this.comboBoxCodeType.Name = "comboBoxCodeType";
            this.comboBoxCodeType.Size = new System.Drawing.Size(160, 23);
            this.comboBoxCodeType.TabIndex = 1;
            // labelCodeType
            this.labelCodeType.AutoSize = true;
            this.labelCodeType.Location = new System.Drawing.Point(16, 34);
            this.labelCodeType.Name = "labelCodeType";
            this.labelCodeType.Size = new System.Drawing.Size(67, 15);
            this.labelCodeType.TabIndex = 0;
            this.labelCodeType.Text = "条码类型";
            // groupBoxRegion
            this.groupBoxRegion.Controls.Add(this.buttonConfirmRoi);
            this.groupBoxRegion.Controls.Add(this.buttonDrawRoi);
            this.groupBoxRegion.Controls.Add(this.nodeSubscriptionPositionCorrection);
            this.groupBoxRegion.Controls.Add(this.checkBoxUsePositionCorrection);
            this.groupBoxRegion.Controls.Add(this.checkBoxEnableDetectionRegion);
            this.groupBoxRegion.Location = new System.Drawing.Point(12, 108);
            this.groupBoxRegion.Name = "groupBoxRegion";
            this.groupBoxRegion.Size = new System.Drawing.Size(286, 244);
            this.groupBoxRegion.TabIndex = 1;
            this.groupBoxRegion.TabStop = false;
            this.groupBoxRegion.Text = "检测区域";
            // buttonConfirmRoi
            this.buttonConfirmRoi.Location = new System.Drawing.Point(150, 196);
            this.buttonConfirmRoi.Name = "buttonConfirmRoi";
            this.buttonConfirmRoi.Size = new System.Drawing.Size(114, 34);
            this.buttonConfirmRoi.TabIndex = 4;
            this.buttonConfirmRoi.Text = "确认区域";
            this.buttonConfirmRoi.UseVisualStyleBackColor = true;
            this.buttonConfirmRoi.Click += new System.EventHandler(this.buttonConfirmRoi_Click);
            // buttonDrawRoi
            this.buttonDrawRoi.Location = new System.Drawing.Point(18, 196);
            this.buttonDrawRoi.Name = "buttonDrawRoi";
            this.buttonDrawRoi.Size = new System.Drawing.Size(114, 34);
            this.buttonDrawRoi.TabIndex = 3;
            this.buttonDrawRoi.Text = "绘制旋转区域";
            this.buttonDrawRoi.UseVisualStyleBackColor = true;
            this.buttonDrawRoi.Click += new System.EventHandler(this.buttonDrawRoi_Click);
            // nodeSubscriptionPositionCorrection
            this.nodeSubscriptionPositionCorrection.Enabled = false;
            this.nodeSubscriptionPositionCorrection.Location = new System.Drawing.Point(18, 96);
            this.nodeSubscriptionPositionCorrection.Margin = new System.Windows.Forms.Padding(4);
            this.nodeSubscriptionPositionCorrection.Name = "nodeSubscriptionPositionCorrection";
            this.nodeSubscriptionPositionCorrection.Size = new System.Drawing.Size(246, 82);
            this.nodeSubscriptionPositionCorrection.TabIndex = 2;
            // checkBoxUsePositionCorrection
            this.checkBoxUsePositionCorrection.AutoSize = true;
            this.checkBoxUsePositionCorrection.Enabled = false;
            this.checkBoxUsePositionCorrection.Location = new System.Drawing.Point(18, 62);
            this.checkBoxUsePositionCorrection.Name = "checkBoxUsePositionCorrection";
            this.checkBoxUsePositionCorrection.Size = new System.Drawing.Size(89, 19);
            this.checkBoxUsePositionCorrection.TabIndex = 1;
            this.checkBoxUsePositionCorrection.Text = "位置跟随";
            this.checkBoxUsePositionCorrection.UseVisualStyleBackColor = true;
            this.checkBoxUsePositionCorrection.CheckedChanged += new System.EventHandler(this.checkBoxUsePositionCorrection_CheckedChanged);
            // checkBoxEnableDetectionRegion
            this.checkBoxEnableDetectionRegion.AutoSize = true;
            this.checkBoxEnableDetectionRegion.Location = new System.Drawing.Point(18, 28);
            this.checkBoxEnableDetectionRegion.Name = "checkBoxEnableDetectionRegion";
            this.checkBoxEnableDetectionRegion.Size = new System.Drawing.Size(89, 19);
            this.checkBoxEnableDetectionRegion.TabIndex = 0;
            this.checkBoxEnableDetectionRegion.Text = "启用区域";
            this.checkBoxEnableDetectionRegion.UseVisualStyleBackColor = true;
            this.checkBoxEnableDetectionRegion.CheckedChanged += new System.EventHandler(this.checkBoxEnableDetectionRegion_CheckedChanged);
            // groupBoxInput
            this.groupBoxInput.Controls.Add(this.nodeSubscription1);
            this.groupBoxInput.Location = new System.Drawing.Point(12, 12);
            this.groupBoxInput.Name = "groupBoxInput";
            this.groupBoxInput.Size = new System.Drawing.Size(286, 82);
            this.groupBoxInput.TabIndex = 0;
            this.groupBoxInput.TabStop = false;
            this.groupBoxInput.Text = "输入图像";
            // nodeSubscription1
            this.nodeSubscription1.Location = new System.Drawing.Point(16, 28);
            this.nodeSubscription1.Margin = new System.Windows.Forms.Padding(4);
            this.nodeSubscription1.Name = "nodeSubscription1";
            this.nodeSubscription1.Size = new System.Drawing.Size(248, 38);
            this.nodeSubscription1.TabIndex = 0;
            // panelCommands
            this.panelCommands.Controls.Add(this.buttonSave);
            this.panelCommands.Controls.Add(this.buttonRun);
            this.panelCommands.Controls.Add(this.buttonRefresh);
            this.panelCommands.Location = new System.Drawing.Point(312, 588);
            this.panelCommands.Name = "panelCommands";
            this.panelCommands.Size = new System.Drawing.Size(666, 60);
            this.panelCommands.TabIndex = 2;
            this.panelCommands.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            // buttonSave
            this.buttonSave.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
            this.buttonSave.Location = new System.Drawing.Point(540, 12);
            this.buttonSave.Name = "buttonSave";
            this.buttonSave.Size = new System.Drawing.Size(108, 36);
            this.buttonSave.TabIndex = 2;
            this.buttonSave.Text = "保存";
            this.buttonSave.UseVisualStyleBackColor = true;
            this.buttonSave.Click += new System.EventHandler(this.buttonSave_Click);
            // buttonRun
            this.buttonRun.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
            this.buttonRun.Location = new System.Drawing.Point(414, 12);
            this.buttonRun.Name = "buttonRun";
            this.buttonRun.Size = new System.Drawing.Size(108, 36);
            this.buttonRun.TabIndex = 1;
            this.buttonRun.Text = "识别";
            this.buttonRun.UseVisualStyleBackColor = true;
            this.buttonRun.Click += new System.EventHandler(this.buttonRun_Click);
            // buttonRefresh
            this.buttonRefresh.Location = new System.Drawing.Point(18, 12);
            this.buttonRefresh.Name = "buttonRefresh";
            this.buttonRefresh.Size = new System.Drawing.Size(108, 36);
            this.buttonRefresh.TabIndex = 0;
            this.buttonRefresh.Text = "刷新图像";
            this.buttonRefresh.UseVisualStyleBackColor = true;
            this.buttonRefresh.Click += new System.EventHandler(this.buttonRefresh_Click);
            // showImageControl1
            this.showImageControl1.BackColor = System.Drawing.Color.Black;
            this.showImageControl1.BackgroundColorCustom = System.Drawing.Color.Black;
            this.showImageControl1.BackgroundImageCustom = null;
            this.showImageControl1.BackgroundLayoutMode = TDJS_Vision.Forms.DispShowImage.ShowImageControl.BackgroundImageLayoutMode.Fill;
            this.showImageControl1.BackgroundTransparency = 1F;
            this.showImageControl1.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.showImageControl1.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.showImageControl1.Location = new System.Drawing.Point(312, 32);
            this.showImageControl1.Name = "showImageControl1";
            this.showImageControl1.RoiColor = System.Drawing.Color.Lime;
            this.showImageControl1.ShowCheckerBackground = false;
            this.showImageControl1.ShowPixelInfo = false;
            this.showImageControl1.Size = new System.Drawing.Size(666, 556);
            this.showImageControl1.StaticShapeColor = System.Drawing.Color.Red;
            this.showImageControl1.TabIndex = 1;
            // NodeParamFormQRScan
            this.AutoScaleDimensions = new System.Drawing.SizeF(8F, 15F);
            this.ClientSize = new System.Drawing.Size(980, 650);
            this.Controls.Add(this.showImageControl1);
            this.Controls.Add(this.panelCommands);
            this.Controls.Add(this.panelSettings);
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "NodeParamFormQRScan";
            this.Text = "条码识别";
            this.panelSettings.ResumeLayout(false);
            this.groupBoxRecognition.ResumeLayout(false);
            this.groupBoxRecognition.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDownTimeout)).EndInit();
            this.groupBoxRegion.ResumeLayout(false);
            this.groupBoxRegion.PerformLayout();
            this.groupBoxInput.ResumeLayout(false);
            this.panelCommands.ResumeLayout(false);
            this.ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Panel panelSettings;
        private System.Windows.Forms.GroupBox groupBoxInput;
        private TDJS_Vision.Node.NodeSubscription nodeSubscription1;
        private System.Windows.Forms.GroupBox groupBoxRegion;
        private System.Windows.Forms.CheckBox checkBoxEnableDetectionRegion;
        private System.Windows.Forms.CheckBox checkBoxUsePositionCorrection;
        private TDJS_Vision.Node.NodeSubscription nodeSubscriptionPositionCorrection;
        private System.Windows.Forms.Button buttonDrawRoi;
        private System.Windows.Forms.Button buttonConfirmRoi;
        private System.Windows.Forms.GroupBox groupBoxRecognition;
        private System.Windows.Forms.Label labelCodeType;
        private System.Windows.Forms.ComboBox comboBoxCodeType;
        private System.Windows.Forms.Label labelTimeout;
        private System.Windows.Forms.NumericUpDown numericUpDownTimeout;
        private TDJS_Vision.Forms.DispShowImage.ShowImageControl showImageControl1;
        private System.Windows.Forms.Panel panelCommands;
        private System.Windows.Forms.Button buttonRefresh;
        private System.Windows.Forms.Button buttonRun;
        private System.Windows.Forms.Button buttonSave;
    }
}
