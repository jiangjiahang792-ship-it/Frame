using System;

namespace TDJS_Vision.Node
{
    /// <summary>
    /// 声明节点执行前需要一并 JIT 预编译的纯计算辅助类。
    /// 该特性只预编译方法，不创建实例、不执行业务逻辑。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
    public sealed class NodeExecutionWarmupAttribute : Attribute
    {
        /// <summary>
        /// 初始化节点执行预热特性。
        /// </summary>
        /// <param name="helperType">需预编译的纯计算辅助类。</param>
        public NodeExecutionWarmupAttribute(Type helperType)
        {
            HelperType = helperType ?? throw new ArgumentNullException(nameof(helperType));
        }

        /// <summary>
        /// 获取需预编译的辅助类。
        /// </summary>
        public Type HelperType { get; }
    }
}
