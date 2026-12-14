using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace TDJS_Vision.Forms.ImageViewer
{
    public partial class CanvasSet : FormBase
    {
        /// <summary>
        /// 画布数量改变事件
        /// </summary>
        public static event EventHandler<int> WindowNumChangeEvent;
        /// <summary>
        /// 保存画布布局事件
        /// </summary>
        public static EventHandler SaveDockPanelEvent;

        /// <summary>
        /// 用户在颜色对话框确认新颜色后触发，订阅方应立即刷新所有图像显示控件。
        /// </summary>
        public static event Action<Color> CanvasBackColorChanged;

        /// <summary>
        /// 设置窗口当前展示的画布颜色；在颜色对话框确认后立即写入用户配置。
        /// </summary>
        private Color pendingCanvasBackColor;

        public CanvasSet()
        {
            InitializeComponent();
            TDJS_Vision.UiLocalization.Attach(this);
            BindLanguage();
            foreach (var control in tableLayoutPanel17.Controls)
            {
                if(control is TableLayoutPanel tableLayoutPanel)
                {
                    tableLayoutPanel.MouseClick += TableLayoutPanel_MouseClick;
                    foreach (var con in tableLayoutPanel.Controls)
                    {
                        if (con is Label label)
                        {
                            label.MouseClick += Label_MouseClick;
                        }
                    }
                }
                else if (control is CanvasLayoutPreview layoutPreview)
                {
                    layoutPreview.MouseClick += CanvasLayoutPreview_MouseClick;
                }
            }
            LanguageManager.LanguageChanged += LanguageManager_LanguageChanged;
            FormClosed += (s, e) => LanguageManager.LanguageChanged -= LanguageManager_LanguageChanged;
        }

        private void BindLanguage()
        {
            LanguageManager.Bind(this, "ImageViewer.CanvasLayoutTitle");
            LanguageManager.Bind(button1, "Common.OK");
            LanguageManager.Bind(button2, "Common.Cancel");
            LanguageManager.Bind(labelCanvasColor, "ImageViewer.CanvasColor");
            LanguageManager.Bind(buttonCanvasColor, "ImageViewer.SelectCanvasColor");
            ApplyLanguage();
        }

        private void LanguageManager_LanguageChanged(object sender, EventArgs e)
        {
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            LanguageManager.Apply(this);
            foreach (var control in tableLayoutPanel17.Controls)
            {
                if (control is RadioButton radioButton)
                {
                    int num = GetRadioButtonNumber(radioButton);
                    radioButton.Tag = num;
                    radioButton.Text = LanguageManager.Format("ImageViewer.CanvasName", num);
                }
            }
        }

        private int GetRadioButtonNumber(RadioButton radioButton)
        {
            if (radioButton.Tag is int num)
                return num;

            if (radioButton.Name.StartsWith("radioButton") &&
                int.TryParse(radioButton.Name.Substring("radioButton".Length), out num))
                return num;

            string text = radioButton.Text;
            if (!string.IsNullOrEmpty(text))
            {
                var digits = string.Empty;
                foreach (char c in text)
                {
                    if (char.IsDigit(c))
                        digits += c;
                }
                if (int.TryParse(digits, out num))
                    return num;
            }

            return 0;
        }

        private void TableLayoutPanel_MouseClick(object sender, MouseEventArgs e)
        {
            TableLayoutPanel tableLayoutPanel = (TableLayoutPanel)sender;
            int selected = int.Parse(tableLayoutPanel.Name.Remove(0, 16));
            SelectWindowCount(selected);
        }

        /// <summary>
        /// 点击 17～20 的自绘布局预览时，选中与预览数量匹配的单选项。
        /// </summary>
        /// <param name="sender">被点击的布局预览控件。</param>
        /// <param name="e">鼠标点击参数。</param>
        private void CanvasLayoutPreview_MouseClick(object sender, MouseEventArgs e)
        {
            CanvasLayoutPreview layoutPreview = (CanvasLayoutPreview)sender;
            SelectWindowCount(layoutPreview.WindowCount);
        }

        /// <summary>
        /// 选中指定窗口数量对应的单选按钮，统一处理旧预览和新增预览的点击行为。
        /// </summary>
        /// <param name="selected">需要选中的窗口数量。</param>
        private void SelectWindowCount(int selected)
        {
            foreach (var control in tableLayoutPanel17.Controls)
            {
                if (control is RadioButton radioButton)
                {
                    if (radioButton.Name == $"radioButton{selected}")
                    {
                        radioButton.Checked = true;
                    }
                }
            }
        }

        private void Label_MouseClick(object sender, MouseEventArgs e)
        {
            Label label = (Label)sender;
            int selected = int.Parse(label.Parent.Name.Remove(0, 16));
            SelectWindowCount(selected);
        }

        /// <summary>
        /// 取消按钮
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void button2_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        /// <summary>
        /// 确认按钮
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void button1_Click(object sender, EventArgs e)
        {
            foreach (var control in tableLayoutPanel17.Controls)
            {
                if(control is RadioButton radioButton)
                {
                    if(radioButton.Checked)
                    {
                        int num = GetRadioButtonNumber(radioButton);
                        if(num != FrmImageViewer.CurWindowsNum)
                            WindowNumChangeEvent?.Invoke(this, num);
                    }
                }
            }
            SaveDockPanelEvent?.Invoke(this, EventArgs.Empty);
            this.Close();
        }

        /// <summary>
        /// 打开系统颜色选择器，选中后立即保存并应用到所有图像显示窗口。
        /// </summary>
        /// <param name="sender">颜色选择按钮。</param>
        /// <param name="e">点击事件参数。</param>
        private void buttonCanvasColor_Click(object sender, EventArgs e)
        {
            colorDialogCanvas.Color = pendingCanvasBackColor;
            if (colorDialogCanvas.ShowDialog(this) != DialogResult.OK)
                return;

            pendingCanvasBackColor = colorDialogCanvas.Color;
            UpdateCanvasColorPreview();
            Properties.Settings.Default.ImageCanvasBackColorArgb = pendingCanvasBackColor.ToArgb();
            Properties.Settings.Default.Save();
            CanvasBackColorChanged?.Invoke(pendingCanvasBackColor);
        }

        /// <summary>
        /// 更新颜色按钮预览，并按颜色亮度自动选择可读的文字颜色。
        /// </summary>
        private void UpdateCanvasColorPreview()
        {
            buttonCanvasColor.BackColor = pendingCanvasBackColor;
            double brightness = pendingCanvasBackColor.R * 0.299D +
                pendingCanvasBackColor.G * 0.587D + pendingCanvasBackColor.B * 0.114D;
            buttonCanvasColor.ForeColor = brightness < 145D ? Color.White : Color.Black;
        }

        /// <summary>
        /// 窗口显示时选中匹配数量的单选框
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CanvasSet_Shown(object sender, EventArgs e)
        {
            pendingCanvasBackColor = Color.FromArgb(Properties.Settings.Default.ImageCanvasBackColorArgb);
            UpdateCanvasColorPreview();
            foreach (var control in tableLayoutPanel17.Controls)
            {
                if (control is RadioButton radioButton)
                {
                    int num = GetRadioButtonNumber(radioButton);
                    if (num == FrmImageViewer.CurWindowsNum)
                    {
                        radioButton.Checked = true;
                    }
                }
            }
        }
    }

    /// <summary>
    /// 17～20 个图像窗口的轻量布局预览控件，避免为每个预览创建大量标签控件。
    /// </summary>
    [DesignerCategory("Code")]
    public sealed class CanvasLayoutPreview : Control
    {
        /// <summary>预览固定列数，与 17～20 个窗口的运行时布局保持一致。</summary>
        private const int PreviewColumnCount = 5;

        /// <summary>预览固定最大行数。</summary>
        private const int PreviewRowCount = 4;

        /// <summary>当前预览中需要填充的窗口数量。</summary>
        private int _windowCount = 17;

        /// <summary>
        /// 创建双缓冲布局预览控件，降低窗体缩放和重绘时的闪烁。
        /// </summary>
        public CanvasLayoutPreview()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            BackColor = SystemColors.Control;
            Cursor = Cursors.Hand;
        }

        /// <summary>
        /// 预览的图像窗口数量，允许 17～20。
        /// </summary>
        [DefaultValue(17)]
        public int WindowCount
        {
            get => _windowCount;
            set
            {
                int normalizedValue = Math.Max(17, Math.Min(FrmImageViewer.MaxImageWindowCount, value));
                if (_windowCount == normalizedValue)
                    return;

                _windowCount = normalizedValue;
                Invalidate();
            }
        }

        /// <summary>
        /// 绘制五列四行预览；超出窗口数量的末尾单元格使用浅色标识为空位。
        /// </summary>
        /// <param name="e">绘图事件参数。</param>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (ClientSize.Width <= 1 || ClientSize.Height <= 1)
                return;

            const int gap = 2;
            float cellWidth =
                (ClientSize.Width - gap * (PreviewColumnCount - 1)) / (float)PreviewColumnCount;
            float cellHeight =
                (ClientSize.Height - gap * (PreviewRowCount - 1)) / (float)PreviewRowCount;

            using (SolidBrush activeBrush = new SolidBrush(SystemColors.ControlDark))
            using (SolidBrush emptyBrush = new SolidBrush(SystemColors.ControlLightLight))
            using (Pen borderPen = new Pen(SystemColors.ControlDarkDark))
            {
                for (int cellIndex = 0; cellIndex < PreviewColumnCount * PreviewRowCount; cellIndex++)
                {
                    int columnIndex = cellIndex % PreviewColumnCount;
                    int rowIndex = cellIndex / PreviewColumnCount;
                    RectangleF cellBounds = new RectangleF(
                        columnIndex * (cellWidth + gap),
                        rowIndex * (cellHeight + gap),
                        cellWidth,
                        cellHeight);
                    e.Graphics.FillRectangle(cellIndex < WindowCount ? activeBrush : emptyBrush, cellBounds);
                    e.Graphics.DrawRectangle(
                        borderPen,
                        cellBounds.X,
                        cellBounds.Y,
                        Math.Max(0F, cellBounds.Width - 1F),
                        Math.Max(0F, cellBounds.Height - 1F));
                }
            }
        }
    }
}
