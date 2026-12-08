$ErrorActionPreference = "Stop"

$root = if ([string]::IsNullOrWhiteSpace($PSScriptRoot)) {
    (Get-Location).Path
}
else {
    Split-Path -Parent $PSScriptRoot
}

$gridPath = Join-Path $root "Forms\SolRunParam\MyDataGridViewForm.cs"
$runParamPath = Join-Path $root "Forms\SolRunParam\SolRunParam.cs"
$conditionPath = Join-Path $root "Node\6-LogicTool\MultiCondition\NodeParamMultiCondition.cs"
$conditionFormPath = Join-Path $root "Node\6-LogicTool\MultiCondition\NodeParamFormMultiCondition.cs"
$arithmeticParamPath = Join-Path $root "Node\6-LogicTool\ArithmeticOperation\NodeParamArithmeticOperation.cs"
$arithmeticNodePath = Join-Path $root "Node\6-LogicTool\ArithmeticOperation\NodeArithmeticOperation.cs"
$arithmeticFormPath = Join-Path $root "Node\6-LogicTool\ArithmeticOperation\NodeParamFormArithmeticOperation.cs"

function Assert-Contains {
    param([string]$Content, [string]$Pattern, [string]$Message)
    if ($Content -notlike "*$Pattern*") {
        throw $Message
    }
}

$grid = Get-Content -Raw -Encoding UTF8 $gridPath
$runParam = Get-Content -Raw -Encoding UTF8 $runParamPath
$condition = Get-Content -Raw -Encoding UTF8 $conditionPath
$conditionForm = Get-Content -Raw -Encoding UTF8 $conditionFormPath
$arithmeticParam = Get-Content -Raw -Encoding UTF8 $arithmeticParamPath
$arithmeticNode = Get-Content -Raw -Encoding UTF8 $arithmeticNodePath
$arithmeticForm = Get-Content -Raw -Encoding UTF8 $arithmeticFormPath

Assert-Contains $condition 'public float Compensation { get; set; }' '多条件配置缺少四则运算补偿值。'
Assert-Contains $grid 'CanEditCompensation = true' 'AI检测项补偿值必须继续允许编辑。'
Assert-Contains $grid 'ReadOnly = !item.CanEditCompensation' '补偿值列没有按来源能力控制只读状态。'
Assert-Contains $runParam 'CanEditCompensation = MultiConditionEvaluator.IsArithmeticConditionSource(node, condition)' '四则运算来源没有开放补偿值编辑。'
Assert-Contains $runParam 'condition.Compensation = item.Info.Compensation' '手动调参保存时没有写回四则运算补偿值。'
Assert-Contains $condition 'TryResolveArithmeticConditionSource(currentNode, condition' '补偿逻辑没有限制为四则运算来源。'
Assert-Contains $runParam 'SetArithmeticOutputCompensation(node, condition, item.Info.Compensation)' '手动补偿没有写入四则运算统一输出。'
Assert-Contains $arithmeticParam 'public Dictionary<string, float> OutputCompensations' '四则运算参数缺少按输出变量保存的补偿配置。'
Assert-Contains $arithmeticNode 'double compensatedValue = pair.Value + compensation' '四则运算对外变量没有统一叠加补偿。'
Assert-Contains $arithmeticNode 'variables.TryGetValue(measureResult.DefaultVariableName' '默认计算结果没有复用补偿后的动态变量值。'
Assert-Contains $arithmeticNode 'double.IsNaN(compensatedValue) || double.IsInfinity(compensatedValue)' '补偿结果缺少非有限数校验。'
Assert-Contains $arithmeticForm 'OutputCompensations = existingParam' '四则运算参数窗体重新保存时会丢失手动补偿。'
Assert-Contains $conditionForm 'Compensation = condition.Compensation' '参数窗体加载条件时会丢失补偿值。'
Assert-Contains $conditionForm 'Compensation = Compensation' '参数窗体保存条件时会清空补偿值。'

Write-Host "四则运算手动补偿行为检查通过。"
