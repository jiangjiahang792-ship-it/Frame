$ErrorActionPreference = 'Stop'

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) {
        throw $Message
    }
}

$projectRoot = if ([string]::IsNullOrWhiteSpace($PSScriptRoot)) {
    (Get-Location).Path
}
else {
    Split-Path -Parent $PSScriptRoot
}

$parsePath = Join-Path $projectRoot 'Node\3-Detection\TDAI\Parse\MultiTerminalParse.cs'
$zhPath = Join-Path $projectRoot 'Languages\zh-CN.json'
$source = Get-Content -LiteralPath $parsePath -Raw -Encoding UTF8
$zhSource = Get-Content -LiteralPath $zhPath -Raw -Encoding UTF8
$caseMatches = [regex]::Matches($source, 'case\s+"([^"]+)":')
$expectedCases = @(
    '前铆脚露线芯长度', '飞丝', '屏蔽网顶部到端子头顶部的距离',
    '屏蔽网长度', '屏蔽网宽度', '端子头面积', '铝箔长度', '铝箔宽度', '胶皮面积'
)
$actualCases = @($caseMatches | ForEach-Object { $_.Groups[1].Value })

Assert-True ($source.Contains('switch (itemName)')) 'MultiTerminalParse must keep itemName switch branches.'
Assert-True ($caseMatches.Count -eq $expectedCases.Count) "MultiTerminalParse should expose $($expectedCases.Count) current readable switch branches, actual: $($caseMatches.Count)."
Assert-True (@(Compare-Object $expectedCases $actualCases -SyncWindow 0).Count -eq 0) 'MultiTerminalParse switch branches do not match the current nine-class model contract.'
Assert-True (-not ([regex]::IsMatch($source,
    'case\s+"(后铆脚[^" ]*|咬胶[^" ]*|[^" ]*防水栓[^" ]*|飞胶|线芯长度|线芯高度|前铆脚露线芯高度|前铆脚面积)"'))) 'Removed business items must not return to MultiTerminalParse.'
Assert-True (-not ([regex]::IsMatch($source, 'case\s+"DetectItem\.'))) 'MultiTerminalParse switch branches must not use internal DetectItem keys.'
Assert-True ($source.Contains('string itemKey = item.Name;')) 'MultiTerminalParse must keep internal itemKey for persistence.'
Assert-True ($source.Contains('detectResults[itemKey] = singleResults;')) 'MultiTerminalParse result dictionary must keep internal keys.'
Assert-True ($source.Contains('Name = itemKey')) 'MultiTerminalParse SingleDetectResult names must keep internal keys.'
Assert-True ($zhSource.Contains('"DetectItem.ShieldingMeshLength"')) 'zh-CN language file must include ShieldingMeshLength.'
Assert-True ($zhSource.Contains('"DetectItem.RubberArea"')) 'zh-CN language file must include RubberArea.'

Write-Host 'MultiTerminalParse Chinese switch checks passed.'
