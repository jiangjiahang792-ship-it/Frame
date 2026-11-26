using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TDJS_Vision.Node._3_Detection.TargetClassification;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

/// <summary>验证目标分类对 ROI 绘制只发布 Top1 标签文本。</summary>
internal static class TargetClassificationTop1Tests
{
    /// <summary>执行 Top1 输出契约测试。</summary>
    private static int Main()
    {
        NodeResultTargetClassification result = new NodeResultTargetClassification();
        NodeParamTargetClassification parameter = new NodeParamTargetClassification { ScoreThreshold = 0.01F };
        List<ClsResult> classifications = new List<ClsResult>
        {
            new ClsResult { ClassId = 1, Score = 0.91F },
            new ClsResult { ClassId = 2, Score = 0.08F }
        };
        IReadOnlyList<string> labels = new[] { "类别零", "合格品", "次选类别" };

        MethodInfo publish = typeof(NodeTargetClassification).GetMethod(
            "PublishImageResult", BindingFlags.Static | BindingFlags.NonPublic);
        publish.Invoke(null, new object[] { result, classifications, parameter, labels, 0, 1 });

        if (result.AlgorithmResult.Texts.Count != 1 || result.AlgorithmResult.Texts[0].Text != "合格品")
            throw new InvalidOperationException("ROI文本不是唯一的 Top1 标签名称。");
        if (result.AlgorithmResult.Texts[0].Text.Contains("Top") ||
            result.AlgorithmResult.Texts[0].Text.Contains("0.91") ||
            result.AlgorithmResult.Texts[0].Text.Contains("次选类别"))
            throw new InvalidOperationException("ROI文本仍包含排名、分数或 Top2 类别。");
        if (result.Top1ClassId != 1 || result.Top1ClassName != "合格品" || Math.Abs(result.Top1Score - 0.91F) > 0.0001F)
            throw new InvalidOperationException("Top1 快捷结果字段不正确。");
        if (result.AlgorithmResult.DetectResults.Single().Value.Count != 1)
            throw new InvalidOperationException("通用算法结果仍保留多个分类候选。");

        Console.WriteLine("目标分类 ROI 仅输出 Top1 标签名称的回归检查通过。");
        return 0;
    }
}
