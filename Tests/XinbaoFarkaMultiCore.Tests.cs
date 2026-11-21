using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Newtonsoft.Json;
using OpenCvSharp;
using TDJS_Vision;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._3_Detection.TDAI.Parse;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

/// <summary>新宝farka独立模型的排序、过滤、学习及下游输出回归，不连接相机或加载推理模型。</summary>
internal static class XinbaoFarkaMultiCoreTests
{
    /// <summary>检查不满足时立即终止，避免把部分通过当作成功。</summary>
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    /// <summary>创建独立检测项配置，尺寸范围用于识别被过滤的异常胶皮是否污染判定。</summary>
    private static NodeParamTDAI Parameter()
    {
        string name = Guid.NewGuid().ToString();
        Solution.Instance.DetectItemDic[name] = new List<DetectItemInfo>
        {
            new DetectItemInfo { Name = "线芯宽度", Enable = true, MinValue = "1", MaxValue = "100" },
            new DetectItemInfo { Name = "胶皮宽度", Enable = true, MinValue = "1", MaxValue = "100" },
            new DetectItemInfo { Name = "胶皮数量", Enable = true, MinValue = "0", MaxValue = "2" }
        };
        return new NodeParamTDAI { ModelName = ModelName.新宝farka多线芯模型,
            CurDetectItemName = name, DetectItemName1 = name, IsFixed = true, NodeName = name,
            StudyNum = 1, StudyPercentage = 0, Scale = 1 };
    }

    /// <summary>生成旋转框，宽度作为识别框身份，中心Y决定保留次序。</summary>
    private static ObbResult Box(float y, float width, int category = 1)
    {
        return new ObbResult { center_x = 50, center_y = y, width = width,
            height = 10, angle = 15, class_id = category, confidence = 0.9F };
    }

    /// <summary>执行主要过滤用例，并验证节点使用的类别框发布方法收到相同结果。</summary>
    private static void VerifyObb()
    {
        var input = new List<ObbResult> { Box(300, 999), Box(250, 18, 0), Box(200, 22),
            Box(100, 11), Box(350, 19, 0), Box(0, 0), Box(float.NaN, 99) };
        var snapshot = input.ToArray();
        var param = Parameter();
        var result = new NodeResultTDAI();
        var filtered = XinbaoFarkaMultiCoreParse.Parse(input, input.Count, param,
            new TDJS_Vision.Process("新宝回归"), ref result);
        Check(filtered.Where(x => x.class_id == 1).Select(x => x.center_y).SequenceEqual(new[] { 100F, 200F }),
            "胶皮未按中心Y保留前两个。");
        Check(filtered.Count(x => x.class_id == 0) == 2 && input.SequenceEqual(snapshot), "线芯或原始输入被误改。");
        Check(result.AlgorithmResult.IsAllOk && result.AlgorithmResult.Rects.Count == 4,
            "被过滤的异常胶皮仍影响判定或显示。");
        Check(result.AlgorithmResult.DetectResults["胶皮宽度"].Select(x => float.Parse(x.Value))
            .SequenceEqual(new[] { 11F, 22F }), "尺寸结果次序未与胶皮排序一致。");
        Check(result.AlgorithmResult.DetectResults["胶皮数量"][0].Value == "2", "胶皮数量未使用过滤结果。");

        var publish = typeof(NodeTDAI).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .Single(m => m.Name == "PopulateClassRects" && !m.IsGenericMethod &&
                m.GetParameters()[2].ParameterType == typeof(IEnumerable<ObbResult>));
        publish.Invoke(null, new object[] { result.AlgorithmResult,
            new AIInputInfo { ClassNames = new List<string> { "line", "rubber" } }, filtered });
        Check(result.AlgorithmResult.ClassRects["rubber"].Count == 2 &&
            result.AlgorithmResult.ClassRects["line"].Count == 2, "下游类别订阅含多余胶皮框。");

        param.IsAutoStudy = true;
        XinbaoFarkaMultiCoreParse.Parse(input, input.Count, param, new TDJS_Vision.Process("学习回归"), ref result);
        var width = Solution.Instance.DetectItemDic[param.CurDetectItemName].Single(x => x.Name == "胶皮宽度");
        Check(float.Parse(width.MaxValue) <= 22 && !param.IsAutoStudy, "被过滤胶皮参与了自动学习。");

        var original = new NodeResultTDAI();
        MultiCoreParse.Parse(input.Take(5).ToList(), 5, Parameter(), new TDJS_Vision.Process("旧模型回归"), ref original);
        Check(original.AlgorithmResult.DetectResults["胶皮数量"][0].Value == "3", "原多线芯模型被误加过滤。");

        for (int count = 0; count <= 2; count++)
        {
            var few = Enumerable.Range(0, count).Select(i => Box(100 - i * 10, i + 1)).ToList();
            filtered = XinbaoFarkaMultiCoreParse.Parse(few, count, Parameter(),
                new TDJS_Vision.Process("边界回归"), ref result);
            Check(filtered.Count == count, "不足两个胶皮时发生补框或丢框。");
        }
        filtered = XinbaoFarkaMultiCoreParse.Parse(new List<ObbResult> { Box(10, 1), Box(10, 2), Box(10, 3) },
            3, Parameter(), new TDJS_Vision.Process("同Y回归"), ref result);
        Check(filtered.Select(x => x.width).SequenceEqual(new[] { 1F, 2F }), "同Y没有保持原始顺序。");
        filtered = XinbaoFarkaMultiCoreParse.Parse((List<ObbResult>)null, 0, Parameter(),
            new TDJS_Vision.Process("空输入回归"), ref result);
        Check(filtered.Count == 0, "空输入处理错误。");
    }

