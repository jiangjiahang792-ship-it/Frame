param(
    [Parameter(Mandatory = $true)][string]$SourcePath,
    [Parameter(Mandatory = $true)][string]$MigratedPath
)

$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath $SourcePath -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
$migrated = Get-Content -LiteralPath $MigratedPath -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
$checks = 0

# 统一抛出带业务语义的迁移断言，便于精确定位方案字段损失。
function Assert-True([bool]$Condition, [string]$Message) {
    $script:checks++
    if (!$Condition) { throw $Message }
}

# JSON压缩比较用于确认设备、检测项及未迁移流程没有语义变化。
function Convert-CompactJson($Value) {
    return $Value | ConvertTo-Json -Depth 100 -Compress
}

# 获取唯一流程。
function Get-Process($Scheme, [string]$Name) {
    $items = @($Scheme.ProcessInfos | Where-Object ProcessName -eq $Name)
    Assert-True ($items.Count -eq 1) "流程【$Name】数量不是1。"
    return $items[0]
}

# 获取节点参数内容。
function Get-NodeParameter($Node) {
    Assert-True ($Node.NodeParam.Count -eq 1) "节点 $($Node.ID) 参数包装异常。"
    return @($Node.NodeParam.Values)[0]
}

# 验证画布节点矩形没有相交。
function Assert-NoOverlap($Scope, [string]$Name) {
    $nodes = @($Scope.NodeInfos | Where-Object HasCanvasLayout)
    for ($leftIndex = 0; $leftIndex -lt $nodes.Count; $leftIndex++) {
        for ($rightIndex = $leftIndex + 1; $rightIndex -lt $nodes.Count; $rightIndex++) {
            $left = $nodes[$leftIndex]
            $right = $nodes[$rightIndex]
            $overlap = $left.CanvasX -lt ($right.CanvasX + $right.CanvasWidth) -and
                ($left.CanvasX + $left.CanvasWidth) -gt $right.CanvasX -and
                $left.CanvasY -lt ($right.CanvasY + $right.CanvasHeight) -and
                ($left.CanvasY + $left.CanvasHeight) -gt $right.CanvasY
            Assert-True (!$overlap) "作用域【$Name】节点$($left.ID)与$($right.ID)重叠。"
        }
    }
}

Assert-True ($source.ProcessInfos.Count -eq 4) '源方案顶层流程数量不是4。'
Assert-True ($migrated.ProcessInfos.Count -eq 2) '迁移方案顶层流程数量不是2。'
Assert-True ($source.NodeCount -eq $migrated.NodeCount -and $source.ProcessCount -eq $migrated.ProcessCount) '编号高水位被修改。'

$sourceRoot = [ordered]@{}
$migratedRoot = [ordered]@{}
foreach ($property in $source.Keys | Where-Object { $_ -ne 'ProcessInfos' }) {
    $sourceRoot[$property] = $source[$property]
    $migratedRoot[$property] = $migrated[$property]
}
Assert-True ((Convert-CompactJson $sourceRoot) -ceq (Convert-CompactJson $migratedRoot)) '设备、检测项、全局信号或根方案数据被意外修改。'

$main = Get-Process $migrated '中心端子正面检测'
$sourceConcentricity = Get-Process $source '同心度检测'
$concentricity = Get-Process $migrated '同心度检测'
Assert-True ((Convert-CompactJson $sourceConcentricity) -ceq (Convert-CompactJson $concentricity)) '同心度流程发生变化。'

Assert-True ($main.NodeInfos.Count -eq 5) '中心端子顶层不是5个节点。'
Assert-True ((@($main.NodeInfos.ID | Sort-Object) -join ',') -eq '2,4,20,74,75') '中心端子顶层节点编号不符合最终拓扑。'
Assert-True ((@($main.NodeInfos | Where-Object NodeType -eq 'CompositeModule').Count) -eq 2) '顶层组合模块数量不是2。'
Assert-True ($main.ConnectionInfos.Count -eq 4) '中心端子顶层不是4条连线。'

$edgeKeys = @($main.ConnectionInfos | ForEach-Object { "$($_.FromNodeId)>$($_.ToNodeId):$($_.Branch)" })
Assert-True ('20>2:Default' -in $edgeKeys) '20号图像源没有连接2号Modbus读取。'
Assert-True ('2>4:Default' -in $edgeKeys) '2号Modbus读取没有连接4号多条件判断。'
Assert-True ('4>74:False' -in $edgeKeys) '4号False没有进入侧面组合模块。'
Assert-True ('4>75:True' -in $edgeKeys) '4号True没有进入正面组合模块。'
Assert-True (@($main.ConnectionInfos | Where-Object FromNodeId -in @(74, 75)).Count -eq 0) '组合模块后仍连接了顶层节点。'
Assert-NoOverlap $main $main.ProcessName

