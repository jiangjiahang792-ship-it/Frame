using System;
using System.Reflection;
using TDJS_Vision;
using TDJS_Vision.Forms.ProcessNew;
using TDJS_Vision.Node;
using TDJS_Vision.Node._3_Detection.TDAI;
using TDJS_Vision.Node._3_Detection.TargetClassification;

/// <summary>
/// 使用与客户端一致的 .NET Framework STA 宿主真实创建旧 AI 节点和新分类节点。
/// </summary>
internal static class TargetClassificationNodeCreationTests
{
    /// <summary>创建两个节点并校验其参数窗体，防止只检查源码却遗漏构造异常。</summary>
    [STAThread]
    private static int Main()
    {
        LanguageManager.Initialize();
        var process = new TDJS_Vision.Process("节点创建回归");
        using (NodeBase detection = NodeFactory.CreateNode(1, "AI目标检测", process, NodeType.AITD))
        using (NodeBase classification = NodeFactory.CreateNode(2, "目标分类", process, NodeType.TargetClassification))
        {
            if (!(detection is NodeTDAI) || !(detection.ParamForm is ParamFormTDAI))
                throw new InvalidOperationException("旧 AI 目标检测节点创建类型错误。");
            if (!(classification is NodeTargetClassification) ||
                !(classification.ParamForm is ParamFormTargetClassification))
                throw new InvalidOperationException("新目标分类节点创建类型错误。");
        }

        using (var editor = new ProcessEditPanel("拖拽创建回归", false))
        {
            MethodInfo createNode = typeof(ProcessEditPanel).GetMethod(
                "CreateNode", BindingFlags.Instance | BindingFlags.NonPublic);
            if (createNode == null)
                throw new InvalidOperationException("未找到流程编辑器节点创建入口。");

            var createdDetection = (NodeBase)createNode.Invoke(editor,
                new object[] { NodeType.AITD, "AI目标检测", -1, null, false, false });
            var createdClassification = (NodeBase)createNode.Invoke(editor,
                new object[] { NodeType.TargetClassification, "目标分类", -1, null, false, false });
            if (!(createdDetection is NodeTDAI))
                throw new InvalidOperationException("流程编辑器未创建旧 AI 目标检测节点。");
            if (!(createdClassification is NodeTargetClassification))
                throw new InvalidOperationException("流程编辑器未创建新目标分类节点。");
        }

        Console.WriteLine("AI目标检测与目标分类节点的工厂及流程编辑器真实创建通过。");
        return 0;
    }
}
