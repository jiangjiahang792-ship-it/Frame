using TDJS_Vision.Node._3_Detection.TDAI;

namespace TDJS_Vision.Node._3_Detection.TargetClassification
{
    /// <summary>
    /// 独立目标分类节点参数，保存图像订阅、模型、设备和阈值。
    /// </summary>
    public sealed class NodeParamTargetClassification : INodeParam
    {
        /// <summary>输入图像订阅节点文本。</summary>
        public string Text1 { get; set; }

        /// <summary>输入图像订阅结果文本。</summary>
        public string Text2 { get; set; }

        /// <summary>分类 ONNX 或加密模型路径。</summary>
        public string ModelPath { get; set; }

        /// <summary>推理设备；GPU 固定走 TensorRT mode=1。</summary>
        public DeviceType DeviceType { get; set; } = DeviceType.CPU;

        /// <summary>分类得分阈值，范围 0 到 1。</summary>
        public float ScoreThreshold { get; set; }

    }
}
