namespace TDJS_Vision.Node._3_Detection.TargetClassification
{
    partial class ParamFormTargetClassification
    {
        /// <summary>设计器组件容器。</summary>
        private System.ComponentModel.IContainer components = null;
        /// <summary>参数布局容器。</summary>
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        /// <summary>输入图像标签。</summary>
        private System.Windows.Forms.Label labelInput;
        /// <summary>输入图像订阅控件。</summary>
        private TDJS_Vision.Node.NodeSubscription nodeSubscription1;
        /// <summary>模型路径标签。</summary>
        private System.Windows.Forms.Label labelModel;
        /// <summary>模型路径输入框。</summary>
        private System.Windows.Forms.TextBox textBoxModelPath;
        /// <summary>选择模型按钮。</summary>
        private System.Windows.Forms.Button buttonSelectModel;
        /// <summary>设备标签。</summary>
        private System.Windows.Forms.Label labelDevice;
        /// <summary>设备下拉框。</summary>
        private System.Windows.Forms.ComboBox comboBoxDevice;
        /// <summary>得分阈值标签。</summary>
        private System.Windows.Forms.Label labelThreshold;
        /// <summary>得分阈值输入框。</summary>
        private System.Windows.Forms.NumericUpDown numericUpDownThreshold;
        /// <summary>保存按钮。</summary>
        private System.Windows.Forms.Button buttonSave;
        /// <summary>模型选择对话框。</summary>
        private System.Windows.Forms.OpenFileDialog openFileDialogModel;

