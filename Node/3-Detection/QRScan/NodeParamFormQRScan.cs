using OpenCvSharp;
using OpenCvSharp.Extensions;
using QRCodeRecognitionDemo.Models;
using QRCodeRecognitionDemo.Services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TDJS_Vision.Forms.YTMessageBox;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._4_Measurement.Common;

namespace TDJS_Vision.Node._3_Detection.QRScan
{
    /// <summary>
    /// 条码识别节点参数窗体，使用统一图像控件管理旋转区域和识别预览。
    /// </summary>
    public partial class NodeParamFormQRScan : FormBase, INodeParamForm
    {
        /// <summary>所属流程，用于手动刷新上游图像。</summary>
        private readonly Process _process;

        /// <summary>所属节点，用于限定上游运行范围。</summary>
        private readonly NodeBase _node;

        /// <summary>可替换的多码制识别服务。</summary>
        private readonly IBarcodeRecognitionService _recognitionService;

        /// <summary>保护非线程安全的识别器。</summary>
        private readonly SemaphoreSlim _recognitionGate = new SemaphoreSlim(1, 1);

        /// <summary>防止窗体资源被重复释放。</summary>
        private int _resourcesReleased;

        /// <summary>记录已确认区域的行坐标，静态 ROI 不再出现于动态 ROI 查询结果中。</summary>
        private float _confirmedRegionRow;

        /// <summary>记录已确认区域的列坐标。</summary>
        private float _confirmedRegionColumn;

        /// <summary>记录已确认区域的弧度角。</summary>
        private float _confirmedRegionPhi;

        /// <summary>记录已确认区域的半宽。</summary>
        private float _confirmedRegionLength1;

        /// <summary>记录已确认区域的半高。</summary>
        private float _confirmedRegionLength2;

        /// <summary>指示当前是否已将动态 ROI 确认为静态区域。</summary>
        private bool _hasConfirmedRegion;

        /// <summary>初始化条码识别参数窗体。</summary>
        public NodeParamFormQRScan(Process process, NodeBase nodeBase)
            : this(process, nodeBase, new OpenCvBarcodeRecognitionService())
        {
        }

        /// <summary>使用指定识别服务初始化参数窗体。</summary>
        internal NodeParamFormQRScan(Process process, NodeBase nodeBase, IBarcodeRecognitionService recognitionService)
        {
            InitializeComponent();
            _process = process;
            _node = nodeBase;
            _recognitionService = recognitionService ?? throw new ArgumentNullException(nameof(recognitionService));
            Shown += NodeParamFormQRScan_Shown;
            BindCodeTypes();
            UpdateRegionControlState();
        }

        /// <summary>获取或设置节点持久化参数。</summary>
        public INodeParam Params { get; set; }

        /// <summary>将保存参数还原到窗体控件。</summary>
        public void SetParam2Form()
        {
            NodeParamQRScan param = Params as NodeParamQRScan;
            if (param == null) return;

            nodeSubscription1.SetText(param.Text1, param.Text2);
            nodeSubscriptionPositionCorrection.SetText(param.CorrectionText1, param.CorrectionText2);
            comboBoxCodeType.SelectedValue = param.CodeType;
            numericUpDownTimeout.Value = Math.Max(numericUpDownTimeout.Minimum,
                Math.Min(numericUpDownTimeout.Maximum, param.TimeoutMilliseconds > 0 ? param.TimeoutMilliseconds : 1000));
            checkBoxEnableDetectionRegion.Checked = param.EnableDetectionRegion;
            checkBoxUsePositionCorrection.Checked = param.EnableDetectionRegion && param.UsePositionCorrection;
            RestoreRegion(param);
            UpdateRegionControlState();
        }

        /// <summary>绑定节点归属并限定两个订阅的数据类型。</summary>
        public void SetNodeBelong(NodeBase node)
        {
            nodeSubscription1.SetExpectedValueType<OutputImage>();
            nodeSubscription1.Init(node);
            nodeSubscriptionPositionCorrection.SetExpectedValueType<List<PositionCorrectionInfo>>();
            nodeSubscriptionPositionCorrection.Init(node);
        }

