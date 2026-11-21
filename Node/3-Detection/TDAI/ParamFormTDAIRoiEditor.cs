using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using TDJS_Vision.Forms.YTMessageBox;

namespace TDJS_Vision.Node._3_Detection.TDAI
{
    /// <summary>
    /// AI检测 ROI 绘制窗口，负责把 ShowImageControl 上的动态矩形转换为节点参数。
    /// </summary>
    public partial class ParamFormTDAIRoiEditor : FormBase
    {
        /// <summary>
        /// 最小有效 ROI 宽高，低于该值视为误操作。
        /// </summary>
        private const float MinimumRoiSize = 5F;

        /// <summary>
        /// 获取当前订阅图像的异步委托；只读取上游已经保留的图像，不运行流程或触发相机。
        /// </summary>
        private readonly Func<Task<Bitmap>> _currentImageProvider;

        /// <summary>是否启用4棱镜四面编辑模式。</summary>
        private readonly bool _isFourPrismMode;

        /// <summary>当前预览源图，独立持有以支持反复调整角度。</summary>
        private Bitmap _previewSourceImage;

        /// <summary>
        /// 初始化 AI检测 ROI 绘制窗口。
        /// </summary>
        /// <param name="sourceImage">用于绘制 ROI 的源图像。</param>
        /// <param name="roiRegions">已经保存的 ROI 区域。</param>
        /// <param name="currentImageProvider">手动获取当前图像的异步委托。</param>
        public ParamFormTDAIRoiEditor(Bitmap sourceImage, IEnumerable<TDAIRoiRegion> roiRegions,
            Func<Task<Bitmap>> currentImageProvider, bool isFourPrismMode = false)
        {
            InitializeComponent();
            _currentImageProvider = currentImageProvider;
            _isFourPrismMode = isFourPrismMode;
            showImageControl1.EnableRectangleRoiDrawing = true;
            showImageControl1.RoiColor = Color.Lime;
            showImageControl1.SetBuiltInMenuVisible(true);

            if (sourceImage != null)
            {
                showImageControl1.SetImage(new Bitmap(sourceImage));
                _previewSourceImage = new Bitmap(sourceImage);
            }

            LoadRoiRegions(roiRegions);
            panelFourPrismPreview.Visible = _isFourPrismMode;
            if (_isFourPrismMode)
            {
                Text = "4棱镜四面ROI与旋转预览";
                labelPrompt.Text = "请依次绘制4个矩形：正面、背面、侧面1、侧面2；设置各面旋转角度后点击“预览四面”。";
                LoadRotationAngles(roiRegions);
            }
        }

        /// <summary>
        /// 获取用户确认后的 ROI 区域集合。
        /// </summary>
        public List<TDAIRoiRegion> RoiRegions { get; private set; } = new List<TDAIRoiRegion>();

        /// <summary>
        /// 窗口显示后把焦点交给图像控件，便于 Del 删除选中 ROI。
        /// </summary>
        /// <param name="e">事件参数。</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            showImageControl1.Focus();
        }