    /// <summary>DET按中心Y排序，确保不是误用左上角Y，并保留原始得分与坐标。</summary>
    private static void VerifyDet()
    {
        var input = new List<DetResult>
        {
            new DetResult { ClassId = 1, Box = new Rect(1, 0, 33, 300), Score = 0.8F },
            new DetResult { ClassId = 1, Box = new Rect(2, 80, 22, 10), Score = 0.7F },
            new DetResult { ClassId = 0, Box = new Rect(3, 300, 18, 10), Score = 0.6F },
            new DetResult { ClassId = 1, Box = new Rect(4, 40, 11, 10), Score = 0.9F }
        };
        var result = new NodeResultTDAI();
        var filtered = XinbaoFarkaMultiCoreParse.Parse(input, input.Count, Parameter(),
            new TDJS_Vision.Process("DET回归"), ref result);
        Check(filtered.Where(x => x.ClassId == 1).SequenceEqual(new[] { input[3], input[1] }),
            "DET排序、原框坐标或置信度发生错误。");
        Check(filtered.Count == 3, "DET线芯被误删。");
    }

    /// <summary>验证实际参数窗体能选中新增模型，并核对可导入配置与序列化兼容。</summary>
    private static void VerifyConfiguration()
    {
        using (var form = new ParamFormTDAI())
        {
            var combo = (ComboBox)typeof(ParamFormTDAI).GetField("comboBoxModelName",
                BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
            Check(combo.Items.Contains("新宝farka多线芯模型"), "实际窗体缺少新模型选项。");
            combo.SelectedItem = "新宝farka多线芯模型";
            Check(combo.Text == "新宝farka多线芯模型", "新模型选项不能选中。");
        }
        string template = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Template", "TDAI");
        string json = File.ReadAllText(Path.Combine(template, "新宝farka多线芯模型配置.json"));
        Check(StringCipher.Decrypt(File.ReadAllText(Path.Combine(template, "新宝farka多线芯模型.ai"))) == json,
            "导入配置与JSON不一致。");
        var config = JsonConvert.DeserializeObject<AIInputInfo>(json);
        Check(config.ModelName == "新宝farka多线芯模型" && config.ClassNames.SequenceEqual(new[] { "line", "rubber" }),
            "配置名称或类别顺序不正确。");
        Check((int)ModelName.多线芯模型 == 5 && (int)ModelName.四棱镜剥皮模型 == 22, "历史枚举编号被改变。");
        var parameter = Parameter();
        Check(JsonConvert.DeserializeObject<NodeParamTDAI>(JsonConvert.SerializeObject(parameter)).ModelName ==
            ModelName.新宝farka多线芯模型, "新模型序列化往返失败。");
    }

    /// <summary>执行不依赖现场权重的真实程序集回归。</summary>
    [STAThread]
    private static int Main()
    {
        try
        {
            VerifyObb();
            VerifyDet();
            VerifyConfiguration();
            Console.WriteLine("新宝farka排序、过滤、原模型隔离、学习、类别订阅、窗体与配置回归通过。");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
