param(
    [string]$BuildDirectory = 'bin/x64/Debug',
    [string]$ModelPath,
    [string]$ImagePath
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root $BuildDirectory
$compiler = 'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/Roslyn/csc.exe'
$references = @('机器视觉AI检测系统V1.0.exe', 'Newtonsoft.Json.dll', 'OpenCvSharp.dll', 'SunnyUI.dll') |
    ForEach-Object { '/reference:' + (Join-Path $build $_) }
$output = Join-Path $build 'ColorDiscernAreaConsistency.Tests.exe'
& $compiler /nologo /target:exe /platform:x64 /langversion:7.3 "/out:$output" @references /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'ColorDiscernAreaConsistency.Tests.cs')
if ($LASTEXITCODE -ne 0) { throw '颜色面积回归编译失败。' }
Copy-Item -LiteralPath (Join-Path $build '机器视觉AI检测系统V1.0.exe.config') -Destination ($output + '.config') -Force
if ($ModelPath -and $ImagePath) { & $output $ModelPath $ImagePath } else { & $output }
if ($LASTEXITCODE -ne 0) { throw '颜色面积回归失败。' }

# 模型预览是异步绘图入口，补充检查四处计算公式，防止仅修复运行入口。
foreach ($file in @('ColorCreate.cs', 'NodeParamFormColorDiscern.cs')) {
    $source = Get-Content -LiteralPath (Join-Path $root "Node/3-Detection/ColorDiscern/$file") -Raw -Encoding UTF8
    if ($source.Contains('Cv2.ContourArea(contour)') -or
        ([regex]::Matches($source, 'double area = minRect\.Size\.Width \* minRect\.Size\.Height;')).Count -ne 2) {
        throw "$file 的单个与全部识别未统一为最小外接矩形面积。"
    }
}
Write-Host '模型预览和运行入口面积公式检查通过。'
