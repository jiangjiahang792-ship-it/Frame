using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using OpenCvSharp;
using TDJS_Vision;
using TDJS_Vision.Forms.SolRunParam;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

/// <summary>使用真实Release程序集验证焊锡解析器的标签映射、数量与配置编辑。</summary>
internal static class SolderDefectsParseTests
{
    /// <summary>生产程序集中的内部解析器类型。</summary>
    private static readonly Type ParserType = typeof(NodeTDAI).Assembly.GetType(
        "TDJS_Vision.Node._3_Detection.TDAI.Parse.SolderDefectsParse", true);

    /// <summary>已完成的行为断言数。</summary>
    private static int _checks;

    /// <summary>在单线程单元执行 WinForms 表格及解析回归。</summary>
    [STAThread]
    private static void Main()
    {
        VerifyTopWithReorderedLabels();
        VerifySideDetAndObb();
        VerifyMissingLabelAndEmptyResults();
        VerifyConfigEditorAndSerialization();
        VerifyModelSelector();
        VerifyLanguage();
        Console.WriteLine("焊锡顶部/侧面解析与配置回归通过：" + _checks + "项断言。");
    }

    /// <summary>顶部类别顺序由模型配置决定，额外类别不得混入业务数量。</summary>
    private static void VerifyTopWithReorderedLabels()
    {
        NodeParamTDAI param = Configure("焊锡顶部回归",
            new[] { "solder_spike", "pad", "other", "solder_bridge", "line", "solder" },
            "pad", "solder_spike");
        DetectItemInfo pad = Item(param, "pad");
        pad.MinValue = pad.MaxValue = "1";
        DetectItemInfo spike = Item(param, "solder_spike");
        spike.MinValue = spike.MaxValue = "1";
        var detections = new List<DetResult>
        {
            new DetResult { ClassId = 1, Score = .95f, Box = new Rect(10, 20, 30, 15) },
            new DetResult { ClassId = 0, Score = .85f, Box = new Rect(70, 20, 4, 5) },
            new DetResult { ClassId = 2, Score = .99f, Box = new Rect(0, 0, 100, 100) }
        };
        NodeResultTDAI result = Invoke("ParseTop", detections, param);
        Check(result.AlgorithmResult.IsAllOk, "顶部正常数量被判NG");
        Check(pad.CurValue == "1" && spike.CurValue == "1", "顶部使用了固定类别下标");
        Check(Item(param, "line").CurValue == "0", "未检出类别没有清空当前值");
        Check(result.AlgorithmResult.Rects.Count == 2 && result.AlgorithmResult.DetectResults.Count == 2,
            "额外类别或禁用项进入了业务输出");
        Check(result.AlgorithmResult.DetectResults["pad"][0].Value == "0.950", "英文业务键或分数丢失");
        Check(result.AlgorithmResult.Texts.Any(text => text.Text.Contains("焊盘(pad)")), "显示名未走中文资源键");
        PublishClassRects(result, param, detections);
        Check(result.AlgorithmResult.ClassRects["pad"].Count == 1 &&
            result.AlgorithmResult.ClassRects["other"].Count == 1,
            "下游类别订阅没有使用实际模型标签");

        pad.MinValue = pad.MaxValue = "2";
        result = Invoke("ParseTop", detections, param);
        Check(!result.AlgorithmResult.IsAllOk && pad.CurValue == "1", "数量上下限不匹配时应判NG且保留实际数量");
        Check(!result.AlgorithmResult.DetectResults["pad"][0].IsOk, "数量不匹配的目标未标记NG");
    }

