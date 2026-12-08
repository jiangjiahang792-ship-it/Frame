param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'

function Assert-ContainsText {
    param(
        [string]$Text,
        [string]$Expected,
        [string]$Message
    )

    if (-not $Text.Contains($Expected)) {
        throw $Message
    }
}

$geometryPath = Join-Path $ProjectRoot 'Node\4-Measurement\Common\GeometryMeasurement.cs'
$paramPath = Join-Path $ProjectRoot 'Node\4-Measurement\PointLineDistance\NodeParamPointLineDistance.cs'
$formPath = Join-Path $ProjectRoot 'Node\4-Measurement\PointLineDistance\NodeParamFormPointLineDistance.cs'
$designerPath = Join-Path $ProjectRoot 'Node\4-Measurement\PointLineDistance\NodeParamFormPointLineDistance.Designer.cs'

$geometry = Get-Content -LiteralPath $geometryPath -Raw -Encoding UTF8
$param = Get-Content -LiteralPath $paramPath -Raw -Encoding UTF8
$form = Get-Content -LiteralPath $formPath -Raw -Encoding UTF8
$designer = Get-Content -LiteralPath $designerPath -Raw -Encoding UTF8

Assert-ContainsText $geometry 'PointLineDistanceDirection direction = PointLineDistanceDirection.X' 'The algorithm default direction must be X.'
Assert-ContainsText $geometry 'double t = (usedPoint.Y - usedStart.Y) / dy;' 'The X direction must intersect by the target Y coordinate.'
Assert-ContainsText $geometry 'distance = Math.Abs(usedPoint.X - foot.X);' 'The X direction must return the X-coordinate difference.'
Assert-ContainsText $geometry 'double t = (usedPoint.X - usedStart.X) / dx;' 'The Y direction must intersect by the target X coordinate.'
Assert-ContainsText $geometry 'distance = Math.Abs(usedPoint.Y - foot.Y);' 'The Y direction must return the Y-coordinate difference.'
Assert-ContainsText $geometry 'Direction = direction' 'The result must retain the selected direction.'
Assert-ContainsText $geometry 'Math.Abs(dy) < 1e-8' 'The X direction must guard the parallel-line case.'
Assert-ContainsText $geometry 'Math.Abs(dx) < 1e-8' 'The Y direction must guard the parallel-line case.'
Assert-ContainsText $param 'DistanceDirection { get; set; } = PointLineDistanceDirection.X;' 'The node parameter default direction must be X.'
Assert-ContainsText $form 'SelectComboValue(comboBoxDistanceDirection, param.DistanceDirection);' 'The direction parameter must load into the form.'
Assert-ContainsText $form 'DistanceDirection = GetComboValue<PointLineDistanceDirection>(comboBoxDistanceDirection)' 'The form must save the selected direction.'
Assert-ContainsText $designer 'this.labelDistanceDirection.Text = "' 'The direction controls must be declared in the designer file.'

Write-Host 'Point-line X/Y direction contract tests passed.'
