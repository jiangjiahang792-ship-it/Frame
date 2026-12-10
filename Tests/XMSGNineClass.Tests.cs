using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TDJS_Vision;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._3_Detection.TDAI.Parse;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

/// <summary>验证厦门山高XM_Fakra九类模型的检测项映射、测量换算、箭头和目标框显示。</summary>
internal static class XMSGNineClassTests
{
    /// <summary>运行全部离线解析回归。</summary>
    [STAThread]
    private static void Main()
    {
        string[] labels =
        {
            "out_line", "front_foot", "line", "rubber", "head", "fly_line", "fly_rubber",
            "aluminum_foil", "shielding_mesh"
        };
        List<DetectItemInfo> items = new List<DetectItemInfo>
        {
            Item("前铆脚露线芯长度", "5", "5"),
            new DetectItemInfo { Name = "飞丝", Enable = true, IsCountItem = true, MinValue = "1", MaxValue = "1" },
            Item("屏蔽网顶部到端子头顶部的距离", "15", "15"),
            Item("屏蔽网长度", "10", "10"),
            Item("屏蔽网宽度", "5", "5"),
            Item("端子头面积", "150", "150"),
            Item("铝箔长度", "12.5", "12.5"),
            Item("铝箔宽度", "2.5", "2.5"),
            Item("胶皮面积", "200", "200")
        };
        Solution.Instance.DetectItemDic["XM九类验证"] = items;
        NodeParamTDAI parameter = new NodeParamTDAI
        {
            CurDetectItemName = "XM九类验证",
            NeedConvert = true,
            Scale = 0.5F,
            AIInputInfo = new AIInputInfo { ClassNames = labels.ToList() }
        };
        List<DetResult> boxes = new List<DetResult>
        {
            Box(0, 0, 0, 10, 5),
            Box(3, 20, 20, 40, 20),
            Box(4, 60, 10, 20, 30),
            Box(5, 90, 0, 4, 4),
            Box(7, 110, 20, 5, 25),
            Box(8, 60, 40, 10, 20),
            Box(2, 140, 0, 7, 7)
        };

        NodeResultTDAI result = new NodeResultTDAI();
        XMSGParse.Parse(boxes, boxes.Count, parameter, new TDJS_Vision.Process("XM九类验证"), ref result);

        Check(Value(result, "前铆脚露线芯长度") == "5.00", "露线芯长度映射错误");
        Check(Value(result, "飞丝") == "1", "飞丝没有使用类别5");
        Check(Value(result, "屏蔽网顶部到端子头顶部的距离") == "15.00", "顶部距离或比例换算错误");
        Check(Value(result, "屏蔽网长度") == "10.00" && Value(result, "屏蔽网宽度") == "5.00",
            "屏蔽网长宽错误");
        Check(Value(result, "端子头面积") == "150.00" && Value(result, "胶皮面积") == "200.00",
            "面积未使用比例平方换算");
        Check(Value(result, "铝箔长度") == "12.50" && Value(result, "铝箔宽度") == "2.50",
            "铝箔长宽错误");
        Check(result.AlgorithmResult.Lines.Count == 5, "顶部距离未绘制AST样式双向箭头");
        Check(result.AlgorithmResult.Rects.Count == boxes.Count - 1,
            "未配置检测项的line类别仍显示ROI，或启用检测项的目标框缺失");
        Check(result.IsOk, "九项均在上下限内却判为NG");

        items.First(item => item.Name == DetectItemLanguage.NormalizeName("铝箔长度")).Enable = false;
        items.First(item => item.Name == DetectItemLanguage.NormalizeName("铝箔宽度")).Enable = false;
        result = new NodeResultTDAI();
        XMSGParse.Parse(boxes, boxes.Count, parameter, new TDJS_Vision.Process("XM禁用项验证"), ref result);
        Check(result.AlgorithmResult.Rects.Count == boxes.Count - 2,
            "铝箔检测项全部禁用后仍显示铝箔ROI");

        VerifyBusinessFiltering();
        Console.WriteLine("XM_Fakra九类检测项、业务过滤、学习、ROI及类别订阅：验证通过。");
    }

