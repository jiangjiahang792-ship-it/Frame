#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;
using QRCodeRecognitionDemo.Models;
using ZXingCpp;

namespace QRCodeRecognitionDemo.Services;

/// <summary>
/// 使用 OpenCV 分块、旋转矩形和透视校正定位全部工业 DPM，并通过 ZXingCpp 解码。
/// </summary>
public sealed class OpenCvDpmGridDecoder : IDpmGridDecoder
{
    /// <summary>
    /// 单个工件允许用于 DPM 候选纠错的最大毫秒数，避免遮挡码拖慢整张图。
    /// </summary>
    private const int MaxWorkpieceDecodeMilliseconds = 2500;

    /// <summary>
    /// 支持尝试的常见矩形 Data Matrix ECC200 与 DMRE 模块尺寸。
    /// </summary>
    private static readonly SymbolDimension[] SupportedDimensions =
    {
        new(12, 26), new(16, 36), new(8, 18), new(12, 36), new(16, 48),
        new(8, 32), new(24, 48), new(24, 36), new(26, 40), new(26, 48),
    };

    /// <summary>
    /// 二值候选阈值集合，用于覆盖不同曝光和金属反光强度。
    /// </summary>
    private static readonly double[] DetectionThresholds = { 75, 105, 135, 165 };

    /// <summary>
    /// 初始化工业 DPM 旋转多码解码器。
    /// </summary>
    public OpenCvDpmGridDecoder()
    {
    }

