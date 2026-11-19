#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using OpenCvSharp;
using QRCodeRecognitionDemo.Models;

namespace QRCodeRecognitionDemo.Services;

// DotCode 码字表、折叠规则和模 113 校验逻辑参考 libzint 的 BSD-3-Clause 实现。
// 完整版权和许可文本见项目根目录 THIRD_PARTY_NOTICES.md。

/// <summary>
/// 使用 OpenCV 完成 DotCode 候选定位、旋转校正、点阵采样和数据解码。
/// </summary>
public sealed class OpenCvDotCodeDecoder : IDotCodeDecoder
{
    /// <summary>
    /// DotCode Annex C 定义的 113 个九点码字图案。
    /// </summary>
    private static readonly ushort[] DotPatterns =
    {
        0x155,0x0ab,0x0ad,0x0b5,0x0d5,0x156,0x15a,0x16a,0x1aa,0x0ae,
        0x0b6,0x0ba,0x0d6,0x0da,0x0ea,0x12b,0x12d,0x135,0x14b,0x14d,
        0x153,0x159,0x165,0x169,0x195,0x1a5,0x1a9,0x057,0x05b,0x05d,
        0x06b,0x06d,0x075,0x097,0x09b,0x09d,0x0a7,0x0b3,0x0b9,0x0cb,
        0x0cd,0x0d3,0x0d9,0x0e5,0x0e9,0x12e,0x136,0x13a,0x14e,0x15c,
        0x166,0x16c,0x172,0x174,0x196,0x19a,0x1a6,0x1ac,0x1b2,0x1b4,
        0x1ca,0x1d2,0x1d4,0x05e,0x06e,0x076,0x07a,0x09e,0x0bc,0x0ce,
        0x0dc,0x0e6,0x0ec,0x0f2,0x0f4,0x117,0x11b,0x11d,0x127,0x133,
        0x139,0x147,0x163,0x171,0x18b,0x18d,0x193,0x199,0x1a3,0x1b1,
        0x1c5,0x1c9,0x1d1,0x02f,0x037,0x03b,0x03d,0x04f,0x067,0x073,
        0x079,0x08f,0x0c7,0x0e3,0x0f1,0x11e,0x13c,0x178,0x18e,0x19c,
        0x1b8,0x1c6,0x1cc,
    };

    /// <summary>
    /// 网格尺寸搜索时优先尝试的中心采样内缩像素。
    /// </summary>
    private static readonly double[] SamplingInsets = { 1.0, 1.5, 2.0, 2.5, 3.0, 0.5 };

    /// <summary>
    /// 估算高度时围绕理论值尝试的偏差顺序。
    /// </summary>
    private static readonly int[] DimensionOffsets = { 0, -1, 1, -2, 2, -3, 3 };

    /// <inheritdoc />
    public DotCodeDecodeOutcome DecodeAll(
        Mat image,
        int timeoutMilliseconds,
        CancellationToken cancellationToken)
    {
        if (image == null)
        {
            throw new ArgumentNullException(nameof(image));
        }
        if (image.Empty())
        {
            throw new ArgumentException("DotCode 识别图像不能为空。", nameof(image));
        }

        var outcome = new DotCodeDecodeOutcome();
        var stopwatch = Stopwatch.StartNew();
        using var gray = ConvertToGray(image);
        foreach (var region in FindCandidateRegions(gray, cancellationToken))
        {
            if (HasExpired(stopwatch, timeoutMilliseconds, cancellationToken))
            {
                outcome.IsTimedOut = true;
                break;
            }

            using var rectified = RectifyRegion(gray, region);
            var decoded = TryDecodeRectified(rectified, stopwatch, timeoutMilliseconds, cancellationToken);
            if (decoded is null)
            {
                continue;
            }

            if (outcome.Items.Any(item => IsSameRegion(item.Corners, region.Corners)))
            {
                continue;
            }

            outcome.Items.Add(new DotCodeDecodeItem
            {
                Content = decoded.Content,
                Corners = region.Corners,
            });
        }

        outcome.Items.Sort((first, second) =>
        {
            var firstY = first.Corners.Average(point => point.Y);
            var secondY = second.Corners.Average(point => point.Y);
            var averageHeight = (GetRegionHeight(first.Corners) + GetRegionHeight(second.Corners)) / 2;
            return Math.Abs(firstY - secondY) <= averageHeight * 0.35
                ? first.Corners.Average(point => point.X).CompareTo(second.Corners.Average(point => point.X))
                : firstY.CompareTo(secondY);
        });
        outcome.IsTimedOut |= HasExpired(stopwatch, timeoutMilliseconds, cancellationToken);
        return outcome;
    }

