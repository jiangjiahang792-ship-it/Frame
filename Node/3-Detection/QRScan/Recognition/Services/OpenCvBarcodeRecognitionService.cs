#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using OpenCvSharp;
using QRCodeRecognitionDemo.Models;
using ZXingCpp;
using CvPoint = OpenCvSharp.Point;
using CvSize = OpenCvSharp.Size;
using CppBarcode = ZXingCpp.Barcode;
using CppBarcodeFormat = ZXingCpp.BarcodeFormat;
using CppBarcodeReader = ZXingCpp.BarcodeReader;

namespace QRCodeRecognitionDemo.Services;

/// <summary>
/// 基于 OpenCV 图像处理、QRCodeDetector 和 ZXingCpp 的多码制工业条码识别服务。
/// </summary>
public sealed class OpenCvBarcodeRecognitionService : IBarcodeRecognitionService, IDisposable
{
    /// <summary>
    /// DPM ROI 四周自动补充的最小上下文像素，避免紧框截断定位边附近的背景。
    /// </summary>
    private const int MinimumDpmRoiPadding = 40;

    /// <summary>
    /// DPM ROI 四周自动补充的最大上下文像素，限制额外检测面积和识别耗时。
    /// </summary>
    private const int MaximumDpmRoiPadding = 120;

    /// <summary>
    /// DPM ROI 上下文相对短边的扩展比例。
    /// </summary>
    private const double DpmRoiPaddingRatio = 0.25;

    /// <summary>
    /// 用于识别 QR Code 与多 QR Code 的 OpenCV 检测器。
    /// </summary>
    private readonly QRCodeDetector _qrCodeDetector = new();

    /// <summary>
    /// 用于恢复工业 Data Matrix DPM 标准模块网格的可插拔解码器。
    /// </summary>
    private readonly IDpmGridDecoder _dpmGridDecoder;

    /// <summary>
    /// 用于识别 GS1 DotCode 的可插拔 OpenCV 点阵后端。
    /// </summary>
    private readonly IDotCodeDecoder _dotCodeDecoder;

    /// <summary>
    /// 当前服务可识别或尝试识别的工业常见一维码和二维码类型。
    /// </summary>
    public IReadOnlyList<string> SupportedCodeTypes { get; } =
        ((BarcodeCodeType[])Enum.GetValues(typeof(BarcodeCodeType)))
            .Select(codeType => codeType.GetDisplayName())
            .ToArray();

    /// <summary>
    /// 初始化 OpenCV 条码识别服务。
    /// </summary>
    public OpenCvBarcodeRecognitionService()
        : this(new OpenCvDpmGridDecoder(), new OpenCvDotCodeDecoder())
    {
    }

    /// <summary>
    /// 使用指定 DPM 网格解码器初始化多码制识别服务。
    /// </summary>
    /// <param name="dpmGridDecoder">工业 DPM 模块网格恢复解码器。</param>
    /// <param name="dotCodeDecoder">GS1 DotCode 专用解码器。</param>
    public OpenCvBarcodeRecognitionService(
        IDpmGridDecoder dpmGridDecoder,
        IDotCodeDecoder dotCodeDecoder)
    {
        _dpmGridDecoder = dpmGridDecoder ?? throw new ArgumentNullException(nameof(dpmGridDecoder));
        _dotCodeDecoder = dotCodeDecoder ?? throw new ArgumentNullException(nameof(dotCodeDecoder));
        _qrCodeDetector.SetEpsX(0.2);
        _qrCodeDetector.SetEpsY(0.2);
    }

