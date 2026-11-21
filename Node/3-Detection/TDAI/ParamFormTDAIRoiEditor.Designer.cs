namespace TDJS_Vision.Node._3_Detection.TDAI
{
    partial class ParamFormTDAIRoiEditor
    {
        /// <summary>
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows 窗体设计器生成的代码

        /// <summary>
        /// 设计器支持所需的方法 - 不要修改
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent()
        {
            this.tableLayoutPanelMain = new System.Windows.Forms.TableLayoutPanel();
            this.labelPrompt = new System.Windows.Forms.Label();
            this.showImageControl1 = new TDJS_Vision.Forms.DispShowImage.ShowImageControl();
            this.flowLayoutPanelButtons = new System.Windows.Forms.FlowLayoutPanel();
            this.buttonConfirm = new System.Windows.Forms.Button();
            this.buttonGetCurrentImage = new System.Windows.Forms.Button();
            this.buttonClear = new System.Windows.Forms.Button();
            this.buttonCancel = new System.Windows.Forms.Button();
            this.panelFourPrismPreview = new System.Windows.Forms.TableLayoutPanel();
            this.pictureFront = new System.Windows.Forms.PictureBox();
            this.pictureBack = new System.Windows.Forms.PictureBox();
            this.pictureSide1 = new System.Windows.Forms.PictureBox();
            this.pictureSide2 = new System.Windows.Forms.PictureBox();
            this.numericFrontAngle = new System.Windows.Forms.NumericUpDown();
            this.numericBackAngle = new System.Windows.Forms.NumericUpDown();
            this.numericSide1Angle = new System.Windows.Forms.NumericUpDown();
            this.numericSide2Angle = new System.Windows.Forms.NumericUpDown();
            this.labelFront = new System.Windows.Forms.Label();
            this.labelBack = new System.Windows.Forms.Label();
            this.labelSide1 = new System.Windows.Forms.Label();
            this.labelSide2 = new System.Windows.Forms.Label();
            this.buttonPreviewFaces = new System.Windows.Forms.Button();
            this.tableLayoutPanelMain.SuspendLayout();
            this.flowLayoutPanelButtons.SuspendLayout();
            this.panelFourPrismPreview.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureFront)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBack)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.pictureSide1)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.pictureSide2)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericFrontAngle)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericBackAngle)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericSide1Angle)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericSide2Angle)).BeginInit();
            this.SuspendLayout();
            //
            // tableLayoutPanelMain
            //
            this.tableLayoutPanelMain.ColumnCount = 2;
            this.tableLayoutPanelMain.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 68F));
            this.tableLayoutPanelMain.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 32F));
            this.tableLayoutPanelMain.Controls.Add(this.labelPrompt, 0, 0);
            this.tableLayoutPanelMain.Controls.Add(this.showImageControl1, 0, 1);
            this.tableLayoutPanelMain.Controls.Add(this.flowLayoutPanelButtons, 0, 2);
            this.tableLayoutPanelMain.Controls.Add(this.panelFourPrismPreview, 1, 1);
            this.tableLayoutPanelMain.SetColumnSpan(this.labelPrompt, 2);
            this.tableLayoutPanelMain.SetColumnSpan(this.flowLayoutPanelButtons, 2);
            this.tableLayoutPanelMain.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tableLayoutPanelMain.Location = new System.Drawing.Point(2, 38);
            this.tableLayoutPanelMain.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.tableLayoutPanelMain.Name = "tableLayoutPanelMain";
            this.tableLayoutPanelMain.RowCount = 3;
            this.tableLayoutPanelMain.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 42F));
            this.tableLayoutPanelMain.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tableLayoutPanelMain.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 58F));
            this.tableLayoutPanelMain.Size = new System.Drawing.Size(1096, 660);
            this.tableLayoutPanelMain.TabIndex = 0;
            //
            // labelPrompt
            //
            this.labelPrompt.AutoEllipsis = true;
            this.labelPrompt.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelPrompt.Font = new System.Drawing.Font("宋体", 10.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.labelPrompt.Location = new System.Drawing.Point(3, 0);
            this.labelPrompt.Name = "labelPrompt";
            this.labelPrompt.Size = new System.Drawing.Size(1090, 42);
            this.labelPrompt.TabIndex = 0;
            this.labelPrompt.Text = "在图像空白处按住鼠标左键拖拽绘制检测区域；可绘制多个 ROI；点击目标框选中后按 Del 删除对应 ROI。";
            this.labelPrompt.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // showImageControl1
            //
            this.showImageControl1.BackgroundColorCustom = System.Drawing.Color.Black;
            this.showImageControl1.BackgroundImageCustom = null;
            this.showImageControl1.BackgroundLayoutMode = TDJS_Vision.Forms.DispShowImage.ShowImageControl.BackgroundImageLayoutMode.Fill;
            this.showImageControl1.BackgroundTransparency = 1F;
            this.showImageControl1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.showImageControl1.EnableRectangleRoiDrawing = true;
            this.showImageControl1.Location = new System.Drawing.Point(3, 45);
            this.showImageControl1.Name = "showImageControl1";
            this.showImageControl1.RoiColor = System.Drawing.Color.Lime;
            this.showImageControl1.ShowCheckerBackground = false;
            this.showImageControl1.ShowPixelInfo = false;
            this.showImageControl1.Size = new System.Drawing.Size(739, 554);
            this.showImageControl1.StaticShapeColor = System.Drawing.Color.Red;
            this.showImageControl1.TabIndex = 1;
            //
            // flowLayoutPanelButtons
            //
            this.flowLayoutPanelButtons.Controls.Add(this.buttonConfirm);
            this.flowLayoutPanelButtons.Controls.Add(this.buttonGetCurrentImage);
            this.flowLayoutPanelButtons.Controls.Add(this.buttonClear);
            this.flowLayoutPanelButtons.Controls.Add(this.buttonCancel);
            this.flowLayoutPanelButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.flowLayoutPanelButtons.FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft;
            this.flowLayoutPanelButtons.Location = new System.Drawing.Point(3, 605);
            this.flowLayoutPanelButtons.Name = "flowLayoutPanelButtons";
            this.flowLayoutPanelButtons.Padding = new System.Windows.Forms.Padding(0, 8, 12, 0);
            this.flowLayoutPanelButtons.Size = new System.Drawing.Size(1090, 52);
            this.flowLayoutPanelButtons.TabIndex = 2;
            // 
            // buttonConfirm
            // 
            this.buttonConfirm.Font = new System.Drawing.Font("宋体", 10.5F);
            this.buttonConfirm.Location = new System.Drawing.Point(963, 11);
            this.buttonConfirm.Name = "buttonConfirm";
            this.buttonConfirm.Size = new System.Drawing.Size(112, 36);
            this.buttonConfirm.TabIndex = 0;
            this.buttonConfirm.Text = "确定";
            this.buttonConfirm.UseVisualStyleBackColor = true;
            this.buttonConfirm.Click += new System.EventHandler(this.buttonConfirm_Click);
            // 
            // buttonGetCurrentImage
            // 
            this.buttonGetCurrentImage.Font = new System.Drawing.Font("宋体", 10.5F);
            this.buttonGetCurrentImage.Location = new System.Drawing.Point(815, 11);
            this.buttonGetCurrentImage.Name = "buttonGetCurrentImage";
            this.buttonGetCurrentImage.Size = new System.Drawing.Size(142, 36);
            this.buttonGetCurrentImage.TabIndex = 1;
            this.buttonGetCurrentImage.Text = "获取当前图像";
            this.buttonGetCurrentImage.UseVisualStyleBackColor = true;
            this.buttonGetCurrentImage.Click += new System.EventHandler(this.buttonGetCurrentImage_Click);
            // 
            // buttonClear
            // 
            this.buttonClear.Font = new System.Drawing.Font("宋体", 10.5F);
            this.buttonClear.Location = new System.Drawing.Point(697, 11);
            this.buttonClear.Name = "buttonClear";
            this.buttonClear.Size = new System.Drawing.Size(112, 36);
            this.buttonClear.TabIndex = 2;
            this.buttonClear.Text = "清空ROI";
            this.buttonClear.UseVisualStyleBackColor = true;
            this.buttonClear.Click += new System.EventHandler(this.buttonClear_Click);
            // 
            // buttonCancel
            // 
            this.buttonCancel.Font = new System.Drawing.Font("宋体", 10.5F);
            this.buttonCancel.Location = new System.Drawing.Point(579, 11);
            this.buttonCancel.Name = "buttonCancel";
            this.buttonCancel.Size = new System.Drawing.Size(112, 36);
            this.buttonCancel.TabIndex = 3;
            this.buttonCancel.Text = "取消";
            this.buttonCancel.UseVisualStyleBackColor = true;
            this.buttonCancel.Click += new System.EventHandler(this.buttonCancel_Click);
            //
            // panelFourPrismPreview
            // 
            this.panelFourPrismPreview.ColumnCount = 2;
            this.panelFourPrismPreview.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.panelFourPrismPreview.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.panelFourPrismPreview.Controls.Add(this.labelFront, 0, 0);
            this.panelFourPrismPreview.Controls.Add(this.labelBack, 1, 0);
            this.panelFourPrismPreview.Controls.Add(this.pictureFront, 0, 1);
            this.panelFourPrismPreview.Controls.Add(this.pictureBack, 1, 1);
            this.panelFourPrismPreview.Controls.Add(this.numericFrontAngle, 0, 2);
            this.panelFourPrismPreview.Controls.Add(this.numericBackAngle, 1, 2);
            this.panelFourPrismPreview.Controls.Add(this.labelSide1, 0, 3);
            this.panelFourPrismPreview.Controls.Add(this.labelSide2, 1, 3);
            this.panelFourPrismPreview.Controls.Add(this.pictureSide1, 0, 4);
            this.panelFourPrismPreview.Controls.Add(this.pictureSide2, 1, 4);
            this.panelFourPrismPreview.Controls.Add(this.numericSide1Angle, 0, 5);
            this.panelFourPrismPreview.Controls.Add(this.numericSide2Angle, 1, 5);
            this.panelFourPrismPreview.Controls.Add(this.buttonPreviewFaces, 0, 6);
            this.panelFourPrismPreview.SetColumnSpan(this.buttonPreviewFaces, 2);
            this.panelFourPrismPreview.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelFourPrismPreview.RowCount = 7;
            this.panelFourPrismPreview.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 28F));
            this.panelFourPrismPreview.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.panelFourPrismPreview.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 34F));
            this.panelFourPrismPreview.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 28F));
            this.panelFourPrismPreview.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.panelFourPrismPreview.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 34F));
            this.panelFourPrismPreview.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 42F));
            this.panelFourPrismPreview.Name = "panelFourPrismPreview";
            this.panelFourPrismPreview.Visible = false;
            //
            // four face controls
            //
            this.labelFront.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelBack.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelSide1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelSide2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelFront.Text = "正面旋转角度";
            this.labelFront.Name = "labelFront";
            this.labelBack.Text = "背面旋转角度";
            this.labelBack.Name = "labelBack";
            this.labelSide1.Text = "侧面1旋转角度";
            this.labelSide1.Name = "labelSide1";
            this.labelSide2.Text = "侧面2旋转角度";
            this.labelSide2.Name = "labelSide2";
            this.labelFront.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.labelBack.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.labelSide1.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.labelSide2.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.pictureFront.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pictureFront.Name = "pictureFront";
            this.pictureBack.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pictureBack.Name = "pictureBack";
            this.pictureSide1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pictureSide1.Name = "pictureSide1";
            this.pictureSide2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pictureSide2.Name = "pictureSide2";
            this.pictureFront.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
            this.pictureBack.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
            this.pictureSide1.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
            this.pictureSide2.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
            this.pictureFront.BackColor = System.Drawing.Color.Black;
            this.pictureBack.BackColor = System.Drawing.Color.Black;
            this.pictureSide1.BackColor = System.Drawing.Color.Black;
            this.pictureSide2.BackColor = System.Drawing.Color.Black;
            this.numericFrontAngle.Dock = System.Windows.Forms.DockStyle.Fill;
            this.numericFrontAngle.Name = "numericFrontAngle";
            this.numericBackAngle.Dock = System.Windows.Forms.DockStyle.Fill;
            this.numericBackAngle.Name = "numericBackAngle";
            this.numericSide1Angle.Dock = System.Windows.Forms.DockStyle.Fill;
            this.numericSide1Angle.Name = "numericSide1Angle";
            this.numericSide2Angle.Dock = System.Windows.Forms.DockStyle.Fill;
            this.numericSide2Angle.Name = "numericSide2Angle";
            this.numericFrontAngle.DecimalPlaces = 1;
            this.numericBackAngle.DecimalPlaces = 1;
            this.numericSide1Angle.DecimalPlaces = 1;
            this.numericSide2Angle.DecimalPlaces = 1;
            this.numericFrontAngle.Minimum = -180M;
            this.numericBackAngle.Minimum = -180M;
            this.numericSide1Angle.Minimum = -180M;
            this.numericSide2Angle.Minimum = -180M;
            this.numericFrontAngle.Maximum = 180M;
            this.numericBackAngle.Maximum = 180M;
            this.numericSide1Angle.Maximum = 180M;
            this.numericSide2Angle.Maximum = 180M;
            this.buttonPreviewFaces.Dock = System.Windows.Forms.DockStyle.Fill;
            this.buttonPreviewFaces.Name = "buttonPreviewFaces";
            this.buttonPreviewFaces.Text = "预览四面";
            this.buttonPreviewFaces.UseVisualStyleBackColor = true;
            this.buttonPreviewFaces.Click += new System.EventHandler(this.buttonPreviewFaces_Click);
            //
            // ParamFormTDAIRoiEditor
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(9F, 18F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1100, 700);
            this.Controls.Add(this.tableLayoutPanelMain);
            this.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.MinimizeBox = false;
            this.Name = "ParamFormTDAIRoiEditor";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "AI检测ROI绘制";
            this.Controls.SetChildIndex(this.tableLayoutPanelMain, 0);
            this.tableLayoutPanelMain.ResumeLayout(false);
            this.flowLayoutPanelButtons.ResumeLayout(false);
            this.panelFourPrismPreview.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.pictureFront)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBack)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.pictureSide1)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.pictureSide2)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericFrontAngle)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericBackAngle)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericSide1Angle)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericSide2Angle)).EndInit();
            this.ResumeLayout(false);

        }

        #endregion

        /// <summary>主布局面板。</summary>
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanelMain;
        /// <summary>绘制操作提示标签。</summary>
        private System.Windows.Forms.Label labelPrompt;
        /// <summary>ROI 绘制图像控件。</summary>
        private TDJS_Vision.Forms.DispShowImage.ShowImageControl showImageControl1;
        /// <summary>底部按钮布局面板。</summary>
        private System.Windows.Forms.FlowLayoutPanel flowLayoutPanelButtons;
        /// <summary>确定按钮。</summary>
        private System.Windows.Forms.Button buttonConfirm;
        /// <summary>获取当前图像按钮。</summary>
        private System.Windows.Forms.Button buttonGetCurrentImage;
        /// <summary>清空 ROI 按钮。</summary>
        private System.Windows.Forms.Button buttonClear;
        /// <summary>取消按钮。</summary>
        private System.Windows.Forms.Button buttonCancel;
        /// <summary>4棱镜四面预览布局。</summary>
        private System.Windows.Forms.TableLayoutPanel panelFourPrismPreview;
        /// <summary>正面预览。</summary>
        private System.Windows.Forms.PictureBox pictureFront;
        /// <summary>背面预览。</summary>
        private System.Windows.Forms.PictureBox pictureBack;
        /// <summary>侧面1预览。</summary>
        private System.Windows.Forms.PictureBox pictureSide1;
        /// <summary>侧面2预览。</summary>
        private System.Windows.Forms.PictureBox pictureSide2;
        /// <summary>正面旋转角度。</summary>
        private System.Windows.Forms.NumericUpDown numericFrontAngle;
        /// <summary>背面旋转角度。</summary>
        private System.Windows.Forms.NumericUpDown numericBackAngle;
        /// <summary>侧面1旋转角度。</summary>
        private System.Windows.Forms.NumericUpDown numericSide1Angle;
        /// <summary>侧面2旋转角度。</summary>
        private System.Windows.Forms.NumericUpDown numericSide2Angle;
        /// <summary>正面标签。</summary>
        private System.Windows.Forms.Label labelFront;
        /// <summary>背面标签。</summary>
        private System.Windows.Forms.Label labelBack;
        /// <summary>侧面1标签。</summary>
        private System.Windows.Forms.Label labelSide1;
        /// <summary>侧面2标签。</summary>
        private System.Windows.Forms.Label labelSide2;
        /// <summary>四面预览按钮。</summary>
        private System.Windows.Forms.Button buttonPreviewFaces;
    }
}
