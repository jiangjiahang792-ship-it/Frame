using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenCvSharp;
using TDJS_Vision.Node;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._4_Measurement.BlobAnalysis;
using TDJS_Vision.Node._4_Measurement.Common;

/// <summary>通过真实Blob实现验证旋转矩形来自筛选后的前景，并保持ROI、空值和多目标契约。</summary>
internal static class BlobForegroundRotatedRectTests
{
    /// <summary>已完成的业务断言数量。</summary>
    private static int _assertions;

    /// <summary>运行真实程序集专项；异常链使用简短文本，便于离线客户端查验。</summary>
    [STAThread]
    private static int Main()
    {
        try
        {
            VerifyRotationAndEmpty();
            VerifyFilteredForeground();
            VerifyMultipleTargetsAndPorts();
            Console.WriteLine("Blob前景旋转矩形专项通过，断言数=" + _assertions);
            return 0;
        }
        catch (Exception error)
        {
            for (var current = error; current != null; current = current.InnerException)
                Console.Error.WriteLine(current.GetType().Name + ": " + current.Message);
            return 1;
        }
    }

    /// <summary>调用真实分析入口，不建立替代算法或使用模拟结果。</summary>
    private static NodeResultBlobAnalysis Analyze(Mat image, NodeParamBlobAnalysis param, List<PositionCorrectionInfo> targets = null)
    {
        return (NodeResultBlobAnalysis)typeof(NodeBlobAnalysis).GetMethod("ExecuteAnalysis", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { image, param, targets });
    }

