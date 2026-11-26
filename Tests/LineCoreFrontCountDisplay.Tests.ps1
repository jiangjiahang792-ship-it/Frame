param([string]$BuildDirectory = 'bin/x64/Release')
$ErrorActionPreference = 'Stop'

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) {
        throw $Message
    }
}

$projectRoot = Split-Path -Parent $PSScriptRoot
$buildPath = Join-Path $projectRoot $BuildDirectory
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $buildPath '机器视觉AI检测系统V1.0.exe'))
$parser = $assembly.GetType('TDJS_Vision.Node._3_Detection.TDAI.Parse.LineCoreFront_C1_Seg', $true)
$flags = [Reflection.BindingFlags]'Static, NonPublic'
$applyLimits = $parser.GetMethod('TryApplyCountLimits', $flags)
$addSample = $parser.GetMethod('AddAutoStudyValue', $flags)
$finishStudy = $parser.GetMethod('FinishAutoStudyIfNeeded', $flags)

$itemType = $applyLimits.GetParameters()[0].ParameterType
$listType = [Collections.Generic.List[object]].GetGenericTypeDefinition().MakeGenericType($itemType)
$paramType = $addSample.GetParameters()[2].ParameterType
$item = [Activator]::CreateInstance($itemType)
$item.Name = 'DetectItem.CoreCount'
$item.Enable = $true
$item.IsCountItem = $true
$items = [Activator]::CreateInstance($listType)
$items.Add($item)
$left = [Activator]::CreateInstance($paramType)
$left.IsAutoStudy = $true
$left.StudyNum = 3
$right = [Activator]::CreateInstance($paramType)
$right.IsAutoStudy = $true
$right.StudyNum = 3

foreach ($count in 7, 8, 10) {
    $null = $addSample.Invoke($null, @($item.Name, [single]$count, $left))
    $null = $addSample.Invoke($null, @($item.Name, [single]20, $right))
    $null = $finishStudy.Invoke($null, @($items, $left))
}
Assert-True ($item.MinValue -eq '7' -and $item.MaxValue -eq '10' -and $item.CurValue -eq '10') 'Golden samples did not produce 7..10.'
Assert-True (!$left.IsAutoStudy -and $right.IsAutoStudy) 'Learning completion must be isolated by node.'

foreach ($case in @(
    @{ Detected = 6; Display = 6; IsOk = $false },
    @{ Detected = 7; Display = 7; IsOk = $true },
    @{ Detected = 9; Display = 9; IsOk = $true },
    @{ Detected = 10; Display = 10; IsOk = $true },
    @{ Detected = 11; Display = 10; IsOk = $true },
    @{ Detected = 0; Display = 0; IsOk = $false }
)) {
    $callArgs = @($item, [int]$case.Detected, [int]0)
    $actual = $applyLimits.Invoke($null, $callArgs)
    Assert-True ($actual -eq $case.IsOk -and $callArgs[2] -eq $case.Display) "Unexpected result for $($case.Detected) cores."
}

$source = Get-Content -LiteralPath (Join-Path $projectRoot 'Node/3-Detection/TDAI/Parse/LineCoreFront_C1_Seg.cs') -Raw -Encoding UTF8
Assert-True ($source.Contains('Value = displayValueStr')) 'The node result must use the capped display value.'
Assert-True ($source.Contains('SetDetectItemCurValue(ref param, itemName, displayValueStr)')) 'The current value must use the capped display value.'
Write-Host 'LineCoreFront learning, count limits and display regression checks passed.'