    /// <inheritdoc />
    public BarcodeRecognitionResult Recognize(
        Mat image,
        Rect? roi,
        BarcodeCodeType codeType,
        int timeoutMilliseconds = 200)
    {
        if (image.Empty())
        {
            throw new ArgumentException("图像不能为空。", nameof(image));
        }

        if (timeoutMilliseconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds), "识别超时必须大于 0 毫秒。");
        }

        var stopwatch = Stopwatch.StartNew();
        using var timeoutSource = new CancellationTokenSource(timeoutMilliseconds);
        var cancellationToken = timeoutSource.Token;
        var selectedRoi = roi.HasValue
            ? BoundRect(roi.Value, image.Width, image.Height)
            : new Rect(0, 0, image.Width, image.Height);
        var recognitionRoi = roi.HasValue && codeType == BarcodeCodeType.DataMatrixDpm
            ? ExpandDpmRecognitionRoi(selectedRoi, image.Width, image.Height)
            : selectedRoi;
        var isDpmRoiExpanded = !AreRectsEqual(selectedRoi, recognitionRoi);
        using var searchImage = new Mat(image, recognitionRoi);
        var result = new BarcodeRecognitionResult
        {
            SearchRegion = roi.HasValue ? RectangleSnapshot.FromRect(selectedRoi) : null,
            VisualizationImage = image.Clone(),
        };

        var dotCodeTimedOut = false;
        string? dotCodeError = null;
        if (codeType == BarcodeCodeType.Gs1DotCode)
        {
            var outcome = RecognizeDotCodeWithinRemainingTime(
                searchImage,
                recognitionRoi,
                result,
                stopwatch,
                timeoutMilliseconds,
                cancellationToken);
            dotCodeTimedOut = outcome.IsTimedOut;
            dotCodeError = outcome.ErrorMessage;
        }
        else
        {
            var uniqueContents = new HashSet<string>(StringComparer.Ordinal);
            var useOpenCvQr = codeType is BarcodeCodeType.Automatic or BarcodeCodeType.QrCode;
            var zxingReader = CreateZxingReader(codeType);
            if (codeType == BarcodeCodeType.DataMatrixDpm)
            {
                AddDpmGridResults(
                    searchImage,
                    recognitionRoi,
                    selectedRoi,
                    isDpmRoiExpanded,
                    result,
                    cancellationToken);
            }

            if (result.Items.Count == 0 && !cancellationToken.IsCancellationRequested)
            {
                foreach (var candidate in BuildRecognitionCandidates(searchImage, codeType))
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        candidate.Image.Dispose();
                        break;
                    }

                    using (candidate.Image)
                    {
                        if (useOpenCvQr)
                        {
                            AddMultiCodeResults(candidate, recognitionRoi, result, uniqueContents);
                            AddSingleCodeResult(candidate, recognitionRoi, result, uniqueContents);
                        }

                        AddZxingResults(
                            zxingReader,
                            candidate,
                            recognitionRoi,
                            result,
                            uniqueContents,
                            isDpmRoiExpanded ? selectedRoi : null);

                        if (candidate.IsDiagnosticBinary)
                        {
                            result.DiagnosticBinaryImage?.Dispose();
                            result.DiagnosticBinaryImage = candidate.Image.Clone();
                        }
                    }

                    if (result.Items.Count > 0 && candidate.Name != "原图")
                    {
                        break;
                    }
                }
            }

            if (codeType == BarcodeCodeType.Automatic && result.Items.Count == 0 && !cancellationToken.IsCancellationRequested)
            {
                var outcome = RecognizeDotCodeWithinRemainingTime(
                    searchImage,
                    recognitionRoi,
                    result,
                    stopwatch,
                    timeoutMilliseconds,
                    cancellationToken);
                dotCodeTimedOut = outcome.IsTimedOut;
            }
        }

        DrawRecognitionOverlay(result.VisualizationImage!, selectedRoi, result.Items);
        stopwatch.Stop();
        result.Elapsed = stopwatch.Elapsed;
        result.IsTimedOut = dotCodeTimedOut
            || cancellationToken.IsCancellationRequested
            || result.Elapsed.TotalMilliseconds >= timeoutMilliseconds;
        result.Summary = !string.IsNullOrWhiteSpace(dotCodeError) && result.Items.Count == 0
            ? dotCodeError!
            : result.IsTimedOut
            ? result.Items.Count == 0
                ? $"识别超时（限制 {timeoutMilliseconds} ms），未识别到{codeType.GetDisplayName()}。"
                : $"识别超时（限制 {timeoutMilliseconds} ms），已识别到 {result.Items.Count} 个{codeType.GetDisplayName()}。"
            : result.Items.Count == 0
                ? $"未识别到{codeType.GetDisplayName()}，耗时 {result.Elapsed.TotalMilliseconds:F0} ms。"
                : $"识别到 {result.Items.Count} 个{codeType.GetDisplayName()}，耗时 {result.Elapsed.TotalMilliseconds:F0} ms。";
        return result;
    }

    /// <summary>
    /// 使用剩余总时限调用 GS1 DotCode 后端并合并全部结果。
    /// </summary>
    /// <param name="searchImage">当前 ROI 或全图搜索区域。</param>
    /// <param name="roi">搜索区域在原图中的坐标。</param>
    /// <param name="result">统一识别结果容器。</param>
    /// <param name="stopwatch">本次总识别计时器。</param>
    /// <param name="timeoutMilliseconds">本次识别总时限。</param>
    /// <param name="cancellationToken">总识别取消令牌。</param>
    /// <returns>DotCode 后端执行结果。</returns>
    private DotCodeDecodeOutcome RecognizeDotCodeWithinRemainingTime(
        Mat searchImage,
        Rect roi,
        BarcodeRecognitionResult result,
        Stopwatch stopwatch,
        int timeoutMilliseconds,
        CancellationToken cancellationToken)
    {
        var remainingMilliseconds = timeoutMilliseconds - (int)Math.Ceiling(stopwatch.Elapsed.TotalMilliseconds);
        if (remainingMilliseconds <= 0 || cancellationToken.IsCancellationRequested)
        {
            return new DotCodeDecodeOutcome { IsTimedOut = true };
        }

        var outcome = _dotCodeDecoder.DecodeAll(searchImage, remainingMilliseconds, cancellationToken);
        foreach (var item in outcome.Items)
        {
            var corners = item.Corners
                .Select(point => new Point2f(point.X + roi.X, point.Y + roi.Y))
                .ToArray();
            result.Items.Add(CreateItem(
                result.Items.Count + 1,
                "GS1 DotCode",
                item.Content,
                corners,
                "OpenCV点阵恢复",
                "OpenCV DotCode"));
        }

        return outcome;
    }

    /// <summary>
    /// 恢复图像中全部 DPM 标准模块网格并逐个加入解码结果。
    /// </summary>
    /// <param name="searchImage">当前 ROI 或全图搜索区域。</param>
    /// <param name="roi">搜索区域在原图中的坐标。</param>
    /// <param name="selectedRoi">用户实际选择的 ROI，用于排除扩展区内的相邻码。</param>
    /// <param name="isRoiExpanded">是否为紧框 ROI 自动补充了上下文。</param>
    /// <param name="result">统一识别结果容器。</param>
    private void AddDpmGridResults(
        Mat searchImage,
        Rect roi,
        Rect selectedRoi,
        bool isRoiExpanded,
        BarcodeRecognitionResult result,
        CancellationToken cancellationToken)
    {
        var dpmResults = _dpmGridDecoder.DecodeAll(searchImage, cancellationToken);
        foreach (var dpmResult in dpmResults)
        {
            var corners = dpmResult.Corners
                .Select(point => new Point2f(point.X + roi.X, point.Y + roi.Y))
                .ToArray();
            if (isRoiExpanded && !IsCodeCenteredInRoi(corners, selectedRoi))
            {
                continue;
            }

            result.Items.Add(CreateItem(
                result.Items.Count + 1,
                "Data Matrix",
                dpmResult.Content,
                corners,
                isRoiExpanded
                    ? $"DPM网格恢复 {dpmResult.Rows}x{dpmResult.Columns}（ROI智能扩展）"
                    : $"DPM网格恢复 {dpmResult.Rows}x{dpmResult.Columns}",
                "OpenCV旋转网格恢复 + ZXing纠错"));
        }
    }

    /// <summary>
    /// 按用户选择创建只启用对应码制的 ZXing 解码器，减少无效扫描。
    /// </summary>
    /// <param name="codeType">用户选择的条码类型。</param>
    /// <returns>已配置识别格式的 ZXing 解码器。</returns>
    private static CppBarcodeReader CreateZxingReader(BarcodeCodeType codeType)
    {
        return new CppBarcodeReader
        {
            Formats = GetZxingFormats(codeType),
            TryRotate = true,
            TryInvert = true,
            TryDownscale = true,
            TryHarder = true,
            MaxNumberOfSymbols = 64,
            ReturnErrors = false,
        };
    }

    /// <summary>
    /// 将界面码类型映射为 ZXing 支持的格式集合。
    /// </summary>
    /// <param name="codeType">用户选择的条码类型。</param>
    /// <returns>ZXing 格式集合。</returns>
    private static BarcodeFormats GetZxingFormats(BarcodeCodeType codeType)
    {
        return codeType switch
        {
            BarcodeCodeType.QrCode => CppBarcodeFormat.QRCode,
            BarcodeCodeType.DataMatrix or BarcodeCodeType.DataMatrixDpm => CppBarcodeFormat.DataMatrix,
            BarcodeCodeType.Aztec => CppBarcodeFormat.Aztec,
            BarcodeCodeType.Pdf417 => CppBarcodeFormat.PDF417,
            BarcodeCodeType.MaxiCode => CppBarcodeFormat.MaxiCode,
            BarcodeCodeType.LinearAutomatic => CppBarcodeFormat.AllLinear,
            BarcodeCodeType.Code128 => CppBarcodeFormat.Code128,
            BarcodeCodeType.Code39 => CppBarcodeFormat.Code39,
            BarcodeCodeType.Code93 => CppBarcodeFormat.Code93,
            BarcodeCodeType.EanUpc => CppBarcodeFormat.EANUPC,
            BarcodeCodeType.Itf => BarcodeFormats.Parse("ITF,ITF14"),
            BarcodeCodeType.Codabar => CppBarcodeFormat.Codabar,
            BarcodeCodeType.Gs1DataBar => CppBarcodeFormat.DataBar,
            _ => CppBarcodeFormat.AllReadable,
        };
    }

    /// <summary>
    /// 构建适配工业现场低对比、轻微模糊、反光和小码的图像处理候选。
    /// </summary>
    /// <param name="image">ROI 或全图区域。</param>
    /// <returns>候选图像序列。</returns>
    private static IEnumerable<RecognitionCandidate> BuildRecognitionCandidates(Mat image, BarcodeCodeType codeType)
    {
        yield return new RecognitionCandidate("原图", image.Clone(), 1.0, false, 0, 0);

        if (codeType == BarcodeCodeType.DataMatrixDpm)
        {
            foreach (var candidate in BuildDpmRecognitionCandidates(image))
            {
                yield return candidate;
            }

            yield break;
        }

        using var gray = new Mat();
        Cv2.CvtColor(image, gray, ColorConversionCodes.BGR2GRAY);

        using var denoised = new Mat();
        Cv2.GaussianBlur(gray, denoised, new CvSize(3, 3), 0);

        using var clahe = Cv2.CreateCLAHE(2.0, new CvSize(8, 8));
        using var enhanced = new Mat();
        clahe.Apply(denoised, enhanced);
        yield return new RecognitionCandidate("灰度增强", enhanced.Clone(), 1.0, false, 0, 0);

        var otsu = new Mat();
        Cv2.Threshold(enhanced, otsu, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);
        yield return new RecognitionCandidate("Otsu二值", otsu, 1.0, true, 0, 0);

        var adaptive = new Mat();
        Cv2.AdaptiveThreshold(enhanced, adaptive, 255, AdaptiveThresholdTypes.GaussianC, ThresholdTypes.Binary, 31, 5);
        yield return new RecognitionCandidate("自适应二值", adaptive, 1.0, true, 0, 0);

        if (Math.Max(image.Width, image.Height) < 1800)
        {
            var scale = Math.Max(1.5, Math.Min(3.0, 1800.0 / Math.Max(image.Width, image.Height)));
            var upscaled = new Mat();
            Cv2.Resize(enhanced, upscaled, new CvSize(0, 0), scale, scale, InterpolationFlags.Cubic);
            yield return new RecognitionCandidate("小码放大", upscaled, scale, false, 0, 0);
        }
    }

    /// <summary>
    /// 构建适配金属表面反光、纹理和静区不足的 Data Matrix DPM 候选图像。
    /// </summary>
    /// <param name="image">ROI 或全图区域。</param>
    /// <returns>DPM 专用候选图像序列。</returns>
    private static IEnumerable<RecognitionCandidate> BuildDpmRecognitionCandidates(Mat image)
    {
        using var gray = new Mat();
        Cv2.CvtColor(image, gray, ColorConversionCodes.BGR2GRAY);

        using var background = new Mat();
        Cv2.GaussianBlur(gray, background, new CvSize(0, 0), 12);

        using var normalized = new Mat();
        Cv2.AddWeighted(gray, 1.8, background, -0.8, 0, normalized);

        using var clahe = Cv2.CreateCLAHE(3.0, new CvSize(8, 8));
        using var enhanced = new Mat();
        clahe.Apply(normalized, enhanced);
        yield return CreatePaddedCandidate("DPM局部增强", enhanced, 1.0, false);

        using var denoised = new Mat();
        Cv2.MedianBlur(enhanced, denoised, 3);

        using var otsu = new Mat();
        Cv2.Threshold(denoised, otsu, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);
        yield return CreatePaddedCandidate("DPM-Otsu补静区", otsu, 1.0, true);

        using var adaptive = new Mat();
        Cv2.AdaptiveThreshold(denoised, adaptive, 255, AdaptiveThresholdTypes.GaussianC, ThresholdTypes.Binary, 31, 7);
        yield return CreatePaddedCandidate("DPM自适应补静区", adaptive, 1.0, true);

        const double scale = 2.5;
        using var upscaled = new Mat();
        Cv2.Resize(adaptive, upscaled, new CvSize(0, 0), scale, scale, InterpolationFlags.Nearest);
        yield return CreatePaddedCandidate("DPM模块放大", upscaled, scale, true);
    }

    /// <summary>
    /// 为候选图像增加白色静区，并记录静区对坐标映射造成的偏移。
    /// </summary>
    /// <param name="name">识别流水线名称。</param>
    /// <param name="image">需要补静区的候选图像。</param>
    /// <param name="scale">候选图像相对原始 ROI 的缩放比例。</param>
    /// <param name="isDiagnosticBinary">是否为可展示的诊断二值图。</param>
    /// <returns>补静区后的识别候选。</returns>
    private static RecognitionCandidate CreatePaddedCandidate(string name, Mat image, double scale, bool isDiagnosticBinary)
    {
        var padding = CompatibilityMath.Clamp(Math.Min(image.Width, image.Height) / 12, 16, 80);
        var padded = new Mat();
        Cv2.CopyMakeBorder(image, padded, padding, padding, padding, padding, BorderTypes.Constant, Scalar.White);
        return new RecognitionCandidate(name, padded, scale, isDiagnosticBinary, padding, padding);
    }

    /// <summary>
    /// 尝试通过 OpenCV 多码检测入口批量解码 QR Code。
    /// </summary>
    /// <param name="candidate">预处理候选图像。</param>
    /// <param name="roi">候选图像对应的原图 ROI。</param>
    /// <param name="result">识别结果容器。</param>
    /// <param name="uniqueContents">已加入的内容集合。</param>
    private void AddMultiCodeResults(
        RecognitionCandidate candidate,
        Rect roi,
        BarcodeRecognitionResult result,
        ISet<string> uniqueContents)
    {
        if (!_qrCodeDetector.DetectMulti(candidate.Image, out var points) || points.Length < 4)
        {
            return;
        }

        if (!_qrCodeDetector.DecodeMulti(candidate.Image, points, out var decodedInfo))
        {
            return;
        }

        var codeCount = Math.Min(decodedInfo.Length, points.Length / 4);
        for (var index = 0; index < codeCount; index++)
        {
            var text = decodedInfo[index];
            if (string.IsNullOrWhiteSpace(text) || !uniqueContents.Add(BuildDeduplicationKey("QR Code", text!)))
            {
                continue;
            }

            var corners = points
                .Skip(index * 4)
                .Take(4)
                .Select(point => TransformCandidatePoint(point, candidate, roi))
                .ToArray();
            result.Items.Add(CreateItem(result.Items.Count + 1, "QR Code", text!, corners, candidate.Name, "OpenCV QRCodeDetector"));
        }
    }

    /// <summary>
    /// 尝试通过 OpenCV 单码入口解码 QR Code，作为多码入口未返回内容时的补充。
    /// </summary>
    /// <param name="candidate">预处理候选图像。</param>
    /// <param name="roi">候选图像对应的原图 ROI。</param>
    /// <param name="result">识别结果容器。</param>
    /// <param name="uniqueContents">已加入的内容集合。</param>
    private void AddSingleCodeResult(
        RecognitionCandidate candidate,
        Rect roi,
        BarcodeRecognitionResult result,
        ISet<string> uniqueContents)
    {
        using var straightCode = new Mat();
        var text = _qrCodeDetector.DetectAndDecode(candidate.Image, out var points, straightCode);
        if (string.IsNullOrWhiteSpace(text) || points.Length < 4 || !uniqueContents.Add(BuildDeduplicationKey("QR Code", text)))
        {
            return;
        }

        var corners = points
            .Take(4)
            .Select(point => TransformCandidatePoint(point, candidate, roi))
            .ToArray();
        result.Items.Add(CreateItem(result.Items.Count + 1, "QR Code", text, corners, candidate.Name, "OpenCV QRCodeDetector"));
    }

    /// <summary>
    /// 尝试通过 ZXing 多码制解码器识别工业常见一维码和二维码。
    /// </summary>
    /// <param name="zxingReader">已按用户选择配置格式的 ZXing 解码器。</param>
    /// <param name="candidate">预处理候选图像。</param>
    /// <param name="roi">候选图像对应的原图 ROI。</param>
    /// <param name="result">识别结果容器。</param>
    /// <param name="uniqueContents">已加入的内容集合。</param>
    /// <param name="selectedRoi">可选的用户原始 ROI，用于排除智能扩展区中的相邻码。</param>
    private void AddZxingResults(
        CppBarcodeReader zxingReader,
        RecognitionCandidate candidate,
        Rect roi,
        BarcodeRecognitionResult result,
        ISet<string> uniqueContents,
        Rect? selectedRoi)
    {
        using var gray = new Mat();
        if (candidate.Image.Channels() == 1)
        {
            candidate.Image.CopyTo(gray);
        }
        else
        {
            Cv2.CvtColor(candidate.Image, gray, ColorConversionCodes.BGR2GRAY);
        }

        var imageView = new ImageView(gray.Data, gray.Width, gray.Height, ImageFormat.Lum);
        var decodeResults = zxingReader.From(imageView);
        foreach (var decodeResult in decodeResults)
        {
            using (decodeResult)
            {
                AddZxingResultItem(
                    decodeResult,
                    candidate,
                    roi,
                    gray.Width,
                    gray.Height,
                    result,
                    uniqueContents,
                    selectedRoi);
            }
        }
    }

    /// <summary>
    /// 将 ZXing 解码结果加入统一结果容器。
    /// </summary>
    /// <param name="decodeResult">ZXing 解码结果。</param>
    /// <param name="candidate">预处理候选图像。</param>
    /// <param name="roi">候选图像对应的原图 ROI。</param>
    /// <param name="candidateWidth">候选图像宽度。</param>
    /// <param name="candidateHeight">候选图像高度。</param>
    /// <param name="result">识别结果容器。</param>
    /// <param name="uniqueContents">已加入的内容集合。</param>
    /// <param name="selectedRoi">可选的用户原始 ROI，用于排除智能扩展区中的相邻码。</param>
    private static void AddZxingResultItem(
        CppBarcode decodeResult,
        RecognitionCandidate candidate,
        Rect roi,
        int candidateWidth,
        int candidateHeight,
        BarcodeRecognitionResult result,
        ISet<string> uniqueContents,
        Rect? selectedRoi)
    {
        var codeType = ConvertBarcodeFormatName(decodeResult.Format);
        if (string.IsNullOrWhiteSpace(decodeResult.Text))
        {
            return;
        }

        var corners = BuildCornersFromZxingResult(decodeResult, candidateWidth, candidateHeight)
            .Select(point => TransformCandidatePoint(point, candidate, roi))
            .ToArray();
        if (selectedRoi.HasValue && !IsCodeCenteredInRoi(corners, selectedRoi.Value))
        {
            return;
        }

        if (!uniqueContents.Add(BuildDeduplicationKey(codeType, decodeResult.Text)))
        {
            return;
        }

        result.Items.Add(CreateItem(
            result.Items.Count + 1,
            codeType,
            decodeResult.Text,
            corners,
            candidate.Name,
            "ZXingCpp"));
    }

    /// <summary>
    /// 创建单个识别结果项并计算外接矩形。
    /// </summary>
    /// <param name="index">结果序号。</param>
    /// <param name="content">条码内容。</param>
    /// <param name="corners">图像坐标系下的角点。</param>
    /// <param name="pipelineName">命中的预处理流水线名称。</param>
    /// <returns>识别结果项。</returns>
    private static BarcodeRecognitionItem CreateItem(
        int index,
        string codeType,
        string content,
        IReadOnlyList<Point2f> corners,
        string pipelineName,
        string engineName)
    {
        var minX = (int)Math.Floor(corners.Min(point => point.X));
        var minY = (int)Math.Floor(corners.Min(point => point.Y));
        var maxX = (int)Math.Ceiling(corners.Max(point => point.X));
        var maxY = (int)Math.Ceiling(corners.Max(point => point.Y));
        return new BarcodeRecognitionItem
        {
            Index = index,
            CodeType = codeType,
            Content = content,
            PipelineName = pipelineName,
            EngineName = engineName,
            BoundingBox = new RectangleSnapshot
            {
                X = minX,
                Y = minY,
                Width = Math.Max(1, maxX - minX),
                Height = Math.Max(1, maxY - minY),
            },
            Corners = corners.Select(CodePointSnapshot.FromPoint).ToList(),
        };
    }

    /// <summary>
    /// 根据 ZXing 返回的结果点构建四角区域，结果点不足时退化为整张候选图像范围。
    /// </summary>
    /// <param name="result">ZXing 解码结果。</param>
    /// <param name="width">候选图像宽度。</param>
    /// <param name="height">候选图像高度。</param>
    /// <returns>候选图像坐标下的四个角点。</returns>
    private static Point2f[] BuildCornersFromZxingResult(CppBarcode result, int width, int height)
    {
        var position = result.Position;
        return new[]
        {
            ClampPoint(position.TopLeft.X, position.TopLeft.Y, width, height),
            ClampPoint(position.TopRight.X, position.TopRight.Y, width, height),
            ClampPoint(position.BottomRight.X, position.BottomRight.Y, width, height),
            ClampPoint(position.BottomLeft.X, position.BottomLeft.Y, width, height),
        };
    }

    /// <summary>
    /// 将 ZXingCpp 返回的整数角点限制在当前候选图像范围内。
    /// </summary>
    /// <param name="x">角点横坐标。</param>
    /// <param name="y">角点纵坐标。</param>
    /// <param name="width">候选图像宽度。</param>
    /// <param name="height">候选图像高度。</param>
    /// <returns>限制后的 OpenCV 浮点角点。</returns>
    private static Point2f ClampPoint(int x, int y, int width, int height)
    {
        return new Point2f(
            CompatibilityMath.Clamp(x, 0, Math.Max(0, width - 1)),
            CompatibilityMath.Clamp(y, 0, Math.Max(0, height - 1)));
    }

    /// <summary>
    /// 将 ZXing 码制枚举转换为界面显示名称。
    /// </summary>
    /// <param name="format">ZXing 码制枚举。</param>
    /// <returns>中文界面中使用的码制名称。</returns>
    private static string ConvertBarcodeFormatName(CppBarcodeFormat format)
    {
        if (format == CppBarcodeFormat.QRCode)
        {
            return "QR Code";
        }

        if (format == CppBarcodeFormat.DataMatrix)
        {
            return "Data Matrix";
        }

        if (format == CppBarcodeFormat.Aztec)
        {
            return "Aztec";
        }

        if (format == CppBarcodeFormat.PDF417)
        {
            return "PDF417";
        }

        if (format == CppBarcodeFormat.MaxiCode)
        {
            return "MaxiCode";
        }

        return format.ToString();
    }

    /// <summary>
    /// 生成跨解码引擎通用的结果去重键。
    /// </summary>
    /// <param name="codeType">码制类型。</param>
    /// <param name="content">解码内容。</param>
    /// <returns>去重键。</returns>
    private static string BuildDeduplicationKey(string codeType, string content)
    {
        return $"{codeType}:{content}";
    }

    /// <summary>
    /// 将候选图像坐标变回原图坐标。
    /// </summary>
    /// <param name="point">候选图像中的点。</param>
    /// <param name="candidate">候选图像及其缩放、补边坐标参数。</param>
    /// <param name="roi">候选图像对应的原图 ROI。</param>
    /// <returns>原图坐标点。</returns>
    private static Point2f TransformCandidatePoint(Point2f point, RecognitionCandidate candidate, Rect roi)
    {
        return new Point2f(
            (float)((point.X - candidate.OffsetX) / candidate.Scale + roi.X),
            (float)((point.Y - candidate.OffsetY) / candidate.Scale + roi.Y));
    }

    /// <summary>
    /// 判断识别码中心是否仍位于用户实际选择的 ROI 内。
    /// </summary>
    /// <param name="corners">原图坐标系下的码区角点。</param>
    /// <param name="selectedRoi">用户实际选择的 ROI。</param>
    /// <returns>码中心位于用户 ROI 内时返回 true。</returns>
    private static bool IsCodeCenteredInRoi(IReadOnlyList<Point2f> corners, Rect selectedRoi)
    {
        if (corners.Count == 0)
        {
            return false;
        }

        var centerX = corners.Average(point => point.X);
        var centerY = corners.Average(point => point.Y);
        return centerX >= selectedRoi.X
            && centerX < selectedRoi.X + selectedRoi.Width
            && centerY >= selectedRoi.Y
            && centerY < selectedRoi.Y + selectedRoi.Height;
    }

    /// <summary>
    /// 在结果图上绘制 ROI、码框和序号。
    /// </summary>
    /// <param name="image">需要绘制的 BGR 图像。</param>
    /// <param name="roi">识别使用的 ROI。</param>
    /// <param name="items">识别结果项。</param>
    private static void DrawRecognitionOverlay(Mat image, Rect roi, IReadOnlyList<BarcodeRecognitionItem> items)
    {
        Cv2.Rectangle(image, roi, new Scalar(255, 180, 30), 2);
        foreach (var item in items)
        {
            var corners = item.Corners.Select(point => point.ToPoint()).ToArray();
            for (var index = 0; index < corners.Length; index++)
            {
                var start = ToCvPoint(corners[index]);
                var end = ToCvPoint(corners[(index + 1) % corners.Length]);
                Cv2.Line(image, start, end, new Scalar(20, 220, 80), 3, LineTypes.AntiAlias);
            }

            var labelPoint = ToCvPoint(corners.OrderBy(point => point.Y).ThenBy(point => point.X).First());
            Cv2.PutText(
                image,
                $"#{item.Index} {item.CodeType}",
                new CvPoint(labelPoint.X, Math.Max(24, labelPoint.Y - 8)),
                HersheyFonts.HersheySimplex,
                0.75,
                new Scalar(20, 220, 80),
                2,
                LineTypes.AntiAlias);
        }
    }

    /// <summary>
    /// 将浮点坐标转换为 OpenCV 整数坐标。
    /// </summary>
    /// <param name="point">浮点坐标。</param>
    /// <returns>整数坐标。</returns>
    private static CvPoint ToCvPoint(Point2f point)
    {
        return new CvPoint((int)Math.Round(point.X), (int)Math.Round(point.Y));
    }

    /// <summary>
    /// 将 ROI 限制在图像范围内。
    /// </summary>
    /// <param name="rect">原始 ROI。</param>
    /// <param name="imageWidth">图像宽度。</param>
    /// <param name="imageHeight">图像高度。</param>
    /// <returns>边界修正后的 ROI。</returns>
    private static Rect BoundRect(Rect rect, int imageWidth, int imageHeight)
    {
        var x = CompatibilityMath.Clamp(rect.X, 0, Math.Max(0, imageWidth - 1));
        var y = CompatibilityMath.Clamp(rect.Y, 0, Math.Max(0, imageHeight - 1));
        var right = CompatibilityMath.Clamp(rect.X + rect.Width, x + 1, imageWidth);
        var bottom = CompatibilityMath.Clamp(rect.Y + rect.Height, y + 1, imageHeight);
        return new Rect(x, y, right - x, bottom - y);
    }

    /// <summary>
    /// 为工业 DPM 紧框 ROI 自动补充定位所需的周边纹理，同时限制额外计算面积。
    /// </summary>
    /// <param name="selectedRoi">用户实际选择且已限制到图像内的 ROI。</param>
    /// <param name="imageWidth">原图宽度。</param>
    /// <param name="imageHeight">原图高度。</param>
    /// <returns>限制在原图范围内的 DPM 实际识别区域。</returns>
    private static Rect ExpandDpmRecognitionRoi(Rect selectedRoi, int imageWidth, int imageHeight)
    {
        var proportionalPadding = (int)Math.Ceiling(
            Math.Min(selectedRoi.Width, selectedRoi.Height) * DpmRoiPaddingRatio);
        var padding = CompatibilityMath.Clamp(
            proportionalPadding,
            MinimumDpmRoiPadding,
            MaximumDpmRoiPadding);
        return BoundRect(
            new Rect(
                selectedRoi.X - padding,
                selectedRoi.Y - padding,
                selectedRoi.Width + padding * 2,
                selectedRoi.Height + padding * 2),
            imageWidth,
            imageHeight);
    }

    /// <summary>
    /// 判断两个 OpenCV 矩形是否具有完全相同的位置和尺寸。
    /// </summary>
    /// <param name="left">第一个矩形。</param>
    /// <param name="right">第二个矩形。</param>
    /// <returns>位置和尺寸完全相同时返回 true。</returns>
    private static bool AreRectsEqual(Rect left, Rect right)
    {
        return left.X == right.X
            && left.Y == right.Y
            && left.Width == right.Width
            && left.Height == right.Height;
    }

    /// <summary>
    /// 释放 OpenCV 检测器和可复用的 DotCode 后端资源。
    /// </summary>
    public void Dispose()
    {
        _qrCodeDetector.Dispose();
        _dotCodeDecoder.Dispose();
    }

    /// <summary>
    /// 表示一条预处理候选图像及其坐标映射参数。
    /// </summary>
    /// <param name="Name">流水线名称。</param>
    /// <param name="Image">候选图像。</param>
    /// <param name="Scale">候选图像相对 ROI 的缩放比例。</param>
    /// <param name="IsDiagnosticBinary">是否可作为诊断二值图展示。</param>
    /// <param name="OffsetX">补静区后原始候选图像在水平方向的偏移。</param>
    /// <param name="OffsetY">补静区后原始候选图像在垂直方向的偏移。</param>
    private sealed record RecognitionCandidate(
        string Name,
        Mat Image,
        double Scale,
        bool IsDiagnosticBinary,
        int OffsetX,
        int OffsetY);
}