    /// <summary>不满足明确业务约束时立即失败。</summary>
    private static void Check(bool condition, string message)
    {
        _assertions++;
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>把生产绘制结果还原为OpenCV几何，检查四角与方向。</summary>
    private static OpenCvSharp.RotatedRect Geometry(ColorRotatedRect result)
    {
        var rectangle = result.RotatedRect;
        return new OpenCvSharp.RotatedRect(new Point2f(rectangle.center.x, rectangle.center.y),
            new Size2f(rectangle.size.width, rectangle.size.height), rectangle.angle);
    }

    /// <summary>倾斜矩形必须保持其真实方向；空前景不能输出搜索ROI或沿用旧框。</summary>
    private static void VerifyRotationAndEmpty()
    {
        foreach (float angle in new[] { -32F, 0F, 24F, 67F })
        using (var image = new Mat(200, 240, MatType.CV_8UC1, Scalar.Black))
        {
            var expected = new OpenCvSharp.RotatedRect(new Point2f(115, 96), new Size2f(84, 30), angle);
            Point[] corners = expected.Points().Select(point => new Point((int)Math.Round(point.X), (int)Math.Round(point.Y))).ToArray();
            Cv2.FillConvexPoly(image, corners, Scalar.White, LineTypes.Link8);
            var param = new NodeParamBlobAnalysis { MinGray = 255, MaxGray = 255, EnableDetectionRegion = true,
                RegionColumn = 120, RegionRow = 100, RegionLength1 = 110, RegionLength2 = 90 };
            var result = Analyze(image, param);
            try
            {
                Check(result.IsOk && result.ForegroundRotatedRect != null, "有效前景没有拟合框。");
                var actual = Geometry(result.ForegroundRotatedRect);
                Check(Math.Abs(actual.Center.X - expected.Center.X) < 1 && Math.Abs(actual.Center.Y - expected.Center.Y) < 1, "拟合中心偏离前景。");
                // 浮点四角先取整再栅格填充，边缘覆盖会带来最多约三个像素的尺寸偏差。
                Check(Math.Abs(Math.Max(actual.Size.Width, actual.Size.Height) - 84) < 3 &&
                    Math.Abs(Math.Min(actual.Size.Width, actual.Size.Height) - 30) < 3,
                    "拟合尺寸不符：输入角度=" + angle + "，实际=" + actual.Size + "。");
                double axis = actual.Angle + (actual.Size.Width < actual.Size.Height ? 90 : 0);
                double delta = Math.Abs(((axis - angle + 90) % 180 + 180) % 180 - 90);
                Check(delta < 1.5, "旋转方向丢失或角度镜像。");
                Check(!ReferenceEquals(result.ForegroundRotatedRect, result.DetectionRegion) &&
                    Geometry(result.DetectionRegion).Size.Width * Geometry(result.DetectionRegion).Size.Height > actual.Size.Width * actual.Size.Height * 3,
                    "把检测ROI误当成前景框。");
                Check(result.Width > 0 && result.Height > 0 && result.Area == Cv2.CountNonZero(image), "旧宽高或面积输出被改变。");
                Check(result.Result.Rects.Contains(result.ForegroundRotatedRect) && result.OutputImage.DisplayResult == result.Result,
                    "前景框没有进入实际显示结果。");
                Check(result.ForegroundRotatedRects.Count == 1 && result.Items.Single().ForegroundRotatedRect == result.ForegroundRotatedRect,
                    "首目标及列表摘要不一致。");
                using (var difference = new Mat())
                {
                    Cv2.Absdiff(image, result.OutputImage.SrcImg, difference);
                    Check(Cv2.CountNonZero(difference) == 0, "拟合修改了二值前景。");
                }
            }
            finally { result.ReleaseResources(); }
            image.SetTo(Scalar.Black);
            result = Analyze(image, param);
            try
            {
                Check(result.ForegroundRotatedRect == null && result.ForegroundRotatedRects.Count == 0, "空前景遗留了上轮拟合框。");
                Check(result.Area == 0 && result.Width == 0 && result.Height == 0 && result.Result.Rects.Count == 1, "空前景应保留ROI且不得画伪造前景框。");
            }
            finally { result.ReleaseResources(); }
        }
    }

    /// <summary>最大区域模式必须先筛选再拟合，远处小区域不能拉大输出矩形。</summary>
    private static void VerifyFilteredForeground()
    {
        using (var image = new Mat(120, 240, MatType.CV_8UC1, Scalar.Black))
        {
            Cv2.Rectangle(image, new Rect(15, 20, 50, 30), Scalar.White, -1);
            Cv2.Rectangle(image, new Rect(180, 80, 5, 5), Scalar.White, -1);
            var param = new NodeParamBlobAnalysis { MinGray = 255, MaxGray = 255, OutputRegionMode = BlobOutputRegionMode.Max };
            var result = Analyze(image, param);
            try
            {
                Check(result.Count == 1 && result.Area == 1500, "最大区域筛选改变。");
                Check(Math.Abs(Geometry(result.ForegroundRotatedRect).Center.X - 39.5) < 0.01, "拟合混入被过滤区域。");
            }
            finally { result.ReleaseResources(); }
            param.OutputRegionMode = BlobOutputRegionMode.All;
            result = Analyze(image, param);
            try { Check(result.Count == 2 && Geometry(result.ForegroundRotatedRect).Center.X > 80, "所有区域模式没有共同拟合。"); }
            finally { result.ReleaseResources(); }
        }
    }

    /// <summary>多个定位目标独立拟合并保持编号；失效定位不能发布错误矩形。</summary>
    private static void VerifyMultipleTargetsAndPorts()
    {
        using (var image = new Mat(80, 160, MatType.CV_8UC1, Scalar.Black))
        {
            Cv2.Rectangle(image, new Rect(15, 20, 20, 10), Scalar.White, -1);
            Cv2.Rectangle(image, new Rect(95, 20, 20, 10), Scalar.White, -1);
            var param = new NodeParamBlobAnalysis { MinGray = 255, MaxGray = 255, EnableDetectionRegion = true,
                CorrectionText1 = "定位", CorrectionText2 = "区域列表", RegionColumn = 25, RegionRow = 25,
                RegionLength1 = 18, RegionLength2 = 16 };
            var targets = new List<PositionCorrectionInfo> { new PositionCorrectionInfo { IsValid = true, TargetIndex = 7 },
                new PositionCorrectionInfo { IsValid = true, TargetIndex = 9, CurrentX = 80 } };
            var result = Analyze(image, param, targets);
            try
            {
                Check(result.IsOk && result.ForegroundRotatedRects.Count == 2, "多目标拟合矩形没有独立保留。");
                Check(result.Items[0].TargetIndex == 7 && result.Items[1].TargetIndex == 9, "拟合目标编号改变。");
                Check(Math.Abs(Geometry(result.Items[1].ForegroundRotatedRect).Center.X - Geometry(result.Items[0].ForegroundRotatedRect).Center.X - 80) < 0.01,
                    "多个目标拟合串用坐标。");
            }
            finally { result.ReleaseResources(); result.ReleaseResources(); }
            targets[0].IsValid = false;
            result = Analyze(image, param, targets);
            try
            {
                Check(!result.IsOk && result.Items[0].ForegroundRotatedRect == null && result.Items[1].ForegroundRotatedRect != null,
                    "无效定位仍输出框或阻断后续目标。");
                Check(result.ForegroundRotatedRect == null && result.ForegroundRotatedRects.Count == 1, "失败首目标摘要被第二目标替换。");
            }
            finally { result.ReleaseResources(); }
        }
        var outputs = SubscriptionPortCatalog.GetStaticOutputs(typeof(NodeResultBlobAnalysis));
        Check(outputs.Any(port => port.PropertyPath == "ForegroundRotatedRect" && port.Category == SubscriptionDataCategory.Rectangle), "订阅目录缺少前景旋转矩形。");
        Check(outputs.Any(port => port.PropertyPath == "ForegroundRotatedRects" && port.Category == SubscriptionDataCategory.Rectangle), "高级订阅目录缺少前景旋转矩形列表。");
    }
}
