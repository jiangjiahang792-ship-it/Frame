# TDAI 方案预热结构契约测试：不需要真实模型或 GPU，用于防止加载顺序和无副作用边界回退。
$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$configSource = Get-Content -LiteralPath (Join-Path $repositoryRoot 'ConfigHelper.cs') -Raw -Encoding UTF8
$nodeSource = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Node\3-Detection\TDAI\NodeTDAI.cs') -Raw -Encoding UTF8
$interfaceSource = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Node\INodeRuntimePreloader.cs') -Raw -Encoding UTF8
$executionPrewarmerSource = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Startup\SolutionNodeExecutionPrewarmer.cs') -Raw -Encoding UTF8
$multiConditionSource = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Node\6-LogicTool\MultiCondition\NodeMultiCondition.cs') -Raw -Encoding UTF8
$overlaySource = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Node\7-ResultProcessing\ResultOverlayDraw\NodeResultOverlayDraw.cs') -Raw -Encoding UTF8
$imageShowSource = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Node\1-Acquisition\ImageShow\NodeImageShow.cs') -Raw -Encoding UTF8
$contourNodeSource = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Node\3-Detection\NewContourMatch\NodeNewContourMatch.cs') -Raw -Encoding UTF8
$contourSessionSource = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Node\3-Detection\NewContourMatch\NewContourMatchSession.cs') -Raw -Encoding UTF8

function Assert-ContainsText {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Expected,
        [Parameter(Mandatory = $true)][string]$Message
    )

    if (-not $Source.Contains($Expected)) {
        throw $Message
    }
}

$beforeIndex = $configSource.IndexOf('PreloadEnabledNodes(NodeRuntimePreloadStage.BeforeTDAILoad)', [System.StringComparison]::Ordinal)
$flushIndex = $configSource.IndexOf('StartupAiRuntimeLoadGate.FlushDeferredTDAILoads()', [System.StringComparison]::Ordinal)
$afterIndex = $configSource.IndexOf('PreloadEnabledNodes(NodeRuntimePreloadStage.AfterTDAILoad)', [System.StringComparison]::Ordinal)
if ($beforeIndex -lt 0 -or $flushIndex -lt 0 -or $afterIndex -lt 0 -or
    -not ($beforeIndex -lt $flushIndex -and $flushIndex -lt $afterIndex)) {
    throw '方案加载顺序必须为：前置AI预热 -> TDAI模型加载 -> TDAI首轮推理预热。'
}

Assert-ContainsText $interfaceSource 'NodeRuntimePreloadStage RuntimePreloadStage' '节点预加载接口缺少阶段契约。'
Assert-ContainsText $nodeSource 'class NodeTDAI : NodeBase, INodeRuntimePreloader' 'NodeTDAI未接入统一预加载接口。'
Assert-ContainsText $nodeSource 'NodeRuntimePreloadStage.AfterTDAILoad' 'NodeTDAI必须在模型加载后预热。'
Assert-ContainsText $nodeSource 'RequireModelHandle<Yolo8Det>(param).Detect(warmupImage)' 'DET模型缺少真实推理预热。'
Assert-ContainsText $nodeSource 'RequireModelHandle<Yolo8Obb>(param).Detect(warmupImage)' 'OBB模型缺少真实推理预热。'
Assert-ContainsText $nodeSource 'RequireModelHandle<Yolo8Seg>(param).Detect(warmupImage, 0, 0, true)' 'SEG模型缺少真实推理预热。'
Assert-ContainsText $nodeSource 'RequireModelHandle<Yolo8Pose>(param).Detect(warmupImage)' 'POSE模型缺少真实推理预热。'
Assert-ContainsText $nodeSource 'RequireModelHandle<Yolo8Cls>(param).Classify(warmupImage, 1)' 'CLS模型缺少真实推理预热。'

$warmupMethodStart = $nodeSource.IndexOf('private static void WarmupModel', [System.StringComparison]::Ordinal)
$nextMethodStart = $nodeSource.IndexOf('private static TModel RequireModelHandle', $warmupMethodStart, [System.StringComparison]::Ordinal)
if ($warmupMethodStart -lt 0 -or $nextMethodStart -lt 0) {
    throw '无法定位TDAI预热方法边界。'
}

$warmupBody = $nodeSource.Substring($warmupMethodStart, $nextMethodStart - $warmupMethodStart)
if ($warmupBody.Contains('.Run(') -or
    $warmupBody.Contains('IsAutoStudy') -or
    $warmupBody.Contains('DetectItemDic') -or
    $warmupBody.Contains('GetOutputImage')) {
    throw 'TDAI预热不得调用完整节点流程、自动学习、检测项或上游图像读取。'
}

$nodeWarmupIndex = $configSource.IndexOf('SolutionNodeExecutionPrewarmer.PrewarmEnabledNodes()', [System.StringComparison]::Ordinal)
if ($nodeWarmupIndex -lt $afterIndex) {
    throw '通用节点执行预热必须在TDAI首轮推理预热之后执行。'
}

Assert-ContainsText $executionPrewarmerSource 'RuntimeHelpers.PrepareMethod(method.MethodHandle)' '通用节点预热缺少JIT预编译。'
Assert-ContainsText $executionPrewarmerSource 'AsyncStateMachineAttribute' '通用节点预热缺少async状态机处理。'
Assert-ContainsText $executionPrewarmerSource 'using (Bitmap bitmap = image.ToBitmap())' '图像显示预热缺少Mat到Bitmap转换路径。'
Assert-ContainsText $multiConditionSource '[NodeExecutionWarmup(typeof(MultiConditionEvaluator))]' '多条件判断未声明辅助计算路径预热。'
Assert-ContainsText $overlaySource '[NodeExecutionWarmup(typeof(ResultOverlayDrawBuilder))]' 'ROI结果绘制未声明辅助计算路径预热。'
Assert-ContainsText $imageShowSource '[NodeExecutionWarmup(typeof(NodeImageShow))]' '图像显示未声明节点内部方法预热。'
Assert-ContainsText $contourNodeSource 'IDynamicResultVariableTypeProvider, INodeRuntimePreloader' '形状轮廓模板匹配未接入统一运行时预加载接口。'
Assert-ContainsText $contourNodeSource 'form.PreloadRuntime(parameters, CancellationToken.None)' '形状轮廓节点未使用已保存参数预热生产会话。'
Assert-ContainsText $contourSessionSource 'EnsureModels(parameters, token);' '轮廓会话预热未恢复原生模板句柄。'

if ($executionPrewarmerSource.Contains('.Run(') -or
    $executionPrewarmerSource.Contains('ImageShowChanged?.Invoke') -or
    $executionPrewarmerSource.Contains('DetectItemDic')) {
    throw '通用节点执行预热不得真正调用Run、发布图像事件或修改检测项。'
}

Write-Host '方案AI与通用节点预热结构契约测试通过。'