        /// <summary>使用当前参数识别条码，未启用区域时直接使用整图。</summary>
        public async Task<BarcodeRecognitionResult> RecognizeAsync(bool showPreview)
        {
            await _recognitionGate.WaitAsync().ConfigureAwait(true);
            Mat recognitionImage = null;
            Mat sourceImage = null;
            try
            {
                sourceImage = GetInputImageClone();
                NodeParamQRScan param = !showPreview && Params is NodeParamQRScan savedParam
                    ? savedParam
                    : BuildRuntimeParam();
                PositionCorrectionInfo correction = GetCurrentCorrection(param);
                recognitionImage = param.EnableDetectionRegion
                    ? ExtractRotatedRegion(sourceImage, param, correction)
                    : sourceImage.Clone();

                // WinForms 控件只允许在 UI 线程访问，进入后台识别前必须快照为普通值。
                BarcodeCodeType codeType = GetSelectedCodeType();
                int timeoutMilliseconds = decimal.ToInt32(numericUpDownTimeout.Value);
                BarcodeRecognitionResult result = await Task.Run(() => _recognitionService.Recognize(
                    recognitionImage, null, codeType, timeoutMilliseconds));
                if (showPreview)
                    ShowRecognitionOnSourceImage(sourceImage, param, correction, result);
                return result;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("条码识别失败，原因：" + ex.Message, ex);
            }
            finally
            {
                recognitionImage?.Dispose();
                sourceImage?.Dispose();
                _recognitionGate.Release();
            }
        }

        /// <summary>
        /// 始终在完整原图上显示识别结果；ROI 裁剪只是内部识别优化，不改变用户观察坐标系。
        /// </summary>
        private void ShowRecognitionOnSourceImage(Mat sourceImage, NodeParamQRScan param,
            PositionCorrectionInfo correction, BarcodeRecognitionResult result)
        {
            showImageControl1.SetImage(sourceImage.ToBitmap());
            showImageControl1.ClearAllRoi();

            if (param.EnableDetectionRegion)
            {
                List<PointF> regionPoints = BuildCurrentRegionPoints(param, correction)
                    .Select(point => new PointF(point.X, point.Y)).ToList();
                showImageControl1.AddStaticPolygon(regionPoints, Color.Lime, "条码识别区域");
            }

            foreach (BarcodeRecognitionItem item in result.Items)
            {
                List<PointF> corners = item.Corners
                    .Select(point => new PointF(point.X, point.Y))
                    .ToList();
                if (corners.Count < 3)
                {
                    RectangleSnapshot box = item.BoundingBox;
                    corners = new List<PointF>
                    {
                        new PointF(box.X, box.Y),
                        new PointF(box.X + box.Width, box.Y),
                        new PointF(box.X + box.Width, box.Y + box.Height),
                        new PointF(box.X, box.Y + box.Height)
                    };
                }

                if (param.EnableDetectionRegion)
                    corners = MapRecognitionPointsToSource(corners, param, correction);
                string label = $"{item.Index} {item.CodeType}：{item.Content}";
                showImageControl1.AddStaticPolygon(corners, Color.Lime, label);
            }
        }

        /// <summary>窗体首次显示时加载订阅图像。</summary>
        private void NodeParamFormQRScan_Shown(object sender, EventArgs e) => UpdateImage();

        /// <summary>绑定支持的码制。</summary>
        private void BindCodeTypes()
        {
            comboBoxCodeType.DisplayMember = "Text";
            comboBoxCodeType.ValueMember = "Value";
            comboBoxCodeType.DataSource = ((BarcodeCodeType[])Enum.GetValues(typeof(BarcodeCodeType)))
                .Select(item => new BarcodeCodeTypeItem(item, item.GetDisplayName())).ToList();
        }

        /// <summary>获取当前选择的码制。</summary>
        private BarcodeCodeType GetSelectedCodeType() => comboBoxCodeType.SelectedValue is BarcodeCodeType value
            ? value : BarcodeCodeType.Automatic;

        /// <summary>取得当前输入图像的独立副本。</summary>
        private Mat GetInputImageClone()
        {
            OutputImage output = nodeSubscription1.GetValue<OutputImage>();
            if (output?.Bitmaps == null || output.Bitmaps.Count == 0 || output.Bitmaps[0] == null || output.Bitmaps[0].Empty())
                throw new InvalidOperationException("输入图像为空，请检查图像订阅。");
            return output.Bitmaps[0].Clone();
        }

        /// <summary>从当前订阅结果刷新唯一图像控件。</summary>
        private void UpdateImage()
        {
            try
            {
                using (Mat source = GetInputImageClone())
                {
                    showImageControl1.SetImage(source.ToBitmap());
                }
                RestoreRegion(Params as NodeParamQRScan);
            }
            catch (Exception)
            {
                showImageControl1.SetImage(null);
            }
        }

