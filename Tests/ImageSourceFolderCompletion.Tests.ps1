$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot
$parameterSource = Get-Content -Raw -Encoding UTF8 -LiteralPath (
    Join-Path $projectRoot 'Node\1-Acquisition\ImageSource\NodeParamImageSoucre.cs')
$nodeSource = Get-Content -Raw -Encoding UTF8 -LiteralPath (
    Join-Path $projectRoot 'Node\1-Acquisition\ImageSource\NodeImageSource.cs')
$formSource = Get-Content -Raw -Encoding UTF8 -LiteralPath (
    Join-Path $projectRoot 'Node\1-Acquisition\ImageSource\ParamFormImageSource.cs')
$designerSource = Get-Content -Raw -Encoding UTF8 -LiteralPath (
    Join-Path $projectRoot 'Node\1-Acquisition\ImageSource\ParamFormImageSource.Designer.cs')

function Assert-Contains([string]$source, [string]$expected, [string]$name) {
    if (-not $source.Contains($expected)) {
        throw "$name 失败：缺少 $expected"
    }
    Write-Host "通过：$name"
}

Assert-Contains $parameterSource 'public bool StopAtLastImage { get; set; }' '参数能够随方案保存'
Assert-Contains $designerSource 'private System.Windows.Forms.CheckBox checkBoxStopAtLastImage;' '复选框位于设计器文件'
Assert-Contains $designerSource '文件夹跑完后终止流程运行' '复选框使用中文显示'
Assert-Contains $formSource 'checkBoxStopAtLastImage.Checked = param.StopAtLastImage;' '打开参数窗体恢复选项'
Assert-Contains $formSource '_nodeParamImageSource.StopAtLastImage = checkBoxStopAtLastImage.Checked;' '保存参数窗体写入选项'
Assert-Contains $nodeSource 'Process?.RequestSolutionStopAfterCurrentRun();' '最后一张请求整轮完成后停止'
Assert-Contains $nodeSource '? 0' '最后一张完成后索引复位'
Assert-Contains $nodeSource ': (currentIndex + 1) % param.ImagePaths.Count;' '未勾选时保持原有循环行为'

Write-Host '图像源文件夹跑完终止流程检查通过。'
