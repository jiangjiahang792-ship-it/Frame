using TDJS_Vision.Node._6_LogicTool.MultiCondition;
using TDJS_Vision.Node._6_LogicTool.ArithmeticOperation;
using TDJS_Vision.Node._6_LogicTool.CompositeModule;
using Logger;
using OpenCvSharp;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using TDJS_Vision.Diagnostics;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._4_Measurement.Common;
using TDJS_Vision.Node._7_ResultProcessing.ResultOverlayDraw2;

namespace TDJS_Vision.Node._7_ResultProcessing.ResultOverlayDraw
{
    /// <summary>
    /// 结果叠加绘制节点，负责把订阅到的测量/检测结果转换为统一的显示结果。
    /// </summary>
    [NodeExecutionWarmup(typeof(ResultOverlayDrawBuilder))]
    public class NodeResultOverlayDraw : NodeBase, INodeSubscriptionDependencyProvider
    {
        public NodeResultOverlayDraw(int nodeId, string nodeName, Process process, NodeType nodeType)
            : base(nodeId, nodeName, process, nodeType)
        {
            ParamForm = new NodeParamFormResultOverlayDraw();
            ParamForm.SetNodeBelong(this);
            Result = new NodeResultResultOverlayDraw();
        }

        /// <summary>
        /// 获取绘制参数中订阅的源节点 ID，供图运行器等待这些隐藏输入先完成。
        /// </summary>
        public IEnumerable<int> GetSubscriptionDependencyNodeIds()
        {
            HashSet<int> nodeIds = new HashSet<int>();
            NodeParamResultOverlayDraw param = ParamForm == null ? null : ParamForm.Params as NodeParamResultOverlayDraw;
            if (param == null)
                return nodeIds;

            AddNodeId(nodeIds, param.ImageText1);
            if (param.Items == null)
                return nodeIds;

            foreach (ResultOverlayDrawItem item in param.Items)
            {
                if (item == null || !item.Enabled)
                    continue;

                if (item.ItemType == ResultOverlayDrawItemType.CombinedBooleanText)
                {
                    foreach (OverlayBooleanSource source in item.BooleanSources ?? new List<OverlayBooleanSource>())
                        AddNodeId(nodeIds, source?.SourceText1);
                    continue;
                }

                bool needSource = item.ItemType != ResultOverlayDrawItemType.Text || !item.UseManualText;
                if (needSource)
                    AddNodeId(nodeIds, item.SourceText1);
            }

            nodeIds.Remove(ID);
            return nodeIds;
        }

        /// <summary>
        /// 从订阅控件保存的“ID.节点名”文本中提取节点 ID。
        /// </summary>
        private static void AddNodeId(HashSet<int> nodeIds, string nodeText)
        {
            if (nodeIds == null || string.IsNullOrWhiteSpace(nodeText))
                return;

            int separatorIndex = nodeText.IndexOf('.');
            string idText = separatorIndex > 0 ? nodeText.Substring(0, separatorIndex) : nodeText;
            int nodeId;
            if (int.TryParse(idText, out nodeId) && nodeId > 0)
                nodeIds.Add(nodeId);
        }

        public override Task<NodeReturn> Run(CancellationToken token, bool showLog)
        {
            DateTime startTime = DateTime.Now;
            OutputImage pendingOutputImage = null;

            if (!Active)
            {
                SetRunResult(startTime, NodeStatus.Unexecuted);
                return Task.FromResult(new NodeReturn(NodeRunFlag.StopRun));
            }

            if (ParamForm.Params == null)
            {
                LogHelper.AddLog(MsgLevel.Fatal, $"节点({NodeName})运行参数未设置或保存！", true);
                SetRunResult(startTime, NodeStatus.Failed);
                throw new Exception($"节点({NodeName})运行参数未设置或保存！");
            }

            try
            {
                SetStatus(NodeStatus.Unexecuted, "*");
                CheckTokenCancel(token);

                var param = (NodeParamResultOverlayDraw)ParamForm.Params;
                AlgorithmResult displayResult;
                ResultOverlayDrawPerformanceDiagnostics performanceDiagnostics;
                ResultOverlayDrawBuilder.Build(this, param, out pendingOutputImage, out displayResult, out performanceDiagnostics);

                var nodeResult = new NodeResultResultOverlayDraw
                {
                    OutputImage = pendingOutputImage,
                    Result = displayResult
                };

                int time = SetRunResult(startTime, NodeStatus.Successful);
                nodeResult.RunTime = time;
                Result = nodeResult;
                pendingOutputImage = null;
                if (performanceDiagnostics != null)
                {
                    PerformanceSpikeDiagnostics.LogIfEnabled(
                        MsgLevel.Debug,
                        () => $"【性能诊断-ROI结果绘制】流程={Process?.ProcessName}；TraceId={Process?.CurrentPerformanceTraceId}；RunId={Process?.CurrentRunId}；节点={ID}.{NodeName}；{performanceDiagnostics.ToLogText()}；状态耗时={time}ms",
                        true);
                    if (performanceDiagnostics.ShouldLogSlow())
                    {
                        PerformanceSpikeDiagnostics.LogIfEnabled(
                            MsgLevel.Debug,
                            () => $"【慢诊断-ROI结果绘制】流程={Process?.ProcessName}；TraceId={Process?.CurrentPerformanceTraceId}；RunId={Process?.CurrentRunId}；节点={ID}.{NodeName}；{performanceDiagnostics.ToLogText()}；图像源={performanceDiagnostics.ImageSourceNodeText}；输入图像={performanceDiagnostics.InputImageText}；输出图像={performanceDiagnostics.OutputImageText}；显示结果={PerformanceSpikeDiagnostics.GetAlgorithmResultText(displayResult)}；状态耗时={time}ms；{PerformanceSpikeDiagnostics.GetRuntimeText()}",
                            true);
                    }
                }
                if (showLog)
                    LogHelper.AddLog(MsgLevel.Info, $"节点({ID}.{NodeName})运行成功！({time} ms)", true);

                return Task.FromResult(new NodeReturn(NodeRunFlag.ContinueRun));
            }
            catch (OperationCanceledException)
            {
                LogHelper.AddLog(MsgLevel.Warn, $"节点({ID}.{NodeName})运行取消！", true);
                SetRunResult(startTime, NodeStatus.Unexecuted);
                throw;
            }
            catch (Exception ex)
            {
                LogHelper.AddLog(MsgLevel.Fatal, $"节点({ID}.{NodeName})运行失败！原因:{ex.Message}", true);
                SetRunResult(startTime, NodeStatus.Failed);
                throw new Exception($"节点({ID}.{NodeName})运行失败！原因:{ex.Message}");
            }
            finally
            {
                pendingOutputImage?.Dispose();
            }
        }
    }

    internal static partial class ResultOverlayDrawBuilder
    {
        /// <summary>
        /// 按来源结果类型缓存自动判定读取器，避免连续运行时每个绘制项重复反射。
        /// </summary>
        private static readonly ConcurrentDictionary<Type, Func<object, bool?>> AutomaticJudgeReaderCache =
            new ConcurrentDictionary<Type, Func<object, bool?>>();

        /// <summary>
        /// 按来源结果类型和订阅结果名称缓存多目标文本访问器，避免连续运行时重复扫描属性。
        /// </summary>
        private static readonly ConcurrentDictionary<Tuple<Type, string>, MultiTargetTextAccessor> MultiTargetTextAccessorCache =
            new ConcurrentDictionary<Tuple<Type, string>, MultiTargetTextAccessor>();

        public static void Build(
            NodeBase owner,
            NodeParamResultOverlayDraw param,
            out OutputImage outputImage,
            out AlgorithmResult displayResult)
        {
            ResultOverlayDrawPerformanceDiagnostics performanceDiagnostics;
            Build(owner, param, out outputImage, out displayResult, out performanceDiagnostics);
        }

        /// <summary>
        /// 根据参数构建输出图像和显示结果，并返回分阶段性能诊断。
        /// </summary>
        /// <param name="owner">当前节点。</param>
        /// <param name="param">节点参数。</param>
        /// <param name="outputImage">输出图像。</param>
        /// <param name="displayResult">显示结果。</param>
        /// <param name="performanceDiagnostics">构建过程性能诊断。</param>
        public static void Build(
            NodeBase owner,
            NodeParamResultOverlayDraw param,
            out OutputImage outputImage,
            out AlgorithmResult displayResult,
            out ResultOverlayDrawPerformanceDiagnostics performanceDiagnostics)
        {
            if (owner == null)
                throw new ArgumentNullException(nameof(owner));
            if (param == null)
                throw new Exception("结果绘制参数为空！");

            Stopwatch stopwatch = PerformanceSpikeDiagnostics.StartStopwatchIfEnabled(MsgLevel.Debug);
            performanceDiagnostics = stopwatch == null ? null : new ResultOverlayDrawPerformanceDiagnostics();

            object imageValue = ReadSubscribedValue(owner, param.ImageText1, param.ImageText2, out NodeBase imageSourceNode);
            long imageSubscriptionMs = PerformanceSpikeDiagnostics.GetElapsedMilliseconds(stopwatch);
            if (performanceDiagnostics != null)
            {
                performanceDiagnostics.ImageSubscriptionMs = imageSubscriptionMs;
                performanceDiagnostics.ImageSourceNodeText = imageSourceNode == null ? "空" : GetNodeText(imageSourceNode);
            }
            OutputImage inputImage = imageValue as OutputImage;
            if (inputImage == null)
                throw new Exception("订阅的图像类型不是 OutputImage！");
            if (performanceDiagnostics != null)
                performanceDiagnostics.InputImageText = PerformanceSpikeDiagnostics.GetOutputImageText(inputImage);

            // 截取为独立可选路径；关闭时沿用原有图像与文字处理。
            if (param.EnableDisplayCrop)
            {
                using (var lease = inputImage.AcquireLease())
                {
                    var source = MeasurementNodeHelper.GetReadOnlyPreviewMat(inputImage);
                    var originalDisplay = BuildDisplayResult(
                        owner,
                        param,
                        performanceDiagnostics,
                        inputImage,
                        imageSourceNode);
                    outputImage = BuildCroppedOutput(source, originalDisplay, inputImage.Rectangles, param);
                    displayResult = outputImage.DisplayResult;
                    if (performanceDiagnostics != null)
                    {
                        performanceDiagnostics.TotalMs = PerformanceSpikeDiagnostics.GetElapsedMilliseconds(stopwatch);
                        performanceDiagnostics.CaptureDisplayResultCounts(displayResult);
                        performanceDiagnostics.OutputImageText = PerformanceSpikeDiagnostics.GetOutputImageText(outputImage);
                    }
                    return;
                }
            }

            Mat cleanImage = MeasurementNodeHelper.GetFirstMat(inputImage);
            long afterGetCleanImage = PerformanceSpikeDiagnostics.GetElapsedMilliseconds(stopwatch);
            if (performanceDiagnostics != null)
                performanceDiagnostics.GetCleanImageMs = afterGetCleanImage - imageSubscriptionMs;

            displayResult = BuildDisplayResult(
                owner,
                param,
                performanceDiagnostics,
                inputImage,
                imageSourceNode);
            long afterBuildDisplay = PerformanceSpikeDiagnostics.GetElapsedMilliseconds(stopwatch);
            if (performanceDiagnostics != null)
                performanceDiagnostics.BuildDisplayResultMs = afterBuildDisplay - afterGetCleanImage;

            int rotationAngle = NormalizeRotationAngle(param.RotationAngle);
            if (rotationAngle != 0)
            {
                OutputImage rotatedOutput = null;
                Mat rotatedImage = null;
                try
                {
                    rotatedImage = RotateImageByQuadrant(cleanImage, rotationAngle);
                    AlgorithmResult rotatedDisplayResult = RotateDisplayResult(
                        displayResult,
                        cleanImage.Width,
                        cleanImage.Height,
                        rotationAngle);
                    rotatedOutput = OutputImage.FromOwnedSingleImage(rotatedImage);
                    rotatedImage = null;
                    rotatedOutput.Rectangles = RotateRectangles(
                        inputImage.Rectangles,
                        cleanImage.Width,
                        cleanImage.Height,
                        rotationAngle);
                    rotatedOutput.DisplayResult = rotatedDisplayResult;
                    displayResult = rotatedDisplayResult;
                    long afterRotatedOutput = PerformanceSpikeDiagnostics.GetElapsedMilliseconds(stopwatch);
                    if (performanceDiagnostics != null)
                    {
                        performanceDiagnostics.RotationAngle = rotationAngle;
                        performanceDiagnostics.RotationMs = afterRotatedOutput - afterBuildDisplay;
                        performanceDiagnostics.BuildOutputImageMs = afterRotatedOutput - afterBuildDisplay;
                        performanceDiagnostics.TotalMs = afterRotatedOutput;
                        performanceDiagnostics.CaptureDisplayResultCounts(displayResult);
                        performanceDiagnostics.OutputImageText = PerformanceSpikeDiagnostics.GetOutputImageText(rotatedOutput);
                    }
                    outputImage = rotatedOutput;
                    rotatedOutput = null;
                    return;
                }
                catch
                {
                    rotatedImage?.Dispose();
                    rotatedOutput?.Dispose();
                    throw;
                }
            }

            OutputImage borrowedOutput = new OutputImage
            {
                Bitmaps = new List<Mat> { cleanImage },
                Rectangles = inputImage.Rectangles == null ? new List<Rect>() : inputImage.Rectangles.ToList(),
                DisplayResult = displayResult
            };
            try
            {
                borrowedOutput.TakeDependency(inputImage);
                long afterBuildOutput = PerformanceSpikeDiagnostics.GetElapsedMilliseconds(stopwatch);
                if (performanceDiagnostics != null)
                {
                    performanceDiagnostics.BuildOutputImageMs = afterBuildOutput - afterBuildDisplay;
                    performanceDiagnostics.TotalMs = afterBuildOutput;
                    performanceDiagnostics.CaptureDisplayResultCounts(displayResult);
                    performanceDiagnostics.OutputImageText = PerformanceSpikeDiagnostics.GetOutputImageText(borrowedOutput);
                }
                outputImage = borrowedOutput;
            }
            catch
            {
                borrowedOutput.Dispose();
                throw;
            }
        }

