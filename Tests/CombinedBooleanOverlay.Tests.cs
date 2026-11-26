using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Newtonsoft.Json;
using TDJS_Vision;
using TDJS_Vision.Node;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._6_LogicTool.ArithmeticOperation;
using TDJS_Vision.Node._6_LogicTool.MultiCondition;
using TDJS_Vision.Node._7_ResultProcessing.ResultOverlayDraw;

/// <summary>验证组合布尔文本的实际读取、失效输入、依赖、保存及窗体编辑。</summary>
internal static class CombinedBooleanOverlayTests
{
    /// <summary>定位真实绘制构建器，不执行相机或PLC。</summary>
    private static readonly MethodInfo Build = typeof(NodeResultOverlayDraw).Assembly
        .GetType("TDJS_Vision.Node._7_ResultProcessing.ResultOverlayDraw.ResultOverlayDrawBuilder")
        .GetMethod("BuildDisplayResult", BindingFlags.Static | BindingFlags.NonPublic);

    /// <summary>失败时报告具体断言。</summary>
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    /// <summary>通过实际多条件评价和绘制构建器验证同一节点的变量独立判色。</summary>
    private static void VerifyArithmeticVariableColors()
    {
        var process = new Process("变量颜色回归") { HasCanvasGraph = true };
        using (var arithmetic = new NodeBase(1, "四则运算", process, NodeType.ArithmeticOperation))
        using (var condition = new NodeMultiCondition(2, "多条件", process, NodeType.MultiCondition))
        using (var overlay = new NodeResultOverlayDraw(3, "绘制", process, NodeType.ResultOverlayDraw))
        {
            process.Nodes.AddRange(new NodeBase[] { arithmetic, condition, overlay });
            process.Connections.Add(new ProcessConnection { FromNodeId = 1, ToNodeId = 2 });
            process.Connections.Add(new ProcessConnection { FromNodeId = 2, ToNodeId = 3 });
            var result = new NodeResultArithmeticOperation
            {
                Variables = new Dictionary<string, double> { ["V1"] = 1, ["V2"] = 2 }
            };
            typeof(NodeBase).GetProperty("Result").SetValue(arithmetic, result);
            arithmetic.SetStatus(NodeStatus.Successful, "0");

            var conditions = new NodeParamMultiCondition();
            conditions.Conditions.Add(new MultiConditionItem { Name = "V1下限", SourceNodeId = 1,
                PropertyPath = "$variable:V1", Operator = MultiConditionOperator.GreaterThan, Value1 = "1" });
            conditions.Conditions.Add(new MultiConditionItem { Name = "V1上限", SourceNodeId = 1,
                PropertyPath = "$variable:V1", Operator = MultiConditionOperator.LessThan, Value1 = "3" });
            conditions.Conditions.Add(new MultiConditionItem { Name = "V2下限", SourceNodeId = 1,
                PropertyPath = "$variable:V2", Operator = MultiConditionOperator.GreaterThan, Value1 = "1" });
            var evaluator = typeof(NodeMultiCondition).Assembly.GetType(
                "TDJS_Vision.Node._6_LogicTool.MultiCondition.MultiConditionEvaluator");
            evaluator.GetMethod("Evaluate").Invoke(null, new object[] { condition, conditions, null });
            Check(!result.JudgeOk, "四则运算总判定应保持NG");

            var parameter = new NodeParamResultOverlayDraw();
            foreach (string variable in new[] { "V1", "V2" })
                parameter.Items.Add(new ResultOverlayDrawItem { UseManualText = false,
                    SourceText1 = "1.四则运算", SourceText2 = "$variable:" + variable });
            var display = (AlgorithmResult)Build.Invoke(null, new object[] { overlay, parameter, null });
            Check(display.Texts.Select(text => text.Text).SequenceEqual(new[] { "1", "2" }),
                "变量数值文本读取错误");
            Check(display.Texts.Select(text => text.Color.ToArgb()).SequenceEqual(
                new[] { Color.Red.ToArgb(), Color.Green.ToArgb() }), "V1应显示红色，V2应显示绿色");

            var nextResult = new NodeResultArithmeticOperation { Variables = result.Variables };
            typeof(NodeBase).GetProperty("Result").SetValue(arithmetic, nextResult);
            display = (AlgorithmResult)Build.Invoke(null, new object[] { overlay, parameter, null });
            Check(display.Texts.Count == 2 && display.Texts.All(text => text.Color.ToArgb() == Color.Green.ToArgb()),
                "新一轮结果不应沿用旧判定");
        }
        Console.WriteLine("四则运算变量独立颜色通过");
    }

