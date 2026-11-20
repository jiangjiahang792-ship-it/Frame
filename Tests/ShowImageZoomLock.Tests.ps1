# 编译并运行真实图像控件的缩放锁定回归，不启动主程序。
param([string]$BuildDirectory = 'bin\x64\Debug')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$validationDirectory = Join-Path $projectRoot $BuildDirectory
$compiler = 'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/Roslyn/csc.exe'
$testExecutable = Join-Path $validationDirectory 'ShowImageZoomLock.Tests.exe'
$references = @(
    (Join-Path $validationDirectory '机器视觉AI检测系统V1.0.exe'),
    'System.Windows.Forms.dll',
    'System.Drawing.dll',
    'System.Core.dll'
) | ForEach-Object { '/reference:' + $_ }
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 "/out:$testExecutable" @references (Join-Path $PSScriptRoot 'ShowImageZoomLock.Tests.cs')
if ($LASTEXITCODE -ne 0) { throw '图像缩放锁定专项测试编译失败。' }
Push-Location $validationDirectory
try {
    & $testExecutable
    if ($LASTEXITCODE -ne 0) { throw '图像缩放锁定专项测试失败。' }
} finally {
    Pop-Location
}
