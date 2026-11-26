using Logger;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TargetClassification
{
    /// <summary>
    /// 独立目标分类节点，只负责整图 CLS 推理和 Top-K 输出，不复用目标检测节点的业务解析与绘框逻辑。
    /// </summary>
    public sealed class NodeTargetClassification : NodeBase
    {
        /// <summary>模型创建、切换和推理共用锁，防止切换参数时释放正在使用的句柄。</summary>
        private readonly object _modelSyncRoot = new object();

        /// <summary>当前已加载的分类模型。</summary>
        private Yolo8Cls _model;

        /// <summary>当前模型配置签名，用于参数不变时复用模型和 worker。</summary>
        private string _loadedSignature;

        /// <summary>初始化独立目标分类节点。</summary>
        public NodeTargetClassification(int nodeId, string nodeName, Process process, NodeType nodeType)
            : base(nodeId, nodeName, process, nodeType)
        {
            ParamForm = new ParamFormTargetClassification();
            ParamForm.SetNodeBelong(this);
            Result = new NodeResultTargetClassification();
        }

        /// <summary>
        /// 应用新参数并释放旧模型；下一次运行按新配置重新创建隔离 worker。
        /// </summary>
        public void ApplyParameters(NodeParamTargetClassification param)
        {
            if (param == null)
                throw new ArgumentNullException(nameof(param));

            lock (_modelSyncRoot)
            {
                DestroyModel();
                ParamForm.Params = param;
            }
        }

        /// <summary>执行本轮分类推理。</summary>
        public override Task<NodeReturn> Run(CancellationToken token, bool showLog)
        {
            DateTime startTime = DateTime.Now;
            if (!Active)
            {
                SetRunResult(startTime, NodeStatus.Unexecuted);
                return Task.FromResult(new NodeReturn(NodeRunFlag.StopRun));
            }

            try
            {
                SetStatus(NodeStatus.Unexecuted, "*");
                CheckTokenCancel(token);
                ParamFormTargetClassification form = ParamForm as ParamFormTargetClassification;
                NodeParamTargetClassification param = form == null ? null : form.Params as NodeParamTargetClassification;
                NodeResultTargetClassification result = Result as NodeResultTargetClassification;
                if (form == null || param == null || result == null)
                    throw new InvalidOperationException("目标分类节点参数尚未保存或结果类型无效。");

                OutputImage input = form.GetOutputImage();
                if (input == null || input.Bitmaps == null || input.Bitmaps.Count == 0)
                    throw new InvalidOperationException("目标分类输入图像为空。");

                result.AlgorithmResult.Clear();
                result.Top1ClassId = -1;
                result.Top1ClassName = string.Empty;
                result.Top1Score = 0F;

                lock (_modelSyncRoot)
                {
                    EnsureModel(param);
                    for (int imageIndex = 0; imageIndex < input.Bitmaps.Count; imageIndex++)
                    {
                        CheckTokenCancel(token);
                        Mat image = input.Bitmaps[imageIndex];
                        if (image == null || image.Empty())
                            throw new InvalidOperationException("目标分类输入图像包含空图。");

                        List<ClsResult> classifications = _model.Classify(image, 1);
                        PublishImageResult(result, classifications, param, _model.Labels,
                            imageIndex, input.Bitmaps.Count);
                    }
                }

                int elapsed = SetRunResult(startTime, NodeStatus.Successful);
                result.RunTime = elapsed;
                ApplyResultOutcomeStatus();
                if (showLog)
                {
                    LogHelper.AddLog(MsgLevel.Info,
                        string.Format(CultureInfo.InvariantCulture,
                            "节点({0}.{1})目标分类成功！({2} ms，Top1={3}，分数={4:F4})",
                            ID, NodeName, elapsed, result.Top1ClassName, result.Top1Score), true);
                }

                return Task.FromResult(new NodeReturn(NodeRunFlag.ContinueRun));
            }
            catch (OperationCanceledException)
            {
                SetRunResult(startTime, NodeStatus.Unexecuted);
                throw;
            }
            catch (Exception ex)
            {
                SetRunResult(startTime, NodeStatus.Failed);
                LogHelper.AddLog(MsgLevel.Fatal, $"节点({ID}.{NodeName})目标分类失败！原因：{ex.Message}", true);
                throw new Exception($"节点({ID}.{NodeName})目标分类失败！原因：{ex.Message}", ex);
            }
        }

        /// <summary>按参数创建或复用分类模型。</summary>
        private void EnsureModel(NodeParamTargetClassification param)
        {
            string signature = param.ModelPath + "|" + param.DeviceType + "|" +
                param.ScoreThreshold.ToString("R", CultureInfo.InvariantCulture);
            if (_model != null && string.Equals(_loadedSignature, signature, StringComparison.Ordinal))
                return;

            DestroyModel();
            if (param.DeviceType == DeviceType.GPU)
                InitializeGpuRuntime();

            Yolo8Cls candidate = new Yolo8Cls();
            try
            {
                candidate.Init(param.ModelPath, param.DeviceType, new string[0], 0,
                    param.ScoreThreshold, 0F);
                _model = candidate;
                _loadedSignature = signature;
            }
            catch
            {
                candidate.Destroy();
                throw;
            }
        }

        /// <summary>
        /// 初始化客户端 GPU 运行环境；兼容发布目录内置和开发输出旁置两种布局。
        /// </summary>
        private static void InitializeGpuRuntime()
        {
            string deployedRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "YoloGPUDll");
            if (Directory.Exists(deployedRoot))
            {
                YoloGpuRuntimeBootstrapper.Initialize(deployedRoot);
                return;
            }

            DirectoryInfo outputDirectory = Directory.GetParent(
                AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            string developmentRoot = outputDirectory == null
                ? deployedRoot
                : Path.Combine(outputDirectory.FullName, "YoloGPUDll");
            YoloGpuRuntimeBootstrapper.Initialize(developmentRoot);
        }

        /// <summary>发布单张图像的 Top-K 分类结果和 Top-1 快捷字段。</summary>
        private static void PublishImageResult(NodeResultTargetClassification target,
            List<ClsResult> classifications, NodeParamTargetClassification param,
            IReadOnlyList<string> modelLabels,
            int imageIndex, int imageCount)
        {
            string resultKey = imageCount == 1 ? "目标分类" : "目标分类" + (imageIndex + 1);
            IReadOnlyList<string> classNames = modelLabels ?? new string[0];
            bool hasResult = classifications.Count > 0;
            target.AlgorithmResult.IsAllOk = target.AlgorithmResult.IsAllOk && hasResult;

            if (!hasResult)
            {
                target.AlgorithmResult.DetectResults[resultKey] = new List<SingleDetectResult>();
                target.AlgorithmResult.Texts.Add(new ColorText("未识别到类别", Color.Red));
                return;
            }

            ClsResult topOne = classifications[0];
            string topOneClassName = topOne.ClassId >= 0 && topOne.ClassId < classNames.Count &&
                !string.IsNullOrWhiteSpace(classNames[topOne.ClassId])
                ? classNames[topOne.ClassId]
                : "类别" + topOne.ClassId.ToString(CultureInfo.InvariantCulture);
            target.AlgorithmResult.DetectResults[resultKey] = new List<SingleDetectResult>
            {
                new SingleDetectResult(topOneClassName,
                    topOne.Score.ToString("0.0000", CultureInfo.InvariantCulture), true)
            };
            target.AlgorithmResult.Texts.Add(new ColorText(topOneClassName, Color.Lime));

            if (imageIndex != 0)
                return;

            target.Top1ClassId = topOne.ClassId;
            target.Top1ClassName = topOneClassName;
            target.Top1Score = topOne.Score;
        }

        /// <summary>释放当前分类模型。</summary>
        private void DestroyModel()
        {
            if (_model != null)
                _model.Destroy();
            _model = null;
            _loadedSignature = null;
        }

        /// <summary>窗体或节点释放时同步释放隔离 worker 和 native 模型。</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                lock (_modelSyncRoot)
                    DestroyModel();
            }
            base.Dispose(disposing);
        }
    }
}