$frontNode = @($main.NodeInfos | Where-Object ID -eq 75)[0]
$sideNode = @($main.NodeInfos | Where-Object ID -eq 74)[0]
$front = Get-NodeParameter $frontNode
$side = Get-NodeParameter $sideNode
foreach ($module in @($front, $side)) {
    Assert-True ($module.UsesDirectInputs -and $module.InputPorts.Count -eq 1) "$($module.ModuleName)没有唯一直接输入。"
    Assert-True ($module.InputPorts[0].Name -eq '输入图像' -and $module.InputPorts[0].ValueType -eq 4) "$($module.ModuleName)输入端口不是图像。"
    Assert-True ($module.InputBindings.Count -eq 1 -and $module.InputBindings[0].SourceMode -eq 1) "$($module.ModuleName)没有订阅外部图像。"
    Assert-True ($module.InputBindings[0].SourceNodeId -eq 20 -and $module.InputBindings[0].PropertyPath -eq 'OutputImage') "$($module.ModuleName)没有直接订阅20号输出图像。"
    Assert-True ($module.OutputPorts.Count -eq 0) "$($module.ModuleName)不应发布外部输出。"
    Assert-True (@($module.NodeInfos | Where-Object NodeType -in @('SharedVariable', 'ProcessTrigger', 'WaitProcessComplete', 'ImageSource')).Count -eq 0) "$($module.ModuleName)仍含共享变量、流程编排或内部图像源。"
    Assert-NoOverlap $module $module.ModuleName
}

$frontIds = @(6, 8, 10, 11, 13, 14, 15, 22, 23, 24, 25, 26, 27, 28, 29,
    30, 31, 32, 33, 34, 35, 39, 40, 123, 124, 126, 143, 151, 269)
$sideIds = @(77, 80, 103, 133, 135, 136, 139, 140, 144, 236, 254, 259,
    157, 167, 175, 177, 178, 181, 223, 224, 225, 226, 227, 228, 229)
Assert-True ((@($front.NodeInfos.ID | Sort-Object) -join ',') -eq (@($frontIds | Sort-Object) -join ',')) '正面模块业务节点集合不完整。'
Assert-True ((@($side.NodeInfos.ID | Sort-Object) -join ',') -eq (@($sideIds | Sort-Object) -join ',')) '侧面模块业务节点集合不完整。'

$frontJson = Convert-CompactJson $front.NodeInfos
$sideJson = Convert-CompactJson $side.NodeInfos
Assert-True ($frontJson -notmatch '20\.图像源' -and $frontJson -match '2147483647\.模块输入') '正面模块仍直接引用顶层节点或没有模块输入。'
Assert-True ($sideJson -notmatch '(73|155)\.图像源' -and $sideJson -match '2147483647\.模块输入') '侧面模块仍引用共享图像源或没有模块输入。'

$summary = @($side.NodeInfos | Where-Object ID -eq 229)[0]
$conditions = (Get-NodeParameter $summary).Conditions
Assert-True ((@($conditions.SourceNodeId) -join ',') -eq '103,167') '侧面汇总没有直接读取左右最终判断。'
Assert-True (@($conditions | Where-Object { $_.PropertyPath -ne 'ConditionResult' -or $_.ValueTypeName -ne 'System.Boolean' }).Count -eq 0) '侧面汇总结果类型不正确。'
$sideEdgeKeys = @($side.ConnectionInfos | ForEach-Object { "$($_.FromNodeId)>$($_.ToNodeId):$($_.Branch)" })
Assert-True ('103>229:Default' -in $sideEdgeKeys -and '167>229:Default' -in $sideEdgeKeys) '左右侧面最终判断没有连入229号汇总。'
Assert-True ('229>223:True' -in $sideEdgeKeys -and '229>226:False' -in $sideEdgeKeys) '侧面汇总结果脉冲分支不完整。'

# 递归确认所有节点编号唯一、连线无悬空，且只删除8个纯编排/共享节点。
$allIds = [Collections.Generic.HashSet[int]]::new()
$nodeTotal = 0
function Assert-Scope($Scope, [string]$Name) {
    $scopeIds = [Collections.Generic.HashSet[int]]::new()
    foreach ($node in $Scope.NodeInfos) {
        Assert-True ($scopeIds.Add([int]$node.ID)) "作用域【$Name】节点编号重复。"
        Assert-True ($script:allIds.Add([int]$node.ID)) "跨作用域节点编号$($node.ID)重复。"
        $script:nodeTotal++
    }
    foreach ($edge in $Scope.ConnectionInfos) {
        Assert-True ($scopeIds.Contains([int]$edge.FromNodeId) -and $scopeIds.Contains([int]$edge.ToNodeId)) "作用域【$Name】存在悬空连线。"
    }
    foreach ($node in $Scope.NodeInfos | Where-Object NodeType -eq 'CompositeModule') {
        Assert-Scope (Get-NodeParameter $node) $node.NodeName
    }
}
foreach ($process in $migrated.ProcessInfos) { Assert-Scope $process $process.ProcessName }
Assert-True ($nodeTotal -eq 78) '迁移后递归节点总数不是78。'
$sourceIds = @($source.ProcessInfos.NodeInfos.ID | Sort-Object)
$removedIds = @($sourceIds | Where-Object { !$allIds.Contains([int]$_) })
Assert-True (($removedIds -join ',') -eq '73,155,186,187,188,189,221,222') '删除的节点不全是预期编排/共享节点。'

Write-Host "中心端子最终组合模块迁移结构检查通过：$checks 项断言。"
