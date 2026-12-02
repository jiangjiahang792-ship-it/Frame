using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using OpenCvSharp;
using TDJS_Vision;
using TDJS_Vision.Node;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._3_Detection.TDAI.Parse;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;
using TDJS_Vision.Node._7_ResultProcessing.ResultOverlayDraw;
using TDJS_Vision.Node._7_ResultProcessing.ResultOverlayDraw2;
using TDJS_Vision.Forms.DispShowImage;

/// <summary>通过实际解析器和显示构建器验证混合OK/NG颜色，不加载设备或运行模型。</summary>
internal static class ResultOverlayDrawAiRoiColorTests
{
    /// <summary>定位内部显示构建器使用的程序集。</summary>
    private static readonly Assembly ApplicationAssembly = typeof(NodeBase).Assembly;

    /// <summary>验证失败时给出明确的业务场景。</summary>
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>调用真实内部构建方法，避免复制被测颜色判断逻辑。</summary>
    private static object Invoke(string builder, string method, params object[] arguments)
    {
        Type type = ApplicationAssembly.GetType("TDJS_Vision.Node._7_ResultProcessing." + builder, true);
        MethodInfo target = type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Single(candidate => candidate.Name == method && candidate.GetParameters().Length == arguments.Length);
        return target.Invoke(null, arguments);
    }

    /// <summary>设置上游结果，不启动节点、相机或通信。</summary>
    private static void SetResult(NodeBase node, INodeResult result)
    {
        typeof(NodeBase).GetProperty("Result").SetValue(node, result);
    }

    /// <summary>创建与用户方案相同的文本和自动ROI订阅。</summary>
    private static NodeParamResultOverlayDraw CreateParameter()
    {
        return new NodeParamResultOverlayDraw
        {
            Items = new List<ResultOverlayDrawItem>
            {
                new ResultOverlayDrawItem { ItemType = ResultOverlayDrawItemType.Text, SourceText1 = "19.目标分类", SourceText2 = "AI输出结果", UseManualText = false, UseJudgeColor = false },
                new ResultOverlayDrawItem { ItemType = ResultOverlayDrawItemType.Roi, SourceText1 = "19.目标分类", SourceText2 = "AI输出结果", UseJudgeColor = false, LineWidth = 3 }
            }
        };
    }

    /// <summary>通过完整显示构建器读取实际节点订阅。</summary>
    private static AlgorithmResult Draw(NodeBase owner, NodeParamResultOverlayDraw parameter)
    {
        return (AlgorithmResult)Invoke("ResultOverlayDraw.ResultOverlayDrawBuilder", "BuildDisplayResult", owner, parameter, null);
    }

