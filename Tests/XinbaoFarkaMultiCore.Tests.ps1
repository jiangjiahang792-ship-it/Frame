param([string]$BuildDirectory = 'bin/x64/Debug')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root $BuildDirectory
$compiler = 'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/Roslyn/csc.exe'
$references = @('机器视觉AI检测系统V1.0.exe', 'Newtonsoft.Json.dll', 'OpenCvSharp.dll', 'SunnyUI.dll') |
    ForEach-Object { '/reference:' + (Join-Path $build $_) }
$output = Join-Path $build 'XinbaoFarkaMultiCore.Tests.exe'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 "/out:$output" @references /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'XinbaoFarkaMultiCore.Tests.cs')
if ($LASTEXITCODE -ne 0) { throw '新宝farka回归编译失败。' }
Copy-Item -LiteralPath (Join-Path $build '机器视觉AI检测系统V1.0.exe.config') -Destination ($output + '.config') -Force
Push-Location $build
try {
    & $output
    if ($LASTEXITCODE -ne 0) { throw '新宝farka回归失败。' }
} finally { Pop-Location }

# 防止运行入口丢弃解析器返回的过滤列表，导致下游类别框重新出现多余胶皮。
$node = Get-Content -LiteralPath (Join-Path $root 'Node/3-Detection/TDAI/NodeTDAI.cs') -Raw -Encoding UTF8
foreach ($name in @('det_results', 'obb_results')) {
    if (-not $node.Contains("$name = XinbaoFarkaMultiCoreParse.Parse($name,")) {
        throw "运行入口未接收过滤结果：$name"
    }
}