        /// <summary>
        /// 把保存的旋转角度归一为当前节点支持的直角顺时针角度。
        /// </summary>
        /// <param name="rotationAngle">保存的旋转角度。</param>
        /// <returns>0、90、180或270。</returns>
        private static int NormalizeRotationAngle(int rotationAngle)
        {
            int normalizedAngle = rotationAngle % 360;
            if (normalizedAngle < 0)
                normalizedAngle += 360;
            if (normalizedAngle == 0 ||
                normalizedAngle == 90 ||
                normalizedAngle == 180 ||
                normalizedAngle == 270)
            {
                return normalizedAngle;
            }

            throw new ArgumentOutOfRangeException(nameof(rotationAngle), "ROI结果绘制旋转角度必须为0、90、180或270。");
        }

        /// <summary>
        /// 使用OpenCV直角快路径旋转输出图像。
        /// </summary>
        /// <param name="source">输入图像。</param>
        /// <param name="rotationAngle">顺时针旋转角度。</param>
        /// <returns>旋转后的新图像。</returns>
        private static Mat RotateImageByQuadrant(Mat source, int rotationAngle)
        {
            if (source == null || source.Empty())
                throw new Exception("ROI结果绘制旋转图像为空！");

            Mat rotated = new Mat();
            switch (rotationAngle)
            {
                case 90:
                    Cv2.Rotate(source, rotated, RotateFlags.Rotate90Clockwise);
                    break;
                case 180:
                    Cv2.Rotate(source, rotated, RotateFlags.Rotate180);
                    break;
                case 270:
                    Cv2.Rotate(source, rotated, RotateFlags.Rotate90Counterclockwise);
                    break;
                default:
                    rotated.Dispose();
                    throw new ArgumentOutOfRangeException(nameof(rotationAngle), "ROI结果绘制旋转角度必须为90、180或270。");
            }

            return rotated;
        }

        /// <summary>
        /// 旋转显示结果中的图像坐标几何，文本保持原显示位置与方向。
        /// </summary>
        /// <param name="source">原始显示结果。</param>
        /// <param name="imageWidth">原图宽度。</param>
        /// <param name="imageHeight">原图高度。</param>
        /// <param name="rotationAngle">顺时针旋转角度。</param>
        /// <returns>旋转后的显示结果。</returns>
        private static AlgorithmResult RotateDisplayResult(
            AlgorithmResult source,
            int imageWidth,
            int imageHeight,
            int rotationAngle)
        {
            if (source == null)
                return new AlgorithmResult();

            AlgorithmResult rotated = new AlgorithmResult
            {
                DetectResults = CloneDetectResults(source.DetectResults)
            };
            rotated.IsAllOk = source.IsAllOk;

            if (source.Rects != null)
            {
                foreach (ColorRotatedRect rect in source.Rects.Where(item => item != null))
                    rotated.Rects.Add(RotateColorRotatedRect(rect, imageWidth, imageHeight, rotationAngle));
            }

            if (source.RectsNgMap != null)
            {
                foreach (KeyValuePair<string, List<ColorRotatedRect>> pair in source.RectsNgMap)
                {
                    List<ColorRotatedRect> rects = new List<ColorRotatedRect>();
                    if (pair.Value != null)
                    {
                        foreach (ColorRotatedRect rect in pair.Value.Where(item => item != null))
                            rects.Add(RotateColorRotatedRect(rect, imageWidth, imageHeight, rotationAngle));
                    }
                    rotated.RectsNgMap[pair.Key] = rects;
                }
            }

            if (source.Texts != null)
            {
                foreach (ColorText text in source.Texts.Where(item => item != null))
                    rotated.Texts.Add(CloneColorText(text));
            }

            if (source.Lines != null)
            {
                foreach (ColorLine line in source.Lines.Where(item => item != null))
                {
                    rotated.Lines.Add(new ColorLine(
                        RotatePoint(line.P1, imageWidth, imageHeight, rotationAngle),
                        RotatePoint(line.P2, imageWidth, imageHeight, rotationAngle),
                        line.Color)
                    {
                        LineWidth = line.LineWidth,
                        ShowCenterCross = line.ShowCenterCross
                    });
                }
            }

            if (source.Circles != null)
            {
                foreach (ColorCircle circle in source.Circles.Where(item => item != null))
                {
                    rotated.Circles.Add(new ColorCircle(
                        RotatePoint(circle.Center, imageWidth, imageHeight, rotationAngle),
                        (int)Math.Round(circle.Radius),
                        circle.Color)
                    {
                        Radius = circle.Radius,
                        LineWidth = circle.LineWidth
                    });
                }
            }

            if (source.Arcs != null)
            {
                foreach (ColorArc arc in source.Arcs.Where(item => item != null))
                {
                    rotated.Arcs.Add(new ColorArc(
                        RotatePoint(arc.Center, imageWidth, imageHeight, rotationAngle),
                        arc.Radius,
                        NormalizeAngle(arc.StartAngle + rotationAngle),
                        arc.SweepAngle,
                        arc.Color)
                    {
                        LineWidth = arc.LineWidth
                    });
                }
            }

            if (source.Ellipses != null)
            {
                foreach (ColorEllipse ellipse in source.Ellipses.Where(item => item != null))
                {
                    rotated.Ellipses.Add(new ColorEllipse(
                        RotatePoint(ellipse.Center, imageWidth, imageHeight, rotationAngle),
                        ellipse.Width,
                        ellipse.Height,
                        NormalizeAngle(ellipse.Angle + rotationAngle),
                        ellipse.Color)
                    {
                        LineWidth = ellipse.LineWidth
                    });
                }
            }

            if (source.Contours != null)
            {
                foreach (ColorContour contour in source.Contours.Where(item => item != null))
                {
                    List<PointF> points = contour.Points == null
                        ? new List<PointF>()
                        : contour.Points
                            .Select(point => RotatePoint(point, imageWidth, imageHeight, rotationAngle))
                            .ToList();
                    rotated.Contours.Add(new ColorContour(points, contour.Color)
                    {
                        IsClosed = contour.IsClosed,
                        LineWidth = contour.LineWidth
                    });
                }
            }

            return rotated;
        }

        /// <summary>
        /// 复制检测结果字典，避免旋转显示层修改上游结果容器。
        /// </summary>
        /// <param name="source">原检测结果字典。</param>
        /// <returns>浅复制后的检测结果字典。</returns>
        private static Dictionary<string, List<SingleDetectResult>> CloneDetectResults(
            Dictionary<string, List<SingleDetectResult>> source)
        {
            Dictionary<string, List<SingleDetectResult>> clone =
                new Dictionary<string, List<SingleDetectResult>>();
            if (source == null)
                return clone;

            foreach (KeyValuePair<string, List<SingleDetectResult>> pair in source)
                clone[pair.Key] = pair.Value == null ? new List<SingleDetectResult>() : pair.Value.ToList();
            return clone;
        }

        /// <summary>
        /// 旋转单个带颜色的旋转矩形。
        /// </summary>
        private static ColorRotatedRect RotateColorRotatedRect(
            ColorRotatedRect source,
            int imageWidth,
            int imageHeight,
            int rotationAngle)
        {
            var sourceRect = source.RotatedRect;
            PointF center = RotatePoint(
                new PointF(sourceRect.center.x, sourceRect.center.y),
                imageWidth,
                imageHeight,
                rotationAngle);
            return new ColorRotatedRect(
                center.X,
                center.Y,
                sourceRect.size.width,
                sourceRect.size.height,
                NormalizeAngle(sourceRect.angle + rotationAngle),
                source.Color)
            {
                LineWidth = source.LineWidth
            };
        }

        /// <summary>
        /// 复制单个文本显示项；ROI结果旋转时文字不参与几何旋转，保持现场读数方向稳定。
        /// </summary>
        private static ColorText CloneColorText(ColorText source)
        {
            return new ColorText(source.Text, source.Color)
            {
                FontSize = source.FontSize,
                BackgroundColor = source.BackgroundColor,
                Margin = source.Margin,
                Title = source.Title,
                CoordinateMode = source.CoordinateMode,
                UseImagePosition = source.UseImagePosition,
                ImagePosition = source.ImagePosition,
                Position = source.Position
            };
        }

        /// <summary>
        /// 旋转裁剪偏移矩形列表。
        /// </summary>
        private static List<Rect> RotateRectangles(List<Rect> rectangles, int imageWidth, int imageHeight, int rotationAngle)
        {
            List<Rect> result = new List<Rect>();
            if (rectangles == null)
                return result;

            foreach (Rect rect in rectangles)
                result.Add(RotateRectangle(rect, imageWidth, imageHeight, rotationAngle));
            return result;
        }