    /// <summary>验证最高分屏蔽网、胶皮顶部过滤、缺失参考及所有消费端的一致性。</summary>
    private static void VerifyBusinessFiltering()
    {
        // 故意打乱标签，防止业务过滤误用固定类别编号。
        var labels = new List<string> { "fly_line", "shielding_mesh", "rubber", "head", "line", "aluminum_foil" };
        const string configName = "XM业务过滤验证";
        var items = new List<DetectItemInfo>
        {
            Item("屏蔽网长度", "20", "20"),
            Item("屏蔽网宽度", "12", "12"),
            Item("屏蔽网顶部到端子头顶部的距离", "30", "30"),
            new DetectItemInfo { Name = "飞丝", Enable = true, IsCountItem = true, MinValue = "2", MaxValue = "2" }
        };
        Solution.Instance.DetectItemDic[configName] = items;
        var parameter = new NodeParamTDAI
        {
            CurDetectItemName = configName,
            AIInputInfo = new AIInputInfo { ClassNames = labels },
            StudyNum = 1,
            StudyPercentage = 0
        };
        var input = new List<DetResult>
        {
            Box(1, 10, 10, 999, 999, 0.5F),
            Box(2, 50, 10, 20, 20, 0.5F),
            Box(0, 10, 90, 4, 40), // 顶部在上方，框跨线且中心在下方，仍保留。
            Box(1, 60, 40, 12, 20, 0.95F),
            Box(0, 200, 100, 4, 4), // 顶部恰在线上，过滤。
            Box(2, 50, 100, 20, 20, 0.95F),
            Box(0, 10, 110, 4, 4), // 左侧下方，过滤。
            Box(0, 200, 80, 4, 4), // 右侧上方，保留。
            Box(1, 90, 40, 13, 21, 0.95F), // 同分保留先出现的屏蔽网。
            Box(4, 300, 200, 8, 8),
            Box(3, 60, 10, 20, 30),
            Box(0, 200, 110, 4, 4), // 右侧下方同样过滤，不附加X条件。
            Box(5, 50, 10, 20, 20, 0.99F) // 铝箔顶部不同且分数更高，也不能替代胶皮参考。
        };
        var snapshot = input.ToArray();
        var result = new NodeResultTDAI();
        var filtered = XMSGParse.Parse(input, input.Count, parameter,
            new TDJS_Vision.Process("XM过滤验证"), ref result);
        Check(input.SequenceEqual(snapshot), "业务过滤修改了原始输入。");
        Check(filtered.SequenceEqual(new[] { input[1], input[2], input[3], input[5], input[7], input[9], input[10], input[12] }),
            "最高分、同分、飞丝边界、胶皮参考或原始顺序过滤错误。");
        Check(result.IsOk && Value(result, "飞丝") == "2", "过滤结果没有用于数量及判定。");
        Check(Value(result, "屏蔽网宽度") == "12.00" && Value(result, "屏蔽网长度") == "20.00" &&
            Value(result, "屏蔽网顶部到端子头顶部的距离") == "30.00", "被排除屏蔽网仍参与测量。");
        Check(result.AlgorithmResult.Rects.Count == 4 && result.AlgorithmResult.Lines.Count == 5,
            "被过滤目标仍参与ROI绘制，或距离箭头丢失。");
        var publish = typeof(NodeTDAI).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .Single(method => method.Name == "PopulateClassRects" && !method.IsGenericMethod &&
                method.GetParameters()[2].ParameterType == typeof(IEnumerable<DetResult>));
        publish.Invoke(null, new object[] { result.AlgorithmResult, parameter.AIInputInfo, filtered });
        Check(result.AlgorithmResult.ClassRects["shielding_mesh"].Count == 1 &&
            result.AlgorithmResult.ClassRects["fly_line"].Count == 2 &&
            result.AlgorithmResult.ClassRects["rubber"].Count == 2 &&
            result.AlgorithmResult.ClassRects["aluminum_foil"].Count == 1,
            "类别订阅没有统一使用业务过滤集合。");

        parameter.IsAutoStudy = true;
        result = new NodeResultTDAI();
        var learned = XMSGParse.Parse(input, input.Count, parameter,
            new TDJS_Vision.Process("XM过滤学习验证"), ref result);
        parameter.IsAutoStudy = false;
        Check(learned.SequenceEqual(filtered), "学习完成分支未返回过滤结果。");
        var meshWidth = items.Single(item => item.Name == DetectItemLanguage.NormalizeName("屏蔽网宽度"));
        var wireCount = items.Single(item => item.Name == DetectItemLanguage.NormalizeName("飞丝"));
        Check(meshWidth.MinValue == "12.00" && meshWidth.MaxValue == "12.00" &&
            wireCount.MinValue == "2" && wireCount.MaxValue == "2", "被过滤目标污染了自动学习上下限。");

        var noRubber = input.Where(target => target.ClassId != 2).ToList();
        result = new NodeResultTDAI();
        filtered = XMSGParse.Parse(noRubber, noRubber.Count, parameter,
            new TDJS_Vision.Process("XM缺失胶皮验证"), ref result);
        Check(filtered.Count(target => target.ClassId == 0) == 5 && Value(result, "飞丝") == "5" && !result.IsOk,
            "没有胶皮但有铝箔时错误排除了飞丝或影响判定。");

        result = new NodeResultTDAI();
        filtered = XMSGParse.Parse(new List<DetResult>(), 0, parameter,
            new TDJS_Vision.Process("XM空结果验证"), ref result);
        Check(filtered.Count == 0 && Value(result, "飞丝") == "0", "空结果未正确输出数量0。");
        Solution.Instance.DetectItemDic.Remove(configName);
    }

    /// <summary>创建启用的非数量型检测项。</summary>
    private static DetectItemInfo Item(string name, string minimum, string maximum)
    {
        return new DetectItemInfo { Name = name, Enable = true, MinValue = minimum, MaxValue = maximum };
    }

    /// <summary>创建检测框。</summary>
    private static DetResult Box(int classId, int x, int y, int width, int height, float score = 0.9F)
    {
        return new DetResult { ClassId = classId, Box = new Rect(x, y, width, height), Score = score };
    }

    /// <summary>取得检测项的首个结果值。</summary>
    private static string Value(NodeResultTDAI result, string chineseName)
    {
        string key = DetectItemLanguage.NormalizeName(chineseName);
        return result.AlgorithmResult.DetectResults[key][0].Value;
    }

    /// <summary>断言条件成立。</summary>
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