    /// <summary>验证AI原图坐标只在显示同一输入裁剪图时转换为局部坐标。</summary>
    private static void VerifyAiCropCoordinateAlignment()
    {
        var process = new TDJS_Vision.Process("AI裁剪坐标回归");
        var cropNode = new NodeBase(31, "图像裁剪", process, NodeType.ImageCrop);
        using (var aiNode = new NodeTDAI(32, "AI检测", process, NodeType.AITD))
        using (var overlayNode = new NodeResultOverlayDraw(33, "ROI结果绘制", process, NodeType.ResultOverlayDraw))
        using (var cropImage = new Mat(1526, 1423, MatType.CV_8UC3, Scalar.Black))
        using (var cropOutput = new OutputImage
        {
            Bitmaps = new List<Mat> { cropImage },
            Rectangles = new List<Rect> { new Rect(1523, 17, 1423, 1526) }
        })
        {
            process.Nodes.AddRange(new NodeBase[] { cropNode, aiNode, overlayNode });
            process.Connections.Add(new ProcessConnection { FromNodeId = cropNode.ID, ToNodeId = aiNode.ID });
            process.Connections.Add(new ProcessConnection { FromNodeId = aiNode.ID, ToNodeId = overlayNode.ID });
            aiNode.ParamForm.Params = new NodeParamTDAI
            {
                Text1 = "31.图像裁剪",
                Text2 = "输出图像"
            };
            var aiResult = new NodeResultTDAI();
            aiResult.AlgorithmResult.Rects.Add(new ColorRotatedRect(new Rect(1600, 100, 70, 20), Color.Green));
            SetResult(aiNode, aiResult);
            aiNode.SetStatus(NodeStatus.Successful, "0");

            var parameter = new NodeParamResultOverlayDraw
            {
                ImageText1 = "31.图像裁剪",
                ImageText2 = "输出图像",
                Items = new List<ResultOverlayDrawItem>
                {
                    new ResultOverlayDrawItem
                    {
                        ItemType = ResultOverlayDrawItemType.Roi,
                        SourceText1 = "32.AI检测",
                        SourceText2 = "AI输出结果"
                    }
                }
            };

            var localDisplay = (AlgorithmResult)Invoke(
                "ResultOverlayDraw.ResultOverlayDrawBuilder",
                "BuildDisplayResult",
                overlayNode,
                parameter,
                null,
                cropOutput,
                cropNode);
            Check(localDisplay.Rects.Single().RotatedRect.center.x == 112F &&
                localDisplay.Rects.Single().RotatedRect.center.y == 93F,
                "整数裁剪ROI上的AI框没有转换回裁剪图局部坐标。");
            Check(aiResult.AlgorithmResult.Rects.Single().RotatedRect.center.x == 1635F &&
                aiResult.AlgorithmResult.Rects.Single().RotatedRect.center.y == 110F,
                "坐标转换修改了AI来源结果。");

            var originalImageNode = new NodeBase(30, "图像源", process, NodeType.ImageSource);
            process.Nodes.Add(originalImageNode);
            parameter.ImageText1 = "30.图像源";
            var originalDisplay = (AlgorithmResult)Invoke(
                "ResultOverlayDraw.ResultOverlayDrawBuilder",
                "BuildDisplayResult",
                overlayNode,
                parameter,
                null,
                cropOutput,
                originalImageNode);
            Check(originalDisplay.Rects.Single().RotatedRect.center.x == 1635F &&
                originalDisplay.Rects.Single().RotatedRect.center.y == 110F,
                "AI框画回原图时不应扣除裁剪偏移。");

            parameter.ImageText1 = "31.图像裁剪";
            parameter.ImageText2 = "其它图像输出";
            var otherOutputDisplay = (AlgorithmResult)Invoke(
                "ResultOverlayDraw.ResultOverlayDrawBuilder",
                "BuildDisplayResult",
                overlayNode,
                parameter,
                null,
                cropOutput,
                cropNode);
            Check(otherOutputDisplay.Rects.Single().RotatedRect.center.x == 1635F &&
                otherOutputDisplay.Rects.Single().RotatedRect.center.y == 110F,
                "同一节点的不同图像输出不应共用裁剪偏移。");

            cropOutput.Rectangles[0] = new Rect(0, 0, 1423, 1526);
            parameter.ImageText2 = "输出图像";
            aiResult.AlgorithmResult.Rects[0] = new ColorRotatedRect(new Rect(77, 83, 70, 20), Color.Green);
            var rectifiedDisplay = (AlgorithmResult)Invoke(
                "ResultOverlayDraw.ResultOverlayDrawBuilder",
                "BuildDisplayResult",
                overlayNode,
                parameter,
                null,
                cropOutput,
                cropNode);
            Check(rectifiedDisplay.Rects.Single().RotatedRect.center.x == 112F &&
                rectifiedDisplay.Rects.Single().RotatedRect.center.y == 93F,
                "亚像素或旋转裁剪的零偏移局部坐标发生了二次转换。");
        }
        Console.WriteLine("AI整数裁剪、原图绘制和零偏移局部坐标回归通过。");
    }

    /// <summary>创建解析测试用上下限配置。</summary>
    private static DetectItemInfo Item(string name, string min, string max)
    {
        return new DetectItemInfo { Name = name, MinValue = min, MaxValue = max, Enable = true };
    }