        /// <summary>
        /// 旋转轴对齐矩形并返回旋转后的外接轴对齐矩形。
        /// </summary>
        private static Rect RotateRectangle(Rect rect, int imageWidth, int imageHeight, int rotationAngle)
        {
            PointF[] points =
            {
                new PointF(rect.Left, rect.Top),
                new PointF(rect.Right, rect.Top),
                new PointF(rect.Right, rect.Bottom),
                new PointF(rect.Left, rect.Bottom)
            };
            PointF[] rotatedPoints = points
                .Select(point => RotatePoint(point, imageWidth, imageHeight, rotationAngle))
                .ToArray();
            float minX = rotatedPoints.Min(point => point.X);
            float minY = rotatedPoints.Min(point => point.Y);
            float maxX = rotatedPoints.Max(point => point.X);
            float maxY = rotatedPoints.Max(point => point.Y);
            int x = (int)Math.Floor(minX);
            int y = (int)Math.Floor(minY);
            int width = Math.Max(0, (int)Math.Ceiling(maxX) - x);
            int height = Math.Max(0, (int)Math.Ceiling(maxY) - y);
            return new Rect(x, y, width, height);
        }

        /// <summary>
        /// 按顺时针直角旋转变换图像坐标点。
        /// </summary>
        private static PointF RotatePoint(PointF point, int imageWidth, int imageHeight, int rotationAngle)
        {
            switch (rotationAngle)
            {
                case 90:
                    return new PointF(imageHeight - point.Y, point.X);
                case 180:
                    return new PointF(imageWidth - point.X, imageHeight - point.Y);
                case 270:
                    return new PointF(point.Y, imageWidth - point.X);
                default:
                    return point;
            }
        }

        /// <summary>
        /// 角度归一到0到360区间。
        /// </summary>
        private static float NormalizeAngle(float angle)
        {
            float normalized = angle % 360F;
            return normalized < 0F ? normalized + 360F : normalized;
        }

        public static object ReadSubscribedValue(NodeBase owner, string nodeText, string resultText, out NodeBase sourceNode)
        {
            sourceNode = null;
            if (owner == null || owner.Process == null)
                throw new Exception("当前节点没有所属流程，无法读取订阅！");
            if (string.IsNullOrWhiteSpace(nodeText))
                throw new Exception("订阅节点为空！");

            foreach (NodeBase node in owner.Process.GetUpstreamNodes(owner))
            {
                if (GetNodeText(node) != nodeText)
                    continue;

                sourceNode = node;
                if (!CompositeSubscriptionResolver.CanRead(node, resultText, owner.Process.IsRuning))
                    throw new Exception($"节点({node.ID}.{node.NodeName})本次流程未成功运行，不能使用上次运行结果!");

                if (string.IsNullOrWhiteSpace(resultText))
                    return node.Result;

                // 动态输出变量不是真实属性，需要先按变量路径读取。
                object dynamicValue;
                if (DynamicResultVariableResolver.TryGetValue(node.Result, resultText, out dynamicValue))
                {
                    sourceNode = CompositeSubscriptionResolver.Resolve(node, resultText, out _) ?? node;
                    return dynamicValue;
                }

                PropertyInfo property = node.Result.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)
                    .FirstOrDefault(item => GetDisplayName(item) == resultText || item.Name == resultText);
                if (property == null || !property.CanRead)
                    throw new Exception($"节点({node.ID}.{node.NodeName})获取订阅的{resultText}值失败!");

                return property.GetValue(node.Result, null);
            }

            throw new Exception($"找不到订阅节点：{nodeText}");
        }

        private static bool TryReadDrawItemValue(NodeBase owner, ResultOverlayDrawItem item, out object value, out NodeBase sourceNode)
        {
            return TryReadDrawItemValueWithPath(owner, item, out value, out sourceNode, out _);
        }

        /// <summary>读取绘制项及其实际结果路径，模块端口解析为内部变量路径。</summary>
        private static bool TryReadDrawItemValueWithPath(NodeBase owner, ResultOverlayDrawItem item, out object value,
            out NodeBase sourceNode, out string sourcePath)
        {
            value = null;
            sourceNode = null;
            sourcePath = item?.SourceText2;
            if (owner == null || owner.Process == null || item == null || string.IsNullOrWhiteSpace(item.SourceText1))
                return false;

            foreach (NodeBase node in owner.Process.GetUpstreamNodes(owner))
            {
                if (GetNodeText(node) != item.SourceText1)
                    continue;

                sourceNode = node;
                if (!CompositeSubscriptionResolver.CanRead(node, item.SourceText2, owner.Process.IsRuning))
                    return false;

                if (node.Result == null)
                    return false;

                if (string.IsNullOrWhiteSpace(item.SourceText2))
                {
                    value = node.Result;
                    return true;
                }

                // 支持四则运算这类节点发布的命名输出变量，例如“变量.宽度差”。
                object dynamicValue;
                if (DynamicResultVariableResolver.TryGetValue(node.Result, item.SourceText2, out dynamicValue))
                {
                    value = dynamicValue;
                    // 保留内部测量的判定回写和颜色，不能将外层模块当作测量结果。
                    sourceNode = CompositeSubscriptionResolver.Resolve(node, item.SourceText2, out sourcePath) ?? node;
                    return true;
                }

                PropertyInfo property = node.Result.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)
                    .FirstOrDefault(propertyInfo => GetDisplayName(propertyInfo) == item.SourceText2 || propertyInfo.Name == item.SourceText2);
                if (property == null || !property.CanRead)
                    return false;

                try
                {
                    value = property.GetValue(node.Result, null);
                }
                catch
                {
                    return false;
                }

                return true;
            }