        /// <summary>窗体关闭时释放四面预览使用的GDI资源。</summary>
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _previewSourceImage?.Dispose();
            _previewSourceImage = null;
            DisposePreviewImages();
            base.OnFormClosed(e);
        }

        /// <summary>
        /// 将已保存的 ROI 参数恢复到图像控件。
        /// </summary>
        /// <param name="roiRegions">已保存 ROI 集合。</param>
        private void LoadRoiRegions(IEnumerable<TDAIRoiRegion> roiRegions)
        {
            if (roiRegions == null)
                return;

            int index = 1;
            foreach (TDAIRoiRegion region in roiRegions)
            {
                if (!IsValidRegion(region))
                    continue;

                float phiRad = (float)(region.Angle * Math.PI / 180.0);
                string label = string.IsNullOrWhiteSpace(region.Name) ? "ROI" + index : region.Name;
                showImageControl1.AddRoiRotatedRect(region.CenterY, region.CenterX, phiRad, region.Width / 2F, region.Height / 2F, 1F, Color.Lime, label);
                index++;
            }
        }

        /// <summary>
        /// 清空当前绘制的全部动态 ROI。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void buttonClear_Click(object sender, EventArgs e)
        {
            showImageControl1.ClearDynamicRoi();
            showImageControl1.Focus();
        }

        /// <summary>
        /// 手动刷新并获取当前订阅图像，保留已经绘制的 ROI。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private async void buttonGetCurrentImage_Click(object sender, EventArgs e)
        {
            if (_currentImageProvider == null)
            {
                MessageBoxTD.Show("当前窗口没有配置图像获取入口。");
                return;
            }

            buttonGetCurrentImage.Enabled = false;
            Bitmap bitmap = null;
            try
            {
                bitmap = await _currentImageProvider();
                if (bitmap == null)
                    throw new Exception("当前图像为空。");

                showImageControl1.SetImage(bitmap);
                _previewSourceImage?.Dispose();
                _previewSourceImage = new Bitmap(bitmap);
                bitmap = null;
                showImageControl1.ShowFit();
                showImageControl1.Focus();
            }
            catch (Exception ex)
            {
                MessageBoxTD.Show("获取当前图像失败，原因：" + ex.Message);
            }
            finally
            {
                bitmap?.Dispose();
                buttonGetCurrentImage.Enabled = true;
            }
        }

        /// <summary>
        /// 确认 ROI 绘制结果并关闭窗口。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void buttonConfirm_Click(object sender, EventArgs e)
        {
            RoiRegions = ReadRoiRegions();
            if (_isFourPrismMode && RoiRegions.Count != 4)
            {
                MessageBoxTD.Show("必须按顺序绘制正面、背面、侧面1、侧面2共四个ROI。当前有效ROI数量：" + RoiRegions.Count);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>
        /// 取消本次 ROI 编辑。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        /// <summary>
        /// 从 ShowImageControl 读取全部动态矩形 ROI。
        /// </summary>
        /// <returns>ROI 参数列表。</returns>
        private List<TDAIRoiRegion> ReadRoiRegions()
        {
            var infos = showImageControl1.GetAllRotatedRectInfos();
            var regions = new List<TDAIRoiRegion>();
            for (int i = 0; i < infos.Count; i++)
            {
                var info = infos[i];
                var region = new TDAIRoiRegion
                {
                    Name = _isFourPrismMode ? GetFaceName(i) : "ROI" + (i + 1),
                    CenterX = info.Column,
                    CenterY = info.Row,
                    Width = info.Length1 * 2F,
                    Height = info.Length2 * 2F,
                    Angle = _isFourPrismMode ? 0F : (float)(info.Phi * 180.0 / Math.PI),
                    RotationAngle = _isFourPrismMode ? (float)GetRotationControl(i).Value : 0F
                };

                if (IsValidRegion(region))
                    regions.Add(region);
            }

            if (infos.Count > 0 && regions.Count == 0)
                MessageBoxTD.Show("绘制的 ROI 区域过小，已自动忽略。");

            return regions;
        }

        /// <summary>按当前ROI和角度生成四面截取预览。</summary>
        private void buttonPreviewFaces_Click(object sender, EventArgs e)
        {
            List<TDAIRoiRegion> regions = ReadRoiRegions();
            if (_previewSourceImage == null || regions.Count != 4)
            {
                MessageBoxTD.Show("请先获取图像并绘制四个有效ROI。当前有效ROI数量：" + regions.Count);
                return;
            }

            DisposePreviewImages();
            for (int i = 0; i < 4; i++)
                GetPreviewBox(i).Image = CreateFacePreview(_previewSourceImage, regions[i]);
        }

        /// <summary>恢复已保存的四面旋转角度。</summary>
        private void LoadRotationAngles(IEnumerable<TDAIRoiRegion> regions)
        {
            if (regions == null)
                return;
            int index = 0;
            foreach (TDAIRoiRegion region in regions.Where(item => item != null).Take(4))
                GetRotationControl(index++).Value = ClampDecimal((decimal)region.RotationAngle, -180M, 180M);
        }

        /// <summary>从源图裁剪ROI并围绕中心旋转，预览尺寸与推理输入保持一致。</summary>
        private static Bitmap CreateFacePreview(Bitmap source, TDAIRoiRegion region)
        {
            Rectangle bounds = Rectangle.Round(new RectangleF(
                region.CenterX - region.Width / 2F, region.CenterY - region.Height / 2F,
                region.Width, region.Height));
            bounds.Intersect(new Rectangle(Point.Empty, source.Size));
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return new Bitmap(1, 1);

            var result = new Bitmap(bounds.Width, bounds.Height);
            using (Graphics graphics = Graphics.FromImage(result))
            {
                graphics.Clear(Color.Black);
                graphics.TranslateTransform(result.Width / 2F, result.Height / 2F);
                graphics.RotateTransform(region.RotationAngle);
                graphics.TranslateTransform(-result.Width / 2F, -result.Height / 2F);
                graphics.DrawImage(source, new Rectangle(0, 0, result.Width, result.Height), bounds, GraphicsUnit.Pixel);
            }
            return result;
        }

        /// <summary>获取指定面的中文名称。</summary>
        private static string GetFaceName(int index)
        {
            string[] names = { "正面", "背面", "侧面1", "侧面2" };
            return index >= 0 && index < names.Length ? names[index] : "未知面";
        }

        /// <summary>获取指定面的角度控件。</summary>
        private NumericUpDown GetRotationControl(int index)
        {
            NumericUpDown[] controls = { numericFrontAngle, numericBackAngle, numericSide1Angle, numericSide2Angle };
            return controls[Math.Max(0, Math.Min(controls.Length - 1, index))];
        }

        /// <summary>获取指定面的预览框。</summary>
        private PictureBox GetPreviewBox(int index)
        {
            PictureBox[] controls = { pictureFront, pictureBack, pictureSide1, pictureSide2 };
            return controls[Math.Max(0, Math.Min(controls.Length - 1, index))];
        }

        /// <summary>释放上次四面预览图，避免反复预览导致GDI对象泄漏。</summary>
        private void DisposePreviewImages()
        {
            for (int i = 0; i < 4; i++)
            {
                Image image = GetPreviewBox(i).Image;
                GetPreviewBox(i).Image = null;
                image?.Dispose();
            }
        }

        /// <summary>把数值限制在角度控件允许的范围内。</summary>
        private static decimal ClampDecimal(decimal value, decimal minimum, decimal maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        /// <summary>
        /// 判断 ROI 区域是否达到可保存的最小尺寸。
        /// </summary>
        /// <param name="region">待判断 ROI。</param>
        /// <returns>有效返回 true。</returns>
        private static bool IsValidRegion(TDAIRoiRegion region)
        {
            return region != null &&
                region.Width >= MinimumRoiSize &&
                region.Height >= MinimumRoiSize;
        }
    }
}