    /// <summary>检查各矩形的颜色和坐标完整保留，且没有修改来源对象。</summary>
    private static void CheckGeometry(AlgorithmResult source, AlgorithmResult target)
    {
        Check(source.Rects.Count == target.Rects.Count, "绘制后矩形数量改变。");
        for (int index = 0; index < source.Rects.Count; index++)
        {
            Check(source.Rects[index].Color.ToArgb() == target.Rects[index].Color.ToArgb(),
                "混合判定中第" + index + "个ROI颜色被整体判定覆盖。");
            Check(!ReferenceEquals(source.Rects[index], target.Rects[index]), "绘制层不能复用可修改的来源矩形对象。");
            Check(source.Rects[index].RotatedRect.center.x == target.Rects[index].RotatedRect.center.x, "矩形位置改变。");
        }
    }

    /// <summary>验证算法结果矩形关闭中心十字，而人工编辑ROI仍保留定位标记。</summary>
    private static void VerifyResultRectangleCenterCross()
    {
        var resultRois = new List<ShowImageControl.IRoiShape>();
        MethodInfo addResultRectangle = typeof(ShowImageControl).GetMethod(
            "AddRotatedRectRoi",
            BindingFlags.Static | BindingFlags.NonPublic);
        addResultRectangle.Invoke(null, new object[]
        {
            resultRois,
            new ColorRotatedRect(new Rect(10, 20, 30, 40), Color.Green)
        });

        var resultRectangle = (ShowImageControl.RoiRotatedRect)resultRois.Single();
        Check(!resultRectangle.ShowCenterCross, "AI检测结果矩形仍显示中心十字。");

        var editableRectangle = new ShowImageControl.RoiRotatedRect(25, 40, 30, 40, 0);
        Check(editableRectangle.ShowCenterCross, "人工编辑ROI不应丢失中心定位标记。");
    }

    /// <summary>检查原解析器保留单项颜色、整体NG、文本颜色和直角旋转颜色。</summary>
    private static void VerifyParserAndDrawing(NodeBase owner, NodeBase source, NodeParamResultOverlayDraw parameter,
        List<DetectItemInfo> items, NodeParamTDAI aiParameter)
    {
        Solution.Instance.DetectItemDic[aiParameter.CurDetectItemName] = items;
        var detections = new List<DetResult>
        {
            new DetResult { ClassId = 0, Box = new Rect(10, 20, 70, 10), Score = 1 },
            new DetResult { ClassId = 2, Box = new Rect(100, 20, 41, 10), Score = 1 },
            new DetResult { ClassId = 1, Box = new Rect(170, 20, 140, 150), Score = 1 },
            new DetResult { ClassId = 4, Box = new Rect(20, 100, 80, 150), Score = 1 },
            new DetResult { ClassId = 3, Box = new Rect(330, 20, 45, 10), Score = 1 }
        };
        var result = new NodeResultTDAI();
        RL12Parse.Parse(detections, detections.Count, aiParameter, owner.Process, ref result);
        SetResult(source, result);
        Check(!result.AlgorithmResult.IsAllOk, "后铆脚长度41超出20到35应判NG。");
        Check(result.AlgorithmResult.Rects.Any(rect => rect.Color == Color.Green) &&
            result.AlgorithmResult.Rects.Any(rect => rect.Color == Color.Red), "解析器必须同时输出OK和NG框。");
        AlgorithmResult display = Draw(owner, parameter);
        CheckGeometry(result.AlgorithmResult, display);
        Check(!display.IsAllOk, "保留单框颜色不能把整体NG改成OK。");
        Check(display.Texts.Any(text => text.Color.ToArgb() == Color.Green.ToArgb()) && display.Texts.Any(text => text.Color.ToArgb() == Color.Red.ToArgb()), "文本必须保留单项颜色。");
        foreach (int angle in new[] { 90, 180, 270 })
        {
            var rotated = (AlgorithmResult)Invoke("ResultOverlayDraw.ResultOverlayDrawBuilder", "RotateDisplayResult", display, 800, 600, angle);
            Check(rotated.Rects.Select(rect => rect.Color.ToArgb()).SequenceEqual(display.Rects.Select(rect => rect.Color.ToArgb())), "旋转后颜色改变。");
            Check(!rotated.IsAllOk, "旋转后整体NG改变。");
        }
        Console.WriteLine("RL12解析、方案订阅、混合框/文本颜色及三种旋转通过。");
    }