        /// <summary>释放设计器资源。</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null)
                components.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>初始化全部设计器控件。</summary>
        private void InitializeComponent()
        {
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.labelInput = new System.Windows.Forms.Label();
            this.nodeSubscription1 = new TDJS_Vision.Node.NodeSubscription();
            this.labelModel = new System.Windows.Forms.Label();
            this.textBoxModelPath = new System.Windows.Forms.TextBox();
            this.buttonSelectModel = new System.Windows.Forms.Button();
            this.labelDevice = new System.Windows.Forms.Label();
            this.comboBoxDevice = new System.Windows.Forms.ComboBox();
            this.labelThreshold = new System.Windows.Forms.Label();
            this.numericUpDownThreshold = new System.Windows.Forms.NumericUpDown();
            this.buttonSave = new System.Windows.Forms.Button();
            this.openFileDialogModel = new System.Windows.Forms.OpenFileDialog();
            this.tableLayoutPanel1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDownThreshold)).BeginInit();
            this.SuspendLayout();
            this.tableLayoutPanel1.ColumnCount = 4;
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 128F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 128F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tableLayoutPanel1.Controls.Add(this.labelInput, 0, 0);
            this.tableLayoutPanel1.Controls.Add(this.nodeSubscription1, 1, 0);
            this.tableLayoutPanel1.SetColumnSpan(this.nodeSubscription1, 3);
            this.tableLayoutPanel1.Controls.Add(this.labelModel, 0, 1);
            this.tableLayoutPanel1.Controls.Add(this.textBoxModelPath, 1, 1);
            this.tableLayoutPanel1.SetColumnSpan(this.textBoxModelPath, 2);
            this.tableLayoutPanel1.Controls.Add(this.buttonSelectModel, 3, 1);
            this.tableLayoutPanel1.Controls.Add(this.labelDevice, 0, 2);
            this.tableLayoutPanel1.Controls.Add(this.comboBoxDevice, 1, 2);
            this.tableLayoutPanel1.Controls.Add(this.labelThreshold, 2, 2);
            this.tableLayoutPanel1.Controls.Add(this.numericUpDownThreshold, 3, 2);
            this.tableLayoutPanel1.Controls.Add(this.buttonSave, 0, 3);
            this.tableLayoutPanel1.SetColumnSpan(this.buttonSave, 4);
            this.tableLayoutPanel1.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.tableLayoutPanel1.Location = new System.Drawing.Point(2, 38);
            this.tableLayoutPanel1.Padding = new System.Windows.Forms.Padding(18, 8, 18, 8);
            this.tableLayoutPanel1.Size = new System.Drawing.Size(896, 290);
            this.tableLayoutPanel1.RowCount = 4;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 78F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 62F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 62F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.labelInput.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.labelInput.AutoSize = true;
            this.labelInput.Font = new System.Drawing.Font("宋体", 10.8F);
            this.labelInput.Text = "输入图像";
            this.nodeSubscription1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.nodeSubscription1.Margin = new System.Windows.Forms.Padding(8, 6, 8, 6);
            this.nodeSubscription1.MinimumSize = new System.Drawing.Size(260, 60);
            this.nodeSubscription1.Size = new System.Drawing.Size(716, 60);
            this.labelModel.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.labelModel.AutoSize = true;
            this.labelModel.Font = new System.Drawing.Font("宋体", 10.8F);
            this.labelModel.Text = "分类模型";
            this.textBoxModelPath.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.textBoxModelPath.Font = new System.Drawing.Font("宋体", 10.8F);
            this.textBoxModelPath.Margin = new System.Windows.Forms.Padding(8, 3, 8, 3);
            this.textBoxModelPath.ReadOnly = true;
            this.buttonSelectModel.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.buttonSelectModel.Font = new System.Drawing.Font("宋体", 10.8F);
            this.buttonSelectModel.Size = new System.Drawing.Size(150, 40);
            this.buttonSelectModel.Text = "选择模型";
            this.buttonSelectModel.UseVisualStyleBackColor = true;
            this.buttonSelectModel.Click += new System.EventHandler(this.buttonSelectModel_Click);
            this.labelDevice.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.labelDevice.AutoSize = true;
            this.labelDevice.Font = new System.Drawing.Font("宋体", 10.8F);
            this.labelDevice.Text = "运行设备";
            this.comboBoxDevice.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.comboBoxDevice.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBoxDevice.Font = new System.Drawing.Font("宋体", 10.8F);
            this.comboBoxDevice.Margin = new System.Windows.Forms.Padding(8, 3, 8, 3);
            this.comboBoxDevice.Items.AddRange(new object[] { "CPU", "GPU" });
            this.comboBoxDevice.SelectedIndex = 0;
            this.labelThreshold.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.labelThreshold.AutoSize = true;
            this.labelThreshold.Font = new System.Drawing.Font("宋体", 10.8F);
            this.labelThreshold.Text = "得分阈值";
            this.numericUpDownThreshold.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.numericUpDownThreshold.DecimalPlaces = 3;
            this.numericUpDownThreshold.Font = new System.Drawing.Font("宋体", 10.8F);
            this.numericUpDownThreshold.Increment = 0.01M;
            this.numericUpDownThreshold.Margin = new System.Windows.Forms.Padding(8, 3, 8, 3);
            this.numericUpDownThreshold.Maximum = 1M;
            this.buttonSave.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.buttonSave.Font = new System.Drawing.Font("宋体", 10.8F);
            this.buttonSave.Size = new System.Drawing.Size(120, 44);
            this.buttonSave.Text = "保存";
            this.buttonSave.UseVisualStyleBackColor = true;
            this.buttonSave.Click += new System.EventHandler(this.buttonSave_Click);
            this.openFileDialogModel.Filter = "ONNX模型|*.onnx;*.encrypted|所有文件|*.*";
            this.AutoScaleDimensions = new System.Drawing.SizeF(9F, 18F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(900, 330);
            this.Controls.Add(this.tableLayoutPanel1);
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "ParamFormTargetClassification";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "目标分类参数设置";
            this.Controls.SetChildIndex(this.tableLayoutPanel1, 0);
            this.tableLayoutPanel1.ResumeLayout(false);
            this.tableLayoutPanel1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDownThreshold)).EndInit();
            this.ResumeLayout(false);
        }
    }
}