    /// <inheritdoc />
    public IReadOnlyList<DpmGridDecodeResult> DecodeAll(Mat image, CancellationToken cancellationToken)
    {
        if (image.Empty())
        {
            throw new ArgumentException("DPM 识别图像不能为空。", nameof(image));
        }

        using var gray = ConvertToGray(image);
        var candidates = DetectCandidates(gray, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return Array.Empty<DpmGridDecodeResult>();
        }

        var workpieces = DetectWorkpieces(gray, cancellationToken);
        var reader = CreateReader();
        var results = new List<DpmGridDecodeResult>();

        if (workpieces.Count == 0)
        {
            foreach (var candidate in candidates.Take(64))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                var decoded = TryDecodeCandidate(gray, candidate, reader, true, cancellationToken);
                if (decoded is not null)
                {
                    AddSpatiallyUniqueResult(results, decoded);
                    break;
                }
            }

            if (results.Count == 0)
            {
                foreach (var candidate in candidates.Take(32))
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    var decoded = TryDecodeCandidate(gray, candidate, reader, false, cancellationToken);
                    if (decoded is not null)
                    {
                        AddSpatiallyUniqueResult(results, decoded);
                        break;
                    }
                }
            }
        }
        else
        {
            var workpieceResults = new DpmGridDecodeResult?[workpieces.Count];
            Parallel.For(0, workpieces.Count, new ParallelOptions
            {
                MaxDegreeOfParallelism = CompatibilityMath.Clamp(Environment.ProcessorCount, 1, 4),
            }, workpieceIndex =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                var workpieceCandidates = candidates.Where(candidate =>
                    FindWorkpieceIndex(candidate, workpieces) == workpieceIndex).ToArray();
                workpieceResults[workpieceIndex] = DecodeWorkpiece(
                    gray,
                    workpieceCandidates,
                    CreateReader(),
                    cancellationToken);
            });

            foreach (var decoded in workpieceResults.Where(decoded => decoded is not null))
            {
                AddSpatiallyUniqueResult(results, decoded!);
            }
        }

        return results
            .OrderBy(result => result.Corners.Average(point => point.Y))
            .ThenBy(result => result.Corners.Average(point => point.X))
            .ToArray();
    }

    /// <summary>
    /// 按主尺寸优先、其他尺寸兜底的顺序识别单个圆形工件上的 DPM。
    /// </summary>
    /// <param name="gray">全图灰度图。</param>
    /// <param name="candidates">当前工件所属候选。</param>
    /// <param name="reader">当前并行任务独享的 ZXingCpp 解码器。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>首个有效解码结果，失败时返回空值。</returns>
    private static DpmGridDecodeResult? DecodeWorkpiece(
        Mat gray,
        IReadOnlyList<DpmCandidate> candidates,
        BarcodeReader reader,
        CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        foreach (var candidate in candidates)
        {
            if (cancellationToken.IsCancellationRequested
                || stopwatch.ElapsedMilliseconds >= MaxWorkpieceDecodeMilliseconds)
            {
                return null;
            }

            var decoded = TryDecodeCandidate(gray, candidate, reader, true, cancellationToken);
            if (decoded is not null)
            {
                return decoded;
            }
        }

        foreach (var candidate in candidates.Take(32))
        {
            if (cancellationToken.IsCancellationRequested
                || stopwatch.ElapsedMilliseconds >= MaxWorkpieceDecodeMilliseconds)
            {
                return null;
            }

            var decoded = TryDecodeCandidate(gray, candidate, reader, false, cancellationToken);
            if (decoded is not null)
            {
                return decoded;
            }
        }

        return null;
    }

    /// <summary>
    /// 创建只处理 Data Matrix、支持旋转和反色的 ZXingCpp 解码器。
    /// </summary>
    /// <returns>ZXingCpp 解码器。</returns>
    private static BarcodeReader CreateReader()
    {
        return new BarcodeReader
        {
            Formats = BarcodeFormat.DataMatrix,
            TryRotate = true,
            TryInvert = true,
            TryHarder = true,
            MaxNumberOfSymbols = 4,
            ReturnErrors = false,
        };
    }

    /// <summary>
    /// 将输入图像转换为连续内存的单通道灰度图。
    /// </summary>
    /// <param name="image">输入图像。</param>
    /// <returns>连续灰度图。</returns>
    private static Mat ConvertToGray(Mat image)
    {
        var gray = new Mat();
        if (image.Channels() == 1)
        {
            image.CopyTo(gray);
        }
        else
        {
            Cv2.CvtColor(image, gray, ColorConversionCodes.BGR2GRAY);
        }

        return gray;
    }

    /// <summary>
    /// 尝试将一个旋转候选透视拉正，并解码其中的 Data Matrix。
    /// </summary>
    /// <param name="gray">全图灰度图。</param>
    /// <param name="candidate">旋转候选。</param>
    /// <param name="reader">ZXingCpp 解码器。</param>
    /// <param name="primaryDimensionOnly">是否仅执行当前样品使用的 12x26 主尺寸。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>成功时返回结果，否则返回空值。</returns>
    private static DpmGridDecodeResult? TryDecodeCandidate(
        Mat gray,
        DpmCandidate candidate,
        BarcodeReader reader,
        bool primaryDimensionOnly,
        CancellationToken cancellationToken)
    {
        var dimensions = primaryDimensionOnly
            ? SupportedDimensions.Take(1)
            : SupportedDimensions.Skip(1)
                .OrderBy(dimension => Math.Abs((double)dimension.Columns / dimension.Rows - candidate.Width / candidate.Height))
                .Take(4);

        foreach (var dimension in dimensions)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            var moduleWidth = candidate.Width / dimension.Columns;
            var moduleHeight = candidate.Height / dimension.Rows;
            var profiles = new[]
            {
                new EdgeOffsets(0, 0, 0, 0),
                new EdgeOffsets(moduleWidth * 1.7, -moduleWidth * 2.0, moduleHeight * 0.7, -moduleHeight),
                new EdgeOffsets(-moduleWidth * 0.5, moduleWidth * 0.5, -moduleHeight * 0.5, moduleHeight * 0.5),
                new EdgeOffsets(-moduleWidth, moduleWidth, -moduleHeight, moduleHeight),
                new EdgeOffsets(moduleWidth, -moduleWidth, moduleHeight, -moduleHeight),
                new EdgeOffsets(moduleWidth * 1.5, -moduleWidth * 1.5, moduleHeight * 1.5, -moduleHeight * 1.5),
                new EdgeOffsets(moduleWidth * 2, -moduleWidth * 2, moduleHeight * 2, -moduleHeight * 2),
                new EdgeOffsets(moduleWidth * 0.25, -moduleWidth * 0.25, moduleHeight * 0.25, -moduleHeight * 0.25),
                new EdgeOffsets(moduleWidth * 0.5, -moduleWidth * 0.5, moduleHeight * 0.5, -moduleHeight * 0.5),
                new EdgeOffsets(moduleWidth * 0.25, 0, moduleHeight * 0.5, -moduleHeight),
                new EdgeOffsets(-moduleWidth * 0.25, moduleWidth * 0.25, -moduleHeight * 0.25, moduleHeight * 0.25),
            };

            foreach (var profile in profiles)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return null;
                }

                var corners = BuildCorners(candidate, profile);
                if (!AreCornersValid(corners, gray.Width, gray.Height))
                {
                    continue;
                }

                using var rectified = Rectify(gray, corners, dimension);
                var content = TryDecodeRectified(rectified, dimension, reader, cancellationToken);
                if (!string.IsNullOrWhiteSpace(content))
                {
                    return new DpmGridDecodeResult
                    {
                        Content = content!,
                        Corners = corners,
                        Rows = dimension.Rows,
                        Columns = dimension.Columns,
                        FinderScore = candidate.Score,
                    };
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 将旋转候选透视校正为标准模块比例的水平灰度图。
    /// </summary>
    /// <param name="gray">全图灰度图。</param>
    /// <param name="corners">候选四角。</param>
    /// <param name="dimension">标准模块尺寸。</param>
    /// <returns>透视校正图。</returns>
    private static Mat Rectify(Mat gray, IReadOnlyList<Point2f> corners, SymbolDimension dimension)
    {
        const int pixelsPerModule = 20;
        var width = dimension.Columns * pixelsPerModule;
        var height = dimension.Rows * pixelsPerModule;
        var destination = new[]
        {
            new Point2f(0, 0), new Point2f(width - 1, 0),
            new Point2f(width - 1, height - 1), new Point2f(0, height - 1),
        };
        using var transform = Cv2.GetPerspectiveTransform(corners, destination);
        var rectified = new Mat();
        Cv2.WarpPerspective(gray, rectified, transform, new OpenCvSharp.Size(width, height),
            InterpolationFlags.Cubic, BorderTypes.Constant, Scalar.White);
        return rectified;
    }

    /// <summary>
    /// 对透视校正图依次尝试原图、Otsu 和自适应二值图解码。
    /// </summary>
    /// <param name="rectified">透视校正灰度图。</param>
    /// <param name="dimension">当前尝试的标准模块尺寸。</param>
    /// <param name="reader">ZXingCpp 解码器。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>成功时返回文本，否则返回空值。</returns>
    private static string? TryDecodeRectified(
        Mat rectified,
        SymbolDimension dimension,
        BarcodeReader reader,
        CancellationToken cancellationToken)
    {
        var content = TryDecodeModuleGrid(rectified, dimension, cancellationToken);
        if (!string.IsNullOrWhiteSpace(content))
        {
            return content;
        }

        content = TryDecodeVariant(rectified, reader, cancellationToken);
        if (!string.IsNullOrWhiteSpace(content))
        {
            return content;
        }

        using var otsu = new Mat();
        Cv2.Threshold(rectified, otsu, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);
        content = TryDecodeVariant(otsu, reader, cancellationToken);
        if (!string.IsNullOrWhiteSpace(content))
        {
            return content;
        }

        using var adaptive = new Mat();
        Cv2.AdaptiveThreshold(rectified, adaptive, 255, AdaptiveThresholdTypes.GaussianC,
            ThresholdTypes.Binary, 31, 5);
        return TryDecodeVariant(adaptive, reader, cancellationToken);
    }

    /// <summary>
    /// 将 DPM 灰度图压缩为标准模块网格，去除金属纹理后重建干净码图并执行纠错。
    /// </summary>
    /// <param name="rectified">已按标准长宽比拉正的 DPM 图像。</param>
    /// <param name="dimension">标准模块行列数。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>成功时返回文本，否则返回空值。</returns>
    private static string? TryDecodeModuleGrid(
        Mat rectified,
        SymbolDimension dimension,
        CancellationToken cancellationToken)
    {
        using var binary = new Mat();
        Cv2.Threshold(rectified, binary, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);
        using var moduleAverages = new Mat();
        Cv2.Resize(binary, moduleAverages,
            new OpenCvSharp.Size(dimension.Columns, dimension.Rows), 0, 0, InterpolationFlags.Area);

        foreach (var occupancyThreshold in new[] { 96, 128, 160 })
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            using var moduleGrid = new Mat();
            Cv2.Threshold(moduleAverages, moduleGrid, occupancyThreshold, 255, ThresholdTypes.Binary);
            var content = TryDecodeBitGrid(moduleGrid, cancellationToken);
            if (!string.IsNullOrWhiteSpace(content))
            {
                return content;
            }
        }

        var sampleOffsets = new[]
        {
            new OpenCvSharp.Point(-2, -6), new OpenCvSharp.Point(0, 0),
            new OpenCvSharp.Point(-3, -3),
            new OpenCvSharp.Point(-4, -2), new OpenCvSharp.Point(2, -2),
            new OpenCvSharp.Point(-2, 2),
        };
        foreach (var offset in sampleOffsets)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            using var sampledGray = new Mat(dimension.Rows, dimension.Columns, MatType.CV_8UC1);
            for (var row = 0; row < dimension.Rows; row++)
            {
                for (var column = 0; column < dimension.Columns; column++)
                {
                    var x = CompatibilityMath.Clamp(
                        (int)Math.Round((column + 0.5) * rectified.Width / dimension.Columns) + offset.X,
                        0,
                        rectified.Width - 1);
                    var y = CompatibilityMath.Clamp(
                        (int)Math.Round((row + 0.5) * rectified.Height / dimension.Rows) + offset.Y,
                        0,
                        rectified.Height - 1);
                    sampledGray.Set(row, column, rectified.At<byte>(y, x));
                }
            }

            using var automaticGrid = new Mat();
            var automaticThreshold = Cv2.Threshold(sampledGray, automaticGrid, 0, 255,
                ThresholdTypes.Binary | ThresholdTypes.Otsu);
            var sampleThresholds = new[]
            {
                70.0, 90.0, 110.0,
                automaticThreshold - 30, automaticThreshold - 15,
                automaticThreshold, automaticThreshold + 15, automaticThreshold + 30,
            }.Select(value => CompatibilityMath.Clamp(value, 20, 235)).Distinct();
            foreach (var sampleThreshold in sampleThresholds)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return null;
                }

                using var moduleGrid = new Mat();
                Cv2.Threshold(sampledGray, moduleGrid, sampleThreshold, 255, ThresholdTypes.Binary);
                var content = TryDecodeBitGrid(moduleGrid, cancellationToken);
                if (!string.IsNullOrWhiteSpace(content))
                {
                    return content;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 将二值模块网格校正到标准方向后放大并送入 ZXingCpp 纠错核心。
    /// </summary>
    /// <param name="moduleGrid">二值标准模块网格。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>成功时返回文本，否则返回空值。</returns>
    private static string? TryDecodeBitGrid(Mat moduleGrid, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        using var orientedGrid = OrientAndRepairFinderPattern(moduleGrid);
        const int pixelsPerModule = 12;
        const int quietZoneModules = 2;
        using var enlarged = new Mat();
        Cv2.Resize(orientedGrid, enlarged,
            new OpenCvSharp.Size(
                orientedGrid.Cols * pixelsPerModule,
                orientedGrid.Rows * pixelsPerModule),
            0,
            0,
            InterpolationFlags.Nearest);
        int padding = quietZoneModules * pixelsPerModule;
        using var padded = new Mat();
        Cv2.CopyMakeBorder(enlarged, padded, padding, padding, padding, padding,
            BorderTypes.Constant, Scalar.White);
        var reader = CreateReader();
        var imageView = new ImageView(padded.Data, padded.Width, padded.Height, ImageFormat.Lum);
        foreach (var result in reader.From(imageView))
        {
            using (result)
            {
                if (result.IsValid && !string.IsNullOrWhiteSpace(result.Text))
                {
                    return result.Text;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 根据最暗的相邻边判断 DPM 方向，并修复 Data Matrix 固定的外层定位边。
    /// </summary>
    /// <param name="moduleGrid">二值标准模块网格。</param>
    /// <returns>左边和底边为实线的标准方向网格。</returns>
    private static Mat OrientAndRepairFinderPattern(Mat moduleGrid)
    {
        var topDarkness = CalculateBorderDarkness(moduleGrid, 0, true);
        var rightDarkness = CalculateBorderDarkness(moduleGrid, moduleGrid.Cols - 1, false);
        var bottomDarkness = CalculateBorderDarkness(moduleGrid, moduleGrid.Rows - 1, true);
        var leftDarkness = CalculateBorderDarkness(moduleGrid, 0, false);
        var solidPair = new[]
        {
            topDarkness + leftDarkness,
            topDarkness + rightDarkness,
            bottomDarkness + rightDarkness,
            bottomDarkness + leftDarkness,
        }.Select((score, index) => new { score, index })
            .OrderByDescending(item => item.score)
            .First().index;

        var oriented = new Mat();
        switch (solidPair)
        {
            case 0:
                Cv2.Flip(moduleGrid, oriented, FlipMode.X);
                break;
            case 1:
                Cv2.Rotate(moduleGrid, oriented, RotateFlags.Rotate180);
                break;
            case 2:
                Cv2.Flip(moduleGrid, oriented, FlipMode.Y);
                break;
            default:
                moduleGrid.CopyTo(oriented);
                break;
        }

        var orientedRows = oriented.Rows;
        var orientedColumns = oriented.Cols;
        for (var row = 0; row < orientedRows; row++)
        {
            oriented.Set(row, 0, (byte)0);
            oriented.Set(row, orientedColumns - 1, row % 2 == 1 ? (byte)0 : (byte)255);
        }

        for (var column = 0; column < orientedColumns; column++)
        {
            oriented.Set(orientedRows - 1, column, (byte)0);
            oriented.Set(0, column, column % 2 == 0 ? (byte)0 : (byte)255);
        }

        return oriented;
    }

    /// <summary>
    /// 计算模块网格指定横边或竖边的黑色模块比例。
    /// </summary>
    /// <param name="moduleGrid">二值模块网格。</param>
    /// <param name="index">横边行索引或竖边列索引。</param>
    /// <param name="horizontal">是否读取横边。</param>
    /// <returns>黑色模块占比。</returns>
    private static double CalculateBorderDarkness(Mat moduleGrid, int index, bool horizontal)
    {
        var length = horizontal ? moduleGrid.Cols : moduleGrid.Rows;
        var darkCount = 0;
        for (var offset = 0; offset < length; offset++)
        {
            var value = horizontal
                ? moduleGrid.At<byte>(index, offset)
                : moduleGrid.At<byte>(offset, index);
            if (value < 128)
            {
                darkCount++;
            }
        }

        return (double)darkCount / Math.Max(1, length);
    }

    /// <summary>
    /// 为单个灰度或二值候选补充静区并执行一次 ZXingCpp 解码。
    /// </summary>
    /// <param name="variant">待解码候选。</param>
    /// <param name="reader">ZXingCpp 解码器。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>成功时返回文本，否则返回空值。</returns>
    private static string? TryDecodeVariant(
        Mat variant,
        BarcodeReader reader,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        var padding = CompatibilityMath.Clamp(Math.Min(variant.Width, variant.Height) / 8, 24, 60);
        using var padded = new Mat();
        Cv2.CopyMakeBorder(variant, padded, padding, padding, padding, padding,
            BorderTypes.Constant, Scalar.White);
        var imageView = new ImageView(padded.Data, padded.Width, padded.Height, ImageFormat.Lum);
        foreach (var result in reader.From(imageView))
        {
            using (result)
            {
                if (result.IsValid && !string.IsNullOrWhiteSpace(result.Text))
                {
                    return result.Text;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 在整图和重叠分块中检测旋转矩形候选。
    /// </summary>
    /// <param name="gray">全图灰度图。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>按可信度排序的候选集合。</returns>
    private static IReadOnlyList<DpmCandidate> DetectCandidates(
        Mat gray,
        CancellationToken cancellationToken)
    {
        var candidates = new List<DpmCandidate>();
        MergeTranslatedCandidates(
            candidates,
            DetectCandidatesInRegion(gray, cancellationToken),
            0,
            0,
            gray.Width,
            gray.Height);

        if (!cancellationToken.IsCancellationRequested && Math.Min(gray.Width, gray.Height) >= 1200)
        {
            var tileSize = CompatibilityMath.Clamp(Math.Min(gray.Width, gray.Height) / 4, 600, 900);
            var stride = Math.Max(360, tileSize * 3 / 4);
            foreach (var y in BuildTileStarts(gray.Height, tileSize, stride))
            {
                foreach (var x in BuildTileStarts(gray.Width, tileSize, stride))
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    var width = Math.Min(tileSize, gray.Width - x);
                    var height = Math.Min(tileSize, gray.Height - y);
                    using var tile = new Mat(gray, new Rect(x, y, width, height));
                    MergeTranslatedCandidates(candidates, DetectCandidatesInRegion(tile, cancellationToken), x, y,
                        gray.Width, gray.Height);
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }

        return candidates
            .Where(candidate => candidate.Width <= 700 && candidate.Height <= 360)
            .OrderByDescending(candidate => candidate.Score)
            .Take(192)
            .ToArray();
    }

    /// <summary>
    /// 通过亮金属外圈检测图像中的圆形工件，用于确定期望识别数量并隔离背景纹理。
    /// </summary>
    /// <param name="gray">全图灰度图。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>全图坐标系中的圆形工件集合。</returns>
    private static IReadOnlyList<WorkpieceRegion> DetectWorkpieces(
        Mat gray,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Array.Empty<WorkpieceRegion>();
        }

        const int targetLongEdge = 1200;
        var scale = Math.Min(1.0, (double)targetLongEdge / Math.Max(gray.Width, gray.Height));
        using var resized = new Mat();
        Cv2.Resize(gray, resized, new OpenCvSharp.Size(), scale, scale, InterpolationFlags.Area);
        using var blurred = new Mat();
        Cv2.GaussianBlur(resized, blurred, new OpenCvSharp.Size(9, 9), 0);
        using var binary = new Mat();
        Cv2.Threshold(blurred, binary, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);
        using var kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new OpenCvSharp.Size(11, 11));
        using var closed = new Mat();
        Cv2.MorphologyEx(binary, closed, MorphTypes.Close, kernel, iterations: 2);
        Cv2.FindContours(closed, out var contours, out _, RetrievalModes.External,
            ContourApproximationModes.ApproxSimple);

        if (cancellationToken.IsCancellationRequested)
        {
            return Array.Empty<WorkpieceRegion>();
        }

        var minimumRadius = Math.Min(resized.Width, resized.Height) * 0.07;
        var regions = new List<WorkpieceRegion>();
        foreach (var contour in contours)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            Cv2.MinEnclosingCircle(contour, out var center, out var radius);
            var circleArea = Math.PI * radius * radius;
            var fillRatio = Math.Abs(Cv2.ContourArea(contour)) / Math.Max(1, circleArea);
            if (radius < minimumRadius || radius > Math.Max(resized.Width, resized.Height) * 0.55
                || fillRatio < 0.45)
            {
                continue;
            }

            var region = new WorkpieceRegion(
                new Point2f((float)(center.X / scale), (float)(center.Y / scale)),
                radius / scale);
            if (regions.Any(existing => CalculateDistance(existing.Center, region.Center)
                < Math.Min(existing.Radius, region.Radius) * 0.65))
            {
                continue;
            }

            regions.Add(region);
        }

        return regions
            .OrderBy(region => region.Center.Y)
            .ThenBy(region => region.Center.X)
            .ToArray();
    }

    /// <summary>
    /// 将旋转矩形候选分配到最匹配的圆形工件外环。
    /// </summary>
    /// <param name="candidate">待分配的 DPM 候选。</param>
    /// <param name="workpieces">已检测到的圆形工件。</param>
    /// <returns>匹配工件索引；未匹配时返回 -1。</returns>
    private static int FindWorkpieceIndex(DpmCandidate candidate, IReadOnlyList<WorkpieceRegion> workpieces)
    {
        if (workpieces.Count == 0)
        {
            return -1;
        }

        var center = new Point2f(
            (float)candidate.Corners.Average(point => point.X),
            (float)candidate.Corners.Average(point => point.Y));
        var matches = workpieces
            .Select((workpiece, index) => new
            {
                Index = index,
                NormalizedRadius = CalculateDistance(center, workpiece.Center) / workpiece.Radius,
                Workpiece = workpiece,
            })
            .Where(match => match.NormalizedRadius is >= 0.48 and <= 1.18
                && candidate.Width >= match.Workpiece.Radius * 0.05
                && candidate.Width <= match.Workpiece.Radius * 0.75
                && candidate.Height <= match.Workpiece.Radius * 0.38)
            .OrderBy(match => Math.Abs(match.NormalizedRadius - 0.88))
            .ToArray();
        return matches.Length == 0 ? -1 : matches[0].Index;
    }

    /// <summary>
    /// 在单个图像区域中执行全局阈值与局部阈值候选检测。
    /// </summary>
    /// <param name="gray">当前区域灰度图。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    /// <returns>当前区域坐标中的候选集合。</returns>
    private static IReadOnlyList<DpmCandidate> DetectCandidatesInRegion(
        Mat gray,
        CancellationToken cancellationToken)
    {
        using var blurred = new Mat();
        Cv2.GaussianBlur(gray, blurred, new OpenCvSharp.Size(5, 5), 0);
        var candidates = new List<DpmCandidate>();

        foreach (var threshold in DetectionThresholds)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            using var binary = new Mat();
            Cv2.Threshold(blurred, binary, threshold, 255, ThresholdTypes.BinaryInv);
            CollectCandidatesFromBinary(binary, gray.Width, gray.Height, candidates, cancellationToken);
        }

        foreach (var blockSize in new[] { 31, 61 })
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            using var adaptive = new Mat();
            Cv2.AdaptiveThreshold(blurred, adaptive, 255, AdaptiveThresholdTypes.GaussianC,
                ThresholdTypes.BinaryInv, blockSize, 7);
            CollectCandidatesFromBinary(adaptive, gray.Width, gray.Height, candidates, cancellationToken);
        }

        return candidates.OrderByDescending(candidate => candidate.Score).Take(128).ToArray();
    }

    /// <summary>
    /// 从二值图中提取最小外接旋转矩形候选。
    /// </summary>
    /// <param name="binary">黑色目标已反转为白色的二值图。</param>
    /// <param name="imageWidth">区域宽度。</param>
    /// <param name="imageHeight">区域高度。</param>
    /// <param name="candidates">需要追加的候选集合。</param>
    /// <param name="cancellationToken">总识别时限触发的取消令牌。</param>
    private static void CollectCandidatesFromBinary(Mat binary, int imageWidth, int imageHeight,
        ICollection<DpmCandidate> candidates, CancellationToken cancellationToken)
    {
        using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(3, 3));
        using var closed = new Mat();
        Cv2.MorphologyEx(binary, closed, MorphTypes.Close, kernel, iterations: 1);
        Cv2.FindContours(closed, out var contours, out _, RetrievalModes.External,
            ContourApproximationModes.ApproxSimple);

        foreach (var contour in contours)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            var orderedCorners = OrderCornersAlongLongEdge(Cv2.MinAreaRect(contour).Points());
            var width = CalculateDistance(orderedCorners[0], orderedCorners[1]);
            var height = CalculateDistance(orderedCorners[1], orderedCorners[2]);
            var ratio = width / Math.Max(1, height);
            var areaRatio = width * height / Math.Max(1, imageWidth * imageHeight);
            if (width < 50 || height < 22 || ratio is < 1.3 or > 4.8 || areaRatio < 0.00008)
            {
                continue;
            }

            var bounds = BuildBoundingRect(orderedCorners, imageWidth, imageHeight);
            if (candidates.Any(existing => CalculateIntersectionOverUnion(existing.Bounds, bounds) > 0.82))
            {
                continue;
            }

            candidates.Add(new DpmCandidate(orderedCorners, width, height, bounds,
                ScoreCandidate(bounds, width, height, imageWidth, imageHeight)));
        }
    }

    /// <summary>
    /// 将局部候选平移回全图并进行空间去重。
    /// </summary>
    /// <param name="target">全图候选集合。</param>
    /// <param name="source">局部候选集合。</param>
    /// <param name="offsetX">横向偏移。</param>
    /// <param name="offsetY">纵向偏移。</param>
    /// <param name="imageWidth">全图宽度。</param>
    /// <param name="imageHeight">全图高度。</param>
    private static void MergeTranslatedCandidates(ICollection<DpmCandidate> target,
        IEnumerable<DpmCandidate> source, int offsetX, int offsetY, int imageWidth, int imageHeight)
    {
        foreach (var candidate in source)
        {
            var corners = candidate.Corners
                .Select(point => new Point2f(point.X + offsetX, point.Y + offsetY)).ToArray();
            var bounds = BuildBoundingRect(corners, imageWidth, imageHeight);
            if (target.Any(existing => CalculateIntersectionOverUnion(existing.Bounds, bounds) > 0.72))
            {
                continue;
            }

            target.Add(new DpmCandidate(corners, candidate.Width, candidate.Height, bounds,
                ScoreCandidate(bounds, candidate.Width, candidate.Height, imageWidth, imageHeight)));
        }
    }

    /// <summary>
    /// 根据候选四边偏移构建沿旋转码自身方向的四角。
    /// </summary>
    /// <param name="candidate">旋转候选。</param>
    /// <param name="offsets">四边像素偏移。</param>
    /// <returns>调整后的四角。</returns>
    private static Point2f[] BuildCorners(DpmCandidate candidate, EdgeOffsets offsets)
    {
        var left = offsets.Left / candidate.Width;
        var right = 1 + offsets.Right / candidate.Width;
        var top = offsets.Top / candidate.Height;
        var bottom = 1 + offsets.Bottom / candidate.Height;
        return new[]
        {
            InterpolateQuadrilateral(candidate.Corners, left, top),
            InterpolateQuadrilateral(candidate.Corners, right, top),
            InterpolateQuadrilateral(candidate.Corners, right, bottom),
            InterpolateQuadrilateral(candidate.Corners, left, bottom),
        };
    }

    /// <summary>
    /// 判断候选四角是否完整位于图像范围内。
    /// </summary>
    /// <param name="corners">候选四角。</param>
    /// <param name="imageWidth">图像宽度。</param>
    /// <param name="imageHeight">图像高度。</param>
    /// <returns>四角是否有效。</returns>
    private static bool AreCornersValid(IReadOnlyList<Point2f> corners, int imageWidth, int imageHeight)
    {
        return corners.All(point => point.X >= 0 && point.Y >= 0 && point.X < imageWidth && point.Y < imageHeight)
            && CalculateDistance(corners[0], corners[1]) >= 40
            && CalculateDistance(corners[1], corners[2]) >= 20;
    }

    /// <summary>
    /// 将重复候选结果按空间位置合并，并保留更高评分结果。
    /// </summary>
    /// <param name="results">当前结果集合。</param>
    /// <param name="candidate">待加入结果。</param>
    private static void AddSpatiallyUniqueResult(IList<DpmGridDecodeResult> results,
        DpmGridDecodeResult candidate)
    {
        var candidateBounds = BuildUnboundedRect(candidate.Corners);
        for (var index = 0; index < results.Count; index++)
        {
            if (CalculateIntersectionOverUnion(BuildUnboundedRect(results[index].Corners), candidateBounds) <= 0.45)
            {
                continue;
            }

            if (candidate.FinderScore > results[index].FinderScore)
            {
                results[index] = candidate;
            }

            return;
        }

        results.Add(candidate);
    }

    /// <summary>
    /// 在旋转四边形中执行双线性插值。
    /// </summary>
    /// <param name="corners">四边形角点。</param>
    /// <param name="horizontalAmount">长边方向比例。</param>
    /// <param name="verticalAmount">短边方向比例。</param>
    /// <returns>插值点。</returns>
    private static Point2f InterpolateQuadrilateral(IReadOnlyList<Point2f> corners,
        double horizontalAmount, double verticalAmount)
    {
        var top = Lerp(corners[0], corners[1], horizontalAmount);
        var bottom = Lerp(corners[3], corners[2], horizontalAmount);
        return Lerp(top, bottom, verticalAmount);
    }

    /// <summary>
    /// 将旋转矩形角点连续排序，并确保第一条边为长边。
    /// </summary>
    /// <param name="points">OpenCV 角点。</param>
    /// <returns>沿长边开始排列的四角。</returns>
    private static Point2f[] OrderCornersAlongLongEdge(IReadOnlyList<Point2f> points)
    {
        var centerX = points.Average(point => point.X);
        var centerY = points.Average(point => point.Y);
        var ordered = points.OrderBy(point => Math.Atan2(point.Y - centerY, point.X - centerX)).ToArray();
        var longestEdgeIndex = Enumerable.Range(0, ordered.Length)
            .OrderByDescending(index => CalculateDistance(ordered[index], ordered[(index + 1) % ordered.Length]))
            .First();
        return Enumerable.Range(0, ordered.Length)
            .Select(offset => ordered[(longestEdgeIndex + offset) % ordered.Length]).ToArray();
    }

    /// <summary>
    /// 计算两点距离。
    /// </summary>
    /// <param name="first">第一个点。</param>
    /// <param name="second">第二个点。</param>
    /// <returns>欧氏距离。</returns>
    private static double CalculateDistance(Point2f first, Point2f second)
    {
        var deltaX = first.X - second.X;
        var deltaY = first.Y - second.Y;
        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    /// <summary>
    /// 在两个点之间进行线性插值。
    /// </summary>
    /// <param name="start">起点。</param>
    /// <param name="end">终点。</param>
    /// <param name="amount">插值比例。</param>
    /// <returns>插值点。</returns>
    private static Point2f Lerp(Point2f start, Point2f end, double amount)
    {
        return new Point2f((float)(start.X + (end.X - start.X) * amount),
            (float)(start.Y + (end.Y - start.Y) * amount));
    }

    /// <summary>
    /// 构建限制在图像范围内的角点外接矩形。
    /// </summary>
    /// <param name="corners">候选四角。</param>
    /// <param name="imageWidth">图像宽度。</param>
    /// <param name="imageHeight">图像高度。</param>
    /// <returns>外接矩形。</returns>
    private static Rect BuildBoundingRect(IReadOnlyList<Point2f> corners, int imageWidth, int imageHeight)
    {
        var left = CompatibilityMath.Clamp((int)Math.Floor(corners.Min(point => point.X)), 0, imageWidth - 1);
        var top = CompatibilityMath.Clamp((int)Math.Floor(corners.Min(point => point.Y)), 0, imageHeight - 1);
        var right = CompatibilityMath.Clamp((int)Math.Ceiling(corners.Max(point => point.X)), left + 1, imageWidth);
        var bottom = CompatibilityMath.Clamp((int)Math.Ceiling(corners.Max(point => point.Y)), top + 1, imageHeight);
        return new Rect(left, top, right - left, bottom - top);
    }

    /// <summary>
    /// 构建不受图像边界限制的角点外接矩形。
    /// </summary>
    /// <param name="corners">候选四角。</param>
    /// <returns>外接矩形。</returns>
    private static Rect BuildUnboundedRect(IReadOnlyList<Point2f> corners)
    {
        var left = (int)Math.Floor(corners.Min(point => point.X));
        var top = (int)Math.Floor(corners.Min(point => point.Y));
        var right = (int)Math.Ceiling(corners.Max(point => point.X));
        var bottom = (int)Math.Ceiling(corners.Max(point => point.Y));
        return new Rect(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
    }

    /// <summary>
    /// 计算两个矩形的交并比。
    /// </summary>
    /// <param name="first">第一个矩形。</param>
    /// <param name="second">第二个矩形。</param>
    /// <returns>交并比。</returns>
    private static double CalculateIntersectionOverUnion(Rect first, Rect second)
    {
        var intersection = first & second;
        if (intersection.Width <= 0 || intersection.Height <= 0)
        {
            return 0;
        }

        var intersectionArea = intersection.Width * intersection.Height;
        var unionArea = first.Width * first.Height + second.Width * second.Height - intersectionArea;
        return (double)intersectionArea / Math.Max(1, unionArea);
    }

    /// <summary>
    /// 对候选长宽比、面积和边界占用情况进行排序评分。
    /// </summary>
    /// <param name="bounds">候选外接矩形。</param>
    /// <param name="width">候选长边。</param>
    /// <param name="height">候选短边。</param>
    /// <param name="imageWidth">图像宽度。</param>
    /// <param name="imageHeight">图像高度。</param>
    /// <returns>候选分数。</returns>
    private static double ScoreCandidate(Rect bounds, double width, double height,
        int imageWidth, int imageHeight)
    {
        var ratio = width / Math.Max(1, height);
        var ratioScore = 1.0 / (1.0 + Math.Abs(ratio - 2.2));
        var areaRatio = width * height / Math.Max(1, imageWidth * imageHeight);
        var touchesBorder = bounds.X <= 1 || bounds.Y <= 1
            || bounds.Right >= imageWidth - 1 || bounds.Bottom >= imageHeight - 1;
        return ratioScore + Math.Min(0.8, areaRatio * 3) - (touchesBorder ? 0.8 : 0);
    }

    /// <summary>
    /// 构建覆盖图像末端的重叠分块起始坐标。
    /// </summary>
    /// <param name="length">图像单边长度。</param>
    /// <param name="tileSize">分块尺寸。</param>
    /// <param name="stride">分块步长。</param>
    /// <returns>起始坐标集合。</returns>
    private static IReadOnlyList<int> BuildTileStarts(int length, int tileSize, int stride)
    {
        if (length <= tileSize)
        {
            return new[] { 0 };
        }

        var starts = new List<int>();
        for (var start = 0; start < length - tileSize; start += stride)
        {
            starts.Add(start);
        }

        starts.Add(length - tileSize);
        return starts.Distinct().OrderBy(value => value).ToArray();
    }

    /// <summary>
    /// 表示标准 Data Matrix 模块尺寸。
    /// </summary>
    /// <param name="Rows">模块行数。</param>
    /// <param name="Columns">模块列数。</param>
    private sealed record SymbolDimension(int Rows, int Columns);

    /// <summary>
    /// 表示旋转 DPM 候选。
    /// </summary>
    /// <param name="Corners">沿长边开始排列的四角。</param>
    /// <param name="Width">长边长度。</param>
    /// <param name="Height">短边长度。</param>
    /// <param name="Bounds">轴对齐外接矩形。</param>
    /// <param name="Score">候选评分。</param>
    private sealed record DpmCandidate(Point2f[] Corners, double Width, double Height,
        Rect Bounds, double Score);

    /// <summary>
    /// 表示候选四边相对检测框的像素偏移。
    /// </summary>
    /// <param name="Left">左边偏移。</param>
    /// <param name="Right">右边偏移。</param>
    /// <param name="Top">上边偏移。</param>
    /// <param name="Bottom">下边偏移。</param>
    private sealed record EdgeOffsets(double Left, double Right, double Top, double Bottom);

    /// <summary>
    /// 表示已检测圆形工件的圆心与外圈半径。
    /// </summary>
    /// <param name="Center">工件圆心。</param>
    /// <param name="Radius">工件外圈半径。</param>
    private sealed record WorkpieceRegion(Point2f Center, double Radius);
}



