using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Linq;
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
            Box(3, 20, 0, 40, 20),
            Box(4, 60, 10, 20, 30),
            Box(5, 90, 0, 4, 4),
            Box(7, 110, 0, 5, 25),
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

        Console.WriteLine("XM_Fakra九类检测项、换算、箭头及启用项ROI：验证通过。");
    }

    /// <summary>创建启用的非数量型检测项。</summary>
    private static DetectItemInfo Item(string name, string minimum, string maximum)
    {
        return new DetectItemInfo { Name = name, Enable = true, MinValue = minimum, MaxValue = maximum };
    }

    /// <summary>创建检测框。</summary>
    private static DetResult Box(int classId, int x, int y, int width, int height)
    {
        return new DetResult { ClassId = classId, Box = new Rect(x, y, width, height), Score = 0.9F };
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
