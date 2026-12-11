# 复用项目Release依赖执行真实图像测试，不连接相机或PLC。
param([string]$BuildDirectory = 'bin/x64/Release')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$testBuild = Join-Path $projectRoot $BuildDirectory
$testExe = Join-Path $testBuild 'FrameResourceOwnership.Tests.exe'
$testRefs = @('机器视觉AI检测系统V1.0.exe', 'Newtonsoft.Json.dll', 'OpenCvSharp.dll', 'SunnyUI.dll', 'System.Memory.dll') |
    ForEach-Object { '/reference:' + (Join-Path $testBuild $_) }
& 'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/Roslyn/csc.exe' /nologo /target:exe /platform:x64 /langversion:7.3 "/out:$testExe" @testRefs /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'FrameResourceOwnership.Tests.cs')
if ($LASTEXITCODE -ne 0) { throw '图像资源所有权回归编译失败。' }
Copy-Item -LiteralPath (Join-Path $testBuild '机器视觉AI检测系统V1.0.exe.config') -Destination ($testExe + '.config') -Force
Push-Location $testBuild
try {
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw '图像资源所有权回归失败。' }
} finally { Pop-Location }