            return false;
        }

        /// <summary>
        /// 生成显示结果，并按绘制项类型统计耗时。
        /// </summary>
        /// <param name="owner">当前节点。</param>
        /// <param name="param">节点参数。</param>
        /// <param name="performanceDiagnostics">可选的性能诊断对象。</param>
        /// <returns>显示结果。</returns>
        /// <summary>解析绘制订阅的真实节点和属性，跨组合模块时只沿声明端口追踪，不按名称猜测。</summary>
        private static NodeBase ResolveOverlaySource(Process process, string nodeText, string property, out string leafProperty)
        {
            leafProperty = property;
            var source = CompositeSubscriptionResolver.Find(process, 0, nodeText);
            if (source == null) return null;
            var leaf = CompositeSubscriptionResolver.Resolve(source, property, out leafProperty);
            if (leaf == null) return null;
            // 静态属性的显示名归一为属性名，兼容旧方案保存的中文订阅文本。
            string selectedProperty = leafProperty;
            var member = leaf.Result?.GetType().GetProperties().FirstOrDefault(p => GetDisplayName(p) == selectedProperty);
            if (member != null) leafProperty = member.Name;
            return leaf;
        }

        /// <summary>识别明确的单项条件订阅；只跳过唯一且明确禁用的条件，缺失配置继续走异常提示。</summary>
        private static bool IsDisabledConditionSubscription(NodeBase owner, string nodeText, string property)
        {
            var leaf = ResolveOverlaySource(owner?.Process, nodeText, property, out string path);
            if (!(leaf is NodeMultiCondition) || !(leaf.ParamForm?.Params is NodeParamMultiCondition param)) return false;
            string name = DynamicResultVariableResolver.ExtractVariableName(path);
            if (name == null || !name.StartsWith(NodeResultMultiCondition.ItemResultPrefix, StringComparison.Ordinal)) return false;
            name = name.Substring(NodeResultMultiCondition.ItemResultPrefix.Length);
            var matches = param.Conditions.Where(c => c != null && c.Name == name).Take(2).ToList();
            return matches.Count == 1 && !matches[0].Enabled;
        }

        /// <summary>本次绘制的条件索引；以节点对象区分作用域，嵌套流程编号相同也不会相互串扰。</summary>
        private sealed class ConditionOverlayVisibility
        {
            /// <summary>每个真实来源的属性及启用状态，仅在一次绘制内复用，不缓存调参结果。</summary>
            private readonly Dictionary<NodeBase, List<Tuple<string, bool>>> _conditions = new Dictionary<NodeBase, List<Tuple<string, bool>>>();

            /// <summary>遍历当前作用域和已存在的内部流程，不创建新流程或窗体。</summary>
            public ConditionOverlayVisibility(Process process)
            {
                Collect(process, new HashSet<Process>());
            }

            /// <summary>递归收集条件配置，循环引用或重复流程只处理一次。</summary>
            private void Collect(Process process, HashSet<Process> visited)
            {
                if (process?.Nodes == null || !visited.Add(process)) return;
                // 外层明确配置优先，内部条件只补充外层未关联的来源。
                var inheritedSources = new HashSet<NodeBase>(_conditions.Keys);
                foreach (var node in process.Nodes)
                {
                    if (!node.Active) continue;
                    if (node is NodeMultiCondition && node.ParamForm?.Params is NodeParamMultiCondition param)
                    {
                        foreach (var condition in param.Conditions.Where(c => c != null))
                        {
                            var source = CompositeSubscriptionResolver.Find(process, condition.SourceNodeId, condition.SourceNodeText);
                            if (source == null) continue;
                            var leaf = ResolveOverlaySource(process, GetNodeText(source), condition.PropertyPath, out string path);
                            if (leaf == null || leaf is NodeMultiCondition || inheritedSources.Contains(leaf)) continue;
                            if (!_conditions.TryGetValue(leaf, out var list))
                                _conditions[leaf] = list = new List<Tuple<string, bool>>();
                            list.Add(Tuple.Create(path, condition.Enabled));
                        }
                    }
                }
                foreach (var module in process.Nodes.OfType<NodeCompositeModule>().Where(n => n.Active))
                    Collect(module.ExistingRuntimeProcess, visited);
            }

            /// <summary>单项文字按条件跳过；共享ROI仅在其来源全部关联条件禁用时跳过。</summary>
            public bool ShouldSkip(NodeBase owner, ResultOverlayDrawItem item)
            {
                if (item.ItemType == ResultOverlayDrawItemType.CombinedBooleanText || (item.ItemType == ResultOverlayDrawItemType.Text && item.UseManualText)) return false;
                if (IsDisabledConditionSubscription(owner, item.SourceText1, item.SourceText2)) return true;
                var leaf = ResolveOverlaySource(owner?.Process, item.SourceText1, item.SourceText2, out string property);
                if (leaf == null || !_conditions.TryGetValue(leaf, out var conditions)) return false;
                bool geometry = item.ItemType == ResultOverlayDrawItemType.Roi || item.ItemType == ResultOverlayDrawItemType.Line ||
                    item.ItemType == ResultOverlayDrawItemType.Rectangle || item.ItemType == ResultOverlayDrawItemType.Region ||
                    item.ItemType == ResultOverlayDrawItemType.CustomRoi;
                var related = geometry ? conditions : conditions.Where(c => c.Item1 == property).ToList();
                return related.Count > 0 && related.All(c => !c.Item2);
            }
        }

        private static AlgorithmResult BuildDisplayResult(
            NodeBase owner,
            NodeParamResultOverlayDraw param,
            ResultOverlayDrawPerformanceDiagnostics performanceDiagnostics)
        {
            return BuildDisplayResult(owner, param, performanceDiagnostics, null, null);
        }

        /// <summary>
        /// 生成显示结果，并把与底图相同裁剪输入的AI几何转换到当前裁剪图坐标。
        /// </summary>
        /// <param name="owner">当前结果绘制节点。</param>
        /// <param name="param">结果绘制参数。</param>
        /// <param name="performanceDiagnostics">可选性能诊断。</param>
        /// <param name="inputImage">当前选作底图的图像输出。</param>
        /// <param name="imageSourceNode">当前底图来源节点。</param>
        /// <returns>与当前底图坐标基准一致的显示结果。</returns>
        private static AlgorithmResult BuildDisplayResult(
            NodeBase owner,
            NodeParamResultOverlayDraw param,
            ResultOverlayDrawPerformanceDiagnostics performanceDiagnostics,
            OutputImage inputImage,
            NodeBase imageSourceNode)
        {
            var displayResult = new AlgorithmResult();
            if (param.Items == null)
            {
                AppendCornerText(displayResult, param);
                return displayResult;
            }

            var visibility = new ConditionOverlayVisibility(owner.Process);
            List<ResultOverlayDrawItem> enabledItems = param.Items.Where(i => i != null && i.Enabled && !visibility.ShouldSkip(owner, i)).ToList();
            if (performanceDiagnostics != null)
                performanceDiagnostics.EnabledItemCount = enabledItems.Count;

            foreach (ResultOverlayDrawItem item in enabledItems)
            {
                Stopwatch itemWatch = performanceDiagnostics == null ? null : Stopwatch.StartNew();
                switch (item.ItemType)
                {
                    case ResultOverlayDrawItemType.Text:
                    case ResultOverlayDrawItemType.BooleanText:
                    case ResultOverlayDrawItemType.CombinedBooleanText:
                        AppendText(owner, displayResult, item, param);
                        if (performanceDiagnostics != null)
                        {
                            performanceDiagnostics.TextItemCount++;
                            performanceDiagnostics.TextItemsMs += itemWatch.ElapsedMilliseconds;
                        }
                        break;
                    case ResultOverlayDrawItemType.Line:
                        AppendLines(owner, displayResult, item, param);
                        if (performanceDiagnostics != null)
                        {
                            performanceDiagnostics.LineItemCount++;
                            performanceDiagnostics.LineItemsMs += itemWatch.ElapsedMilliseconds;
                        }
                        break;
                    case ResultOverlayDrawItemType.Rectangle:
                        AppendRectangles(owner, displayResult, item, param);
                        if (performanceDiagnostics != null)
                        {
                            performanceDiagnostics.RectangleItemCount++;
                            performanceDiagnostics.RectangleItemsMs += itemWatch.ElapsedMilliseconds;
                        }
                        break;
                    case ResultOverlayDrawItemType.Region:
                        AppendRegions(owner, displayResult, item, param);
                        if (performanceDiagnostics != null)
                        {
                            performanceDiagnostics.RegionItemCount++;
                            performanceDiagnostics.RegionItemsMs += itemWatch.ElapsedMilliseconds;
                        }
                        break;
                    case ResultOverlayDrawItemType.Roi:
                        AppendAutomaticRoi(owner, displayResult, item, param, inputImage, imageSourceNode);
                        if (performanceDiagnostics != null)
                        {
                            performanceDiagnostics.RoiItemCount++;
                            performanceDiagnostics.RoiItemsMs += itemWatch.ElapsedMilliseconds;
                        }
                        break;
                    case ResultOverlayDrawItemType.CustomRoi:
                        AppendCustomRoi(owner, displayResult, item, param);
                        if (performanceDiagnostics != null)
                        {
                            performanceDiagnostics.RoiItemCount++;
                            performanceDiagnostics.RoiItemsMs += itemWatch.ElapsedMilliseconds;
                        }
                        break;
                }
            }

            // 最后追加，避免订阅文本的重复提示合并逻辑影响独立固定内容。
            AppendCornerText(displayResult, param);
            // 不修改订阅源或保存的绘制项，统一本次生成的全部文本坐标系。
            foreach (ColorText text in displayResult.Texts)
            {
                text.CoordinateMode = param.TextCoordinateMode;
                if (param.TextCoordinateMode == DisplayTextCoordinateMode.Control)
                    text.UseImagePosition = false;
            }
            return displayResult;
        }

        /// <summary>额外添加节点级固定文本，不读取或修改任何订阅文本项。</summary>
        private static void AppendCornerText(AlgorithmResult displayResult, NodeParamResultOverlayDraw param)
        {
            if (!param.UseCornerTextBox || string.IsNullOrWhiteSpace(param.CornerText))
                return;

            displayResult.Texts.Add(new ColorText(param.CornerText, Color.FromArgb(param.CornerForegroundArgb))
            {
                FontSize = Math.Max(1, param.CornerFontSize),
                Position = DisplayTextPosition.BottomRight,
                CoordinateMode = param.TextCoordinateMode,
                BackgroundColor = Color.FromArgb(param.CornerBackgroundArgb),
                Margin = 10,
                Title = string.Empty
            });
        }

        private static void AppendText(
            NodeBase owner,
            AlgorithmResult displayResult,
            ResultOverlayDrawItem item,
            NodeParamResultOverlayDraw param)
        {
            if (item.ItemType == ResultOverlayDrawItemType.CombinedBooleanText)
            {
                AppendCombinedBooleanText(owner, displayResult, item, param);
                return;
            }
            if (item.ItemType == ResultOverlayDrawItemType.BooleanText)
            {
                AppendBooleanText(owner, displayResult, item, param);
                return;
            }
            List<string> texts = new List<string>();
            bool usePrefix = false;
            string sourcePath = null;
            object sourceValue = null;
            NodeBase sourceNode = null;
            if (item.UseManualText || string.IsNullOrWhiteSpace(item.SourceText1))
            {
                AddManualTextLines(texts, item.ManualText);
            }
            else
            {
                if (!TryReadDrawItemValueWithPath(owner, item, out sourceValue, out sourceNode, out sourcePath))
                {
                    AppendMissingResultText(displayResult, item, sourceNode);
                    return;
                }

                AlgorithmResult sourceAlgorithmResult = TryGetAlgorithmResult(sourceValue);
                if (sourceAlgorithmResult != null)
                {
                    displayResult.IsAllOk = displayResult.IsAllOk && sourceAlgorithmResult.IsAllOk;
                    AppendAlgorithmResultTexts(displayResult, sourceAlgorithmResult, item, param.OkColor, param.NgColor);
                    return;
                }

                texts.AddRange(BuildTextValueLines(
                    sourceNode == null ? null : sourceNode.Result,
                    item.SourceText2,
                    sourceValue));
                if (texts.Count == 0 && sourceNode != null)
                    AddTextFromValue(texts, sourceNode.Result);

                if (texts.Count == 0)
                {
                    AppendMissingResultText(displayResult, item, sourceNode);
                    return;
                }

                usePrefix = !string.IsNullOrEmpty(item.TextPrefix);
            }

            // 数值变量优先使用自身判定；算法结果已在上方按检测项独立着色。
            var arithmetic = sourceNode?.Result as NodeResultArithmeticOperation;
            bool isOk = arithmetic?.ReadVariableJudgment(sourcePath)
                ?? ResolveAutomaticJudgeOk(sourceValue, sourceNode?.Result);
            displayResult.IsAllOk = displayResult.IsAllOk && isOk;
            Color drawColor = isOk ? param.OkColor : param.NgColor;
            foreach (string text in texts.Where(t => !string.IsNullOrWhiteSpace(t)))
            {
                string displayText = usePrefix ? LanguageManager.TranslatePrefix(item.TextPrefix) + text : text;
                AddDisplayText(displayResult, new ColorText(displayText, drawColor)
                {
                    FontSize = Math.Max(1, item.FontSize),
                    Position = item.TextPosition,
                    CoordinateMode = item.TextCoordinateMode,
                    Margin = Math.Max(0, item.TextMargin),
                    Title = string.Empty
                }, IsMissingPromptText(displayText));
            }
        }

        /// <summary>读取明确的布尔输出，避免把整个算法结果或数值误解释为判定。</summary>
        private static void AppendBooleanText(NodeBase owner, AlgorithmResult displayResult,
            ResultOverlayDrawItem item, NodeParamResultOverlayDraw param)
        {
            object value;
            NodeBase sourceNode;
            if (!TryReadDrawItemValue(owner, item, out value, out sourceNode))
            {
                AppendMissingResultText(displayResult, item, sourceNode);
                return;
            }
            // 空结果属于未查到，保留异常提示并继续绘制其他项，不能作为类型错误中断整幅图。
            if (value == null)
            {
                AppendMissingResultText(displayResult, item, sourceNode);
                return;
            }
            if (!(value is bool))
                throw new InvalidOperationException("布尔文本项必须订阅布尔类型的结果，请选择判定OK或条件结果。");

            bool isOk = (bool)value;
            displayResult.IsAllOk = displayResult.IsAllOk && isOk;
            // 布尔文本是方案可编辑的显示字段，必须和检测项名称、文本前缀一样经过显示层翻译。
            // 方案仍保存中文原文，中文模式下 TranslateDisplay 会原样返回，避免改变配置和判定逻辑。
            string content = LanguageManager.TranslateDisplay(isOk ? item.BooleanOkText : item.BooleanNgText);
            AddDisplayText(displayResult, new ColorText(content, isOk ? param.OkColor : param.NgColor)
            {
                FontSize = Math.Max(1, item.FontSize),
                Position = item.TextPosition,
                CoordinateMode = item.TextCoordinateMode,
                Margin = Math.Max(0, item.TextMargin),
                Title = string.Empty
            }, false);
        }

        /// <summary>
        /// 读取全部布尔订阅后组合；任一来源缺失、失败或类型错误均显示异常，禁止OR短路掩盖失效输入。
        /// </summary>
        private static void AppendCombinedBooleanText(NodeBase owner, AlgorithmResult displayResult,
            ResultOverlayDrawItem item, NodeParamResultOverlayDraw param)
        {
            bool isOk = item.BooleanMatchMode == OverlayBooleanMatchMode.All;
            int evaluatedCount = 0;
            string error = null;
            if (item.BooleanSources == null || item.BooleanSources.Count == 0)
                error = "未配置订阅";
            else if (!Enum.IsDefined(typeof(OverlayBooleanMatchMode), item.BooleanMatchMode))
                error = "组合方式无效";
            else
            {
                foreach (OverlayBooleanSource source in item.BooleanSources)
                {
                    // 禁用条件不参与组合运算，尤其不能把跳过产生的true当作OR的合格依据。
                    if (source != null && IsDisabledConditionSubscription(owner, source.SourceText1, source.SourceText2)) continue;
                    evaluatedCount++;
                    var subscription = new ResultOverlayDrawItem
                    {
                        SourceText1 = source?.SourceText1,
                        SourceText2 = source?.SourceText2
                    };
                    if (source == null || string.IsNullOrWhiteSpace(source.SourceText2)
                        || !TryReadDrawItemValue(owner, subscription, out object value, out NodeBase sourceNode)
                        || !sourceNode.Active || sourceNode.RuntimeStatus != NodeStatus.Successful)
                    {
                        error = "订阅结果不可用：" + source?.DisplayText;
                        break;
                    }
                    if (!(value is bool result))
                    {
                        error = "订阅结果不是布尔值：" + source.DisplayText;
                        break;
                    }
                    isOk = item.BooleanMatchMode == OverlayBooleanMatchMode.All ? isOk & result : isOk | result;
                }
            }
            isOk = error == null && (evaluatedCount == 0 || isOk);
            displayResult.IsAllOk &= isOk;
            AddDisplayText(displayResult, new ColorText(
                error == null
                    ? LanguageManager.TranslateDisplay(isOk ? item.BooleanOkText : item.BooleanNgText)
                    : LanguageManager.T("组合判定异常：") + LanguageManager.TranslateDisplay(error),
                error != null ? Color.Red : isOk ? param.OkColor : param.NgColor)
            {
                FontSize = Math.Max(1, item.FontSize),
                Position = item.TextPosition,
                CoordinateMode = item.TextCoordinateMode,
                Margin = Math.Max(0, item.TextMargin),
                Title = string.Empty
            }, false);
        }

        /// <summary>
        /// 按订阅值实际类型自动追加全部ROI几何内容。
        /// </summary>
        /// <param name="owner">当前ROI结果绘制节点。</param>
        /// <param name="displayResult">目标显示结果。</param>
        /// <param name="item">自动ROI绘制项。</param>
        /// <param name="param">包含统一OK/NG颜色的节点参数。</param>
        private static void AppendAutomaticRoi(
            NodeBase owner,
            AlgorithmResult displayResult,
            ResultOverlayDrawItem item,
            NodeParamResultOverlayDraw param,
            OutputImage inputImage,
            NodeBase imageSourceNode)
        {
            if (!TryReadDrawItemValue(owner, item, out object value, out NodeBase sourceNode))
            {
                AppendMissingResultText(displayResult, item, sourceNode);
                return;
            }

            SubscriptionDataCategory category = ResolveSubscriptionCategory(
                sourceNode,
                item.SourceText2,
                value);
            bool isOk = ResolveAutomaticJudgeOk(value, sourceNode == null ? null : sourceNode.Result);
            displayResult.IsAllOk = displayResult.IsAllOk && isOk;
            Color displayColor = isOk ? param.OkColor : param.NgColor;
            // 来源元素只提供OK/NG语义，最终颜色必须统一映射到本节点顶部配置的OK/NG颜色。
            // 这样既保留单个检测项的判定差异，也不会继续透传目标检测节点写死的红绿颜色。
            OverlayGeometryRenderContext context = new OverlayGeometryRenderContext
            {
                FallbackColor = displayColor,
                UseJudgePalette = true,
                OkColor = param.OkColor,
                NgColor = param.NgColor,
                LineWidth = Math.Max(1, item.LineWidth)
            };

            int originalRectCount = displayResult.Rects.Count;
            int originalLineCount = displayResult.Lines.Count;
            int originalCircleCount = displayResult.Circles.Count;
            int originalArcCount = displayResult.Arcs.Count;
            int originalEllipseCount = displayResult.Ellipses.Count;
            int originalContourCount = displayResult.Contours.Count;
            bool recognized = OverlayGeometryAdapterRegistry.TryAppend(
                displayResult,
                value,
                sourceNode == null ? null : sourceNode.Result,
                category,
                context,
                out int addedCount);
            if (recognized && addedCount > 0 &&
                TryGetAiCropDisplayOffset(
                    sourceNode,
                    inputImage,
                    imageSourceNode,
                    param.ImageText2,
                    out PointF displayOffset))
            {
                TranslateAppendedGeometry(
                    displayResult,
                    originalRectCount,
                    originalLineCount,
                    originalCircleCount,
                    originalArcCount,
                    originalEllipseCount,
                    originalContourCount,
                    displayOffset);
            }
            if (!recognized || addedCount == 0)
                AppendMissingResultText(displayResult, item, sourceNode);
        }

        /// <summary>
        /// 计算AI原图坐标到当前裁剪底图局部坐标的平移量。
        /// 只有底图与AI输入订阅完全相同时才转换，避免把需要画回原图的检测框错误平移。
        /// </summary>
        /// <param name="sourceNode">自动ROI的订阅来源节点。</param>
        /// <param name="inputImage">当前结果绘制底图。</param>
        /// <param name="imageSourceNode">当前底图来源节点。</param>
        /// <param name="imageOutputName">当前底图订阅的输出属性名称。</param>
        /// <param name="displayOffset">应用到AI几何上的显示平移量。</param>
        /// <returns>需要执行裁剪图坐标转换时返回 true。</returns>
        private static bool TryGetAiCropDisplayOffset(
            NodeBase sourceNode,
            OutputImage inputImage,
            NodeBase imageSourceNode,
            string imageOutputName,
            out PointF displayOffset)
        {
            displayOffset = PointF.Empty;
            NodeTDAI aiNode = sourceNode as NodeTDAI;
            NodeParamTDAI aiParam = aiNode?.ParamForm?.Params as NodeParamTDAI;
            if (aiParam == null || imageSourceNode == null || inputImage == null ||
                !string.Equals(aiParam.Text1, GetNodeText(imageSourceNode), StringComparison.Ordinal) ||
                !string.Equals(aiParam.Text2, imageOutputName, StringComparison.Ordinal) ||
                inputImage.Bitmaps == null || inputImage.Bitmaps.Count == 0 ||
                !OutputImage.HasValidImage(inputImage.Bitmaps[0]) ||
                inputImage.Rectangles == null || inputImage.Rectangles.Count == 0)
            {
                return false;
            }

            Rect imageRect = inputImage.Rectangles[0];
            Mat displayImage = inputImage.Bitmaps[0];
            if (imageRect.Width != displayImage.Width || imageRect.Height != displayImage.Height ||
                (imageRect.X == 0 && imageRect.Y == 0))
            {
                return false;
            }

            displayOffset = new PointF(-imageRect.X, -imageRect.Y);
            return true;
        }

        /// <summary>
        /// 平移本次自动ROI刚追加的全部几何，来源对象和此前绘制项保持不变。
        /// </summary>
        /// <param name="result">目标显示结果。</param>
        /// <param name="rectStart">新增矩形起始索引。</param>
        /// <param name="lineStart">新增线段起始索引。</param>
        /// <param name="circleStart">新增圆起始索引。</param>
        /// <param name="arcStart">新增圆弧起始索引。</param>
        /// <param name="ellipseStart">新增椭圆起始索引。</param>
        /// <param name="contourStart">新增轮廓起始索引。</param>
        /// <param name="offset">坐标平移量。</param>
        private static void TranslateAppendedGeometry(
            AlgorithmResult result,
            int rectStart,
            int lineStart,
            int circleStart,
            int arcStart,
            int ellipseStart,
            int contourStart,
            PointF offset)
        {
            for (int index = rectStart; index < result.Rects.Count; index++)
            {
                var rect = result.Rects[index].RotatedRect;
                rect.center.x += offset.X;
                rect.center.y += offset.Y;
                result.Rects[index].RotatedRect = rect;
            }

            for (int index = lineStart; index < result.Lines.Count; index++)
            {
                ColorLine line = result.Lines[index];
                line.P1 = new PointF(line.P1.X + offset.X, line.P1.Y + offset.Y);
                line.P2 = new PointF(line.P2.X + offset.X, line.P2.Y + offset.Y);
            }

            for (int index = circleStart; index < result.Circles.Count; index++)
            {
                ColorCircle circle = result.Circles[index];
                circle.Center = new PointF(circle.Center.X + offset.X, circle.Center.Y + offset.Y);
            }

            for (int index = arcStart; index < result.Arcs.Count; index++)
            {
                ColorArc arc = result.Arcs[index];
                arc.Center = new PointF(arc.Center.X + offset.X, arc.Center.Y + offset.Y);
            }

            for (int index = ellipseStart; index < result.Ellipses.Count; index++)
            {
                ColorEllipse ellipse = result.Ellipses[index];
                ellipse.Center = new PointF(ellipse.Center.X + offset.X, ellipse.Center.Y + offset.Y);
            }

            for (int index = contourStart; index < result.Contours.Count; index++)
            {
                ColorContour contour = result.Contours[index];
                contour.Points = contour.Points
                    .Select(point => new PointF(point.X + offset.X, point.Y + offset.Y))
                    .ToList();
            }
        }

        /// <summary>
        /// 绘制用户指定的旋转矩形，并严格按布尔订阅选择节点级OK/NG颜色。
        /// </summary>
        /// <param name="owner">当前ROI结果绘制节点。</param>
        /// <param name="displayResult">本次输出的叠加结果。</param>
        /// <param name="item">包含矩形位置、大小及布尔订阅的绘制项。</param>
        /// <param name="param">提供统一OK/NG颜色的节点参数。</param>
        private static void AppendCustomRoi(
            NodeBase owner,
            AlgorithmResult displayResult,
            ResultOverlayDrawItem item,
            NodeParamResultOverlayDraw param)
        {
            if (!TryReadDrawItemValue(owner, item, out object value, out NodeBase sourceNode) ||
                !TryConvertToBoolean(value, out bool isOk))
            {
                AppendMissingResultText(displayResult, item, sourceNode);
                return;
            }

            if (item.CustomRoiLength1 <= 0F || item.CustomRoiLength2 <= 0F)
            {
                AppendMissingResultText(displayResult, item, sourceNode);
                return;
            }

            displayResult.IsAllOk = displayResult.IsAllOk && isOk;
            Color color = isOk ? param.OkColor : param.NgColor;
            float angleDegrees = item.CustomRoiPhi * 180F / (float)Math.PI;
            displayResult.Rects.Add(new ColorRotatedRect(
                item.CustomRoiColumn,
                item.CustomRoiRow,
                item.CustomRoiLength1 * 2F,
                item.CustomRoiLength2 * 2F,
                angleDegrees,
                color)
            {
                LineWidth = Math.Max(1, item.LineWidth)
            });
        }

        /// <summary>
        /// 从统一订阅目录读取输出类别，找不到描述时按实际CLR类型回退。
        /// </summary>
        /// <param name="sourceNode">订阅来源节点。</param>
        /// <param name="resultText">结果显示名或属性路径。</param>
        /// <param name="value">已经读取一次的订阅值。</param>
        /// <returns>统一订阅数据类别。</returns>
        private static SubscriptionDataCategory ResolveSubscriptionCategory(
            NodeBase sourceNode,
            string resultText,
            object value)
        {
            if (sourceNode != null)
            {
                IReadOnlyList<SubscriptionOutputDescriptor> outputs = SubscriptionPortCatalog.GetOutputs(
                    sourceNode,
                    SubscriptionInputContract.AnyVisible(),
                    true,
                    resultText);
                SubscriptionOutputDescriptor descriptor = outputs.FirstOrDefault(output =>
                    string.Equals(output.DisplayName, resultText, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(output.PropertyPath, resultText, StringComparison.OrdinalIgnoreCase));
                if (descriptor != null && !descriptor.IsMissing)
                    return descriptor.Category;
            }

            return value == null
                ? SubscriptionDataCategory.Unknown
                : SubscriptionTypeCompatibility.ResolveCategory(value.GetType());
        }

        private static void AppendLines(NodeBase owner, AlgorithmResult displayResult, ResultOverlayDrawItem item, NodeParamResultOverlayDraw param)
        {
            if (!TryReadDrawItemValue(owner, item, out object value, out NodeBase sourceNode))
            {
                AppendMissingResultText(displayResult, item, sourceNode);
                return;
            }

            Color drawColor = ResolveItemColor(param, value, sourceNode);
            AlgorithmResult algorithmResult = TryGetAlgorithmResult(value) ?? TryGetAlgorithmResult(sourceNode == null ? null : sourceNode.Result);
            if (algorithmResult != null && algorithmResult.Lines.Count > 0)
            {
                foreach (ColorLine line in algorithmResult.Lines)
                {
                    displayResult.Lines.Add(new ColorLine(line.P1, line.P2, drawColor)
                    {
                        LineWidth = Math.Max(1, item.LineWidth),
                        ShowCenterCross = line.ShowCenterCross
                    });
                }
                return;
            }

            INodeResult nodeResult = value as INodeResult;
            if ((nodeResult != null && MeasurementResultReader.TryReadLine(nodeResult, out MeasuredLine measuredLine)) ||
                (sourceNode != null && MeasurementResultReader.TryReadLine(sourceNode.Result, out measuredLine)))
            {
                displayResult.Lines.Add(new ColorLine(measuredLine.Start, measuredLine.End, drawColor)
                {
                    LineWidth = Math.Max(1, item.LineWidth)
                });
                return;
            }

            AppendMissingResultText(displayResult, item, sourceNode);
            return;
        }

        private static void AppendRegions(NodeBase owner, AlgorithmResult displayResult, ResultOverlayDrawItem item, NodeParamResultOverlayDraw param)
        {
            if (!TryReadDrawItemValue(owner, item, out object value, out NodeBase sourceNode))
            {
                AppendMissingResultText(displayResult, item, sourceNode);
                return;
            }

            Color drawColor = ResolveItemColor(param, value, sourceNode);
            AlgorithmResult algorithmResult = TryGetAlgorithmResult(value) ?? TryGetAlgorithmResult(sourceNode == null ? null : sourceNode.Result);
            if (algorithmResult != null && algorithmResult.Contours.Count > 0)
            {
                foreach (ColorContour contour in algorithmResult.Contours)
                {
                    displayResult.Contours.Add(new ColorContour(contour.Points == null ? new List<PointF>() : contour.Points.ToList(), drawColor)
                    {
                        IsClosed = contour.IsClosed,
                        LineWidth = Math.Max(1, item.LineWidth)
                    });
                }
                return;
            }

            if (algorithmResult != null && algorithmResult.Rects.Count > 0)
            {
                foreach (ColorRotatedRect rect in algorithmResult.Rects)
                {
                    displayResult.Rects.Add(new ColorRotatedRect(rect.RotatedRect)
                    {
                        Color = drawColor,
                        LineWidth = Math.Max(1, item.LineWidth)
                    });
                }
                return;
            }

            INodeResult nodeResult = value as INodeResult;
            List<PointF> points;
            if ((nodeResult != null && MeasurementResultReader.TryReadRegion(nodeResult, out points)) ||
                (sourceNode != null && MeasurementResultReader.TryReadRegion(sourceNode.Result, out points)))
            {
                displayResult.Contours.Add(new ColorContour(points, drawColor)
                {
                    LineWidth = Math.Max(1, item.LineWidth)
                });
                return;
            }

            AppendMissingResultText(displayResult, item, sourceNode);
            return;
        }

        private static void AppendRectangles(NodeBase owner, AlgorithmResult displayResult, ResultOverlayDrawItem item, NodeParamResultOverlayDraw param)
        {
            if (!TryReadDrawItemValue(owner, item, out object value, out NodeBase sourceNode))
            {
                AppendMissingResultText(displayResult, item, sourceNode);
                return;
            }

            Color drawColor = ResolveItemColor(param, value, sourceNode);
            AlgorithmResult algorithmResult = TryGetAlgorithmResult(value) ?? TryGetAlgorithmResult(sourceNode == null ? null : sourceNode.Result);
            if (algorithmResult != null)
            {
                bool added = false;
                bool preserveElementColor = ShouldPreserveAlgorithmResultElementColor(item, algorithmResult);
                foreach (ColorRotatedRect rect in algorithmResult.Rects)
                {
                    displayResult.Rects.Add(new ColorRotatedRect(rect.RotatedRect)
                    {
                        Color = preserveElementColor ? rect.Color : drawColor,
                        LineWidth = Math.Max(1, item.LineWidth)
                    });
                    added = true;
                }

                foreach (List<ColorRotatedRect> rects in algorithmResult.RectsNgMap.Values)
                {
                    foreach (ColorRotatedRect rect in rects)
                    {
                        displayResult.Rects.Add(new ColorRotatedRect(rect.RotatedRect)
                        {
                            Color = preserveElementColor ? rect.Color : drawColor,
                            LineWidth = Math.Max(1, item.LineWidth)
                        });
                        added = true;
                    }
                }

                if (added)
                    return;
            }

            AppendMissingResultText(displayResult, item, sourceNode);
            return;
        }

        /// <summary>
        /// 订阅结果不存在或没有可绘制几何时追加红色提示，避免失败项在客户画面上静默消失。
        /// </summary>
        private static void AppendMissingResultText(AlgorithmResult displayResult, ResultOverlayDrawItem item, NodeBase sourceNode)
        {
            if (displayResult == null || item == null)
                return;
            if (ShouldSuppressMissingPromptForSource(sourceNode))
                return;

            string text = BuildMissingResultText(item, sourceNode);
            displayResult.IsAllOk = false;
            AddDisplayText(displayResult, new ColorText(text, Color.Red)
            {
                FontSize = Math.Max(1, item.FontSize),
                Position = item.TextPosition,
                CoordinateMode = item.TextCoordinateMode,
                Margin = Math.Max(0, item.TextMargin),
                Title = string.Empty
            }, true);
        }

        /// <summary>
        /// 生成缺失结果提示文本，文本绘制项优先沿用配置前缀，图形绘制项优先显示订阅源名称。
        /// </summary>
        private static string BuildMissingResultText(ResultOverlayDrawItem item, NodeBase sourceNode)
        {
            if (item.ItemType == ResultOverlayDrawItemType.Text && !string.IsNullOrEmpty(item.TextPrefix))
                return LanguageManager.TranslatePrefix(item.TextPrefix) + LanguageManager.T("未查到");

            string sourceText = sourceNode == null ? item.SourceText1 : GetNodeText(sourceNode);
            if (!string.IsNullOrWhiteSpace(sourceText))
                return sourceText + "：" + LanguageManager.T("未查到");

            if (!string.IsNullOrWhiteSpace(item.Name))
                return item.Name + "：" + LanguageManager.T("未查到");

            return LanguageManager.T("未查到");
        }

        /// <summary>
        /// 判断订阅来源成功运行但没有几何输出时，是否应视为正常空结果。
        /// </summary>
        /// <param name="sourceNode">订阅来源节点。</param>
        /// <returns>需要隐藏缺失提示时返回 true。</returns>
        private static bool ShouldSuppressMissingPromptForSource(NodeBase sourceNode)
        {
            if (sourceNode == null || sourceNode.RuntimeStatus != NodeStatus.Successful)
                return false;

            return IsSuccessfulEmptyGeometrySource(sourceNode);
        }

        /// <summary>
        /// 判断节点类型是否允许“成功运行但没有矩形/轮廓”作为有效输出。
        /// </summary>
        /// <param name="sourceNode">订阅来源节点。</param>
        /// <returns>允许成功空几何输出时返回 true。</returns>
        private static bool IsSuccessfulEmptyGeometrySource(NodeBase sourceNode)
        {
            return sourceNode is NodeTDAI ||
                sourceNode.NodeType == NodeType.UnsupervisedDetection ||
                sourceNode.NodeType == NodeType.LargeModelDetection;
        }

        /// <summary>
        /// 判断算法结果是否应该保留检测项内部颜色，避免AI多检测项被整体IsAllOk颜色覆盖。
        /// </summary>
        /// <param name="item">当前绘制项。</param>
        /// <param name="algorithmResult">源算法结果。</param>
        /// <returns>需要保留源元素颜色返回true。</returns>
        private static bool ShouldPreserveAlgorithmResultElementColor(ResultOverlayDrawItem item, AlgorithmResult algorithmResult)
        {
            return item != null &&
                item.UseJudgeColor &&
                algorithmResult != null &&
                algorithmResult.DetectResults != null &&
                algorithmResult.DetectResults.Count > 0;
        }

        /// <summary>
        /// 按AI检测项自身颜色追加文本结果，避免整节点NG时所有文本都变红。
        /// </summary>
        /// <param name="displayResult">目标显示结果。</param>
        /// <param name="algorithmResult">源算法结果。</param>
        /// <param name="item">当前绘制项。</param>
        private static void AppendAlgorithmResultTexts(AlgorithmResult displayResult, AlgorithmResult algorithmResult, ResultOverlayDrawItem item)
        {
            AppendAlgorithmResultTexts(displayResult, algorithmResult, item, item.OkColor, item.NgColor);
        }

        /// <summary>
        /// 按AI检测项自身的OK/NG语义追加文本，并统一使用结果绘制节点配置的颜色。
        /// </summary>
        /// <param name="displayResult">目标显示结果。</param>
        /// <param name="algorithmResult">源算法结果。</param>
        /// <param name="item">当前绘制项。</param>
        /// <param name="okColor">结果绘制节点配置的OK颜色。</param>
        /// <param name="ngColor">结果绘制节点配置的NG颜色。</param>
        private static void AppendAlgorithmResultTexts(
            AlgorithmResult displayResult,
            AlgorithmResult algorithmResult,
            ResultOverlayDrawItem item,
            Color okColor,
            Color ngColor)
        {
            if (displayResult == null || algorithmResult == null || item == null)
                return;

            bool usePrefix = !string.IsNullOrEmpty(item.TextPrefix);
            int addedCount = 0;
            if (algorithmResult.Texts != null)
            {
                foreach (ColorText textInfo in algorithmResult.Texts)
                {
                    if (textInfo == null || string.IsNullOrWhiteSpace(textInfo.Text))
                        continue;

                    string[] lines = textInfo.Text.Replace("\r\n", "\n").Split('\n');
                    foreach (string line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line))
                            continue;

                        string translatedLine = LanguageManager.TranslateDisplay(line);
                        string displayText = usePrefix ? LanguageManager.TranslatePrefix(item.TextPrefix) + translatedLine : translatedLine;
                        Color mappedColor = IsNgSourceColor(textInfo.Color) ? ngColor : okColor;
                        AddDisplayText(displayResult, new ColorText(displayText, mappedColor)
                        {
                            FontSize = Math.Max(1, item.FontSize),
                            Position = item.TextPosition,
                            CoordinateMode = item.TextCoordinateMode,
                            Margin = Math.Max(0, item.TextMargin),
                            Title = string.Empty,
                            UseImagePosition = textInfo.UseImagePosition,
                            ImagePosition = textInfo.ImagePosition
                        }, IsMissingPromptText(displayText));
                        addedCount++;
                    }
                }
            }

            if (addedCount > 0 || algorithmResult.DetectResults == null)
                return;

            foreach (var pair in algorithmResult.DetectResults)
            {
                if (pair.Value == null)
                    continue;

                foreach (SingleDetectResult result in pair.Value)
                {
                    if (result == null)
                        continue;

                    string text = $"{result.Name}:{result.Value} {(result.IsOk ? "OK" : "NG")}";
                    string displayText = usePrefix ? LanguageManager.TranslatePrefix(item.TextPrefix) + text : text;
                    AddDisplayText(displayResult, new ColorText(displayText, result.IsOk ? okColor : ngColor)
                    {
                        FontSize = Math.Max(1, item.FontSize),
                        Position = item.TextPosition,
                        CoordinateMode = item.TextCoordinateMode,
                        Margin = Math.Max(0, item.TextMargin),
                        Title = string.Empty
                    }, IsMissingPromptText(displayText));
                }
            }
        }

        /// <summary>
        /// 判断来源文本颜色是否表达NG语义；检测节点约定红色系表示NG。
        /// </summary>
        /// <param name="sourceColor">来源文本颜色。</param>
        /// <returns>来源颜色表示NG时返回true。</returns>
        private static bool IsNgSourceColor(Color sourceColor)
        {
            return !sourceColor.IsEmpty &&
                sourceColor.R > sourceColor.G &&
                sourceColor.R > sourceColor.B;
        }

        /// <summary>
        /// 添加显示文本；失败提示相同且来自不同坐标系时只保留一份，优先保留控件坐标系。
        /// </summary>
        private static void AddDisplayText(AlgorithmResult displayResult, ColorText text, bool suppressDuplicate)
        {
            if (displayResult == null || text == null || string.IsNullOrWhiteSpace(text.Text))
                return;

            if (displayResult.Texts == null)
                displayResult.Texts = new List<ColorText>();

            if (suppressDuplicate)
            {
                ColorText existing = displayResult.Texts.FirstOrDefault(item => IsSameDisplayText(item == null ? null : item.Text, text.Text));
                if (existing != null)
                {
                    if (existing.CoordinateMode != DisplayTextCoordinateMode.Control &&
                        text.CoordinateMode == DisplayTextCoordinateMode.Control)
                    {
                        existing.Color = text.Color;
                        existing.FontSize = text.FontSize;
                        existing.Position = text.Position;
                        existing.CoordinateMode = text.CoordinateMode;
                        existing.Margin = text.Margin;
                        existing.Title = text.Title;
                    }

                    return;
                }
            }

            displayResult.Texts.Add(text);
        }

        /// <summary>
        /// 判断文本是否是失败提示，避免同一个未查到结果在图像坐标和控件坐标各显示一次。
        /// </summary>
        private static bool IsMissingPromptText(string text)
        {
            return !string.IsNullOrWhiteSpace(text) &&
                (text.IndexOf(LanguageManager.T("未查到"), StringComparison.Ordinal) >= 0 || text.IndexOf("未查到", StringComparison.Ordinal) >= 0 ||
                 text.IndexOf("未找到", StringComparison.Ordinal) >= 0);
        }

        /// <summary>
        /// 比较显示文本内容，忽略首尾空白和换行差异。
        /// </summary>
        private static bool IsSameDisplayText(string left, string right)
        {
            return string.Equals(NormalizeDisplayText(left), NormalizeDisplayText(right), StringComparison.Ordinal);
        }

        /// <summary>
        /// 归一化显示文本，避免同一提示因为换行格式不同无法去重。
        /// </summary>
        private static string NormalizeDisplayText(string text)
        {
            return string.IsNullOrWhiteSpace(text)
                ? string.Empty
                : text.Replace("\r\n", "\n").Trim();
        }

        /// <summary>
        /// 根据源结果判定状态解析顶部统一配置的最终绘制颜色。
        /// </summary>
        /// <param name="param">包含顶部OK/NG颜色的节点参数。</param>
        /// <param name="value">订阅值。</param>
        /// <param name="sourceNode">订阅来源节点。</param>
        /// <returns>顶部OK或NG颜色。</returns>
        private static Color ResolveItemColor(NodeParamResultOverlayDraw param, object value, NodeBase sourceNode)
        {
            bool judgeOk;
            if ((sourceNode != null && TryReadJudgeOk(sourceNode.Result, out judgeOk)) ||
                TryReadJudgeOk(value, out judgeOk))
            {
                return judgeOk ? param.OkColor : param.NgColor;
            }

            return ResolveAutomaticJudgeOk(value, sourceNode == null ? null : sourceNode.Result)
                ? param.OkColor
                : param.NgColor;
        }

        /// <summary>
        /// 从当前绘制项的来源结果自动解析OK/NG状态；来源没有判定字段时按OK处理。
        /// 来源节点完整结果优先于单个订阅值，确保多条件回写的JudgeOk能够立即控制颜色。
        /// </summary>
        /// <param name="sourceValue">绘制项订阅读取到的实际值。</param>
        /// <param name="sourceResult">绘制项来源节点的完整结果。</param>
        /// <returns>自动判定状态；没有任何判定信息时返回true。</returns>
        internal static bool ResolveAutomaticJudgeOk(object sourceValue, INodeResult sourceResult)
        {
            if (TryReadAutomaticJudgeOk(sourceResult, out bool sourceResultOk))
                return sourceResultOk;
            if (TryReadAutomaticJudgeOk(sourceValue, out bool sourceValueOk))
                return sourceValueOk;
            return true;
        }

        /// <summary>
        /// 只读取明确的布尔判定字段，不把普通数字或文本误当成OK/NG状态。
        /// </summary>
        /// <param name="source">待检查的来源对象。</param>
        /// <param name="judgeOk">读取到的判定状态。</param>
        /// <returns>找到明确判定状态时返回true。</returns>
        private static bool TryReadAutomaticJudgeOk(object source, out bool judgeOk)
        {
            judgeOk = true;
            if (source == null)
                return false;

            IJudgmentResult judgmentResult = source as IJudgmentResult;
            if (judgmentResult != null)
            {
                judgeOk = judgmentResult.JudgeOk;
                return true;
            }

            if (source is bool)
            {
                judgeOk = (bool)source;
                return true;
            }

            Func<object, bool?> reader = AutomaticJudgeReaderCache.GetOrAdd(
                source.GetType(),
                CreateAutomaticJudgeReader);
            bool? result = reader(source);
            if (!result.HasValue)
                return false;

            judgeOk = result.Value;
            return true;
        }

        /// <summary>
        /// 为一种来源结果类型创建可复用的明确布尔判定读取器。
        /// </summary>
        /// <param name="sourceType">来源结果实际类型。</param>
        /// <returns>读取到判定时返回布尔值，没有判定字段时返回null。</returns>
        private static Func<object, bool?> CreateAutomaticJudgeReader(Type sourceType)
        {
            string[] propertyNames = { "JudgeOk", "JudgmentOk", "DisplayOk", "ConditionResult", "IsAllOk", "IsOk" };
            PropertyInfo property = sourceType
                .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .FirstOrDefault(item =>
                {
                    if (!item.CanRead || item.GetIndexParameters().Length > 0 || item.PropertyType != typeof(bool))
                        return false;

                    string displayName = GetDisplayName(item);
                    return propertyNames.Contains(item.Name) ||
                        string.Equals(displayName, "判定OK", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(displayName, "条件结果", StringComparison.OrdinalIgnoreCase);
                });
            if (property != null)
                return source => (bool)property.GetValue(source, null);

            return source =>
            {
                AlgorithmResult algorithmResult = OverlayGeometryAdapterRegistry.TryExtractAlgorithmResult(source);
                return algorithmResult == null ? (bool?)null : algorithmResult.IsAllOk;
            };
        }

        /// <summary>
        /// 从结果对象或常见布尔属性中读取判定OK状态。
        /// </summary>
        private static bool TryReadJudgeOk(object source, out bool judgeOk)
        {
            judgeOk = true;
            if (source == null)
                return false;

            IJudgmentResult judgmentResult = source as IJudgmentResult;
            if (judgmentResult != null)
            {
                judgeOk = judgmentResult.JudgeOk;
                return true;
            }

            if (TryConvertToBoolean(source, out judgeOk))
                return true;

            string[] propertyNames = { "JudgeOk", "JudgmentOk", "DisplayOk", "ConditionResult", "IsAllOk", "IsOk" };
            PropertyInfo[] properties = source.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public);
            foreach (PropertyInfo property in properties)
            {
                if (!property.CanRead || property.GetIndexParameters().Length > 0)
                    continue;

                string displayName = GetDisplayName(property);
                bool isJudgeProperty = propertyNames.Contains(property.Name) ||
                    string.Equals(displayName, "判定OK", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(displayName, "条件结果", StringComparison.OrdinalIgnoreCase);
                if (!isJudgeProperty)
                    continue;

                object value = property.GetValue(source, null);
                if (TryConvertToBoolean(value, out judgeOk))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 将布尔、数字和常见OK/NG文本转换为布尔值。
        /// </summary>
        private static bool TryConvertToBoolean(object value, out bool result)
        {
            result = false;
            if (value == null)
                return false;

            if (value is bool)
            {
                result = (bool)value;
                return true;
            }

            string text = value as string;
            if (text != null)
            {
                string normalized = text.Trim();
                if (string.Equals(normalized, "OK", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, "True", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, "1", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, "是", StringComparison.OrdinalIgnoreCase))
                {
                    result = true;
                    return true;
                }

                if (string.Equals(normalized, "NG", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, "False", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, "0", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, "否", StringComparison.OrdinalIgnoreCase))
                {
                    result = false;
                    return true;
                }

                return false;
            }

            if (value is IConvertible && !(value is char))
            {
                try
                {
                    result = Convert.ToDouble(value) != 0D;
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            return false;
        }

        private static void AddTextFromValue(List<string> texts, object value)
        {
            if (value == null)
                return;

            AlgorithmResult algorithmResult = TryGetAlgorithmResult(value);
            if (algorithmResult != null)
            {
                foreach (ColorText text in algorithmResult.Texts)
                    AddManualTextLines(texts, text.Text);

                if (texts.Count == 0)
                {
                    foreach (var pair in algorithmResult.DetectResults)
                    {
                        foreach (var result in pair.Value)
                            texts.Add($"{result.Name}:{result.Value} {(result.IsOk ? "OK" : "NG")}");
                    }
                }
                return;
            }

            if (value is string)
            {
                AddManualTextLines(texts, (string)value);
                return;
            }

            IEnumerable enumerable = value as IEnumerable;
            if (enumerable != null && !(value is byte[]))
            {
                foreach (object item in enumerable)
                    if (item != null)
                        texts.Add(Convert.ToString(item));
                return;
            }

            texts.Add(Convert.ToString(value));
        }

        /// <summary>
        /// 为文本绘制项生成显示行；多目标结果的第一目标摘要会自动合并为全部目标的同名值数组。
        /// </summary>
        /// <param name="sourceResult">订阅来源节点的完整结果。</param>
        /// <param name="selectedResultText">用户选择的结果显示名或属性名。</param>
        /// <param name="selectedValue">普通订阅读取到的摘要值。</param>
        /// <returns>多目标值返回单行方括号数组；非多目标结果返回普通文本行。</returns>
        internal static List<string> BuildTextValueLines(
            object sourceResult,
            string selectedResultText,
            object selectedValue)
        {
            var texts = new List<string>();
            if (TryAddMultiTargetTextLines(texts, sourceResult, selectedResultText))
                return texts;

            var formatter = sourceResult as ISubscriptionTextFormatter;
            if (formatter != null && formatter.TryFormatSubscriptionText(selectedResultText, selectedValue, out string formatted))
            {
                if (!string.IsNullOrEmpty(formatted)) texts.Add(formatted);
                return texts;
            }
            AddTextFromValue(texts, selectedValue);
            return texts;
        }

        /// <summary>
        /// 把多目标结果Items中与摘要属性同名的字段按顺序合并为“[值1,值2,值3]”。
        /// </summary>
        /// <param name="texts">目标文本集合。</param>
        /// <param name="sourceResult">来源节点完整结果。</param>
        /// <param name="selectedResultText">已选择的结果显示名或属性名。</param>
        /// <returns>成功展开至少一个目标时返回true。</returns>
        private static bool TryAddMultiTargetTextLines(
            ICollection<string> texts,
            object sourceResult,
            string selectedResultText)
        {
            if (texts == null || sourceResult == null || string.IsNullOrWhiteSpace(selectedResultText))
                return false;

            Tuple<Type, string> cacheKey = Tuple.Create(
                sourceResult.GetType(),
                selectedResultText.Trim().ToUpperInvariant());
            MultiTargetTextAccessor accessor = MultiTargetTextAccessorCache.GetOrAdd(
                cacheKey,
                key => CreateMultiTargetTextAccessor(key.Item1, selectedResultText));
            if (!accessor.IsAvailable)
                return false;

            IEnumerable targetItems = accessor.ItemsProperty.GetValue(sourceResult, null) as IEnumerable;
            if (targetItems == null)
                return false;

            var targetValues = new List<string>();
            foreach (object targetItem in targetItems)
            {
                if (targetItem == null)
                    continue;

                if (!accessor.TargetProperty.DeclaringType.IsAssignableFrom(targetItem.GetType()))
                    return false;

                object targetValue = accessor.TargetProperty.GetValue(targetItem, null);
                var formatter = sourceResult as ISubscriptionTextFormatter;
                targetValues.Add(formatter != null && formatter.TryFormatSubscriptionText(selectedResultText, targetValue, out string formatted)
                    ? formatted : Convert.ToString(targetValue));
            }

            if (targetValues.Count == 0)
                return false;

            texts.Add("[" + string.Join(",", targetValues) + "]");
            return true;
        }

        /// <summary>
        /// 创建多目标结果中“摘要属性→Items同名属性”的快速访问器。
        /// </summary>
        /// <param name="sourceResultType">来源节点完整结果类型。</param>
        /// <param name="selectedResultText">订阅结果显示名或属性名。</param>
        /// <returns>可用访问器；结构不符合多目标约定时返回不可用访问器。</returns>
        private static MultiTargetTextAccessor CreateMultiTargetTextAccessor(
            Type sourceResultType,
            string selectedResultText)
        {
            PropertyInfo selectedProperty = sourceResultType
                .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .FirstOrDefault(property =>
                    property.CanRead &&
                    (string.Equals(GetDisplayName(property), selectedResultText, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(property.Name, selectedResultText, StringComparison.OrdinalIgnoreCase)));
            PropertyInfo itemsProperty = sourceResultType.GetProperty(
                "Items",
                BindingFlags.Instance | BindingFlags.Public);
            SubscriptionOutputAttribute itemsOutput = itemsProperty == null
                ? null
                : itemsProperty.GetCustomAttribute<SubscriptionOutputAttribute>(true);
            if (selectedProperty == null || itemsProperty == null || !itemsProperty.CanRead ||
                itemsOutput == null || itemsOutput.Multiplicity != SubscriptionValueMultiplicity.MultiTarget)
            {
                return MultiTargetTextAccessor.Unavailable;
            }

            Type itemType = itemsProperty.PropertyType.IsGenericType
                ? itemsProperty.PropertyType.GetGenericArguments().FirstOrDefault()
                : null;
            PropertyInfo targetProperty = itemType == null
                ? null
                : itemType.GetProperty(
                    selectedProperty.Name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            return targetProperty == null || !targetProperty.CanRead
                ? MultiTargetTextAccessor.Unavailable
                : new MultiTargetTextAccessor(itemsProperty, targetProperty);
        }

        private static void AddManualTextLines(List<string> texts, string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;

            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            foreach (string line in lines)
                if (!string.IsNullOrWhiteSpace(line))
                    texts.Add(line.Trim());
        }

        private static AlgorithmResult TryGetAlgorithmResult(object source)
        {
            if (source == null)
                return null;

            AlgorithmResult direct = source as AlgorithmResult;
            if (direct != null)
                return direct;

            OutputImage outputImage = source as OutputImage;
            if (outputImage != null && outputImage.DisplayResult != null)
                return outputImage.DisplayResult;

            PropertyInfo[] properties = source.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public);
            foreach (PropertyInfo property in properties)
            {
                if (!property.CanRead ||
                    property.GetIndexParameters().Length > 0 ||
                    !typeof(AlgorithmResult).IsAssignableFrom(property.PropertyType))
                {
                    continue;
                }

                AlgorithmResult value = property.GetValue(source, null) as AlgorithmResult;
                if (value != null)
                    return value;
            }

            return null;
        }

        /// <summary>
        /// 保存多目标Items集合属性与目标同名结果属性的缓存访问器。
        /// </summary>
        private sealed class MultiTargetTextAccessor
        {
            /// <summary>表示当前结果结构无法进行多目标同名字段展开。</summary>
            internal static readonly MultiTargetTextAccessor Unavailable =
                new MultiTargetTextAccessor(null, null);

            /// <summary>
            /// 初始化多目标文本访问器。
            /// </summary>
            /// <param name="itemsProperty">来源结果的Items属性。</param>
            /// <param name="targetProperty">单目标结果的同名属性。</param>
            internal MultiTargetTextAccessor(PropertyInfo itemsProperty, PropertyInfo targetProperty)
            {
                ItemsProperty = itemsProperty;
                TargetProperty = targetProperty;
            }

            /// <summary>获取来源结果的Items集合属性。</summary>
            internal PropertyInfo ItemsProperty { get; private set; }

            /// <summary>获取单目标结果的同名值属性。</summary>
            internal PropertyInfo TargetProperty { get; private set; }

            /// <summary>获取当前访问器是否可以执行多目标展开。</summary>
            internal bool IsAvailable
            {
                get { return ItemsProperty != null && TargetProperty != null; }
            }
        }

        private static string GetNodeText(NodeBase node)
        {
            return $"{node.ID}.{node.NodeName}";
        }

        private static string GetDisplayName(PropertyInfo property)
        {
            DisplayNameAttribute attribute = property.GetCustomAttribute<DisplayNameAttribute>();
            return attribute == null ? property.Name : attribute.DisplayName;
        }
    }

    /// <summary>
    /// ROI结果绘制节点构建显示层时的性能诊断数据。
    /// </summary>
    internal sealed class ResultOverlayDrawPerformanceDiagnostics
    {
        /// <summary>读取上游图像订阅耗时。</summary>
        public long ImageSubscriptionMs { get; set; }
        /// <summary>获取干净图像引用耗时。</summary>
        public long GetCleanImageMs { get; set; }
        /// <summary>构建显示结果耗时。</summary>
        public long BuildDisplayResultMs { get; set; }
        /// <summary>构建输出图像对象耗时。</summary>
        public long BuildOutputImageMs { get; set; }
        /// <summary>输出图像顺时针旋转角度。</summary>
        public int RotationAngle { get; set; }
        /// <summary>图像和叠加结果旋转耗时。</summary>
        public long RotationMs { get; set; }
        /// <summary>总耗时。</summary>
        public long TotalMs { get; set; }
        /// <summary>启用的绘制项数量。</summary>
        public int EnabledItemCount { get; set; }
        /// <summary>文本绘制项数量。</summary>
        public int TextItemCount { get; set; }
        /// <summary>线段绘制项数量。</summary>
        public int LineItemCount { get; set; }
        /// <summary>矩形绘制项数量。</summary>
        public int RectangleItemCount { get; set; }
        /// <summary>区域绘制项数量。</summary>
        public int RegionItemCount { get; set; }
        /// <summary>自动ROI绘制项数量。</summary>
        public int RoiItemCount { get; set; }
        /// <summary>文本绘制项构建耗时。</summary>
        public long TextItemsMs { get; set; }
        /// <summary>线段绘制项构建耗时。</summary>
        public long LineItemsMs { get; set; }
        /// <summary>矩形绘制项构建耗时。</summary>
        public long RectangleItemsMs { get; set; }
        /// <summary>区域绘制项构建耗时。</summary>
        public long RegionItemsMs { get; set; }
        /// <summary>自动ROI绘制项构建耗时。</summary>
        public long RoiItemsMs { get; set; }
        /// <summary>输出矩形数量。</summary>
        public int OutputRectCount { get; private set; }
        /// <summary>输出NG矩形数量。</summary>
        public int OutputNgRectCount { get; private set; }
        /// <summary>输出线段数量。</summary>
        public int OutputLineCount { get; private set; }
        /// <summary>输出轮廓数量。</summary>
        public int OutputContourCount { get; private set; }
        /// <summary>输出文本数量。</summary>
        public int OutputTextCount { get; private set; }
        /// <summary>图像订阅源节点文本。</summary>
        public string ImageSourceNodeText { get; set; }
        /// <summary>输入图像摘要。</summary>
        public string InputImageText { get; set; }
        /// <summary>输出图像摘要。</summary>
        public string OutputImageText { get; set; }

        /// <summary>
        /// 捕获最终显示结果中的各类元素数量。
        /// </summary>
        /// <param name="displayResult">显示结果。</param>
        public void CaptureDisplayResultCounts(AlgorithmResult displayResult)
        {
            if (displayResult == null)
                return;

            OutputRectCount = displayResult.Rects == null ? 0 : displayResult.Rects.Count;
            OutputNgRectCount = displayResult.RectsNgMap == null ? 0 : displayResult.RectsNgMap.Values.Where(v => v != null).Sum(v => v.Count);
            OutputLineCount = displayResult.Lines == null ? 0 : displayResult.Lines.Count;
            OutputContourCount = displayResult.Contours == null ? 0 : displayResult.Contours.Count;
            OutputTextCount = displayResult.Texts == null ? 0 : displayResult.Texts.Count;
        }

        /// <summary>
        /// 判断ROI结果绘制是否需要输出慢诊断日志。
        /// </summary>
        /// <returns>存在慢耗时阶段时返回 true。</returns>
        public bool ShouldLogSlow()
        {
            return PerformanceSpikeDiagnostics.ShouldLog(
                PerformanceSpikeDiagnostics.CommonSlowMs,
                ImageSubscriptionMs,
                GetCleanImageMs,
                BuildDisplayResultMs,
                BuildOutputImageMs,
                TotalMs,
                TextItemsMs,
                LineItemsMs,
                RectangleItemsMs,
                RegionItemsMs,
                RoiItemsMs,
                RotationMs);
        }

        /// <summary>
        /// 生成便于现场日志查看的诊断文本。
        /// </summary>
        public string ToLogText()
        {
            return $"订阅图像={ImageSubscriptionMs}ms；取图引用={GetCleanImageMs}ms；绘制项构建={BuildDisplayResultMs}ms（含自动判定）；旋转={RotationAngle}度/{RotationMs}ms；输出对象={BuildOutputImageMs}ms；总构建={TotalMs}ms；绘制项=启用{EnabledItemCount}/文本{TextItemCount}({TextItemsMs}ms)/自动ROI{RoiItemCount}({RoiItemsMs}ms)/旧线{LineItemCount}({LineItemsMs}ms)/旧矩形{RectangleItemCount}({RectangleItemsMs}ms)/旧区域{RegionItemCount}({RegionItemsMs}ms)；输出=矩形{OutputRectCount}/NG矩形{OutputNgRectCount}/线{OutputLineCount}/轮廓{OutputContourCount}/文本{OutputTextCount}";
        }
    }
}