        /// <summary>恢复保存的旋转矩形区域。</summary>
        private void RestoreRegion(NodeParamQRScan param)
        {
            showImageControl1.ClearAllRoi();
            if (param?.EnableDetectionRegion == true && param.RegionLength1 > 0 && param.RegionLength2 > 0)
            {
                SetConfirmedRegion(param.RegionRow, param.RegionColumn, param.RegionPhi,
                    param.RegionLength1, param.RegionLength2);
                showImageControl1.AddStaticRotatedRect(param.RegionRow, param.RegionColumn, param.RegionPhi,
                    param.RegionLength1, param.RegionLength2, 1.5F, Color.Lime);
            }
            else
            {
                _hasConfirmedRegion = false;
            }
        }

        /// <summary>区域开关改变时更新操作状态。</summary>
        private void checkBoxEnableDetectionRegion_CheckedChanged(object sender, EventArgs e)
        {
            if (!checkBoxEnableDetectionRegion.Checked)
            {
                checkBoxUsePositionCorrection.Checked = false;
                showImageControl1.ClearAllRoi();
                _hasConfirmedRegion = false;
            }
            UpdateRegionControlState();
        }

        /// <summary>位置跟随开关改变时更新订阅状态。</summary>
        private void checkBoxUsePositionCorrection_CheckedChanged(object sender, EventArgs e) => UpdateRegionControlState();

        /// <summary>使得位置跟随只能在启用区域后配置。</summary>
        private void UpdateRegionControlState()
        {
            bool regionEnabled = checkBoxEnableDetectionRegion.Checked;
            checkBoxUsePositionCorrection.Enabled = regionEnabled;
            nodeSubscriptionPositionCorrection.Enabled = regionEnabled && checkBoxUsePositionCorrection.Checked;
            buttonDrawRoi.Enabled = regionEnabled;
            buttonConfirmRoi.Enabled = regionEnabled;
        }

        /// <summary>在图像中创建一个可编辑的默认旋转矩形。</summary>
        private void buttonDrawRoi_Click(object sender, EventArgs e)
        {
            UpdateImage();
            try
            {
                using (Mat source = GetInputImageClone())
                {
                    float halfWidth = Math.Max(20F, source.Width * 0.25F);
                    float halfHeight = Math.Max(15F, source.Height * 0.15F);
                    showImageControl1.ClearAllRoi();
                    showImageControl1.AddRoiRotatedRect(source.Height * 0.5F, source.Width * 0.5F,
                        0F, halfWidth, halfHeight, 1.5F, Color.Lime, "条码识别区域");
                    _hasConfirmedRegion = false;
                }
            }
            catch (Exception ex)
            {
                MessageBoxTD.Show("绘制区域失败，原因：" + ex.Message);
            }
        }

        /// <summary>确认当前旋转矩形已经有效绘制。</summary>
        private void buttonConfirmRoi_Click(object sender, EventArgs e)
        {
            var regions = showImageControl1.GetAllRotatedRectInfos();
            if (regions.Count == 0)
            {
                MessageBoxTD.Show("请先绘制旋转矩形检测区域！");
                return;
            }

            var region = regions[0];
            SetConfirmedRegion(region.Row, region.Column, region.Phi, region.Length1, region.Length2);
            showImageControl1.ClearDynamicRoi();
            showImageControl1.AddStaticRotatedRect(region.Row, region.Column, region.Phi,
                region.Length1, region.Length2, 1.5F, Color.Lime);
        }

        /// <summary>运行上游节点后刷新图像。</summary>
        private async void buttonRefresh_Click(object sender, EventArgs e)
        {
            try { await _process.RunForUpdateImages(_node); UpdateImage(); }
            catch (Exception ex) { MessageBoxTD.Show("刷新图像失败，原因：" + ex.Message); }
        }

        /// <summary>手动执行识别并在唯一图像控件中显示结果。</summary>
        private async void buttonRun_Click(object sender, EventArgs e)
        {
            try
            {
                // 识别结果已直接叠加在原图上，成功时不再用弹窗打断连续调参。
                using (BarcodeRecognitionResult result = await RecognizeAsync(true))
                {
                }
            }
            catch (Exception ex) { MessageBoxTD.Show(ex.Message); }
        }

        /// <summary>保存参数并隐藏窗体。</summary>
        private void buttonSave_Click(object sender, EventArgs e)
        {
            if (SaveParams()) Hide();
        }

