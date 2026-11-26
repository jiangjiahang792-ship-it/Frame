$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "bin\x64\Release"
$compiler = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
$testExecutable = Join-Path $output "TargetClassificationTop1.Tests.exe"
$applicationAssembly = Join-Path $output "机器视觉AI检测系统V1.0.exe"
$sourceFile = Join-Path $PSScriptRoot "TargetClassificationTop1.Tests.cs"

& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 `
    /out:$testExecutable /reference:$applicationAssembly /reference:System.Core.dll $sourceFile
if ($LASTEXITCODE -ne 0) { throw "Top1 输出测试程序编译失败。" }

Push-Location $output
try {
    & $testExecutable
    if ($LASTEXITCODE -ne 0) { throw "Top1 输出测试失败，退出码：$LASTEXITCODE" }
}
finally {
    Pop-Location
}
