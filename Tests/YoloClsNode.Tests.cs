using OpenCvSharp;
using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

/// <summary>
/// 使用真实分类模型和图片验证 CPU 或 TensorRT GPU 分类路径。
/// </summary>
internal static class YoloClsNodeTests
{
    /// <summary>执行指定设备的真实分类测试。</summary>
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (sender, eventArgs) =>
        {
            Exception exception = eventArgs.ExceptionObject as Exception;
            Console.Error.WriteLine("ERROR=" + (exception == null ? "未知异常" : exception.GetBaseException().Message));
        };
        if (args.Length < 3 || args.Length > 4)
            throw new ArgumentException("用法：YoloClsNode.Tests.exe CPU|GPU 模型路径 图片路径 [得分阈值]");

        DeviceType device = (DeviceType)Enum.Parse(typeof(DeviceType), args[0], true);
        float scoreThreshold = args.Length == 4
            ? float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture)
            : 0F;
        Assembly appAssembly = typeof(Yolo8Cls).Assembly;
        Type contextType = appAssembly.GetType(
            "TDJS_Vision.Node._3_Detection.TDAI.Yolo8.YoloIsolatedRuntimeContext", true);
        contextType.GetMethod("MarkAsWorkerProcess", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Invoke(null, null);

        if (device == DeviceType.GPU)
        {
            Type bootstrapper = appAssembly.GetType(
                "TDJS_Vision.Node._3_Detection.TDAI.Yolo8.YoloGpuRuntimeBootstrapper", true);
            MethodInfo initialize = bootstrapper.GetMethod("Initialize",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { typeof(string) }, null);
            string runtimeRoot = System.IO.Path.Combine(
                System.IO.Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')).FullName,
                "YoloGPUDll");
            initialize.Invoke(null, new object[] { runtimeRoot });
        }

        using (Mat image = Cv2.ImRead(args[2], ImreadModes.Color))
        {
            if (image.Empty())
                throw new InvalidOperationException("分类测试图片读取失败。");

            Yolo8Cls classifier = new Yolo8Cls();
            try
            {
                Stopwatch initWatch = Stopwatch.StartNew();
                classifier.Init(args[1], device, new string[0], 0, scoreThreshold, 0F);
                initWatch.Stop();

                if (classifier.Labels.Count <= 283 ||
                    classifier.Labels[283].IndexOf("Persian", StringComparison.OrdinalIgnoreCase) < 0)
                    throw new InvalidOperationException("模型元数据标签未自动读取，类别283实际名称=" +
                        (classifier.Labels.Count > 283 ? classifier.Labels[283] : "<缺失>"));

                Stopwatch firstWatch = Stopwatch.StartNew();
                var first = classifier.Classify(image, 5);
                firstWatch.Stop();
                Stopwatch secondWatch = Stopwatch.StartNew();
                var second = classifier.Classify(image, 5);
                secondWatch.Stop();

                if (scoreThreshold > 0.1234F)
                {
                    if (first.Count != 0 || second.Count != 0)
                        throw new InvalidOperationException("高于 Top1 分数的阈值未过滤分类结果。");
                    Console.WriteLine("[{0}] threshold={1:F3} result=empty PASS", device, scoreThreshold);
                    return 0;
                }

                if (first.Count == 0 || first[0].ClassId != 283)
                    throw new InvalidOperationException("Top1 类别不是预期的 Persian_cat(283)。");
                if (Math.Abs(first[0].Score - 0.12F) > 0.02F)
                    throw new InvalidOperationException("CPU/GPU Top1 分数超出 0.12±0.02，实际=" + first[0].Score);
                if (second.Count == 0 || second[0].ClassId != first[0].ClassId)
                    throw new InvalidOperationException("连续两次分类结果不一致。");

                Console.WriteLine("[{0}] init={1}ms first={2}ms second={3}ms", device,
                    initWatch.ElapsedMilliseconds, firstWatch.ElapsedMilliseconds, secondWatch.ElapsedMilliseconds);
                Console.WriteLine("top5=" + string.Join(", ", first.Select(item =>
                    classifier.Labels[item.ClassId] + "=" +
                    item.Score.ToString("F6", System.Globalization.CultureInfo.InvariantCulture))));
                Console.WriteLine("PASS");
                return 0;
            }
            finally
            {
                classifier.Destroy();
            }
        }
    }
}