        /// <summary>校验并保存订阅、旋转区域、位置跟随及识别参数。</summary>
        private bool SaveParams()
        {
            try
            {
                NodeParamQRScan param = BuildRuntimeParam();
                Params = param;
                return true;
            }
            catch (Exception ex)
            {
                MessageBoxTD.Show("参数设置异常：" + ex.Message);
                return false;
            }
        }

        /// <summary>从控件状态创建当前运行参数。</summary>
        private NodeParamQRScan BuildRuntimeParam()
        {
            if (string.IsNullOrWhiteSpace(nodeSubscription1.GetText1()) || string.IsNullOrWhiteSpace(nodeSubscription1.GetText2()))
                throw new InvalidOperationException("请选择输入图像。");
            var param = new NodeParamQRScan
            {
                Text1 = nodeSubscription1.GetText1(), Text2 = nodeSubscription1.GetText2(),
                CodeType = GetSelectedCodeType(), TimeoutMilliseconds = decimal.ToInt32(numericUpDownTimeout.Value),
                EnableDetectionRegion = checkBoxEnableDetectionRegion.Checked,
                UsePositionCorrection = checkBoxEnableDetectionRegion.Checked && checkBoxUsePositionCorrection.Checked,
                CorrectionText1 = checkBoxUsePositionCorrection.Checked ? nodeSubscriptionPositionCorrection.GetText1() : string.Empty,
                CorrectionText2 = checkBoxUsePositionCorrection.Checked ? nodeSubscriptionPositionCorrection.GetText2() : string.Empty
            };
            if (param.UsePositionCorrection && (string.IsNullOrWhiteSpace(param.CorrectionText1) || string.IsNullOrWhiteSpace(param.CorrectionText2)))
                throw new InvalidOperationException("启用位置跟随后，请选择位置修正结果。");
            if (param.EnableDetectionRegion)
            {
                if (!_hasConfirmedRegion)
                    throw new InvalidOperationException("请先绘制并确认旋转矩形检测区域。");
                param.RegionRow = _confirmedRegionRow;
                param.RegionColumn = _confirmedRegionColumn;
                param.RegionPhi = _confirmedRegionPhi;
                param.RegionLength1 = _confirmedRegionLength1;
                param.RegionLength2 = _confirmedRegionLength2;
                if (param.UsePositionCorrection)
                {
                    NodeParamQRScan saved = Params as NodeParamQRScan;
                    param.RegionCorrectionReference = saved?.RegionCorrectionReference ?? CloneCorrection(GetCurrentCorrection(param));
                }
            }
            return param;
        }

        /// <summary>保存已确认的旋转矩形几何，供静态显示、保存和识别共用。</summary>
        private void SetConfirmedRegion(float row, float column, float phi, float length1, float length2)
        {
            _confirmedRegionRow = row;
            _confirmedRegionColumn = column;
            _confirmedRegionPhi = phi;
            _confirmedRegionLength1 = length1;
            _confirmedRegionLength2 = length2;
            _hasConfirmedRegion = length1 > 0F && length2 > 0F;
        }

        /// <summary>获取当前第一个有效位置修正结果。</summary>
        private PositionCorrectionInfo GetCurrentCorrection(NodeParamQRScan param)
        {
            if (param == null || !param.UsePositionCorrection) return null;
            PositionCorrectionInfo correction = nodeSubscriptionPositionCorrection.GetValue<List<PositionCorrectionInfo>>()
                ?.FirstOrDefault(item => item != null && item.IsValid);
            PositionCorrectionHelper.EnsureValid(correction);
            return correction;
        }

        /// <summary>复制位置修正快照，避免引用上游可变结果。</summary>
        private static PositionCorrectionInfo CloneCorrection(PositionCorrectionInfo source)
        {
            if (source == null) return null;
            return new PositionCorrectionInfo
            {
                IsValid = source.IsValid, BaseX = source.BaseX, BaseY = source.BaseY, BaseAngle = source.BaseAngle,
                BaseScaleX = source.BaseScaleX, BaseScaleY = source.BaseScaleY, CurrentX = source.CurrentX,
                CurrentY = source.CurrentY, CurrentAngle = source.CurrentAngle,
                CurrentScaleX = source.CurrentScaleX, CurrentScaleY = source.CurrentScaleY
            };
        }

