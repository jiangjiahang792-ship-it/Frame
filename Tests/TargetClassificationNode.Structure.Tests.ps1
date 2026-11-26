$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Assert-Contains([string]$Text, [string]$Value, [string]$Message) {
    if ($Text.IndexOf($Value, [StringComparison]::Ordinal) -lt 0) { throw $Message }
}

$toolbox = Get-Content (Join-Path $root "ToolTreeView.xml") -Raw -Encoding UTF8
$factory = Get-Content (Join-Path $root "Node\NodeFactory.cs") -Raw -Encoding UTF8
$editor = Get-Content (Join-Path $root "Forms\ProcessNew\ProcessEditPanel.cs") -Raw -Encoding UTF8
$node = Get-Content (Join-Path $root "Node\3-Detection\TargetClassification\NodeTargetClassification.cs") -Raw -Encoding UTF8
$designer = Get-Content (Join-Path $root "Node\3-Detection\TargetClassification\ParamFormTargetClassification.Designer.cs") -Raw -Encoding UTF8
$oldNode = Get-Content (Join-Path $root "Node\3-Detection\TDAI\NodeTDAI.cs") -Raw -Encoding UTF8
$oldForm = Get-Content (Join-Path $root "Node\3-Detection\TDAI\ParamFormTDAI.cs") -Raw -Encoding UTF8

Assert-Contains $toolbox 'Tag="TargetClassification"' "工具箱未注册独立目标分类节点。"
Assert-Contains $factory 'case NodeType.TargetClassification:' "节点工厂未注册独立目标分类节点。"
Assert-Contains $editor 'case NodeType.TargetClassification:' "流程编辑器拖拽创建链路未注册独立目标分类节点。"
Assert-Contains $node 'new ParamFormTargetClassification()' "独立节点未使用独立参数窗体。"
Assert-Contains $node '_model.Classify(image, 1)' "独立节点未限制为只取最高分的 Top1 分类。"
if ($node.Contains('"Top" +') -or $node.Contains('displayParts')) { throw "ROI分类文本仍拼接 Top-K 候选。" }
Assert-Contains $node 'new ColorText(topOneClassName, Color.Lime)' "ROI分类文本未只输出 Top1 标签名称。"
if ($designer.Contains('textBoxClassNames') -or $designer.Contains('labelClassNames')) { throw "参数界面仍保留手工类别名称控件。" }
Assert-Contains $node '_model.Labels' "分类结果未使用模型元数据自动标签。"
if ($oldNode.Contains('case ModelType.CLS:')) { throw "原 AI 目标检测节点仍包含 CLS 运行分支。" }
if ($oldForm.Contains('new Yolo8Cls()')) { throw "原 AI 参数窗体仍创建 CLS 模型。" }

Write-Host "Independent target classification node structure checks passed."
