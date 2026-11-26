using System.ComponentModel;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._3_Detection.TDAI.Yolo8;

namespace TDJS_Vision.Node._3_Detection.TargetClassification
{
    /// <summary>
    /// 独立目标分类节点运行结果。
    /// </summary>
    public sealed class NodeResultTargetClassification : INodeResult
    {
        /// <summary>节点运行耗时，单位毫秒。</summary>
        public int RunTime { get; set; }

        /// <summary>供绘制、汇总及条件节点订阅的通用算法结果。</summary>
        [SubscriptionOutput]
        [DisplayName("分类输出结果")]
        public AlgorithmResult AlgorithmResult { get; set; } = new AlgorithmResult();

        /// <summary>当前 Top-1 类别编号；无结果时为 -1。</summary>
        [SubscriptionOutput]
        [DisplayName("Top1类别编号")]
        public int Top1ClassId { get; set; } = -1;

        /// <summary>当前 Top-1 类别名称。</summary>
        [SubscriptionOutput]
        [DisplayName("Top1类别名称")]
        public string Top1ClassName { get; set; } = string.Empty;

        /// <summary>当前 Top-1 分类分数。</summary>
        [SubscriptionOutput]
        [DisplayName("Top1分数")]
        public float Top1Score { get; set; }

    }
}
