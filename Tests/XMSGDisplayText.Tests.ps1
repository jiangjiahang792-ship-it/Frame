$ErrorActionPreference = 'Stop'

# XM_Fakra使用独立解析器，显示规则必须锁定在该文件，避免误改其它模型。
$projectRoot = Split-Path -Parent $PSScriptRoot
$parserPath = Join-Path $projectRoot 'Node\3-Detection\TDAI\Parse\XMSGParse.cs'
$source = Get-Content -LiteralPath $parserPath -Raw -Encoding UTF8

$forbiddenFragments = @(
    'LanguageManager.Format("Result.TotalCount"',
    'LanguageManager.Format("Result.OKCount"',
    'LanguageManager.Format("Result.Yield"',
    'LanguageManager.Format("Result.ProductResult"',
    '设定值:'
)
foreach ($fragment in $forbiddenFragments) {
    if ($source.Contains($fragment)) {
        throw "XM_Fakra结果仍包含禁止显示的文字：$fragment"
    }
}

$currentValueCallCount = ([regex]::Matches($source, 'FormatCurrentValueText\(ParseCommon\.GetDisplayName')).Count
if ($currentValueCallCount -ne 3) {
    throw "XM_Fakra的数量、正常检测和缺失检测三个分支必须统一显示当前值，实际入口数：$currentValueCallCount"
}

if (-not $source.Contains('string.Equals(format, key, StringComparison.Ordinal)') -or
    -not $source.Contains('format = "{0}: {1}"')) {
    throw 'XM_Fakra必须兼容客户旧语言包，缺少当前值语言键时不得直接显示键名。'
}

if (-not $source.Contains('process.OKNumber++') -or -not $source.Contains('process.NGNumber++')) {
    throw '隐藏统计文字不得删除XM_Fakra内部产品计数。'
}

foreach ($language in @('zh-CN', 'en-US', 'ja-JP')) {
    $languagePath = Join-Path $projectRoot "Languages\$language.json"
    $resource = Get-Content -LiteralPath $languagePath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($resource.'检测项当前值文本' -ne '{0}: {1}') {
        throw "$language 未正确配置XM_Fakra检测项当前值文本。"
    }
}

Write-Host 'XM_Fakra结果文字精简专项检查通过。'