    /// <summary>验证公共加框工具只合并同框条件，且不同模型的统一输出均可保留颜色。</summary>
    private static void VerifySharedGeometry(NodeBase owner, NodeBase source)
    {
        var result = new NodeResultTDAI();
        var keys = new HashSet<string>();
        ParseCommon.AddRect(keys, new Rect(10, 20, 50, 10), true, ref result);
        ParseCommon.AddRect(keys, new Rect(10, 20, 50, 10), false, ref result);
        ParseCommon.AddRect(keys, new Rect(100, 20, 50, 10), true, ref result);
        result.AlgorithmResult.DetectResults["共用框"] = new List<SingleDetectResult> { new SingleDetectResult("共用框", "1", false) };
        Check(result.AlgorithmResult.Rects.Count == 2 && result.AlgorithmResult.Rects[0].Color == Color.Red &&
            result.AlgorithmResult.Rects[1].Color == Color.Green, "同框NG不能影响其他框。");
        result.AlgorithmResult.Lines.Add(new ColorLine(new PointF(0, 0), new PointF(10, 10), Color.Green));
        SetResult(source, result);
        foreach (bool legacyFlag in new[] { false, true })
        {
            var parameter = CreateParameter();
            parameter.Items = parameter.Items.Where(item => item.ItemType == ResultOverlayDrawItemType.Roi).ToList();
            parameter.Items[0].UseJudgeColor = legacyFlag;
            foreach (string path in new[] { "AI输出结果", "AlgorithmResult" })
            {
                parameter.Items[0].SourceText2 = path;
                var display = Draw(owner, parameter);
                CheckGeometry(result.AlgorithmResult, display);
                Check(display.Texts.Count == 0 && display.Lines[0].Color.ToArgb() == Color.Green.ToArgb(), "自动ROI只复制几何并保留元素颜色。");
                Check(display.Rects.All(rect => rect.LineWidth == 3), "用户线宽未生效。");
            }
        }
        var ordinary = new NodeResultTDAI();
        ordinary.AlgorithmResult.Rects.Add(new ColorRotatedRect(new Rect(0, 0, 10, 10), Color.Blue));
        SetResult(source, ordinary);
        foreach (bool judge in new[] { false, true })
        {
            ordinary.JudgeOk = judge;
            var parameter = CreateParameter();
            parameter.OkColorArgb = Color.Yellow.ToArgb();
            parameter.NgColorArgb = Color.Magenta.ToArgb();
            Check(Draw(owner, parameter).Rects[0].Color.ToArgb() == (judge ? Color.Yellow : Color.Magenta).ToArgb(), "无检测明细的普通几何应保留自动判定着色。");
        }
        SetResult(source, result);
        Console.WriteLine("公共加框、同框合并、遗留字段、订阅形式、线宽及普通几何颜色通过。");
    }

    /// <summary>验证绘制2默认保色、旧规则兼容，以及显式布尔统一着色。</summary>
    private static void VerifyDraw2(NodeBase owner, NodeBase source)
    {
        var parameter = new NodeParamResultOverlayDraw2
        {
            Items = new List<ResultOverlayDraw2Item>
            {
                new ResultOverlayDraw2Item { ItemType = ResultOverlayDraw2ItemType.Roi, SourceText1 = "19.目标分类", SourceText2 = "AI输出结果" }
            }
        };
        var result = (NodeResultTDAI)source.Result;
        foreach (int mode in new[] { 0, 1, 2 })
        {
            if (mode == 1) parameter.ColorRules.Add(new ResultOverlayDraw2ColorRule { Enabled = true, SourceText1 = "19.目标分类", SourceText2 = "JudgeOk" });
            if (mode == 2) { parameter.JudgeText1 = "19.目标分类"; parameter.JudgeText2 = "JudgeOk"; }
            object state = Invoke("ResultOverlayDraw2.ResultOverlayDraw2Builder", "ResolveColorState", owner, parameter);
            var display = (AlgorithmResult)Invoke("ResultOverlayDraw2.ResultOverlayDraw2Builder", "BuildDisplayResult", owner, parameter, state);
            if (mode < 2) CheckGeometry(result.AlgorithmResult, display);
            else Check(display.Rects.All(rect => rect.Color.ToArgb() == Color.Red.ToArgb()), "显式布尔NG颜色订阅应统一着色。");
        }
        Console.WriteLine("绘制2默认保色、旧规则兼容和显式布尔覆盖通过。");
    }

