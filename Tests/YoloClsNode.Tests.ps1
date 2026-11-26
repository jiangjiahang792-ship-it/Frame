param(
    [ValidateSet("CPU", "GPU")]
    [string]$Device = "CPU",
    [Parameter(Mandatory = $true)]
    [string]$ModelPath,
    [Parameter(Mandatory = $true)]
    [string]$ImagePath,
    [float]$ScoreThreshold = 0
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "bin\x64\Release"
$source = Join-Path $PSScriptRoot "YoloClsNode.Tests.cs"
$testExe = Join-Path $output "YoloClsNode.Tests.exe"
$csc = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
$appAssembly = Join-Path $output "机器视觉AI检测系统V1.0.exe"
$openCvAssembly = Join-Path $output "OpenCvSharp.dll"

if (-not (Test-Path -LiteralPath $ModelPath -PathType Leaf)) { throw "分类模型不存在：$ModelPath" }
if (-not (Test-Path -LiteralPath $ImagePath -PathType Leaf)) { throw "分类图片不存在：$ImagePath" }

& $csc /nologo /target:exe /platform:x64 /langversion:7.3 `
    /out:$testExe `
    /reference:$appAssembly `
    /reference:$openCvAssembly `
    /reference:System.Core.dll `
    $source
if ($LASTEXITCODE -ne 0) { throw "分类测试程序编译失败。" }

Push-Location $output
try {
    & $testExe $Device $ModelPath $ImagePath ($ScoreThreshold.ToString([Globalization.CultureInfo]::InvariantCulture))
    if ($LASTEXITCODE -ne 0) { throw "$Device 分类测试失败，退出码：$LASTEXITCODE" }
}
finally {
    Pop-Location
}
