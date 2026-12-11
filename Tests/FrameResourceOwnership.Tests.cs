using System;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using OpenCvSharp;
using TDJS_Vision;
using TDJS_Vision.Node;
using TDJS_Vision.Device.Camera;
using TDJS_Vision.Node._6_LogicTool.SharedVariable;
using TDJS_Vision.Node._6_LogicTool.CompositeModule;
using TDJS_Vision.Node._7_ResultProcessing.ImageSave;
using TDJS_Vision.Node._1_Acquisition.ImageSource;
using TDJS_Vision.Node._2_ImagePreprocessing.ImageCrop;
using TDJS_Vision.ResourceManagement;

/// <summary>使用真实图像与预算实现验证独立裁图和后台原图保存的释放边界。</summary>
internal static class FrameResourceOwnershipTests
{
    /// <summary>执行的行为断言数量。</summary>
    private static int _checks;

    /// <summary>断言实际资源行为；失败时保留具体上下文。</summary>
    private static void Check(bool condition, string message)
    {
        Interlocked.Increment(ref _checks);
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>构建已绑定预算的彩色原图及灰度缓存。</summary>
    private static OutputImage CreateFrame(WorkpieceFrameMemoryBudgetManager budget, long sequence = 1, long limit = 60000)
    {
        var identity = new WorkpieceIdentity(Guid.NewGuid(), "离线资源测试", sequence);
        var lease = budget.Reserve(identity, 40000, limit);
        return OutputImage.FromOwnedSingleImageWithLifetime(
            new Mat(100, 100, MatType.CV_8UC3, Scalar.All(17)), lease);
    }

    /// <summary>通过生产裁剪入口生成独立旋转图或保留原图基准的轴向裁图。</summary>
    private static OutputImage Crop(OutputImage source, float angle)
    {
        var regions = new List<ImageCropRoiRegion> { new ImageCropRoiRegion {
            CenterX = 50, CenterY = 50, Width = 20, Height = 20, Angle = angle } };
        var method = typeof(NodeImageCrop).GetMethod("BuildCroppedOutput", BindingFlags.Static | BindingFlags.NonPublic);
        return (OutputImage)method.Invoke(null, new object[] { source, source.SrcImg, regions,
            new List<Rect> { new Rect(40, 40, 20, 20) } });
    }

    /// <summary>验证原图保存跨下一帧期间有效，保存完成后不被独立裁图拖住。</summary>
    private static void IndependentCropAndSave()
    {
        var budget = new WorkpieceFrameMemoryBudgetManager();
        using (var source = CreateFrame(budget))
        using (var crop = Crop(source, 45))
        {
            var save = source.AcquireSaveSnapshot();
            source.Dispose();
            Check(budget.GetSnapshot().ReservedBytes == 40000, "大图正在保存时必须保留预算");
            Check(save.SourceImage.At<Vec3b>(50, 50).Item0 == 17, "跨帧保存的大图像素必须有效");
            byte[] encoded = save.SourceImage.ImEncode(".png");
            using (Mat decoded = Cv2.ImDecode(encoded, ImreadModes.Color))
                Check(decoded.Width == 100 && decoded.Height == 100 && decoded.At<Vec3b>(50, 50).Item0 == 17,
                    "最后的大图保存必须保留完整分辨率与无损像素");
            save.Dispose();
            Check(budget.GetSnapshot().ReservedBytes == 0, "独立裁图不得在原图保存完成后继续占用原图预算");
            Check(crop.SrcImg.Width == 20 && crop.SrcImg.At<Vec3b>(10, 10).Item0 == 17,
                "原图释放后独立裁图仍应有效");
        }
    }

    /// <summary>连续转存快照保持常数依赖深度，原拥有者释放后仍可正常存图。</summary>
    private static void SnapshotRelay()
    {
        var budget = new WorkpieceFrameMemoryBudgetManager();
        var source = CreateFrame(budget);
        OutputImage current = source.CreateSnapshot();
        source.Dispose();
        try
        {
            for (int i = 0; i < 2000; i++)
            {
                OutputImage next = current.CreateSnapshot();
                current.Dispose();
                current = next;
                Check(source.ActiveLeaseCount == 1, "共享转存不能逐轮增长原图租约或依赖链");
            }
            Check(current.EstimateRetainedImageBytes() == 40000, "多个外观仍只统计一份像素");
            using (var save = current.AcquireSaveSnapshot())
            {
                current.Dispose();
                Check(save.SourceImage.Width == 100 && budget.GetSnapshot().ReservedBytes == 40000,
                    "快照释放后后台保存仍独立持有原图");
            }
            Check(budget.GetSnapshot().ReservedBytes == 0, "最后保存者退出应归还原图预算");
        }
        finally { current.Dispose(); source.Dispose(); }
    }

    /// <summary>覆盖共享槽覆盖、移除、清空、数组索引与嵌套包装的所有权。</summary>
    private static void SharedReplacement()
    {
        var shared = new SharedVariable();
        var budget = new WorkpieceFrameMemoryBudgetManager();
        var source = CreateFrame(budget);
        shared.SetValue("原图", new SharedVarValue(new List<OutputImage> { source, source }, typeof(List<OutputImage>)));
        source.Dispose();
        using (var reading = shared.AcquireValue("原图", 1))
        {
            var image = (OutputImage)((SharedVarValue)reading.Value).Data;
            shared.SetValue("原图", new SharedVarValue(123, typeof(int)));
            Check(image.SrcImg.Width == 100 && budget.GetSnapshot().ReservedBytes == 40000,
                "共享槽被覆盖后正在读取的旧帧必须有效");
            shared.SetValue("转存", new SharedVarValue(new SharedVarValue(image, typeof(OutputImage)), typeof(SharedVarValue)));
            using (var second = shared.AcquireValue("转存"))
            {
                shared.RemoveOne("转存");
                shared.ClearAll();
                var wrapped = (SharedVarValue)((SharedVarValue)second.Value).Data;
                Check(((OutputImage)wrapped.Data).GrayImg.Width == 100, "删除和清空不能影响已读取的嵌套图像");
            }
        }
        Check(budget.GetSnapshot().ReservedBytes == 0, "共享槽和读取者全部退出后预算应归零");
    }

    /// <summary>多线程交错覆盖与读取共享槽，验证租约取得和旧值释放的原子性。</summary>
    private static void ConcurrentSharedFrames()
    {
        var shared = new SharedVariable();
        var budget = new WorkpieceFrameMemoryBudgetManager();
        using (var first = CreateFrame(budget, 1, 1200000))
            shared.SetValue("并发图像", new SharedVarValue(first, typeof(OutputImage)));
        Task writer = Task.Run(() =>
        {
            for (int i = 0; i < 400; i++)
                using (var frame = CreateFrame(budget, i + 2, 1200000))
                    shared.SetValue("并发图像", new SharedVarValue(frame, typeof(OutputImage)));
        });
        var readers = new List<Task> { writer };
        for (int reader = 0; reader < 3; reader++)
            readers.Add(Task.Run(() =>
            {
                for (int i = 0; i < 400; i++)
                    using (var snapshot = shared.AcquireValue("并发图像"))
                    {
                        var frame = (OutputImage)((SharedVarValue)snapshot.Value).Data;
                        using (var save = frame.AcquireSaveSnapshot())
                            Check(save.SourceImage.At<Vec3b>(50, 50).Item0 == 17, "并发读取不得访问已释放像素");
                    }
            }));
        try { Task.WaitAll(readers.ToArray()); }
        finally { shared.ClearAll(); }
        Check(budget.GetSnapshot().ReservedBytes == 0, "并发替换后不能残留原图预算");
    }

    /// <summary>创建独立工件，避免触发任何真实设备。</summary>
    private static WorkpieceExecutionContext NewContext(int sequence)
    {
        return new WorkpieceExecutionContext(new WorkpieceIdentity(Guid.NewGuid(), "离线资源测试", sequence),
            1, "离线资源测试", "离线测试", DateTime.UtcNow, CancellationToken.None);
    }

    /// <summary>通过生产作用域释放入口验证终态清理。</summary>
    private static void FinishContext(WorkpieceExecutionContext context, WorkpieceTerminalState state)
    {
        context.TryComplete(state);
        typeof(WorkpieceExecutionContext).GetMethod("ReleaseRuntimeResources", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(context, null);
    }

    /// <summary>真实共享读取节点在高低分支交替时，只让独立裁图保留上一轮预览。</summary>
    private static void AlternatingBranches()
    {
        var budget = new WorkpieceFrameMemoryBudgetManager();
        var process = new TDJS_Vision.Process("资源回归");
        var low = new NodeSharedVariable(901, "低曝光读取", process, NodeType.SharedVariable);
        var high = new NodeSharedVariable(902, "高曝光读取", process, NodeType.SharedVariable);
        low.ParamForm.Params = new NodeParamSharedVariable { IsRead = true, ReadName = "资源回归原图" };
        high.ParamForm.Params = new NodeParamSharedVariable { IsRead = true, ReadName = "资源回归原图" };
        var previews = new OutputImage[2];
        try
        {
            for (int i = 0; i < 100; i++)
            {
                var context = NewContext(i + 1);
                using (Solution.Instance.WorkpieceContextAccessor.Push(context))
                using (var frame = CreateFrame(budget, i + 1))
                {
                    Solution.Instance.SharedVariable.SetValue("资源回归原图", new SharedVarValue(frame, typeof(OutputImage)));
                    NodeSharedVariable reader = i % 2 == 0 ? low : high;
                    reader.Run(CancellationToken.None, false).GetAwaiter().GetResult();
                    var readImage = (OutputImage)((NodeResultSharedVariable)reader.Result).Value.Data;
                    previews[i % 2]?.Dispose();
                    previews[i % 2] = Crop(readImage, 45);
                    frame.Dispose();
                    Solution.Instance.SharedVariable.RemoveOne("资源回归原图");
                    FinishContext(context, i % 3 == 0 ? WorkpieceTerminalState.Cancelled : WorkpieceTerminalState.Succeeded);
                    Check(budget.GetSnapshot().ReservedBytes == 0, "工件结束后高低分支缓存不得拖住旧原图");
                    Check(previews[i % 2].SrcImg.Width == 20, "释放临时读取者不能破坏裁图结果");
                }
            }
        }
        finally
        {
            foreach (var preview in previews) preview?.Dispose();
            ((NodeResultSharedVariable)low.Result).ReleaseResources();
            ((NodeResultSharedVariable)high.Result).ReleaseResources();
            low.Dispose(); high.Dispose();
            Solution.Instance.SharedVariable.RemoveOne("资源回归原图");
        }
    }

    /// <summary>嵌套模块对外发布原图时建立独立使用权，内部端口随工件退出。</summary>
    private static void CompositeImageOutput()
    {
        var budget = new WorkpieceFrameMemoryBudgetManager();
        var context = NewContext(1);
        var published = new NodeResultCompositeModule();
        using (Solution.Instance.WorkpieceContextAccessor.Push(context))
        using (var frame = CreateFrame(budget))
        {
            var input = new NodeResultCompositeInput { Values = new Dictionary<string, object> { { "大图", frame } } };
            input.PrepareResources();
            var output = new NodeResultCompositeOutput { Values = input.Values };
            output.PrepareResources();
            published.OutputValues = output.Values;
            published.PrepareResources();
            frame.Dispose();
            FinishContext(context, WorkpieceTerminalState.Succeeded);
            input.ReleaseResources(); output.ReleaseResources();
            using (var save = ((OutputImage)published.OutputValues["大图"]).AcquireSaveSnapshot())
                Check(save.SourceImage.Width == 100, "模块原图输出必须跨内部作用域和工件结束保持有效");
            Check(budget.GetSnapshot().ReservedBytes == 40000, "明确发布原图的模块结果仍须记账");
        }
        published.ReleaseResources(); published.ReleaseResources();
        Check(budget.GetSnapshot().ReservedBytes == 0, "模块结果替换后须释放最后使用权");
    }

    /// <summary>实际单独运行模块，覆盖内部流程返回后再收集原图的生命周期边界。</summary>
    private static void ManualModuleImageOutput()
    {
        var budget = new WorkpieceFrameMemoryBudgetManager();
        var process = new TDJS_Vision.Process("手动模块资源验证") { Enable = true };
        using (var module = new NodeCompositeModule(1, "原图模块", process, NodeType.CompositeModule))
        using (var frame = CreateFrame(budget))
        {
            process.Nodes.Add(module);
            var inner = module.GetEditableProcess();
            var reader = new NodeSharedVariable(2, "原图读取", inner, NodeType.SharedVariable);
            reader.ParamForm.Params = new NodeParamSharedVariable { IsRead = true, ReadName = "手动模块原图" };
            inner.Nodes.Add(reader);
            var param = (NodeParamCompositeModule)module.ParamForm.Params;
            param.UsesDirectOutputs = true;
            param.OutputPorts.Add(new CompositeOutputPortDefinition { Name = "原图", SourceNodeId = 2,
                PropertyPath = "变量.共享变量值", ValueType = CompositePortValueType.Image });
            module.SaveEditableProcess();
            Solution.Instance.SharedVariable.SetValue("手动模块原图", new SharedVarValue(frame, typeof(OutputImage)));
            frame.Dispose();
            SynchronizationContext.SetSynchronizationContext(null);
            module.Run(CancellationToken.None, false).GetAwaiter().GetResult();
            Solution.Instance.SharedVariable.RemoveOne("手动模块原图");
            var result = (NodeResultCompositeModule)module.Result;
            Check(result.OutputValues.ContainsKey("原图"), "手动模块必须成功发布原图端口");
            using (var save = ((OutputImage)result.OutputValues["原图"]).AcquireSaveSnapshot())
                Check(save.SourceImage.Width == 100, "手动运行内部作用域关闭后仍可保存外层原图");
            result.ReleaseResources();
        }
        Check(budget.GetSnapshot().ReservedBytes == 0, "手动模块结果释放后无临时原图残留");
    }

    /// <summary>取消必须等待继承分支退出，不能在仍有消费者时归还预算。</summary>
    private static void CancelWithActiveBranch()
    {
        var context = NewContext(1);
        var acquire = typeof(WorkpieceExecutionContext).GetMethod("TryAcquireExecutionLease", BindingFlags.Instance | BindingFlags.NonPublic);
        var args = new object[] { null };
        Check((bool)acquire.Invoke(context, args), "应能登记运行中的子分支");
        var budget = new WorkpieceFrameMemoryBudgetManager();
        using (var frame = CreateFrame(budget))
        {
            context.OwnRuntimeResource(frame.CreateSnapshot());
            frame.Dispose();
            context.TryComplete(WorkpieceTerminalState.Cancelled);
            Check(!context.Completion.IsCompleted && budget.GetSnapshot().ReservedBytes == 40000,
                "取消申请不能提前释放运行中的子分支图像");
            ((IDisposable)args[0]).Dispose();
            FinishContext(context, WorkpieceTerminalState.Cancelled);
            FinishContext(context, WorkpieceTerminalState.Cancelled);
            Check(budget.GetSnapshot().ReservedBytes == 0, "子分支退出后幂等清理预算");
        }
    }

    /// <summary>模拟相机接口返回固定尺寸，禁止测试访问真实硬件。</summary>
    private sealed class CameraProxy : RealProxy
    {
        /// <summary>创建相机接口代理。</summary>
        public CameraProxy() : base(typeof(ICamera)) { }
        /// <summary>只允许测试目标查询相机输出估算。</summary>
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            if (call.MethodName != "GetProductionFrameMemoryEstimateBytes")
                throw new InvalidOperationException("测试不得调用其他相机接口。");
            return new ReturnMessage(1024L * 1024L, null, 0, call.LogicalCallContext, call);
        }
    }

    /// <summary>相机小图预约不受其他工位存图样本或旧8MB下限影响。</summary>
    private static void CameraEstimateAndDiagnostics()
    {
        var camera = (ICamera)new CameraProxy().GetTransparentProxy();
        var estimate = typeof(NodeImageSource).GetMethod("GetEstimatedCameraFrameBytes", BindingFlags.NonPublic | BindingFlags.Static);
        Check((long)estimate.Invoke(null, new object[] { camera }) == 1024L * 1024L, "相机预算必须来自本相机");
        typeof(Solution).GetMethod("RecordImageSaveResourceSample", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(Solution.Instance, new object[] { 200L * 1024L * 1024L });
        Check((long)estimate.Invoke(null, new object[] { camera }) == 1024L * 1024L, "存图大样本不得抬高其他相机预算");
        var budget = new WorkpieceFrameMemoryBudgetManager();
        using (var first = CreateFrame(budget, 7))
        {
            try { using (CreateFrame(budget, 8)) { } throw new Exception("应拒绝超预算帧"); }
            catch (WorkpieceFrameMemoryBudgetExceededException error)
            {
                Check(error.ReservationDetails.Contains("/7:40000字节") && error.ReservationDetails.Contains("申请工件="),
                    "预算异常须包含故障时仍持有原图的工件明细");
            }
        }
    }

    /// <summary>验证借用原图作为坐标基准的裁剪必须继续保护原图。</summary>
    private static void BorrowedCrop()
    {
        var budget = new WorkpieceFrameMemoryBudgetManager();
        using (var source = CreateFrame(budget))
        using (var crop = Crop(source, 0))
        {
            source.Dispose();
            Check(budget.GetSnapshot().ReservedBytes == 40000, "借用原图基准的裁图必须保留原图");
            Check(crop.SrcImg.Width == 100, "轴向裁剪必须保持原图坐标语义");
        }
        Check(budget.GetSnapshot().ReservedBytes == 0, "最后一个借用者释放后预算应归零");
    }

    /// <summary>真实保存工作池延后启动，确定性覆盖旧原图保存期间下一帧已经采集。</summary>
    private static void DelayedFullFrameSave()
    {
        string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FrameResourceOwnership-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var budget = new WorkpieceFrameMemoryBudgetManager();
        var queue = new ImageQueueProcessor(1, 8, 1000000, 10000, "原图跨帧回归");
        try
        {
            using (var source = CreateFrame(budget, 1, 100000))
            using (var crop = Crop(source, 45))
            {
                var task = new ImageQueueProcessor.SaveImageTask
                {
                    TargetDirectories = new List<string> { directory }, ImageName = "相机完整原图",
                    NeedCompress = false, EstimatedBytes = source.GetRetainedImageBytesEstimateForAdmission(),
                    OwnerKey = "原图跨帧回归"
                };
                var admission = queue.EnqueueImage(task, () => source.AcquireSaveSnapshot());
                if (!admission.Accepted) task.Dispose();
                Check(admission.Accepted, "完整原图应进入真实保存队列");
                source.Dispose();
                Check(budget.GetSnapshot().ReservedBytes == 40000, "工作池尚未消费时不得释放原图");
                using (var next = CreateFrame(budget, 2, 100000))
                {
                    Check(budget.GetSnapshot().ReservedBytes == 80000, "新帧与待保存旧帧各计一份原图预算");
                    queue.StartProcessing();
                    Check(SpinWait.SpinUntil(() => queue.CompletedTaskCount == 1, 10000), "延后启动的工作池未完成原图保存");
                    Check(queue.StopProcessing() && queue.FailedTaskCount == 0, "原图保存工作池必须成功排空");
                    Check(budget.GetSnapshot().ReservedBytes == 40000, "旧原图保存完成后仅剩下一帧预算");
                    string[] files = Directory.GetFiles(directory);
                    Check(files.Length == 1, "原图保存必须输出一张完整文件");
                    using (var bitmap = new System.Drawing.Bitmap(files[0]))
                        Check(bitmap.Width == 100 && bitmap.Height == 100 && bitmap.GetPixel(50, 50).R == 17,
                            "真实后台保存必须保持原图尺寸和像素");
                }
                Check(budget.GetSnapshot().ReservedBytes == 0 && crop.SrcImg.Width == 20,
                    "旧新原图全部释放后裁图预览仍应有效");
            }
        }
        finally
        {
            queue.StopProcessing();
            foreach (string file in Directory.GetFiles(directory)) File.Delete(file);
            Directory.Delete(directory);
        }
    }

    /// <summary>不连接现场设备，仅运行真实图像资源边界验证。</summary>
    [STAThread]
    private static int Main()
    {
        try
        {
            Environment.SetEnvironmentVariable("TDJS_VISION_PERFORMANCE_ACCEPTANCE", "1");
            Environment.SetEnvironmentVariable("TDJS_VISION_BACKGROUND_ACCEPTANCE", "1");
            IndependentCropAndSave();
            BorrowedCrop();
            DelayedFullFrameSave();
            SnapshotRelay();
            SharedReplacement();
            ConcurrentSharedFrames();
            AlternatingBranches();
            CompositeImageOutput();
            ManualModuleImageOutput();
            CancelWithActiveBranch();
            CameraEstimateAndDiagnostics();
            Console.WriteLine("图像资源所有权验证通过：" + _checks + "项。");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