    /// <summary>侧面 DET/OBB 共用标签映射，OBB 保留真实角度与框尺寸。</summary>
    private static void VerifySideDetAndObb()
    {
        NodeParamTDAI param = Configure("焊锡侧面回归",
            new[] { "void", "wire_head", "pad", "solder_spike", "solder", "solder_bridge" },
            "wire_head");
        DetectItemInfo head = Item(param, "wire_head");
        head.MinValue = head.MaxValue = "1";
        var det = new List<DetResult>
        {
            new DetResult { ClassId = 1, Score = .8f, Box = new Rect(10, 20, 20, 80) },
            new DetResult { ClassId = 0, Score = .9f, Box = new Rect(0, 0, 10, 10) }
        };
        NodeResultTDAI result = Invoke("ParseSide", det, param);
        Check(result.AlgorithmResult.IsAllOk && head.CurValue == "1", "侧面DET类别或数量判定错误");
        Check(result.AlgorithmResult.Rects.Count == 1, "未处理的void类别不应成为焊锡业务结果");

        var obb = new List<ObbResult>
        {
            new ObbResult { class_id = 1, confidence = .7f, center_x = 120, center_y = 130,
                width = 24, height = 90, angle = 23 },
            new ObbResult { class_id = 0, confidence = .9f, center_x = 30, center_y = 30,
                width = 10, height = 10 }
        };
        result = Invoke("ParseSide", obb, param);
        Check(result.AlgorithmResult.IsAllOk && result.AlgorithmResult.Rects.Count == 1,
            "侧面OBB数量或额外类别处理错误");
        Check(result.AlgorithmResult.Rects[0].RotatedRect.angle == 23 &&
            result.AlgorithmResult.Rects[0].RotatedRect.center.x == 120,
            "OBB角度或原图坐标丢失");
        PublishClassRects(result, param, obb);
        Check(result.AlgorithmResult.ClassRects["wire_head"].Count == 1 &&
            result.AlgorithmResult.ClassRects["void"].Count == 1,
            "侧面OBB类别框未按当前模型标签发布");
        Solution.Instance.DetectItemDic[param.CurDetectItemName].Add(new DetectItemInfo
        {
            Name = "void", Enable = true, MinValue = "0", MaxValue = "0"
        });
        CheckThrows(() => Invoke("ParseSide", obb, param), "不支持", "旧模板的void项被静默忽略");
    }

    /// <summary>缺失已启用标签应明确失败；未检出目标按零数量判定。</summary>
    private static void VerifyMissingLabelAndEmptyResults()
    {
        NodeParamTDAI param = Configure("焊锡缺失标签回归", new[] { "pad" }, "pad", "solder");
        CheckThrows(() => Invoke("ParseTop", new List<DetResult>(), param), "缺少", "缺失已启用标签被当成零数量");
        Item(param, "solder").Enable = false;
        DetectItemInfo pad = Item(param, "pad");
        pad.MinValue = pad.MaxValue = "1";
        NodeResultTDAI result = Invoke("ParseTop", new List<DetResult>(), param);
        Check(!result.AlgorithmResult.IsAllOk && pad.CurValue == "0", "空结果没有按数量下限判NG");
        Check(result.AlgorithmResult.DetectResults["pad"][0].Value == "0", "空结果没有发布零值");
        pad.Enable = false;
        result = Invoke("ParseTop", new List<DetResult>(), param);
        Check(result.AlgorithmResult.IsAllOk && result.AlgorithmResult.DetectResults.Count == 0,
            "禁用检测项仍参与总判定");
        param.AIInputInfo.ClassNames.Clear();
        CheckThrows(() => Invoke("ParseTop", new List<DetResult>(), param), "类别标签", "缺少模型标签未明确失败");
    }

