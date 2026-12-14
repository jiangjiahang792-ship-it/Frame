param([string]$BuildDirectory = 'bin/x64/Release', [string]$MSBuildPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$build = if ([IO.Path]::IsPathRooted($BuildDirectory)) { $BuildDirectory } else { Join-Path $root $BuildDirectory }
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = $MSBuildPath
if (!$msbuild -and (Test-Path -LiteralPath $vswhere)) {
    $msbuild = & $vswhere -latest -prerelease -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\MSBuild.exe' | Select-Object -First 1
}
if (!$msbuild -or !(Test-Path -LiteralPath $msbuild)) { throw '未找到MSBuild，请使用-MSBuildPath指定现有MSBuild.exe。' }
$compiler = Join-Path (Split-Path -Parent $msbuild) 'Roslyn\csc.exe'
$references = @('机器视觉AI检测系统V1.0.exe', 'Newtonsoft.Json.dll', 'OpenCvSharp.dll', 'SunnyUI.dll') |
    ForEach-Object { '/reference:' + (Join-Path $build $_) }
$output = Join-Path $build 'BlobForegroundRotatedRect.Tests.exe'
try {
    & $compiler /nologo /target:exe /platform:x64 /langversion:7.3 "/out:$output" @references /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'BlobForegroundRotatedRect.Tests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Blob前景旋转矩形专项编译失败。' }
    Copy-Item -LiteralPath (Join-Path $build '机器视觉AI检测系统V1.0.exe.config') -Destination ($output + '.config') -Force
    & $output
    if ($LASTEXITCODE -ne 0) { throw 'Blob前景旋转矩形专项失败。' }
}
finally {
    if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Force }
    if (Test-Path -LiteralPath ($output + '.config')) { Remove-Item -LiteralPath ($output + '.config') -Force }
}
