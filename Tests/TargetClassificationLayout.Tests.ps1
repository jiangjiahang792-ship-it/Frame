param(
    [string]$ScreenshotPath = "$env:TEMP\TDJS-Vision-TargetClassificationLayout.png"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "bin\x64\Release"
$compiler = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
$testExecutable = Join-Path $output "TargetClassificationLayout.Tests.exe"
$applicationAssembly = Join-Path $output "机器视觉AI检测系统V1.0.exe"
$sourceFile = Join-Path $PSScriptRoot "TargetClassificationLayout.Tests.cs"

& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 `
    /out:$testExecutable `
    /reference:$applicationAssembly `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    $sourceFile
if ($LASTEXITCODE -ne 0) { throw "目标分类布局测试程序编译失败。" }

Push-Location $output
try {
    & $testExecutable $ScreenshotPath
    if ($LASTEXITCODE -ne 0) { throw "目标分类布局测试失败，退出码：$LASTEXITCODE" }
}
finally {
    Pop-Location
}

Write-Host "截图：$ScreenshotPath"
