using Logger;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using TDJS_Vision.Node;
using TDJS_Vision.Node._6_LogicTool.CompositeModule;

namespace TDJS_Vision.Startup
{
    /// <summary>
    /// 在方案运行门禁内预编译已启用节点的执行路径，并预热通用图像转换运行时。
    /// </summary>
    internal static class SolutionNodeExecutionPrewarmer
    {
        /// <summary>
        /// 组合模块递归扫描的最大层级，防止异常快照形成循环或过深结构。
        /// </summary>
        private const int MaxCompositeDepth = 16;

        /// <summary>
        /// 预编译已启用节点的 Run 入口、异步状态机及节点声明的辅助路径。
        /// </summary>
        public static void PrewarmEnabledNodes()
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            List<NodeBase> nodes = CollectEnabledNodes();
            HashSet<MethodBase> methods = new HashSet<MethodBase>();

            foreach (NodeBase node in nodes)
            {
                AddRunMethod(node.GetType(), methods);
                AddAttributedHelperMethods(node.GetType(), methods);
            }

            int successCount = 0;
            int skippedCount = 0;
            foreach (MethodBase method in methods)
            {
                if (TryPrepareMethod(method))
                    successCount++;
                else
                    skippedCount++;
            }

            // ToBitmap 首次运行会加载 OpenCV Extensions 和 GDI+ 路径，用小图预热不会发布UI事件。
            WarmupImageConversion();
            stopwatch.Stop();

            LogHelper.AddLog(
                MsgLevel.Info,
                $"方案节点执行预热完成：节点={nodes.Count}，方法={successCount}，跳过={skippedCount}，" +
                $"耗时={stopwatch.ElapsedMilliseconds}毫秒。",
                true);
        }

        /// <summary>
        /// 收集方案中已启用流程和组合模块内的已启用节点。
        /// </summary>
        /// <returns>去重后的已启用节点集合。</returns>
        private static List<NodeBase> CollectEnabledNodes()
        {
            var nodes = new List<NodeBase>();
            var visitedNodes = new HashSet<NodeBase>();
            if (Solution.Instance.AllProcesses == null)
                return nodes;

            foreach (Process process in Solution.Instance.AllProcesses)
            {
                if (process != null && process.Enable)
                    CollectProcessNodes(process, nodes, visitedNodes, 0);
            }

            return nodes;
        }

        /// <summary>
        /// 递归收集当前流程及组合模块内的已启用节点。
        /// </summary>
        /// <param name="process">当前流程。</param>
        /// <param name="nodes">节点输出集合。</param>
        /// <param name="visitedNodes">已扫描节点集合。</param>
        /// <param name="depth">当前组合模块深度。</param>
        private static void CollectProcessNodes(
            Process process,
            List<NodeBase> nodes,
            HashSet<NodeBase> visitedNodes,
            int depth)
        {
            if (process?.Nodes == null || depth > MaxCompositeDepth)
                return;

            foreach (NodeBase node in process.Nodes)
            {
                if (node == null || !node.Active || !visitedNodes.Add(node))
                    continue;

                nodes.Add(node);
                if (!(node is NodeCompositeModule module) || depth >= MaxCompositeDepth)
                    continue;

                try
                {
                    Process innerProcess = module.PrepareRuntimeProcessForStartupPreload();
                    if (innerProcess != null)
                        CollectProcessNodes(innerProcess, nodes, visitedNodes, depth + 1);
                }
                catch (Exception ex)
                {
                    LogHelper.AddLog(
                        MsgLevel.Warn,
                        $"组合模块节点执行预热扫描失败：{node.ID}.{node.NodeName}，原因：{ex.Message}",
                        true);
                }
            }
        }

        /// <summary>
        /// 添加节点 Run 入口；如果是 async 方法，同时添加真正承载方法体的 MoveNext。
        /// </summary>
        /// <param name="nodeType">节点实际类型。</param>
        /// <param name="methods">待预编译方法集合。</param>
        private static void AddRunMethod(Type nodeType, HashSet<MethodBase> methods)
        {
            MethodInfo runMethod = nodeType.GetMethod(
                nameof(NodeBase.Run),
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[] { typeof(System.Threading.CancellationToken), typeof(bool) },
                null);
            AddMethodAndAsyncStateMachine(runMethod, methods);
        }

        /// <summary>
        /// 添加节点特性声明的纯计算辅助类方法。
        /// </summary>
        /// <param name="nodeType">节点实际类型。</param>
        /// <param name="methods">待预编译方法集合。</param>
        private static void AddAttributedHelperMethods(Type nodeType, HashSet<MethodBase> methods)
        {
            IEnumerable<NodeExecutionWarmupAttribute> attributes = nodeType
                .GetCustomAttributes(typeof(NodeExecutionWarmupAttribute), true)
                .Cast<NodeExecutionWarmupAttribute>();
            foreach (NodeExecutionWarmupAttribute attribute in attributes)
            {
                MethodInfo[] helperMethods = attribute.HelperType.GetMethods(
                    BindingFlags.Static | BindingFlags.Instance |
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                foreach (MethodInfo helperMethod in helperMethods)
                    AddMethodAndAsyncStateMachine(helperMethod, methods);
            }
        }

        /// <summary>
        /// 添加普通方法和对应的异步状态机 MoveNext 方法。
        /// </summary>
        /// <param name="method">待添加方法。</param>
        /// <param name="methods">方法集合。</param>
        private static void AddMethodAndAsyncStateMachine(MethodInfo method, HashSet<MethodBase> methods)
        {
            if (method == null)
                return;

            methods.Add(method);
            AsyncStateMachineAttribute asyncAttribute = method.GetCustomAttribute<AsyncStateMachineAttribute>();
            MethodInfo moveNextMethod = asyncAttribute?.StateMachineType?.GetMethod(
                "MoveNext",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (moveNextMethod != null)
                methods.Add(moveNextMethod);
        }

        /// <summary>
        /// 尝试对方法执行 JIT 预编译；泛型定义、抽象和原生方法安全跳过。
        /// </summary>
        /// <param name="method">待预编译方法。</param>
        /// <returns>成功预编译返回 true，否则返回 false。</returns>
        private static bool TryPrepareMethod(MethodBase method)
        {
            if (method == null || method.IsAbstract || method.ContainsGenericParameters)
                return false;
            if ((method.Attributes & MethodAttributes.PinvokeImpl) != 0)
                return false;

            try
            {
                RuntimeHelpers.PrepareMethod(method.MethodHandle);
                return true;
            }
            catch (Exception ex) when (
                ex is ArgumentException ||
                ex is InvalidOperationException ||
                ex is NotSupportedException)
            {
                return false;
            }
        }

        /// <summary>
        /// 使用小尺寸虚拟图预热 OpenCV Mat 到 GDI+ Bitmap 的转换路径。
        /// </summary>
        private static void WarmupImageConversion()
        {
            using (var image = new Mat(8, 8, MatType.CV_8UC3, Scalar.Black))
            using (Bitmap bitmap = image.ToBitmap())
            {
                // 仅触发转换运行时初始化，不向任何界面发布图像。
            }
        }
    }
}