        /// <summary>将旋转矩形透视展平为紧凑图像，减少识别像素量并排除区域外干扰。</summary>
        private static Mat ExtractRotatedRegion(Mat source, NodeParamQRScan param, PositionCorrectionInfo correction)
        {
            Point2f[] sourcePoints = BuildCurrentRegionPoints(param, correction);
            int width = Math.Max(1, (int)Math.Round(param.RegionLength1 * 2F));
            int height = Math.Max(1, (int)Math.Round(param.RegionLength2 * 2F));
            Point2f[] destinationPoints = BuildRecognitionImageCorners(width, height);
            using (Mat matrix = Cv2.GetPerspectiveTransform(sourcePoints, destinationPoints))
            {
                var result = new Mat();
                Cv2.WarpPerspective(source, result, matrix, new OpenCvSharp.Size(width, height),
                    InterpolationFlags.Linear, BorderTypes.Constant, Scalar.White);
                return result;
            }
        }

        /// <summary>根据保存区域和当前位置修正构建原图上的四个顶点。</summary>
        private static Point2f[] BuildCurrentRegionPoints(NodeParamQRScan param, PositionCorrectionInfo correction)
        {
            var rect = new RotatedRect(new Point2f(param.RegionColumn, param.RegionRow),
                new Size2f(param.RegionLength1 * 2F, param.RegionLength2 * 2F),
                (float)(param.RegionPhi * 180.0 / Math.PI));
            Point2f[] sourcePoints = rect.Points();
            if (correction == null) return sourcePoints;

            for (int index = 0; index < sourcePoints.Length; index++)
            {
                PointF point = new PointF(sourcePoints[index].X, sourcePoints[index].Y);
                if (param.RegionCorrectionReference != null)
                    point = param.RegionCorrectionReference.InverseTransformPoint(point.X, point.Y);
                point = correction.TransformPoint(point.X, point.Y);
                sourcePoints[index] = new Point2f(point.X, point.Y);
            }
            return sourcePoints;
        }

        /// <summary>构建内部识别图的四个顶点，顺序与 OpenCV 旋转矩形顶点一致。</summary>
        private static Point2f[] BuildRecognitionImageCorners(int width, int height)
        {
            return new[]
            {
                new Point2f(0, height - 1), new Point2f(0, 0),
                new Point2f(width - 1, 0), new Point2f(width - 1, height - 1)
            };
        }

        /// <summary>把内部 ROI 识别图上的结果点逆透视变换回完整原图坐标。</summary>
        private static List<PointF> MapRecognitionPointsToSource(IEnumerable<PointF> points,
            NodeParamQRScan param, PositionCorrectionInfo correction)
        {
            int width = Math.Max(1, (int)Math.Round(param.RegionLength1 * 2F));
            int height = Math.Max(1, (int)Math.Round(param.RegionLength2 * 2F));
            Point2f[] recognitionCorners = BuildRecognitionImageCorners(width, height);
            Point2f[] sourceCorners = BuildCurrentRegionPoints(param, correction);
            using (Mat matrix = Cv2.GetPerspectiveTransform(recognitionCorners, sourceCorners))
            {
                var result = new List<PointF>();
                foreach (PointF point in points)
                {
                    double denominator = matrix.At<double>(2, 0) * point.X +
                        matrix.At<double>(2, 1) * point.Y + matrix.At<double>(2, 2);
                    if (Math.Abs(denominator) < 1E-9) continue;
                    float x = (float)((matrix.At<double>(0, 0) * point.X +
                        matrix.At<double>(0, 1) * point.Y + matrix.At<double>(0, 2)) / denominator);
                    float y = (float)((matrix.At<double>(1, 0) * point.X +
                        matrix.At<double>(1, 1) * point.Y + matrix.At<double>(1, 2)) / denominator);
                    result.Add(new PointF(x, y));
                }
                return result;
            }
        }

        /// <summary>释放识别服务、同步对象和图像资源。</summary>
        private void ReleaseImageResources()
        {
            if (Interlocked.Exchange(ref _resourcesReleased, 1) != 0) return;
            showImageControl1.SetImage(null);
            (_recognitionService as IDisposable)?.Dispose();
            _recognitionGate.Dispose();
        }

        /// <summary>为下拉框提供码制值和中文显示文本。</summary>
        private sealed class BarcodeCodeTypeItem
        {
            /// <summary>初始化码制下拉项。</summary>
            internal BarcodeCodeTypeItem(BarcodeCodeType value, string text) { Value = value; Text = text; }
            /// <summary>获取实际码制值。</summary>
            public BarcodeCodeType Value { get; }
            /// <summary>获取用户可见的中文名称。</summary>
            public string Text { get; }
        }
    }
}
