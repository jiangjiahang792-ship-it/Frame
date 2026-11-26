using OpenCvSharp;
using System;
using System.Collections.Generic;

namespace TDJS_Vision.Node._3_Detection.TDAI.Yolo8
{
    /// <summary>
    /// YOLO 目标分类模型，复用统一 native 会话和隔离 worker，输出 Top-K 类别及分数。
    /// </summary>
    public sealed class Yolo8Cls : IYolo8
    {
        /// <summary>当前 CPU 分类会话。</summary>
        private YoloOpenVinoCpuSession _cpuSession;

        /// <summary>当前 TensorRT GPU 分类会话。</summary>
        private YoloOpenVinoCpuSession _gpuSession;

        /// <summary>父进程持有的隔离 worker 会话。</summary>
        private YoloIsolatedWorkerClient _isolatedSession;

        /// <summary>获取模型类型。</summary>
        public ModelType ModelType { get; } = ModelType.CLS;

        /// <summary>获取当前推理设备。</summary>
        public DeviceType DeviceType { get; private set; }

        /// <summary>获取当前分类得分阈值。</summary>
        public float ScoreThreshold { get; set; }

        /// <summary>保留统一接口中的 NMS 阈值；分类任务不使用。</summary>
        public float NMSThreshold { get; set; }

        /// <summary>获取模型元数据中按类别编号排列的标签名称。</summary>
        public IReadOnlyList<string> Labels
        {
            get
            {
                if (_isolatedSession != null)
                    return _isolatedSession.Labels;
                if (_cpuSession != null)
                    return _cpuSession.Labels;
                if (_gpuSession != null)
                    return _gpuSession.Labels;
                return new string[0];
            }
        }

        /// <summary>
        /// 初始化分类模型。输入尺寸、类别名称和关键点数量由 native 模型元数据决定，签名仅用于接口兼容。
        /// </summary>
        public void Init(string model_path, DeviceType deviceType, string[] class_names, int input_size,
            float score_threshold, float nms_threshold, int key_point_num = 0)
        {
            DeviceType = deviceType;
            ScoreThreshold = score_threshold;
            NMSThreshold = nms_threshold;

            if (!YoloIsolatedRuntimeContext.IsWorkerProcess)
            {
                _isolatedSession = YoloIsolatedWorkerClient.Open(model_path, ModelType, deviceType,
                    class_names, input_size, score_threshold, nms_threshold, key_point_num);
                return;
            }

            switch (deviceType)
            {
                case DeviceType.CPU:
                    _cpuSession = YoloOpenVinoCpuSession.Open(model_path);
                    break;
                case DeviceType.GPU:
                    // OpenGpu 固定调用 TensorRT mode=1，不能改为缺少 CUDA provider 的 mode=3。
                    _gpuSession = YoloOpenVinoCpuSession.OpenGpu(model_path);
                    break;
                default:
                    throw new InvalidOperationException("未找到对应运行设备的指定。");
            }
        }

        /// <summary>
        /// 更新分类得分阈值并同步隔离 worker；NMS 参数仅为统一接口保留。
        /// </summary>
        public void UpdateThresholds(float scoreThreshold, float nmsThreshold)
        {
            if (ScoreThreshold == scoreThreshold && NMSThreshold == nmsThreshold)
                return;

            _isolatedSession?.UpdateThresholds(scoreThreshold, nmsThreshold);
            ScoreThreshold = scoreThreshold;
            NMSThreshold = nmsThreshold;
        }

        /// <summary>
        /// 对一张 BGR 图像执行分类。
        /// </summary>
        /// <param name="bgr">待分类图像。</param>
        /// <param name="topK">最多返回的类别数量。</param>
        /// <returns>按分数降序排列的分类结果。</returns>
        public List<ClsResult> Classify(Mat bgr, int topK)
        {
            if (_isolatedSession != null)
                return _isolatedSession.Classify(bgr, topK);

            switch (DeviceType)
            {
                case DeviceType.CPU:
                    return _cpuSession.Classify(bgr, ScoreThreshold, NMSThreshold, topK);
                case DeviceType.GPU:
                    return _gpuSession.Classify(bgr, ScoreThreshold, NMSThreshold, topK);
                default:
                    throw new InvalidOperationException("未找到对应运行设备的指定。");
            }
        }

        /// <summary>释放分类模型及隔离 worker 资源。</summary>
        public void Destroy()
        {
            if (_isolatedSession != null)
            {
                _isolatedSession.Dispose();
                _isolatedSession = null;
                return;
            }

            _cpuSession?.Dispose();
            _cpuSession = null;
            _gpuSession?.Dispose();
            _gpuSession = null;
        }
    }
}
