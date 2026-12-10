using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Newtonsoft.Json;
using OpenCvSharp;
using TDJS_Vision;
using TDJS_Vision.Node;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._3_Detection.MatchTemplate;
using TDJS_Vision.Node._3_Detection.NewContourMatch;
using TDJS_Vision.Node._4_Measurement.BlobAnalysis;
using TDJS_Vision.Node._4_Measurement.Common;
using TDJS_Vision.Node._4_Measurement.PositionCorrection;

/// <summary>验证新增模板自动补算、固定ROI锚点、参数事务及真实轮廓节点到位置修正的链路。</summary>
internal static class PositionCorrectionAutoBaselineTests
{
    /// <summary>访问生产内部计算入口，不复制标定实现。</summary>
    private const BindingFlags Internal = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    /// <summary>累计行为断言数。</summary>
    private static int checks;

    /// <summary>失败时说明具体业务契约。</summary>
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }

    /// <summary>独立数值断言，拒绝NaN与无穷。</summary>
    private static void Equal(double actual, double expected, string message, double tolerance = 0.001)
    {
        Check(!double.IsNaN(actual) && !double.IsInfinity(actual) && Math.Abs(actual - expected) <= tolerance,
            message + ": " + actual + "，期望 " + expected);
    }

    /// <summary>创建具有明确身份、版本及尺寸的有效位姿。</summary>
    private static TemplateMatchPose Pose(string id, double x, double y, double angle = 0,
        double sx = 1, double sy = 1)
    {
        return new TemplateMatchPose { TemplateId = id, TemplateRevision = "版本1", TargetIndex = 1,
            CenterX = x, CenterY = y, Angle = angle, ScaleX = sx, ScaleY = sy,
            Width = 40 * sx, Height = 80 * sy, Score = 0.9, IsValid = true };
    }

    /// <summary>把同目标备用观测加入本帧，和生产轮廓节点的ReferencePoses契约一致。</summary>
    private static TemplateMatchPose With(TemplateMatchPose main, params TemplateMatchPose[] others)
    {
        main.ReferencePoses = others.ToList();
        return main;
    }

    /// <summary>调用真实参数提交入口，并展开反射包装异常。</summary>
    private static List<PositionCorrectionInfo> Run(NodeParamFormPositionCorrection form,
        params TemplateMatchPose[] poses)
    {
        return RunWith(form, (NodeParamPositionCorrection)form.Params, poses);
    }

    /// <summary>支持传入旧参数快照，以验证并发替换不会覆盖新基准。</summary>
    private static List<PositionCorrectionInfo> RunWith(NodeParamFormPositionCorrection form,
        NodeParamPositionCorrection parameters, params TemplateMatchPose[] poses)
    {
        try
        {
            return (List<PositionCorrectionInfo>)typeof(NodeParamFormPositionCorrection)
                .GetMethod("BuildAndSaveCorrectionItems", Internal).Invoke(form, new object[] { parameters, poses });
        }
        catch (TargetInvocationException error) { throw error.InnerException; }
    }

    /// <summary>设置独立节点参数，模拟已经创建的主基准。</summary>
    private static void Baseline(NodeParamFormPositionCorrection form, TemplateMatchPose pose)
    {
        form.Params = new NodeParamPositionCorrection { BasePose = pose, HasBaseline = true };
    }

    /// <summary>取得当前已发布的完整基准。</summary>
    private static TemplateMatchPose Saved(NodeParamFormPositionCorrection form)
    {
        return ((NodeParamPositionCorrection)form.Params).BasePose;
    }

    /// <summary>没有共同参考或本轮失败时必须保留参数原引用，不能写入半套标定。</summary>
    private static void Reject(NodeParamFormPositionCorrection form, params TemplateMatchPose[] poses)
    {
        object before = form.Params;
        bool rejected = false;
        try { Run(form, poses); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "缺少可靠参考仍输出修正：" + string.Join(",", poses.Select(pose =>
            pose.TemplateId + "/" + pose.TemplateRevision + "/备用" + (pose.ReferencePoses?.Count ?? 0))));
        Check(ReferenceEquals(before, form.Params), "失败运行写入了部分基准");
    }

    /// <summary>使用独立预期世界坐标验证变换。</summary>
    private static void Point(PositionCorrectionInfo correction, float x, float y, float expectedX, float expectedY)
    {
        PointF actual = correction.TransformPoint(x, y);
        Equal(actual.X, expectedX, "检测点X偏移");
        Equal(actual.Y, expectedY, "检测点Y偏移");
    }

    /// <summary>调用真实Blob固定尺寸ROI路径，验证模板切换不会改变工艺区域。</summary>
    private static void SameRigidRoi(PositionCorrectionInfo expected, PositionCorrectionInfo actual)
    {
        var parameters = new NodeParamBlobAnalysis { RegionColumn = 110, RegionRow = 120,
            RegionLength1 = 15, RegionLength2 = 10, RegionPhi = 0.3f };
        MethodInfo build = typeof(NodeBlobAnalysis).GetMethod("BuildRegionPoints", Internal);
        var first = (List<PointF>)build.Invoke(null, new object[] { parameters, expected });
        var second = (List<PointF>)build.Invoke(null, new object[] { parameters, actual });
        for (int index = 0; index < first.Count; index++)
        {
            Equal(second[index].X, first[index].X, "固定尺寸ROI的X因模板切换而改变");
            Equal(second[index].Y, first[index].Y, "固定尺寸ROI的Y因模板切换而改变");
        }
    }

    /// <summary>非零角度基准、非等比缩放、新模板单独定位、接力补算及持久化。</summary>
    private static void GeometryAndPersistence()
    {
        using (var form = new NodeParamFormPositionCorrection())
        {
            TemplateMatchPose a = Pose("A", 100, 100, 10, 1.2, 0.8);
            Baseline(form, a);
            string original = JsonConvert.SerializeObject(form.Params);
            TemplateMatchPose movedA = Pose("A", 200, 300, 100, 2.4, 0.4);
            TemplateMatchPose movedB = Pose("B", 170, 360, 120, 3, 0.6);
            // B分数更高且在第一行，但补算前后的定位都应以已经标定的A为准。
            movedB.Score = 0.99;
            PositionCorrectionInfo first = Run(form, With(movedB, movedA))[0];
            Point(first, 110, 120, 190, 320);
            Check(Saved(form).ReferencePoses.Count == 1, "没有自动补入新模板B");
            Equal(Saved(form).CenterX, 100, "原主基准发生变化");
            Check(JsonConvert.SerializeObject(new NodeParamPositionCorrection { BasePose = a, HasBaseline = true }) == original,
                "自动标定修改了旧参数快照");
            TemplateMatchPose b = Saved(form).ReferencePoses.Single();
            Equal(b.CenterX, 130, "B基准X计算错误");
            Equal(b.CenterY, 160, "B基准Y计算错误");
            Equal(b.Angle, 30, "B基准角度计算错误");
            Equal(b.ScaleX, 1.5, "B基准X尺度计算错误");
            Equal(b.ScaleY, 1.2, "B基准Y尺度计算错误");
            movedB.ReferencePoses = null;
            PositionCorrectionInfo onlyB = Run(form, movedB)[0];
            Point(onlyB, 110, 120, 190, 320);
            SameRigidRoi(first, onlyB);

            object stableParameters = form.Params;
            for (int index = 0; index < 20; index++) Run(form, With(movedB, movedA));
            Check(ReferenceEquals(stableParameters, form.Params), "已有基准被逐帧重新学习");

            // 方案恢复后只由B定位：独立给定180度旋转、3倍/2倍尺度的下一帧。
            form.Params = JsonConvert.DeserializeObject<NodeParamPositionCorrection>(JsonConvert.SerializeObject(form.Params));
            TemplateMatchPose nextB = Pose("B", 400, 500, 210, 4.5, 2.4);
            onlyB = Run(form, nextB)[0];
            Point(onlyB, 110, 120, 460, 580);
            PositionCorrectionInfo expected = PositionCorrectionInfo.FromPoses(a, Pose("A", 490, 620, 190, 3.6, 1.6));
            SameRigidRoi(expected, onlyB);
            Equal(onlyB.BaseX, 100, "保存恢复后丢失原锚点");
            Equal(onlyB.CurrentX, 490, "保存恢复后的原锚点当前位置错误");
            Equal(onlyB.TargetWidth, expected.TargetWidth, "ROI归属框宽度未跟随原锚点");
            Equal(onlyB.TargetHeight, expected.TargetHeight, "ROI归属框高度未跟随原锚点");

            // A缺席，已自动标定的B继续为新增C提供参考。
            TemplateMatchPose c = Pose("C", 450, 550, 215, 1.8, 1.4);
            Run(form, With(c, nextB));
            Check(Saved(form).ReferencePoses.Count == 2, "备用模板不能接力补算");
            c.ReferencePoses = null;
            PositionCorrectionInfo onlyC = Run(form, c)[0];
            Point(onlyC, 110, 120, 460, 580);
            SameRigidRoi(expected, onlyC);

            TemplateMatchPose copy = Saved(form).Clone();
            copy.ReferencePoses[0].CorrectionAnchor.CenterX = -999;
            Equal(Saved(form).ReferencePoses[0].CorrectionAnchor.CenterX, 100, "定位锚点副本共享可变对象");
        }
    }

    /// <summary>没有共同参考、跨工件、重复/冲突观测、异常数值及版本变化的边界。</summary>
    private static void FailureAndIdentity()
    {
        using (var form = new NodeParamFormPositionCorrection())
        {
            Baseline(form, Pose("A", 100, 100));
            Reject(form, Pose("B", 200, 200));
            Reject(form, Pose("A", 150, 100), Pose("B", 200, 200));
            Reject(form, With(Pose("B", 200, 200), Pose("A", 150, 100)), Pose("C", 300, 300));
            // 不能依靠同一模板的两个候选猜哪一个是本工件。
            Reject(form, With(Pose("B", 200, 200), Pose("A", 150, 100), Pose("A", 151, 100)));
            TemplateMatchPose invalid = Pose("B", double.NaN, 200);
            object original = form.Params;
            Run(form, With(Pose("A", 150, 100), invalid));
            Check(ReferenceEquals(original, form.Params), "NaN观测污染了基准");
            invalid = Pose("B", 200, 200, 0, 0, 1);
            Run(form, With(Pose("A", 150, 100), invalid));
            Check(ReferenceEquals(original, form.Params), "零尺度观测污染了基准");

            TemplateMatchPose oldA = Pose("A", 150, 100);
            TemplateMatchPose newA = oldA.Clone(); newA.TemplateRevision = "版本2";
            Reject(form, With(Pose("B", 200, 200), newA));
            Run(form, With(Pose("B", 200, 200), oldA));
            TemplateMatchPose rebuiltB = Pose("B", 220, 210); rebuiltB.TemplateRevision = "版本2";
            Reject(form, rebuiltB);
            Run(form, With(rebuiltB, oldA));
            Check(Saved(form).ReferencePoses.Count == 1 && Saved(form).ReferencePoses[0].TemplateRevision == "版本2",
                "共同参考未刷新已重建模板版本或累积旧版本");
            rebuiltB.ReferencePoses = null;
            Point(Run(form, rebuiltB)[0], 110, 120, 160, 120);
            Reject(form, Pose("B", 200, 200));

            original = form.Params;
            Check(Run(form).Count == 0 && ReferenceEquals(original, form.Params), "空结果改变了基准");
            // 旧运行不能覆盖人工重新创建的基准。
            var stale = (NodeParamPositionCorrection)form.Params;
            Baseline(form, Pose("X", 700, 700));
            object replacement = form.Params;
            bool rejected = false;
            try { RunWith(form, stale, With(Pose("C", 200, 200), oldA)); }
            catch (InvalidOperationException) { rejected = true; }
            Check(rejected && ReferenceEquals(replacement, form.Params), "后台标定覆盖了用户新基准");
        }
    }

    /// <summary>不同工件可以提供一致标定，但共享同一观测和相互矛盾的几何关系不得永久学习。</summary>
    private static void MultipleTargets()
    {
        using (var form = new NodeParamFormPositionCorrection())
        {
            Baseline(form, Pose("A", 100, 100));
            TemplateMatchPose first = With(Pose("A", 150, 100), Pose("B", 180, 120));
            TemplateMatchPose second = With(Pose("A", 350, 100), Pose("B", 380, 120));
            second.TargetIndex = 2; second.ReferencePoses[0].TargetIndex = 2;
            List<PositionCorrectionInfo> items = Run(form, first, second);
            Check(items.Count == 2 && items[1].TargetIndex == 2, "多目标序号或数量改变");
            Check(Saved(form).ReferencePoses.Count == 1, "同一新模板被重复保存");
            first = Pose("B", 180, 120);
            second = Pose("B", 380, 120); second.TargetIndex = 2;
            items = Run(form, first, second);
            Point(items[0], 110, 120, 160, 120);
            Point(items[1], 110, 120, 360, 120);

            Baseline(form, Pose("A", 100, 100));
            object original = form.Params;
            first = With(Pose("A", 150, 100), Pose("B", 180, 120));
            second = With(Pose("A", 350, 100), Pose("B", 430, 120));
            Run(form, first, second);
            Check(ReferenceEquals(original, form.Params), "多工件相互矛盾的标定被保存");
            second.ReferencePoses[0] = first.ReferencePoses[0].Clone();
            Run(form, first, second);
            Check(ReferenceEquals(original, form.Params), "同一个候选被关联到两个工件仍被学习");
        }
    }

    /// <summary>用两个真实原生轮廓模板验证生产搜索、候选保留、订阅、补算及停用旧模板后的运行。</summary>
    private static void NativePipeline()
    {
        var process = new TDJS_Vision.Process("自动基准离线验证");
        using (var source = new NodeBase(8101, "测试图像", process, NodeType.ImageSource))
        using (var match = new NodeNewContourMatch(8102, "形状轮廓模板匹配", process, NodeType.NewContourMatch))
        using (var correction = new NodePositionCorrection(8103, "位置修正", process, NodeType.PositionCorrection))
        using (var template = new Mat(88, 96, MatType.CV_8UC3, Scalar.All(20)))
        using (var image = new Mat(220, 280, MatType.CV_8UC3, Scalar.All(20)))
        using (var owner = new OutputImage { SrcImg = image })
        {
            int[,] boxes = { {14,14,62,5}, {14,14,5,58}, {14,67,45,5}, {54,41,5,31}, {54,37,25,5}, {74,37,5,18}, {30,30,16,12} };
            for (int index = 0; index < boxes.GetLength(0); index++)
                Cv2.Rectangle(template, new Rect(boxes[index,0], boxes[index,1], boxes[index,2], boxes[index,3]), Scalar.All(230), -1);
            using (var roi = new Mat(image, new Rect(104, 58, 96, 88))) template.CopyTo(roi);
            byte[] bytes; Cv2.ImEncode(".png", template, out bytes);
            var model = new NodeParamNewContourMatch { ModelImageBytes = bytes, ModelRoi = new Rectangle(0,0,96,88),
                ModelOptions = new CreateModelOptions { AlgorithmVersion = 2, PyramidLevels = 2,
                    ScaleToleranceX = 0, ScaleToleranceY = 0 } };
            var a = new ContourTemplateDefinition { Name = "已有模板A", Model = model };
            var b = new ContourTemplateDefinition { Name = "新增模板B", Model = model.Copy() };
            b.Model.ModelRoi = new Rectangle(0,0,88,88);
            var parameters = new NodeParamNewContourMatch { Text1 = "8101.测试图像", Text2 = "输出图像", SourceNodeId = 8101,
                Templates = new List<ContourTemplateDefinition> { a },
                FindOptions = new FindOptions { MinimumScore = 0.55, MaximumMatches = 1 } };
            typeof(NodeBase).GetProperty("Result").SetValue(source, new NodeResultImageSource { OutputImage = owner });
            process.Nodes.Add(source); process.Nodes.Add(match); process.Nodes.Add(correction);
            process.Connections.Add(new ProcessConnection { FromNodeId = 8101, ToNodeId = 8102 });
            process.Connections.Add(new ProcessConnection { FromNodeId = 8102, ToNodeId = 8103 });
            var matchForm = (NodeParamFormNewContourMatch)match.ParamForm;
            var positionForm = (NodeParamFormPositionCorrection)correction.ParamForm;
            positionForm.SetNodeBelong(correction);
            try
            {
                matchForm.Params = parameters; matchForm.SetParam2Form();
                match.Run(CancellationToken.None, false).GetAwaiter().GetResult();
                var poses = ((NodeResultNewContourMatch)match.Result).Poses;
                Check(poses.Count == 1, "原生A未匹配");
                positionForm.Params = new NodeParamPositionCorrection { PoseText1 = "8102.形状轮廓模板匹配",
                    PoseText2 = "匹配位姿列表", HasBaseline = true, BasePose = poses[0].Clone() };
                positionForm.SetParam2Form();
                parameters.Templates.Add(b);
                matchForm.Params = parameters; matchForm.SetParam2Form();
                match.Run(CancellationToken.None, false).GetAwaiter().GetResult();
                poses = ((NodeResultNewContourMatch)match.Result).Poses;
                Check(poses.Count == 1 && poses[0].ReferencePoses.Count == 1, "最大匹配数1时丢失同工件备用模板");
                correction.Run(CancellationToken.None, false).GetAwaiter().GetResult();
                Check(Saved(positionForm).ReferencePoses.Any(pose => pose.TemplateId == b.Id), "生产订阅入口没有保存新增模板基准");
                // 恢复参数并停用A，证明自动基准并非只存在临时测试对象中。
                positionForm.Params = JsonConvert.DeserializeObject<NodeParamPositionCorrection>(JsonConvert.SerializeObject(positionForm.Params));
                positionForm.SetParam2Form();
                a.Enabled = false;
                matchForm.Params = parameters; matchForm.SetParam2Form();
                match.Run(CancellationToken.None, false).GetAwaiter().GetResult();
                correction.Run(CancellationToken.None, false).GetAwaiter().GetResult();
                var result = (NodeResultPositionCorrection)correction.Result;
                Check(result.IsOk && result.TargetCount == 1, "仅新模板定位时生产节点失败");
                Point(result.Items[0], 120, 80, 120, 80);
                var updated = (NodeParamPositionCorrection)typeof(NodeParamFormPositionCorrection)
                    .GetMethod("BuildParamFromForm", Internal).Invoke(positionForm, new object[] { positionForm.Params });
                Check(updated.BasePose.ReferencePoses.Count == 1, "打开参数再保存丢失自动基准");
                positionForm.Show(); Application.DoEvents();
                var status = (Label)typeof(NodeParamFormPositionCorrection).GetField("labelBaselineStatus", Internal).GetValue(positionForm);
                Check(status.Text.Contains("2套"), "重新打开窗体未显示自动补算后的基准数量");
                positionForm.Hide();
            }
            finally
            {
                matchForm.Dispose(); positionForm.Dispose();
                ((NodeResultNewContourMatch)match.Result).OutputImage.Dispose();
            }
        }
    }

    /// <summary>离线验证入口，不读写用户方案、不连接相机或PLC。</summary>
    [STAThread]
    private static int Main()
    {
        try
        {
            GeometryAndPersistence(); FailureAndIdentity(); MultipleTargets(); NativePipeline();
            Console.WriteLine("多模板自动基准回归通过，断言数：" + checks);
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