    /// <summary>
    /// 将输入图像转换为独立的八位灰度图。
    /// </summary>
    /// <param name="image">输入图像。</param>
    /// <returns>灰度图。</returns>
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
    /// 使用点阵连接轮廓生成可能包含 DotCode 的旋转区域。
    /// </summary>
    /// <param name="gray">灰度搜索图像。</param>
    /// <param name="cancellationToken">总识别取消令牌。</param>
    /// <returns>候选区域列表。</returns>
    private static IReadOnlyList<DotCodeRegion> FindCandidateRegions(Mat gray, CancellationToken cancellationToken)
    {
        using var binary = new Mat();
        Cv2.Threshold(gray, binary, 0, 255, ThresholdTypes.BinaryInv | ThresholdTypes.Otsu);
        var regions = new List<DotCodeRegion>();
        var foregroundBounds = Cv2.BoundingRect(binary);

        using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(9, 9));
        using var connected = new Mat();
        Cv2.Dilate(binary, connected, kernel);
        Cv2.FindContours(connected, out var contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);
        foreach (var contour in contours.OrderByDescending(contour => Cv2.ContourArea(contour)))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            var rotated = Cv2.MinAreaRect(contour);
            var width = Math.Max(1, rotated.Size.Width - 8);
            var height = Math.Max(1, rotated.Size.Height - 8);
            if (Math.Min(width, height) < 20 || Math.Max(width, height) / Math.Min(width, height) > 30)
            {
                continue;
            }

