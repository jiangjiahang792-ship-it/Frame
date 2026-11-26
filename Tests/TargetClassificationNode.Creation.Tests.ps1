$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "bin\x64\Release"
$source = Join-Path $PSScriptRoot "TargetClassificationNode.Creation.Tests.cs"
$testExe = Join-Path $output "TargetClassificationNode.Creation.Tests.exe"
$csc = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
$appAssembly = Join-Path $output "机器视觉AI检测系统V1.0.exe"

& $csc /nologo /target:exe /platform:x64 /langversion:7.3 /out:$testExe /reference:$appAssembly $source
if ($LASTEXITCODE -ne 0) { throw "节点创建回归程序编译失败。" }

Push-Location $output
try {
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw "节点创建回归失败，退出码：$LASTEXITCODE" }
}
finally {
    Pop-Location
}