    /// <summary>配置表保留英文键和现有数量上下限，且不扩散焊锡专用尺寸列。</summary>
    private static void VerifyConfigEditorAndSerialization()
    {
        var source = new DetectItemInfo { Name = "pad", Enable = true, IsCountItem = true,
            MinValue = "1", MaxValue = "2" };
        using (var editor = new MyDataGridViewForm())
        {
            editor.LoadConfig(new List<DetectItemInfo> { source });
            var grid = (DataGridView)typeof(MyDataGridViewForm)
                .GetField("dataGridView1", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(editor);
            Check(!grid.Columns.Contains("MinWidth") && !grid.Columns.Contains("MinHeight"), "通用手动调参界面误带焊锡尺寸列");
            Check(grid.Rows[0].Cells["Name"].Value.ToString() == "焊盘", "检测项表未显示中文名称");
            DetectItemInfo saved = editor.GetConfig().Single();
            Check(saved.Name == "pad" && saved.MinValue == "1" && saved.MaxValue == "2",
                "表格保存丢失英文键或数量上下限");
        }
    }

    /// <summary>确认设计器模型下拉项可恢复枚举选择，避免新增解析器无法从参数窗体启用。</summary>
    private static void VerifyModelSelector()
    {
        using (var form = new ParamFormTDAI())
        {
            var combo = (ComboBox)typeof(ParamFormTDAI)
                .GetField("comboBoxModelName", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
            Check(combo.Items.Contains("焊锡缺陷顶部") && combo.Items.Contains("焊锡缺陷侧面"),
                "参数窗体缺少焊锡模型选项");
            MethodInfo select = typeof(ParamFormTDAI).GetMethod("SetComboBoxToEnumValue",
                BindingFlags.Instance | BindingFlags.NonPublic).MakeGenericMethod(typeof(ModelName));
            select.Invoke(form, new object[] { combo, ModelName.焊锡缺陷侧面 });
            Check(combo.Text == "焊锡缺陷侧面", "保存的侧面模型枚举无法在参数窗体恢复");
        }
    }

    /// <summary>语言切换使用中文资源键，且不写入本机用户语言配置。</summary>
    private static void VerifyLanguage()
    {
        LanguageManager.SetLanguage("en-US", false);
        try
        {
            Check(DetectItemLanguage.GetDisplayName("pad") == "Pad" &&
                DetectItemLanguage.GetDisplayName("wire_head") == "Wire head",
                "焊锡检测项未随语言切换");
            Check(LanguageManager.T("焊锡缺陷侧面") == "Solder defects - side",
                "侧面模型选项缺少英文资源");
        }
        finally
        {
            LanguageManager.SetLanguage("zh-CN", false);
        }
    }

    /// <summary>创建五类检测项配置，允许测试按名称启用指定类别。</summary>
    private static NodeParamTDAI Configure(string name, IEnumerable<string> labels, params string[] enabled)
    {
        var items = new List<DetectItemInfo>();
        foreach (string label in new[] { "pad", "line", "solder", "solder_spike", "solder_bridge", "wire_head" })
            items.Add(new DetectItemInfo { Name = label, Enable = enabled.Contains(label), IsCountItem = true,
                MinValue = "0", MaxValue = "0", CurValue = "9" });
        Solution.Instance.DetectItemDic[name] = items;
        return new NodeParamTDAI { CurDetectItemName = name,
            AIInputInfo = new AIInputInfo { ClassNames = labels.ToList() } };
    }

    /// <summary>取得当前方案中的指定检测项。</summary>
    private static DetectItemInfo Item(NodeParamTDAI param, string label)
    {
        return Solution.Instance.DetectItemDic[param.CurDetectItemName].Single(item => item.Name == label);
    }

    /// <summary>调用运行节点现有的类别框发布入口，验证新解析器与下游订阅契约。</summary>
    private static void PublishClassRects<T>(NodeResultTDAI result, NodeParamTDAI param, List<T> detections)
    {
        MethodInfo method = typeof(NodeTDAI).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Single(candidate => candidate.Name == "PopulateClassRects" && !candidate.IsGenericMethod &&
                candidate.GetParameters()[2].ParameterType == typeof(IEnumerable<T>));
        method.Invoke(null, new object[] { result.AlgorithmResult, param.AIInputInfo, detections });
    }

    /// <summary>调用生产内部解析器并返回更新后的节点结果。</summary>
    private static NodeResultTDAI Invoke<T>(string methodName, List<T> detections, NodeParamTDAI param)
    {
        MethodInfo method = ParserType.GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Single(candidate => candidate.Name == methodName &&
                candidate.GetParameters()[0].ParameterType == typeof(List<T>));
        object[] args = { detections, param, new NodeResultTDAI() };
        try { method.Invoke(null, args); }
        catch (TargetInvocationException error) { throw error.InnerException; }
        return (NodeResultTDAI)args[2];
    }

    /// <summary>检查预期异常内容，确保失败原因可定位。</summary>
    private static void CheckThrows(Action action, string expectedText, string message)
    {
        try { action(); }
        catch (InvalidOperationException error)
        {
            Check(error.Message.Contains(expectedText), message + "：" + error.Message);
            return;
        }
        throw new InvalidOperationException(message);
    }

    /// <summary>断言生产行为并累加统计。</summary>
    private static void Check(bool condition, string message)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(message);
    }
}