            rotated.Size = new Size2f(width, height);
            var region = new DotCodeRegion(OrderCorners(rotated.Points()));
            if (!regions.Any(existing => IsSameRegion(existing.Corners, region.Corners)))
            {
                regions.Add(region);
            }
        }

        if (foregroundBounds.Width >= 20 && foregroundBounds.Height >= 20)
        {
            var fallback = CreateAxisAlignedRegion(foregroundBounds);
            if (!regions.Any(existing => IsSameRegion(existing.Corners, fallback.Corners)))
            {
                regions.Add(fallback);
            }
        }

        return regions.Take(32).ToArray();
    }

    /// <summary>
    /// 从普通矩形生成候选区域。
    /// </summary>
    /// <param name="rectangle">图像边界矩形。</param>
    /// <returns>候选区域。</returns>
    private static DotCodeRegion CreateAxisAlignedRegion(Rect rectangle)
    {
        return new DotCodeRegion(new[]
        {
            new Point2f(rectangle.Left, rectangle.Top),
            new Point2f(rectangle.Right - 1, rectangle.Top),
            new Point2f(rectangle.Right - 1, rectangle.Bottom - 1),
            new Point2f(rectangle.Left, rectangle.Bottom - 1),
        });
    }

    /// <summary>
    /// 将旋转候选区透视拉正为水平矩形。
    /// </summary>
    /// <param name="gray">原始灰度图。</param>
    /// <param name="region">旋转候选区。</param>
    /// <returns>拉正后的灰度图。</returns>
    private static Mat RectifyRegion(Mat gray, DotCodeRegion region)
    {
        var corners = region.Corners;
        var width = Math.Max(5, (int)Math.Round(Math.Max(
            Distance(corners[0], corners[1]),
            Distance(corners[3], corners[2]))) + 1);
        var height = Math.Max(5, (int)Math.Round(Math.Max(
            Distance(corners[0], corners[3]),
            Distance(corners[1], corners[2]))) + 1);
        var destination = new[]
        {
            new Point2f(0, 0),
            new Point2f(width - 1, 0),
            new Point2f(width - 1, height - 1),
            new Point2f(0, height - 1),
        };
        using var transform = Cv2.GetPerspectiveTransform(corners.ToArray(), destination);
        var rectified = new Mat();
        Cv2.WarpPerspective(gray, rectified, transform, new OpenCvSharp.Size(width, height), InterpolationFlags.Linear, BorderTypes.Constant, Scalar.White);
        return rectified;
    }

    /// <summary>
    /// 在拉正图像中搜索合法 DotCode 网格并解码。
    /// </summary>
    /// <param name="gray">拉正后的灰度候选。</param>
    /// <param name="stopwatch">总识别计时器。</param>
    /// <param name="timeoutMilliseconds">总超时毫秒数。</param>
    /// <param name="cancellationToken">总识别取消令牌。</param>
    /// <returns>有效解码结果，失败返回空值。</returns>
    private static DecodedDotCode? TryDecodeRectified(
        Mat gray,
        Stopwatch stopwatch,
        int timeoutMilliseconds,
        CancellationToken cancellationToken)
    {
        using var binary = new Mat();
        var otsu = Cv2.Threshold(gray, binary, 0, 255, ThresholdTypes.BinaryInv | ThresholdTypes.Otsu);
        var darkBounds = Cv2.BoundingRect(binary);
        if (darkBounds.Width < 10 || darkBounds.Height < 10)
        {
            return null;
        }

        var threshold = CompatibilityMath.Clamp(otsu, 32, 224);
        var maxWidth = Math.Min(200, Math.Max(5, darkBounds.Width / 2 + 4));
        for (var width = 5; width <= maxWidth; width++)
        {
            if (HasExpired(stopwatch, timeoutMilliseconds, cancellationToken))
            {
                return null;
            }

            var estimatedHeight = 1 + (int)Math.Round((width - 1d) * darkBounds.Height / darkBounds.Width);
            foreach (var dimensionOffset in DimensionOffsets)
            {
                var height = estimatedHeight + dimensionOffset;
                if (height is < 5 or > 200 || (width & 1) == (height & 1))
                {
                    continue;
                }

                foreach (var insetX in SamplingInsets)
                {
                    foreach (var insetY in SamplingInsets)
                    {
                        var spacingX = (darkBounds.Width - 1 - 2 * insetX) / (width - 1);
                        var spacingY = (darkBounds.Height - 1 - 2 * insetY) / (height - 1);
                        if (spacingX < 1.5 || spacingY < 1.5 || spacingX / spacingY is < 0.70 or > 1.30)
                        {
                            continue;
                        }

                        var grid = SampleGrid(gray, darkBounds, width, height, insetX, insetY, threshold);
                        if (!HasValidCheckerboardOccupancy(grid))
                        {
                            continue;
                        }

                        var decoded = TryDecodeGrid(grid);
                        if (decoded is not null)
                        {
                            return decoded;
                        }
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 在规则网格中心对图像进行黑白采样。
    /// </summary>
    /// <param name="gray">灰度图。</param>
    /// <param name="bounds">点阵像素边界。</param>
    /// <param name="width">网格列数。</param>
    /// <param name="height">网格行数。</param>
    /// <param name="insetX">左右中心内缩。</param>
    /// <param name="insetY">上下中心内缩。</param>
    /// <param name="threshold">黑白阈值。</param>
    /// <returns>采样点阵。</returns>
    private static bool[,] SampleGrid(
        Mat gray,
        Rect bounds,
        int width,
        int height,
        double insetX,
        double insetY,
        double threshold)
    {
        var grid = new bool[height, width];
        var left = bounds.Left + insetX;
        var right = bounds.Right - 1 - insetX;
        var top = bounds.Top + insetY;
        var bottom = bounds.Bottom - 1 - insetY;
        for (var row = 0; row < height; row++)
        {
            var y = CompatibilityMath.Clamp((int)Math.Round(top + row * (bottom - top) / (height - 1)), 0, gray.Height - 1);
            for (var column = 0; column < width; column++)
            {
                var x = CompatibilityMath.Clamp((int)Math.Round(left + column * (right - left) / (width - 1)), 0, gray.Width - 1);
                grid[row, column] = gray.At<byte>(y, x) <= threshold;
            }
        }

        return grid;
    }

    /// <summary>
    /// 快速排除在非数据棋盘位置出现大量黑点的错误网格。
    /// </summary>
    /// <param name="grid">待检查点阵。</param>
    /// <returns>是否符合 DotCode 交错点阵结构。</returns>
    private static bool HasValidCheckerboardOccupancy(bool[,] grid)
    {
        var validDark = 0;
        var invalidDark = 0;
        for (var row = 0; row < grid.GetLength(0); row++)
        {
            for (var column = 0; column < grid.GetLength(1); column++)
            {
                if (!grid[row, column])
                {
                    continue;
                }

                if (((row + column) & 1) == 0)
                {
                    validDark++;
                }
                else
                {
                    invalidDark++;
                }
            }
        }

        return validDark >= 12 && invalidDark <= Math.Max(2, validDark / 20);
    }

    /// <summary>
    /// 尝试全部旋转和镜像方向，展开点流并校验码字。
    /// </summary>
    /// <param name="grid">规则 DotCode 点阵。</param>
    /// <returns>成功解码结果，失败返回空值。</returns>
    private static DecodedDotCode? TryDecodeGrid(bool[,] grid)
    {
        foreach (var orientedGrid in EnumerateOrientations(grid))
        {
            var bits = UnfoldDotStream(orientedGrid);
            if (bits.Count < 29)
            {
                continue;
            }

            var mask = (bits[0] ? 2 : 0) | (bits[1] ? 1 : 0);
            for (var dataLength = 1; dataLength <= 130; dataLength++)
            {
                var eccLength = 3 + dataLength / 2;
                var wordCount = dataLength + eccLength;
                var usedBits = 2 + wordCount * 9;
                if (usedBits > bits.Count)
                {
                    break;
                }

                if (bits.Skip(usedBits).Count(bit => !bit) > 6)
                {
                    continue;
                }

                var words = DecodePatternWords(bits, wordCount);
                if (words is null || !ValidateCheckWords(mask, words, dataLength, eccLength))
                {
                    continue;
                }

                var unmaskedData = RemoveMask(words, dataLength, mask);
                var content = DecodeMessage(unmaskedData);
                if (!string.IsNullOrEmpty(content))
                {
                    return new DecodedDotCode(content!, orientedGrid.GetLength(1), orientedGrid.GetLength(0));
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 将点流中的九位图案转换为 0 至 112 的 DotCode 码字。
    /// </summary>
    /// <param name="bits">展开后的点流。</param>
    /// <param name="wordCount">需要读取的码字数量。</param>
    /// <returns>码字数组；单个图案误差超过两点时返回空值。</returns>
    private static int[]? DecodePatternWords(IReadOnlyList<bool> bits, int wordCount)
    {
        var words = new int[wordCount];
        for (var index = 0; index < wordCount; index++)
        {
            var pattern = 0;
            for (var bit = 0; bit < 9; bit++)
            {
                pattern = (pattern << 1) | (bits[2 + index * 9 + bit] ? 1 : 0);
            }

            var bestWord = -1;
            var bestDistance = 10;
            for (var word = 0; word < DotPatterns.Length; word++)
            {
                var distance = CompatibilityMath.PopCount((uint)(pattern ^ DotPatterns[word]));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestWord = word;
                }
            }

            if (bestDistance > 2)
            {
                return null;
            }

            words[index] = bestWord;
        }

        return words;
    }

    /// <summary>
    /// 使用 DotCode 模 113 Reed-Solomon 规则重新计算并验证校验字。
    /// </summary>
    /// <param name="mask">点阵掩码编号。</param>
    /// <param name="words">接收到的数据字和校验字。</param>
    /// <param name="dataLength">数据字数量。</param>
    /// <param name="eccLength">校验字数量。</param>
    /// <returns>校验字是否完全一致。</returns>
    private static bool ValidateCheckWords(int mask, int[] words, int dataLength, int eccLength)
    {
        const int field = 113;
        var work = new int[dataLength + 1 + eccLength];
        work[0] = mask;
        Array.Copy(words, 0, work, 1, dataLength);
        var dataWordsIncludingMask = dataLength + 1;
        var totalWords = dataWordsIncludingMask + eccLength;
        var interleaveStep = (totalWords + field - 2) / (field - 1);
        for (var start = 0; start < interleaveStep; start++)
        {
            var blockDataLength = (dataWordsIncludingMask - start + interleaveStep - 1) / interleaveStep;
            var blockTotalLength = (totalWords - start + interleaveStep - 1) / interleaveStep;
            var blockEccLength = blockTotalLength - blockDataLength;
            var generator = BuildGenerator(blockEccLength);
            var eccStart = start + blockDataLength * interleaveStep;
            for (var index = 0; index < blockDataLength; index++)
            {
                var factor = (work[start + index * interleaveStep] + work[eccStart]) % field;
                for (var eccIndex = 0; eccIndex < blockEccLength - 1; eccIndex++)
                {
                    work[eccStart + eccIndex * interleaveStep] =
                        (field - generator[eccIndex + 1] * factor % field
                         + work[eccStart + (eccIndex + 1) * interleaveStep]) % field;
                }

                work[eccStart + (blockEccLength - 1) * interleaveStep] =
                    (field - generator[blockEccLength] * factor % field) % field;
            }

            for (var eccIndex = 0; eccIndex < blockEccLength; eccIndex++)
            {
                var position = eccStart + eccIndex * interleaveStep;
                if (work[position] != 0)
                {
                    work[position] = field - work[position];
                }
            }
        }

        return words.Skip(dataLength).SequenceEqual(work.Skip(dataWordsIncludingMask));
    }

    /// <summary>
    /// 构造根为 3 的连续幂的模 113 Reed-Solomon 生成多项式。
    /// </summary>
    /// <param name="degree">生成多项式次数。</param>
    /// <returns>从最高次项开始排列的系数。</returns>
    private static int[] BuildGenerator(int degree)
    {
        const int field = 113;
        var generator = new List<int> { 1 };
        var root = 1;
        for (var index = 1; index <= degree; index++)
        {
            root = root * 3 % field;
            var next = new int[generator.Count + 1];
            for (var coefficient = 0; coefficient < generator.Count; coefficient++)
            {
                next[coefficient] = (next[coefficient] + generator[coefficient]) % field;
                next[coefficient + 1] =
                    (next[coefficient + 1] - generator[coefficient] * root % field + field) % field;
            }

            generator = next.ToList();
        }

        return generator.ToArray();
    }

    /// <summary>
    /// 撤销四种 DotCode 数据掩码。
    /// </summary>
    /// <param name="maskedWords">包含数据字和校验字的接收数组。</param>
    /// <param name="dataLength">数据字数量。</param>
    /// <param name="mask">掩码编号。</param>
    /// <returns>原始数据码字。</returns>
    private static int[] RemoveMask(int[] maskedWords, int dataLength, int mask)
    {
        var step = mask switch
        {
            1 => 3,
            2 => 7,
            3 => 17,
            _ => 0,
        };
        return maskedWords
            .Take(dataLength)
            .Select((word, index) => (word - index * step % 113 + 113) % 113)
            .ToArray();
    }

    /// <summary>
    /// 按 DotCode A、B、C 三套文本码集还原数据内容。
    /// </summary>
    /// <param name="words">已撤销掩码的数据码字。</param>
    /// <returns>可显示字符串；非法控制序列返回空值。</returns>
    private static string? DecodeMessage(IReadOnlyList<int> words)
    {
        var output = new StringBuilder();
        var mode = 'C';
        for (var index = 0; index < words.Count; index++)
        {
            var word = words[index];
            if (word == 107)
            {
                if (output.Length > 0)
                {
                    output.Append("<GS>");
                }
                continue;
            }

            if (mode == 'C')
            {
                if (word <= 99)
                {
                    output.Append(word.ToString("D2"));
                }
                else if (word == 100 && index + 3 < words.Count)
                {
                    output.Append("17");
                    output.Append(words[++index].ToString("D2"));
                    output.Append(words[++index].ToString("D2"));
                    output.Append(words[++index].ToString("D2"));
                    output.Append("10");
                }
                else if (word == 101)
                {
                    mode = 'A';
                }
                else if (word is >= 102 and <= 105)
                {
                    var count = word - 101;
                    if (!AppendShiftedB(words, ref index, count, output)) return null;
                }
                else if (word == 106)
                {
                    mode = 'B';
                }
                else if (word is 108 or 109)
                {
                    continue;
                }
                else if (word is 110 or 111)
                {
                    if (++index >= words.Count || !AppendUpperShift(words[index], word == 110 ? 'A' : 'B', output)) return null;
                }
                else
                {
                    return null;
                }
            }
            else if (mode == 'B')
            {
                if (word <= 100)
                {
                    AppendBCharacter(word, output);
                }
                else if (word == 101)
                {
                    if (++index >= words.Count || !AppendACharacter(words[index], output)) return null;
                }
                else if (word == 102)
                {
                    mode = 'A';
                }
                else if (word is >= 103 and <= 105)
                {
                    var count = word - 101;
                    if (!AppendShiftedC(words, ref index, count, output)) return null;
                }
                else if (word == 106)
                {
                    mode = 'C';
                }
                else if (word is 108 or 109)
                {
                    continue;
                }
                else if (word is 110 or 111)
                {
                    if (++index >= words.Count || !AppendUpperShift(words[index], word == 110 ? 'A' : 'B', output)) return null;
                }
                else
                {
                    return null;
                }
            }
            else
            {
                if (word <= 95)
                {
                    AppendACharacter(word, output);
                }
                else if (word is >= 96 and <= 101)
                {
                    var count = word - 95;
                    if (!AppendShiftedB(words, ref index, count, output)) return null;
                }
                else if (word == 102)
                {
                    mode = 'B';
                }
                else if (word is >= 103 and <= 105)
                {
                    var count = word - 101;
                    if (!AppendShiftedC(words, ref index, count, output)) return null;
                }
                else if (word == 106)
                {
                    mode = 'C';
                }
                else if (word is 108 or 109)
                {
                    continue;
                }
                else if (word is 110 or 111)
                {
                    if (++index >= words.Count || !AppendUpperShift(words[index], word == 110 ? 'A' : 'B', output)) return null;
                }
                else
                {
                    return null;
                }
            }
        }

        return output.ToString();
    }

    /// <summary>
    /// 追加一次 B 码集临时切换内容。
    /// </summary>
    /// <param name="words">完整数据码字。</param>
    /// <param name="index">当前控制码字位置。</param>
    /// <param name="count">需要按 B 码集解码的码字数。</param>
    /// <param name="output">文本输出缓冲区。</param>
    /// <returns>临时切换内容是否合法。</returns>
    private static bool AppendShiftedB(IReadOnlyList<int> words, ref int index, int count, StringBuilder output)
    {
        for (var offset = 0; offset < count; offset++)
        {
            if (++index >= words.Count || words[index] > 100) return false;
            AppendBCharacter(words[index], output);
        }
        return true;
    }

    /// <summary>
    /// 追加一次 C 码集临时切换内容。
    /// </summary>
    /// <param name="words">完整数据码字。</param>
    /// <param name="index">当前控制码字位置。</param>
    /// <param name="count">需要按 C 码集解码的码字数。</param>
    /// <param name="output">文本输出缓冲区。</param>
    /// <returns>临时切换内容是否合法。</returns>
    private static bool AppendShiftedC(IReadOnlyList<int> words, ref int index, int count, StringBuilder output)
    {
        for (var offset = 0; offset < count; offset++)
        {
            if (++index >= words.Count || words[index] > 99) return false;
            output.Append(words[index].ToString("D2"));
        }
        return true;
    }

    /// <summary>
    /// 将一个 A 码集值追加到输出。
    /// </summary>
    /// <param name="word">A 码集码字。</param>
    /// <param name="output">文本输出缓冲区。</param>
    /// <returns>码字是否属于 A 码集有效范围。</returns>
    private static bool AppendACharacter(int word, StringBuilder output)
    {
        if (word is < 0 or > 95) return false;
        output.Append((char)(word < 64 ? word + 32 : word - 64));
        return true;
    }

    /// <summary>
    /// 将一个 B 码集值追加到输出。
    /// </summary>
    /// <param name="word">B 码集码字。</param>
    /// <param name="output">文本输出缓冲区。</param>
    private static void AppendBCharacter(int word, StringBuilder output)
    {
        output.Append(word switch
        {
            <= 95 => (char)(word + 32),
            96 => '\n',
            97 => '\t',
            98 => (char)0x1c,
            99 => (char)0x1d,
            _ => (char)0x1e,
        });
    }

    /// <summary>
    /// 追加高位字符临时切换结果。
    /// </summary>
    /// <param name="word">高位字符的基础码字。</param>
    /// <param name="mode">临时使用的 A 或 B 码集。</param>
    /// <param name="output">文本输出缓冲区。</param>
    /// <returns>高位字符是否有效。</returns>
    private static bool AppendUpperShift(int word, char mode, StringBuilder output)
    {
        var temporary = new StringBuilder();
        var valid = mode == 'A' ? AppendACharacter(word, temporary) : word <= 100;
        if (mode == 'B' && valid) AppendBCharacter(word, temporary);
        if (!valid || temporary.Length != 1) return false;
        output.Append((char)(temporary[0] + 128));
        return true;
    }

    /// <summary>
    /// 按 DotCode 横向或纵向折叠规则逆向展开点流。
    /// </summary>
    /// <param name="grid">已校正方向的规则点阵。</param>
    /// <returns>按编码顺序排列的二进制点流。</returns>
    private static List<bool> UnfoldDotStream(bool[,] grid)
    {
        var height = grid.GetLength(0);
        var width = grid.GetLength(1);
        var bits = new List<bool>(height * width / 2);
        if ((height & 1) != 0)
        {
            for (var row = 0; row < height; row++)
            for (var column = 0; column < width; column++)
                if (((column + row) & 1) == 0 && !IsCorner(column, row, width, height))
                    bits.Add(grid[height - row - 1, column]);
            bits.Add(grid[0, width - 2]); bits.Add(grid[height - 1, width - 2]);
            bits.Add(grid[1, width - 1]); bits.Add(grid[height - 2, width - 1]);
            bits.Add(grid[0, 0]); bits.Add(grid[height - 1, 0]);
        }
        else
        {
            for (var column = 0; column < width; column++)
            for (var row = 0; row < height; row++)
                if (((column + row) & 1) == 0 && !IsCorner(column, row, width, height))
                    bits.Add(grid[row, column]);
            bits.Add(grid[height - 2, width - 1]); bits.Add(grid[height - 2, 0]);
            bits.Add(grid[height - 1, width - 2]); bits.Add(grid[height - 1, 1]);
            bits.Add(grid[0, width - 1]); bits.Add(grid[0, 0]);
        }
        return bits;
    }

    /// <summary>
    /// 判断网格位置是否为六个保留角点之一。
    /// </summary>
    /// <param name="column">网格列坐标。</param>
    /// <param name="row">网格行坐标。</param>
    /// <param name="width">网格列数。</param>
    /// <param name="height">网格行数。</param>
    /// <returns>是否为保留角点。</returns>
    private static bool IsCorner(int column, int row, int width, int height)
    {
        if (column == 0 && row == 0) return true;
        if ((height & 1) != 0
                ? (column == width - 2 && row == 0) || (column == width - 1 && row == 1)
                : column == width - 1 && row == 0) return true;
        if ((height & 1) != 0
                ? column == 0 && row == height - 1
                : (column == 0 && row == height - 2) || (column == 1 && row == height - 1)) return true;
        return (column == width - 2 && row == height - 1)
            || (column == width - 1 && row == height - 2);
    }

    /// <summary>
    /// 枚举点阵的四次旋转及其镜像方向。
    /// </summary>
    /// <param name="source">原始采样点阵。</param>
    /// <returns>八种方向的点阵序列。</returns>
    private static IEnumerable<bool[,]> EnumerateOrientations(bool[,] source)
    {
        var current = source;
        for (var index = 0; index < 4; index++)
        {
            yield return current;
            yield return MirrorGrid(current);
            current = RotateGrid(current);
        }
    }

    /// <summary>
    /// 将点阵顺时针旋转九十度。
    /// </summary>
    /// <param name="source">原始点阵。</param>
    /// <returns>旋转后的点阵。</returns>
    private static bool[,] RotateGrid(bool[,] source)
    {
        var height = source.GetLength(0);
        var width = source.GetLength(1);
        var rotated = new bool[width, height];
        for (var row = 0; row < height; row++)
        for (var column = 0; column < width; column++)
            rotated[column, height - 1 - row] = source[row, column];
        return rotated;
    }

    /// <summary>
    /// 沿垂直轴镜像点阵。
    /// </summary>
    /// <param name="source">原始点阵。</param>
    /// <returns>镜像后的点阵。</returns>
    private static bool[,] MirrorGrid(bool[,] source)
    {
        var height = source.GetLength(0);
        var width = source.GetLength(1);
        var mirrored = new bool[height, width];
        for (var row = 0; row < height; row++)
        for (var column = 0; column < width; column++)
            mirrored[row, width - 1 - column] = source[row, column];
        return mirrored;
    }

    /// <summary>
    /// 将任意顺序的四角点规范为左上、右上、右下、左下。
    /// </summary>
    /// <param name="points">任意顺序的四角点。</param>
    /// <returns>规范顺序的四角点。</returns>
    private static IReadOnlyList<Point2f> OrderCorners(IEnumerable<Point2f> points)
    {
        var source = points.OrderBy(point => point.Y).ThenBy(point => point.X).ToArray();
        var top = source.Take(2).OrderBy(point => point.X).ToArray();
        var bottom = source.Skip(2).OrderBy(point => point.X).ToArray();
        return new[]
        {
            top[0],
            top[1],
            bottom[1],
            bottom[0],
        };
    }

    /// <summary>
    /// 计算两个角点的欧氏距离。
    /// </summary>
    /// <param name="first">第一个点。</param>
    /// <param name="second">第二个点。</param>
    /// <returns>两点距离。</returns>
    private static double Distance(Point2f first, Point2f second)
    {
        var deltaX = first.X - second.X;
        var deltaY = first.Y - second.Y;
        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    /// <summary>
    /// 判断两个识别区域是否代表同一个空间位置。
    /// </summary>
    /// <param name="first">第一个区域四角点。</param>
    /// <param name="second">第二个区域四角点。</param>
    /// <returns>两个区域是否重合。</returns>
    private static bool IsSameRegion(IReadOnlyList<Point2f> first, IReadOnlyList<Point2f> second)
    {
        var firstCenter = new Point2f(first.Average(point => point.X), first.Average(point => point.Y));
        var secondCenter = new Point2f(second.Average(point => point.X), second.Average(point => point.Y));
        var firstSize = Math.Max(Distance(first[0], first[1]), Distance(first[0], first[3]));
        var secondSize = Math.Max(Distance(second[0], second[1]), Distance(second[0], second[3]));
        return Distance(firstCenter, secondCenter) <= Math.Max(8, Math.Min(firstSize, secondSize) * 0.25);
    }

    /// <summary>
    /// 估算四角区域的平均高度，用于多码结果按行排序。
    /// </summary>
    /// <param name="corners">区域四角点。</param>
    /// <returns>左右边平均高度。</returns>
    private static double GetRegionHeight(IReadOnlyList<Point2f> corners)
    {
        return (Distance(corners[0], corners[3]) + Distance(corners[1], corners[2])) / 2;
    }

    /// <summary>
    /// 判断总识别时限或取消令牌是否已经触发。
    /// </summary>
    /// <param name="stopwatch">总识别计时器。</param>
    /// <param name="timeoutMilliseconds">总超时毫秒数。</param>
    /// <param name="cancellationToken">总识别取消令牌。</param>
    /// <returns>是否已经超时或取消。</returns>
    private static bool HasExpired(Stopwatch stopwatch, int timeoutMilliseconds, CancellationToken cancellationToken)
    {
        return cancellationToken.IsCancellationRequested || stopwatch.ElapsedMilliseconds >= timeoutMilliseconds;
    }

    /// <summary>
    /// OpenCV DotCode 解码器不持有跨调用原生资源。
    /// </summary>
    public void Dispose()
    {
    }

    /// <summary>
    /// 表示一个待透视校正的 DotCode 图像区域。
    /// </summary>
    /// <param name="Corners">左上、右上、右下、左下四角点。</param>
    private sealed record DotCodeRegion(IReadOnlyList<Point2f> Corners);

    /// <summary>
    /// 表示已通过码字和纠错校验的 DotCode 数据。
    /// </summary>
    /// <param name="Content">解码内容。</param>
    /// <param name="Columns">点阵列数。</param>
    /// <param name="Rows">点阵行数。</param>
    private sealed record DecodedDotCode(string Content, int Columns, int Rows);
}



