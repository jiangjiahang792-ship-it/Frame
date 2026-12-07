using System.Threading.Tasks;

namespace TDJS_Vision.Node
{
    /// <summary>
    /// 节点运行时预加载阶段，用于隔离不同原生运行库的初始化顺序。
    /// </summary>
    public enum NodeRuntimePreloadStage
    {
        /// <summary>
        /// TDAI 模型加载前执行，适用于大模型和无监督等独立原生运行时。
        /// </summary>
        BeforeTDAILoad = 0,

        /// <summary>
        /// TDAI 模型全部加载成功后执行，用于触发首轮真实推理。
        /// </summary>
        AfterTDAILoad = 1
    }

    /// <summary>
    /// 定义方案恢复后可从已保存参数预加载运行时资源的节点。
    /// </summary>
    public interface INodeRuntimePreloader
    {
        /// <summary>
        /// 获取当前节点应执行预加载的阶段。
        /// </summary>
        NodeRuntimePreloadStage RuntimePreloadStage { get; }

        /// <summary>
        /// 获取当前节点是否存在可用于预加载的已保存运行参数。
        /// </summary>
        bool HasSavedRuntimeConfiguration { get; }

        /// <summary>
        /// 从已恢复的节点参数预加载并预热运行时资源。
        /// </summary>
        /// <returns>预加载任务。</returns>
        Task PreloadSavedRuntimeAsync();
    }
}