    /// <summary>读取测试窗体私有控件。</summary>
    private static T Field<T>(object target, string name) => (T)target.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

    /// <summary>模拟参数编辑事件。</summary>
    private static object Call(object target, string name, params object[] args) => target.GetType()
        .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);

    /// <summary>运行真值表和异常场景，再验证保存重载与可视布局。</summary>
    [STAThread]
    private static int Main()
    {
        try { Run(); return 0; }
        catch (Exception ex)
        {
            Console.WriteLine("失败：" + ex.GetType().Name + " " + ex.Message);
            if (ex.InnerException != null) Console.WriteLine("内部：" + ex.InnerException.Message);
            return 1;
        }
    }

    /// <summary>执行实际测试并输出阶段，便于定位环境或控件初始化失败。</summary>
    private static void Run()
    {
        LanguageManager.Initialize();
        VerifyArithmeticVariableColors();
        var process = new Process("组合布尔回归") { HasCanvasGraph = true };
        using (var first = new NodeMultiCondition(1, "多条件判断", process, NodeType.MultiCondition))
        using (var second = new NodeBase(2, "AI检测", process, NodeType.AITD))
        using (var image = new NodeBase(3, "图像", process, NodeType.ImageSource))
        using (var owner = new NodeResultOverlayDraw(4, "绘制", process, NodeType.ResultOverlayDraw))
        {
            process.Nodes.AddRange(new NodeBase[] { first, second, image, owner });
            foreach (int id in new[] { 1, 2, 3 })
                process.Connections.Add(new ProcessConnection { FromNodeId = id, ToNodeId = 4 });
            typeof(NodeBase).GetProperty("Result").SetValue(image, new NodeResultImageSource());
            var item = new ResultOverlayDrawItem
            {
                ItemType = ResultOverlayDrawItemType.CombinedBooleanText,
                BooleanOkText = "OK", BooleanNgText = "NG", FontSize = 24,
                BooleanSources = new List<OverlayBooleanSource> {
                    new OverlayBooleanSource { SourceText1 = "1.多条件判断", SourceText2 = "条件结果" },
                    new OverlayBooleanSource { SourceText1 = "2.AI检测", SourceText2 = "判定OK" }
                }
            };
            var parameter = new NodeParamResultOverlayDraw {
                ImageText1 = "3.图像", ImageText2 = "输出图像",
                TextCoordinateMode = DisplayTextCoordinateMode.Control,
                OkColor = Color.Green, NgColor = Color.Red,
                Items = new List<ResultOverlayDrawItem> { item }
            };
            Func<AlgorithmResult> render = () => (AlgorithmResult)Build.Invoke(null, new object[] { owner, parameter, null });
            foreach (var mode in new[] { OverlayBooleanMatchMode.All, OverlayBooleanMatchMode.Any })
            foreach (bool a in new[] { false, true })
            foreach (bool b in new[] { false, true })
            {
                item.BooleanMatchMode = mode;
                typeof(NodeBase).GetProperty("Result").SetValue(first, new NodeResultMultiCondition { ConditionResult = a });
                typeof(NodeBase).GetProperty("Result").SetValue(second, new NodeResultTDAI { JudgeOk = b });
                first.SetStatus(NodeStatus.Successful, "0");
                second.SetStatus(NodeStatus.Successful, "0");
                bool expected = mode == OverlayBooleanMatchMode.All ? a && b : a || b;
                var actual = render();
                Check(actual.IsAllOk == expected && actual.Texts.Single().Text == (expected ? "OK" : "NG"), "真值表错误");
                Check(actual.Texts[0].Color.ToArgb() == (expected ? Color.Green : Color.Red).ToArgb(), "判定颜色错误");
            }
            Console.WriteLine("真值表通过");
            // OR已有真值也必须检查另一来源，不能将失败或旧值显示成OK。
            Action assertError = () => {
                var result = render();
                Check(!result.IsAllOk && result.Texts.Single().Text.StartsWith("组合判定异常：")
                    && result.Texts[0].Color == Color.Red, "失效来源未标为异常");
            };
            second.SetStatus(NodeStatus.Failed, "0");
            assertError();
            second.SetStatus(NodeStatus.Successful, "0");
            second.Active = false;
            assertError();
            second.Active = true;
            item.BooleanSources[1].SourceText2 = "RunTime";
            assertError();
            item.BooleanSources[1].SourceText2 = "不存在的结果";
            assertError();
            item.BooleanSources[1].SourceText2 = "判定OK";
            process.IsRuning = true;
            typeof(Process).GetProperty("CurrentRunId").SetValue(process, 10);
            assertError();
            process.IsRuning = false;
            var sources = item.BooleanSources;
            item.BooleanSources = new List<OverlayBooleanSource>();
            assertError();
            item.BooleanSources = sources;
            var clone = item.Clone();
            clone.BooleanSources[0].SourceText1 = "被修改";
            Check(item.BooleanSources[0].SourceText1 == "1.多条件判断", "编辑克隆修改了原参数");
            var restored = JsonConvert.DeserializeObject<NodeParamResultOverlayDraw>(JsonConvert.SerializeObject(parameter));
            Check(restored.Items[0].BooleanSources.Count == 2
                && restored.Items[0].BooleanMatchMode == OverlayBooleanMatchMode.Any, "组合配置保存丢失");
            owner.ParamForm.Params = restored;
            Check(owner.GetSubscriptionDependencyNodeIds().OrderBy(x => x).SequenceEqual(new[] { 1, 2, 3 }), "组合依赖未完整登记");
            restored.Items[0].Enabled = false;
            Check(owner.GetSubscriptionDependencyNodeIds().SequenceEqual(new[] { 3 }), "禁用项仍等待订阅");
            item.Enabled = false;
            Check(render().Texts.Count == 0, "禁用项仍绘制");
            item.Enabled = true;
            restored.Items[0].Enabled = true;
            Console.WriteLine("异常、保存、依赖测试通过");

            first.ParamForm.Params = new NodeParamMultiCondition {
                Conditions = new List<MultiConditionItem> {
                    new MultiConditionItem { Name = "线芯高度" },
                    new MultiConditionItem { Name = "端子数量" }
                }
            };
            Check(first.GetDynamicResultVariableNames().Count() == 2, "未运行时不能选择单项条件");
            Check(SubscriptionPortCatalog.GetOutputs(first, SubscriptionInputContract.ForType(typeof(bool)), true, null)
                .Any(o => o.PropertyPath == "$variable:单项结果：线芯高度"), "布尔选择器没有提供单项端口");
            var configured = (NodeParamMultiCondition)first.ParamForm.Params;
            configured.Conditions[0].Enabled = false;
            Check(first.GetDynamicResultVariableNames().Contains("单项结果：线芯高度"), "禁用导致配置端口消失");
            configured.Conditions[0].Enabled = true;
            // 禁用条件跳过来源读取；Any模式也不能用跳过项掩盖启用条件的NG。
            var evaluate = typeof(NodeBase).Assembly.GetType("TDJS_Vision.Node._6_LogicTool.MultiCondition.MultiConditionEvaluator").GetMethod("Evaluate");
            typeof(NodeBase).GetProperty("Result").SetValue(second, new NodeResultTDAI { JudgeOk = false });
            second.SetStatus(NodeStatus.Successful, "0");
            foreach (var mode in new[] { MultiConditionMatchMode.All, MultiConditionMatchMode.Any })
            {
                var disabled = new MultiConditionItem { Name = "已禁用项", Enabled = false, SourceNodeId = 999999, PropertyPath = "不存在" };
                var parameters = new NodeParamMultiCondition { MatchMode = mode, Conditions = new List<MultiConditionItem> { disabled } };
                var arguments = new object[] { first, parameters, null };
                Check((bool)evaluate.Invoke(null, arguments), "全部禁用未跳过放行");
                var disabledResult = new NodeResultMultiCondition { Details = (List<NodeConditionEvaluation>)arguments[2] };
                Check(disabledResult.TryGetDynamicVariable("单项结果：已禁用项", out object bypass) && bypass is bool && (bool)bypass, "禁用项端口未输出true");
                parameters.Conditions.Add(new MultiConditionItem { Name = "启用项", SourceNodeId = second.ID, PropertyPath = "JudgeOk", Operator = MultiConditionOperator.IsTrue });
                arguments = new object[] { first, parameters, null };
                Check(!(bool)evaluate.Invoke(null, arguments), "跳过项掩盖启用项NG");
            }
            var details = new List<NodeConditionEvaluation> {
                new NodeConditionEvaluation { Name = "线芯高度", IsEnabled = true, IsMatched = true },
                new NodeConditionEvaluation { Name = "端子数量", IsEnabled = true, IsMatched = false }
            };
            var conditionResult = new NodeResultMultiCondition { ConditionResult = false, Details = details };
            typeof(NodeBase).GetProperty("Result").SetValue(first, conditionResult);
            first.SetStatus(NodeStatus.Successful, "0");
            item.BooleanSources = new List<OverlayBooleanSource> {
                new OverlayBooleanSource { SourceText1 = "1.多条件判断", SourceText2 = "变量.单项结果：线芯高度" },
                new OverlayBooleanSource { SourceText1 = "1.多条件判断", SourceText2 = "变量.单项结果：端子数量" }
            };
            item.BooleanMatchMode = OverlayBooleanMatchMode.Any;
            Check(render().Texts.Single().Text == "OK", "单项组合误用了总结果");
            item.BooleanMatchMode = OverlayBooleanMatchMode.All;
            Check(render().Texts.Single().Text == "NG", "同一节点多个单项组合错误");
            details.Reverse();
            object value;
            Check(conditionResult.TryGetDynamicVariable("$variable:单项结果：线芯高度", out value) && (bool)value,
                "行顺序变化导致读取另一项");
            details[1].IsEnabled = false;
            Check(conditionResult.TryGetDynamicVariable("单项结果：线芯高度", out value) && value is bool && (bool)value, "禁用条件未放行");
            Check(render().Texts.Single().Text == "NG", "禁用项掩盖另一启用项NG或引发订阅异常");
            details[0].IsEnabled = false;
            Check(render().Texts.Single().Text == "OK", "全部禁用未放行");
            details[0].IsEnabled = true;
            details[1].IsEnabled = true;
            details[1].SourceDisabled = true;
            assertError();
            details[1].SourceDisabled = false;
            configured.Conditions[0].Enabled = false;
            item.BooleanMatchMode = OverlayBooleanMatchMode.Any;
            Check(render().Texts.Single().Text == "NG", "组合OR把禁用条件当作true导致放行");
            configured.Conditions[1].Enabled = false;
            Check(render().Texts.Single().Text == "OK", "组合全部禁用未跳过放行");
            configured.Conditions[0].Enabled = configured.Conditions[1].Enabled = true;
            item.BooleanMatchMode = OverlayBooleanMatchMode.All;
            details.Add(new NodeConditionEvaluation { Name = "线芯高度", IsEnabled = true, IsMatched = false });
            assertError();
            details.RemoveAt(2);
            item.BooleanSources = sources;
            Console.WriteLine("单项端口、同节点多项、行顺序、停用来源及重名防错测试通过");

            var form = (NodeParamFormResultOverlayDraw)owner.ParamForm;
            form.SetParam2Form();
            var list = Field<ListBox>(form, "listBoxBooleanSources");
            Check(list.Items.Count == 2, "窗体未恢复两个订阅");
            list.SelectedIndex = 1;
            Call(form, "buttonRemoveBooleanSource_Click", form, EventArgs.Empty);
            Check(list.Items.Count == 1 && restored.Items[0].BooleanSources.Count == 2, "删除编辑影响已保存参数");
            var selector = Field<NodeSubscription>(form, "nodeSubscriptionSource");
            selector.SetText("2.AI检测", "判定OK");
            Call(form, "buttonAddBooleanSource_Click", form, EventArgs.Empty);
            Call(form, "buttonAddBooleanSource_Click", form, EventArgs.Empty);
            Check(list.Items.Count == 2, "来源添加失败或重复");
            Check((bool)Call(form, "SaveParams", false), "窗体保存失败");
            Check(((NodeParamResultOverlayDraw)form.Params).Items[0].BooleanSources.Count == 2, "保存丢失订阅");
            // 在屏幕外完成真实布局，避免隐藏窗体的DrawToBitmap只返回空白背景。
            form.ShowInTaskbar = false;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-10000, -10000);
            form.Show();
            Application.DoEvents();
            using (var bitmap = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bitmap, form.ClientRectangle);
                bitmap.Save("combined-boolean-preview.png");
            }
            form.Hide();
            Console.WriteLine("通过：AND/OR真值表、失败/禁用/错误类型/缺失/旧批次/空列表、克隆保存、完整依赖、界面增删去重及保存。");
        }
    }
}
