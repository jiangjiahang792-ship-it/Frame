param([string]$BuildDirectory = 'bin/x64/Debug')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$build = [System.IO.Path]::GetFullPath((Join-Path $root $BuildDirectory))
$application = Join-Path $build '机器视觉AI检测系统V1.0.exe'
$output = Join-Path $build 'ParameterAuditRecovery.Tests.exe'
$references = @($application, (Join-Path $build 'Newtonsoft.Json.dll'), 'System.Windows.Forms.dll', 'System.Drawing.dll') |
    ForEach-Object { '/reference:' + $_ }
& 'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/Roslyn/csc.exe' /nologo /target:exe /platform:x64 "/out:$output" @references (Join-Path $PSScriptRoot 'ParameterAuditRecovery.Tests.cs')
if ($LASTEXITCODE -ne 0) { throw '参数审计恢复测试编译失败。' }
Copy-Item -LiteralPath ($application + '.config') -Destination ($output + '.config') -Force
$testRoot = Join-Path $env:TEMP ('TDJS-ParameterAudit-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $testRoot '恢复'), (Join-Path $testRoot '关闭') -Force | Out-Null
# 在Windows PowerShell的.NET Framework宿主运行，避免本机未知测试进程写临时目录被环境拦截。
@('Newtonsoft.Json.dll', '机器视觉AI检测系统V1.0.exe') | ForEach-Object {
    [void][Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $build $_)))
}
$testAssembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($output))
$testResult = $testAssembly.EntryPoint.Invoke($null, [object[]]@(,[string[]]@($testRoot)))
if ($testResult -ne 0) { throw '参数审计恢复回归失败。' }
