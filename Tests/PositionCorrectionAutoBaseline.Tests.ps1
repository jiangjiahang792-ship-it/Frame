# 使用真实生产程序集和原生轮廓库进行离线验证，复用现有构建输出，不连接现场设备。
param([string]$BuildDirectory = 'bin/x64/Release')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$testBuild = Join-Path $projectRoot $BuildDirectory
$testExe = Join-Path $testBuild 'PositionCorrectionAutoBaseline.Tests.exe'
$testRefs = @('机器视觉AI检测系统V1.0.exe', 'Newtonsoft.Json.dll', 'OpenCvSharp.dll', 'SunnyUI.dll') |
    ForEach-Object { '/reference:' + (Join-Path $testBuild $_) }
& 'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/Roslyn/csc.exe' /nologo /target:exe /platform:x64 /langversion:7.3 "/out:$testExe" @testRefs /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'PositionCorrectionAutoBaseline.Tests.cs')
if ($LASTEXITCODE -ne 0) { throw '自动基准回归编译失败。' }
Copy-Item -LiteralPath (Join-Path $testBuild '机器视觉AI检测系统V1.0.exe.config') -Destination ($testExe + '.config') -Force
Push-Location $testBuild
try {
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw '自动基准回归失败。' }
} finally { Pop-Location }
