using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using OpenCvSharp;
using TDJS_Vision.Node._3_Detection.ColorDiscern;

/// <summary>验证颜色检测全部与指定颜色入口采用相同的外接矩形面积及面积阈值。</summary>
internal static class ColorDiscernAreaConsistencyTests
{
    /// <summary>执行无需相机的合成图回归，可额外传入现场模型及待旋转180°的原图。</summary>
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            using (var image = new Mat(140, 140, MatType.CV_8UC3, Scalar.All(0)))
            using (var color = new Mat(1, 1, MatType.CV_8UC3, new Scalar(0, 180, 0)))
            using (var lab = new Mat())
            {
                Cv2.CvtColor(color, lab, ColorConversionCodes.BGR2Lab);
                var profile = new ColorProfile
                {
                    Name = "绿色",
                    TargetLab = Cv2.Mean(lab),
                    ToleranceL = 15, ToleranceA = 15, ToleranceB = 15,
                    UseMorphology = false, MinArea = 100,
                    MinWidth = 4000, MaxWidth = 10000
                };
                // L形轮廓面积小于4000，外接矩形面积大于4000，避免规则矩形掩盖错误。
                Cv2.FillPoly(image, new[] { new[] {
                    new Point(20, 20), new Point(100, 20), new Point(100, 40),
                    new Point(40, 40), new Point(40, 100), new Point(20, 100)
                } }, new Scalar(0, 180, 0));
                var model = new ColorParam();
                model.Profiles.Add(profile);
                Verify(model, image, new Rect(0, 0, image.Width, image.Height), null);
                // 最小区域过滤也必须使用矩形面积，不能只改显示数值。
                profile.MinArea = 4000;
                Verify(model, image, new Rect(0, 0, image.Width, image.Height), null);
            }

            if (args.Length == 2)
            {
                var model = JsonConvert.DeserializeObject<ColorParam>(File.ReadAllText(args[0]),
                    new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None });
                using (var original = Cv2.ImRead(args[1]))
                using (var image = new Mat())
                {
                    Cv2.Rotate(original, image, RotateFlags.Rotate180);
                    Verify(model, image, model.DetectedRoi.BoundingRect(), new[] { 3000.0, 2550.0 });
                }
            }
            Console.WriteLine("颜色面积一致性回归通过。");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    /// <summary>调用真实运行方法，检查面积、输出框、合格判定和可选的现场期望值。</summary>
    private static void Verify(ColorParam model, Mat image, Rect roi, double[] expected)
    {
        // 绕过界面构造以隔离设备与方案，只注入检测算法需要的颜色参数。
        var form = (NodeParamFormColorDiscern)FormatterServices.GetUninitializedObject(typeof(NodeParamFormColorDiscern));
        typeof(NodeParamFormColorDiscern).GetField("colorParam", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(form, model);
        var all = form.RunDetection(image, roi);
        if (all.Count != model.Profiles.Count)
            throw new Exception("全部识别的候选数量不符合预期。");
        for (int i = 0; i < model.Profiles.Count; i++)
        {
            var single = form.RunCurrentDetection(image, model.Profiles[i], roi);
            if (single.Count != 1 || Math.Abs(all[i].Area - single[0].Area) > 0.01)
                throw new Exception("全部识别与单个识别面积不一致：" + model.Profiles[i].Name);
            if (!all[i].Region.Equals(single[0].Region) || !all[i].IsOk || !single[0].IsOk)
                throw new Exception("检测区域或面积上下限判定不一致。");
            if (expected != null && Math.Abs(all[i].Area - expected[i]) > 0.01)
                throw new Exception("现场模型面积未达到预期值。");
            Console.WriteLine("{0}: 全部={1}，单个={2}，判定=OK", all[i].Name, all[i].Area, single[0].Area);
        }
    }
}
