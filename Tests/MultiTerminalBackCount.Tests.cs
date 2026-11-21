using System;
using System.Collections.Generic;
using OpenCvSharp;
using TDJS_Vision;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._3_Detection.TDAI.Parse;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

/// <summary>验证多端子后铆脚独立计数和旧公共数量限制取消。</summary>
internal static class MultiTerminalBackCountTests
{
    /// <summary>运行无相机和模型依赖的实际解析验证。</summary>
    [STAThread]
    private static void Main()
    {
        try
        {
            RunAll();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"{exception.GetType().FullName}: {exception.Message}");
            if (exception.InnerException != null)
                Console.Error.WriteLine($"内部异常：{exception.InnerException.GetType().FullName}: {exception.InnerException.Message}");
            Environment.ExitCode = 1;
        }
    }

    /// <summary>运行全部多端子解析回归场景。</summary>
    private static void RunAll()
    {
        VerifyHorizontallyOrderedBiteGlue();
        Console.WriteLine("多端子咬胶按X配对、按Y计算：验证通过。");

        var count = new DetectItemInfo { Name = "后铆脚数量", Enable = true, MinValue = "2", MaxValue = "2" };
        Solution.Instance.DetectItemDic["后铆脚验证"] = new List<DetectItemInfo> {
            count,
            new DetectItemInfo { Name = "端子数量", Enable = true, IsCountItem = true, MinValue = "99", MaxValue = "99" },
            new DetectItemInfo { Name = "前铆脚面积", Enable = true, MinValue = "4000", MaxValue = "4000" }
        };
        var param = new NodeParamTDAI { CurDetectItemName = "后铆脚验证", NeedConvert = true, Scale = 10 };
        var boxes = new List<DetResult> {
            new DetResult { ClassId = 4, Box = new Rect(0, 0, 20, 30) },
            new DetResult { ClassId = 4, Box = new Rect(50, 0, 30, 40) },
            new DetResult { ClassId = 1, Box = new Rect(100, 0, 20, 20) }
        };
        var result = Parse(param, boxes);
        Check(result.IsOk, "不同类别数量不同或旧端子数量仍影响结果");
        Check(count.IsCountItem && result.AlgorithmResult.DetectResults["DetectItem.BackRivetCount"][0].Value == "2",
            "后铆脚未固定按数量统计");
        Check(!result.AlgorithmResult.DetectResults.ContainsKey("DetectItem.TerminalCount"), "旧端子数量仍输出结果");
        boxes.RemoveAt(0);
        Check(!Parse(param, boxes).AlgorithmResult.DetectResults["DetectItem.BackRivetCount"][0].IsOk, "数量不足未判NG");
        boxes.RemoveAt(0);
        Check(Parse(param, boxes).AlgorithmResult.DetectResults["DetectItem.BackRivetCount"][0].Value == "0", "缺失未输出0");
        count.MinValue = count.MaxValue = "0";
        Check(Parse(param, boxes).IsOk, "零数量上下限错误");
        count.Enable = false;
        Check(!Parse(param, boxes).AlgorithmResult.DetectResults.ContainsKey("DetectItem.BackRivetCount"), "禁用项仍执行");
        Console.WriteLine("多端子后铆脚数量：7项验证通过。");
    }

    /// <summary>验证竖直放置的多个物料按中心X配对，咬胶只使用Y方向高度和间距。</summary>
    private static void VerifyHorizontallyOrderedBiteGlue()
    {
        Solution.Instance.DetectItemDic["多物料咬胶验证"] = new List<DetectItemInfo>
        {
            new DetectItemInfo { Name = "咬胶长度", Enable = true, MinValue = "20", MaxValue = "50" }
        };
        var param = new NodeParamTDAI { CurDetectItemName = "多物料咬胶验证", NeedConvert = false };

        // 故意打乱模型输出顺序：左侧物料应为15/30*100=50，右侧物料应为10/50*100=20。
        var boxes = new List<DetResult>
        {
            new DetResult { ClassId = 1, Box = new Rect(200, 200, 30, 20) },
            new DetResult { ClassId = 3, Box = new Rect(210, 160, 80, 10) },
            new DetResult { ClassId = 4, Box = new Rect(10, 50, 30, 20) },
            new DetResult { ClassId = 3, Box = new Rect(20, 75, 120, 15) },
            new DetResult { ClassId = 4, Box = new Rect(200, 120, 30, 30) },
            new DetResult { ClassId = 1, Box = new Rect(10, 100, 30, 20) }
        };

        NodeResultTDAI result = Parse(param, boxes);
        List<SingleDetectResult> biteResults = result.AlgorithmResult.DetectResults["DetectItem.BiteGlueLength"];
        Check(biteResults.Count == 2 && biteResults[0].Value == "50.00" && biteResults[1].Value == "20.00",
            "多个竖直物料未按中心X逐一配对，或咬胶没有使用高度和垂直间距");
        Check(biteResults[0].IsOk && biteResults[1].IsOk, "咬胶横向配对后的上下限判定错误");

        // 只改变宽度与横向位置，保持左右次序；Y方向尺寸结果必须完全不变。
        boxes[1] = new DetResult { ClassId = 3, Box = new Rect(230, 160, 15, 10) };
        boxes[3] = new DetResult { ClassId = 3, Box = new Rect(30, 75, 17, 15) };
        result = Parse(param, boxes);
        biteResults = result.AlgorithmResult.DetectResults["DetectItem.BiteGlueLength"];
        Check(biteResults[0].Value == "50.00" && biteResults[1].Value == "20.00",
            "胶皮宽度或横向间距错误参与了Y方向咬胶计算");

        // 右侧物料整体上移，改变各类框的Y排序但不改变左右配对及内部垂直间距。
        for (int i = 0; i < boxes.Count; i++)
        {
            DetResult box = boxes[i];
            if (box.Box.X >= 200)
            {
                box.Box.Y -= 200;
                boxes[i] = box;
            }
        }
        boxes.Reverse();
        result = Parse(param, boxes);
        biteResults = result.AlgorithmResult.DetectResults["DetectItem.BiteGlueLength"];
        Check(biteResults[0].Value == "50.00" && biteResults[1].Value == "20.00",
            "Y位置或推理输出顺序改变后未保持从左到右的配对");

        param.NeedConvert = true;
        param.Scale = 0.5F;
        result = Parse(param, boxes);
        biteResults = result.AlgorithmResult.DetectResults["DetectItem.BiteGlueLength"];
        Check(biteResults[0].Value == "25.00" && biteResults[1].Value == "10.00" &&
            biteResults[0].IsOk && !biteResults[1].IsOk, "已有Scale换算或上下限判定被意外改变");
    }

    /// <summary>直接调用生产解析器。</summary>
    private static NodeResultTDAI Parse(NodeParamTDAI param, List<DetResult> boxes)
    {
        var result = new NodeResultTDAI();
        MultiTerminalParse.Parse(boxes, boxes.Count, param, new TDJS_Vision.Process("离线验证"), ref result);
        return result;
    }

    /// <summary>发现错误立即报告场景。</summary>
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