    /// <summary>验证自定义ROI的位置、大小、旋转角度、布尔配色、依赖和序列化。</summary>
    private static void VerifyCustomRoi(NodeBase owner, NodeBase source)
    {
        var item = new ResultOverlayDrawItem
        {
            ItemType = ResultOverlayDrawItemType.CustomRoi,
            SourceText1 = "19.目标分类",
            SourceText2 = "判定OK",
            CustomRoiColumn = 120F,
            CustomRoiRow = 80F,
            CustomRoiPhi = (float)Math.PI / 6F,
            CustomRoiLength1 = 30F,
            CustomRoiLength2 = 20F,
            LineWidth = 4
        };
        var parameter = new NodeParamResultOverlayDraw
        {
            OkColor = Color.Cyan,
            NgColor = Color.Orange,
            Items = new List<ResultOverlayDrawItem> { item }
        };
        var result = new NodeResultTDAI();
        SetResult(source, result);

        foreach (bool expected in new[] { true, false })
        {
            result.JudgeOk = expected;
            AlgorithmResult display = Draw(owner, parameter);
            ColorRotatedRect rectangle = display.Rects.Single();
            Check(display.IsAllOk == expected, "自定义ROI整体判定与布尔订阅不一致。");
            Check(rectangle.Color.ToArgb() == (expected ? Color.Cyan : Color.Orange).ToArgb(), "自定义ROI没有使用节点OK/NG颜色。");
            Check(rectangle.RotatedRect.center.x == 120F && rectangle.RotatedRect.center.y == 80F, "自定义ROI中心位置改变。");
            Check(rectangle.RotatedRect.size.width == 60F && rectangle.RotatedRect.size.height == 40F, "自定义ROI大小改变。");
            Check(Math.Abs(rectangle.RotatedRect.angle - 30F) < 0.01F && rectangle.LineWidth == 4F, "自定义ROI角度或线宽错误。");
        }

        using (var dependencyOwner = new NodeResultOverlayDraw(26, "自定义ROI依赖", owner.Process, NodeType.ResultOverlayDraw))
        {
            dependencyOwner.ParamForm.Params = parameter;
            Check(dependencyOwner.GetSubscriptionDependencyNodeIds().Single() == source.ID, "自定义ROI布尔订阅未登记为运行依赖。");
        }
        ResultOverlayDrawItem restored = Newtonsoft.Json.JsonConvert.DeserializeObject<NodeParamResultOverlayDraw>(
            Newtonsoft.Json.JsonConvert.SerializeObject(parameter)).Items.Single();
        Check(restored.ItemType == ResultOverlayDrawItemType.CustomRoi && restored.CustomRoiColumn == 120F &&
            restored.CustomRoiLength2 == 20F, "自定义ROI方案保存恢复丢失。");
        Check(typeof(NodeParamFormResultOverlayDraw).GetField("buttonAddCustomRoi", BindingFlags.Instance | BindingFlags.NonPublic) != null &&
            typeof(NodeParamFormResultOverlayDraw).GetField("buttonDrawCustomRoi", BindingFlags.Instance | BindingFlags.NonPublic) != null,
            "自定义ROI控件没有放入设计器文件。");

        var imageNode = new NodeBase(27, "预览图像", owner.Process, NodeType.ImageSource);
        using (var previewOwner = new NodeResultOverlayDraw(28, "自定义ROI预览", owner.Process, NodeType.ResultOverlayDraw))
        using (var input = new OutputImage())
        {
            input.SrcImg = new Mat(80, 100, MatType.CV_8UC3, Scalar.Black);
            SetResult(imageNode, new NodeResultImageSource { OutputImage = input });
            imageNode.SetStatus(NodeStatus.Successful, "0");
            owner.Process.Nodes.Add(imageNode);
            owner.Process.Nodes.Add(previewOwner);
            owner.Process.Connections.Add(new ProcessConnection { FromNodeId = imageNode.ID, ToNodeId = previewOwner.ID });
            var previewParameter = new NodeParamResultOverlayDraw
            {
                ImageText1 = "27.预览图像",
                ImageText2 = "输出图像",
                Items = new List<ResultOverlayDrawItem>
                {
                    new ResultOverlayDrawItem
                    {
                        ItemType = ResultOverlayDrawItemType.CustomRoi,
                        SourceText1 = "19.目标分类",
                        SourceText2 = "判定OK"
                    }
                }
            };
            var form = (NodeParamFormResultOverlayDraw)previewOwner.ParamForm;
            form.Params = previewParameter;
            form.SetParam2Form();
            form.ShowInTaskbar = false;
            form.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            form.Location = new System.Drawing.Point(-10000, -10000);
            form.Show();
            System.Windows.Forms.Application.DoEvents();
            form.GetType().GetMethod("buttonPreview_Click", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(form, new object[] { form, EventArgs.Empty });
            System.Windows.Forms.Application.DoEvents();
            var viewer = (TDJS_Vision.Forms.DispShowImage.ShowImageControl)form.GetType()
                .GetField("showImageControl1", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
            Console.WriteLine("预览诊断：图像=" + (viewer.ImageBitmap != null) + "，动态ROI=" + viewer.DynamicRoiCount);
            Check(viewer.ImageBitmap != null && viewer.DynamicRoiCount == 1,
                "未确认自定义ROI时点击预览没有在右侧保留输入图像和可编辑ROI。");
            form.Hide();
        }
        Console.WriteLine("自定义ROI布尔配色、几何、依赖、序列化及设计器控件通过。");
    }

    /// <summary>运行离线回归；可选传入方案路径，只读取检测项和绘制参数。</summary>
    [STAThread]
    private static int Main(string[] arguments)
    {
        try
        {
            var process = new TDJS_Vision.Process("ROI颜色离线回归");
            var source = new NodeBase(19, "目标分类", process, NodeType.AITD);
            var owner = new NodeBase(25, "ROI结果绘制", process, NodeType.ResultOverlayDraw);
            process.Nodes.AddRange(new[] { source, owner });
            process.Connections.Add(new ProcessConnection { FromNodeId = 19, ToNodeId = 25 });
            if (arguments.Length > 0 && arguments[0] == "--center-cross-only")
            {
                VerifyResultRectangleCenterCross();
                Console.WriteLine("AI矩形中心十字专项通过。");
                return 0;
            }
            var parameter = CreateParameter();
            var aiParameter = new NodeParamTDAI { CurDetectItemName = "颜色回归", NeedConvert = false };
            var items = new List<DetectItemInfo>
            {
                Item("DetectItem.FrontRivetCoreLength", "70", "80"),
                Item("DetectItem.BackRivetCoreLength", "20", "35")
            };
            if (arguments.Length > 0 && arguments[0] == "--custom-only")
            {
                VerifyCustomRoi(owner, source);
                Console.WriteLine("自定义ROI专项全部通过。");
                return 0;
            }
            if (arguments.Length > 0 && arguments[0] == "--crop-alignment-only")
            {
                VerifyAiCropCoordinateAlignment();
                return 0;
            }
            VerifyParserAndDrawing(owner, source, parameter, items, aiParameter);
            if (arguments.Length > 0)
            {
                JObject solution = JObject.Parse(File.ReadAllText(arguments[0]));
                parameter = solution.Descendants().OfType<JProperty>()
                    .Single(property => property.Name == typeof(NodeParamResultOverlayDraw).FullName).Value.ToObject<NodeParamResultOverlayDraw>();
                aiParameter = solution.Descendants().OfType<JProperty>()
                    .Single(property => property.Name == typeof(NodeParamTDAI).FullName).Value.ToObject<NodeParamTDAI>();
                items = solution["DetectItemDic"][aiParameter.CurDetectItemName].ToObject<List<DetectItemInfo>>();
                VerifyParserAndDrawing(owner, source, parameter, items, aiParameter);
            }
            VerifySharedGeometry(owner, source);
            VerifyAiCropCoordinateAlignment();
            VerifyDraw2(owner, source);
            VerifyCustomRoi(owner, source);
            VerifyResultRectangleCenterCross();
            Console.WriteLine("AI矩形颜色专项全部通过。");
            return 0;
        }
        catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
    }
}
