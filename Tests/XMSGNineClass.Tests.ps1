param([string]$BuildDirectory = 'bin/x64/Release')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$nodeSource = Get-Content -LiteralPath (Join-Path $root 'Node/3-Detection/TDAI/NodeTDAI.cs') -Raw -Encoding UTF8
if ($nodeSource -notmatch 'case ModelName\.XM_Fakra模型:\s*(?://[^\r\n]*\r?\n\s*)*det_results\s*=\s*XMSGParse\.Parse\(') {
    throw 'XM_Fakra运行入口必须把解析后的过滤集合传递给下游类别订阅。'
}
$build = Join-Path $root $BuildDirectory
$compiler = 'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/Roslyn/csc.exe'
$references = @('机器视觉AI检测系统V1.0.exe', 'Newtonsoft.Json.dll', 'OpenCvSharp.dll', 'SunnyUI.dll') |
    ForEach-Object { '/reference:' + (Join-Path $build $_) }
$output = Join-Path $build 'XMSGNineClass.Tests.exe'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 "/out:$output" @references `
    /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll `
    (Join-Path $PSScriptRoot 'XMSGNineClass.Tests.cs')
if ($LASTEXITCODE -ne 0) { throw 'XM_Fakra九类回归编译失败。' }
Copy-Item -LiteralPath (Join-Path $build '机器视觉AI检测系统V1.0.exe.config') `
    -Destination ($output + '.config') -Force
Push-Location $build
try {
    & $output
    if ($LASTEXITCODE -ne 0) { throw 'XM_Fakra九类回归失败。' }
}
finally {
    Pop-Location
}
