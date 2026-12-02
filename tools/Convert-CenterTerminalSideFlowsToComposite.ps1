# 将中心端子正面与左右侧面检测收口为两个完整组合模块；只输出新文件。
param(
    [Parameter(Mandatory = $true)][string]$SourcePath,
    [Parameter(Mandatory = $true)][string]$DestinationPath
)

$ErrorActionPreference = 'Stop'
$sourceFull = (Resolve-Path -LiteralPath $SourcePath).Path
$destinationFull = [IO.Path]::GetFullPath($DestinationPath)
if ($sourceFull -eq $destinationFull -or (Test-Path -LiteralPath $destinationFull)) {
    throw '目标必须是尚不存在的新方案文件。'
}

$sourceHash = (Get-FileHash -LiteralPath $sourceFull -Algorithm SHA256).Hash
$sourceJson = Get-Content -LiteralPath $sourceFull -Raw -Encoding UTF8
$scheme = $sourceJson | ConvertFrom-Json -AsHashtable
$original = $sourceJson | ConvertFrom-Json -AsHashtable
$moduleParameterType = 'TDJS_Vision.Node._6_LogicTool.CompositeModule.NodeParamCompositeModule'
$moduleInputText = '2147483647.模块输入'
$moduleInputName = '输入图像'
$imageTypeName = 'TDJS_Vision.Node._1_Acquisition.ImageSource.OutputImage'

# 获取节点参数的多态包装内容。
function Get-NodeParameter($Node) {
    if ($null -eq $Node.NodeParam -or $Node.NodeParam.Count -ne 1) {
        throw "节点 $($Node.ID) 参数包装异常。"
    }
    return @($Node.NodeParam.Values)[0]
}

# 按名称取得唯一顶层流程，防止同名或缺失时改错方案。
function Get-UniqueProcess([string]$Name) {
    $matches = @($scheme.ProcessInfos | Where-Object ProcessName -eq $Name)
    if ($matches.Count -ne 1) {
        throw "流程【${Name}】数量不是1，已停止迁移。"
    }
    return $matches[0]
}

# 按编号取得唯一节点，并在方案结构不符合现场基线时立即停止。
function Get-UniqueNode($Process, [int]$Id, [string]$ExpectedType = '') {
    $nodes = @($Process.NodeInfos | Where-Object ID -eq $Id)
    if ($nodes.Count -ne 1 -or ($ExpectedType -and $nodes[0].NodeType -ne $ExpectedType)) {
        throw "流程【$($Process.ProcessName)】节点${Id}不存在、重复或类型不符。"
    }
    return $nodes[0]
}

# 递归替换节点参数中的图像来源文本，避免只改Text1而遗漏存图等复合订阅字段。
function Set-ParameterTextReference($Value, [string[]]$OldValues, [string]$NewValue) {
    if ($null -eq $Value) { return }
    if ($Value -is [Collections.IDictionary]) {
        foreach ($key in @($Value.Keys)) {
            $child = $Value[$key]
            if ($child -is [string] -and $child -in $OldValues) {
                $Value[$key] = $NewValue
                # NodeSubscription系列参数以“*Text1/*Text2”成对保存来源和输出名。
                # 来源切换到模块输入时，结果名也必须从“输出图像”改为端口名。
                $keyText = [string]$key
                if ($keyText.EndsWith('Text1', [StringComparison]::Ordinal)) {
                    $resultKey = $keyText.Substring(0, $keyText.Length - 1) + '2'
                    if ($Value.Contains($resultKey)) {
                        $Value[$resultKey] = $moduleInputName
                    }
                }
            }
            else {
                Set-ParameterTextReference $child $OldValues $NewValue
            }
        }
        return
    }
    if ($Value -is [Collections.IList]) {
        for ($index = 0; $index -lt $Value.Count; $index++) {
            $child = $Value[$index]
            if ($child -is [string] -and $child -in $OldValues) {
                $Value[$index] = $NewValue
            }
            else {
                Set-ParameterTextReference $child $OldValues $NewValue
            }
        }
    }
}

# 创建由20号图像源直接供图且无外部输出的组合模块参数。
function New-CompositeParameter(
    [string]$ModuleName,
    [int]$SourceProcessId,
    [string]$SourceProcessName,
    $Nodes,
    $Connections) {
    return [ordered]@{
        ModuleName = $ModuleName
        SourceProcessId = $SourceProcessId
        SourceProcessName = $SourceProcessName
        HasCanvasGraph = $true
        NodeInfos = @($Nodes)
        ConnectionInfos = @($Connections)
        InputPorts = @([ordered]@{
            Name = $moduleInputName
            ValueType = 4
            DefaultValue = $null
            Note = '中心端子20号图像源'
        })
        UsesDirectInputs = $true
        UsesDirectOutputs = $true
        ContinueDownstreamOnFailure = $false
        InputBindings = @([ordered]@{
            PortName = $moduleInputName
            ValueType = 4
            SourceMode = 1
            ConstantText = $null
            SourceNodeId = 20
            SourceNodeText = '20.图像源'
            PropertyPath = 'OutputImage'
            PropertyDisplayName = '输出图像'
            ValueTypeName = $imageTypeName
            Note = $null
        })
        OutputPorts = @()
    }
}

# 将已删除的编排节点原位改造成组合模块，保留稳定编号并显式设置画布位置。
function Set-CompositeNode($Node, [string]$Name, $Parameter, [int]$X, [int]$Y) {
    $Node.NodeType = 'CompositeModule'
    $Node.NodeName = $Name
    $Node.Notes = '无备注'
    $Node.Active = $true
    $Node.OutputLog = $true
    $Node.Selected = $false
    $Node.HasCanvasLayout = $true
    $Node.CanvasX = $X
    $Node.CanvasY = $Y
    $Node.CanvasWidth = 240
    $Node.CanvasHeight = 64
    $Node.IsStartNode = $false
    $Node.NodeParam = @{ $moduleParameterType = $Parameter }
}

# 创建组合模块内部连线，使用标准分支名称并避免复用旧流程之外的悬空ID。
function New-Connection([int]$From, [int]$To, [string]$FromAnchor = 'Bottom', [string]$Branch = 'Default') {
    return [ordered]@{
        ID = [Guid]::NewGuid().ToString('N')
        FromNodeId = $From
        ToNodeId = $To
        FromAnchor = $FromAnchor
        ToAnchor = 'Top'
        Branch = $Branch
    }
}

# 校验一个画布作用域内所有节点矩形互不相交。
function Test-NoNodeOverlap($Scope, [string]$ScopeName) {
    $nodes = @($Scope.NodeInfos | Where-Object HasCanvasLayout)
    for ($leftIndex = 0; $leftIndex -lt $nodes.Count; $leftIndex++) {
        $left = $nodes[$leftIndex]
        for ($rightIndex = $leftIndex + 1; $rightIndex -lt $nodes.Count; $rightIndex++) {
            $right = $nodes[$rightIndex]
            $overlap = $left.CanvasX -lt ($right.CanvasX + $right.CanvasWidth) -and
                ($left.CanvasX + $left.CanvasWidth) -gt $right.CanvasX -and
                $left.CanvasY -lt ($right.CanvasY + $right.CanvasHeight) -and
                ($left.CanvasY + $left.CanvasHeight) -gt $right.CanvasY
            if ($overlap) {
                throw "作用域【${ScopeName}】节点$($left.ID)与$($right.ID)画布矩形重叠。"
            }
        }
    }
}

$main = Get-UniqueProcess '中心端子正面检测'
$concentricity = Get-UniqueProcess '同心度检测'
$left = Get-UniqueProcess '中心端子侧面左检测'
$right = Get-UniqueProcess '中心端子侧面右检测'

# 正面业务节点包含检测、显示、存图及正面结果脉冲，不把20/2/4号顶层节点收入模块。
$frontIds = @(6, 8, 10, 11, 13, 14, 15, 22, 23, 24, 25, 26, 27, 28, 29,
    30, 31, 32, 33, 34, 35, 39, 40, 123, 124, 126, 143, 151, 269)
$frontNodes = @($main.NodeInfos | Where-Object ID -in $frontIds)
if ($frontNodes.Count -ne $frontIds.Count) { throw '正面组合模块业务节点不完整。' }
foreach ($node in $frontNodes) {
    Set-ParameterTextReference $node.NodeParam @('20.图像源') $moduleInputText
}
$frontEdges = @($main.ConnectionInfos | Where-Object {
    $_.FromNodeId -in $frontIds -and $_.ToNodeId -in $frontIds
})

# 侧面业务节点去掉两路共享图像源和两路共享结果写入；左右最终判断在模块内直接汇总。
$leftIds = @(77, 80, 103, 133, 135, 136, 139, 140, 144, 236, 254, 259)
$rightIds = @(157, 167, 175, 177, 178, 181)
$sideResultIds = @(223, 224, 225, 226, 227, 228, 229)
$leftNodes = @($left.NodeInfos | Where-Object ID -in $leftIds)
$rightNodes = @($right.NodeInfos | Where-Object ID -in $rightIds)
$sideResultNodes = @($main.NodeInfos | Where-Object ID -in $sideResultIds)
if ($leftNodes.Count -ne $leftIds.Count -or $rightNodes.Count -ne $rightIds.Count -or
    $sideResultNodes.Count -ne $sideResultIds.Count) {
    throw '侧面组合模块业务节点不完整。'
}
foreach ($node in $leftNodes) {
    Set-ParameterTextReference $node.NodeParam @('73.图像源') $moduleInputText
}
foreach ($node in $rightNodes) {
    Set-ParameterTextReference $node.NodeParam @('155.图像源') $moduleInputText
    # 原左右流程画布坐标重叠，右侧检测整体右移形成独立分区。
    $node.CanvasX = [int]$node.CanvasX + 1400
}

# 汇总及两路PLC脉冲放在左右检测下方，保证合并画布无节点重叠。
$sidePositions = @{
    229 = @(1500, 1600)
    226 = @(1200, 1750); 227 = @(1200, 1850); 228 = @(1200, 1950)
    223 = @(1800, 1750); 224 = @(1800, 1850); 225 = @(1800, 1950)
}
foreach ($node in $sideResultNodes) {
    $position = $sidePositions[[int]$node.ID]
    $node.CanvasX = $position[0]
    $node.CanvasY = $position[1]
}

$leftEdges = @($left.ConnectionInfos | Where-Object {
    $_.FromNodeId -in $leftIds -and $_.ToNodeId -in $leftIds
})
$rightEdges = @($right.ConnectionInfos | Where-Object {
    $_.FromNodeId -in $rightIds -and $_.ToNodeId -in $rightIds
})
$sideResultEdges = @($main.ConnectionInfos | Where-Object {
    $_.FromNodeId -in $sideResultIds -and $_.ToNodeId -in $sideResultIds
})
$sideEdges = @($leftEdges) + @($rightEdges) + @($sideResultEdges) + @(
    (New-Connection 103 229),
    (New-Connection 167 229)
)

# 229号汇总条件直接读取左右最终布尔结果，不再经过共享变量对象。
$summaryNode = @($sideResultNodes | Where-Object ID -eq 229)[0]
$summaryParameter = Get-NodeParameter $summaryNode
if ($summaryParameter.Conditions.Count -ne 2) { throw '229号侧面汇总条件数量不是2。' }
$summarySources = @(
    [ordered]@{ Id = 103; Text = '103.多条件判断' },
    [ordered]@{ Id = 167; Text = '167.多条件判断' }
)
for ($index = 0; $index -lt 2; $index++) {
    $condition = $summaryParameter.Conditions[$index]
    $condition.SourceNodeId = $summarySources[$index].Id
    $condition.SourceNodeText = $summarySources[$index].Text
    $condition.PropertyPath = 'ConditionResult'
    $condition.PropertyDisplayName = '条件结果'
    $condition.ValueTypeName = 'System.Boolean'
}

$frontModuleNode = Get-UniqueNode $main 75 'ProcessTrigger'
$sideModuleNode = Get-UniqueNode $main 74 'SharedVariable'
$frontParameter = New-CompositeParameter '组合模块_中心端子正面检测' $main.ID $main.ProcessName $frontNodes $frontEdges
$sideNodes = @($leftNodes) + @($rightNodes) + @($sideResultNodes)
$sideParameter = New-CompositeParameter '组合模块_中心端子侧面检测' $left.ID '中心端子侧面左右检测' $sideNodes $sideEdges
Set-CompositeNode $frontModuleNode '组合模块_中心端子正面检测' $frontParameter 800 457
Set-CompositeNode $sideModuleNode '组合模块_中心端子侧面检测' $sideParameter 303 457

# 顶层严格收口为5个节点和4条连线，两个组合模块均为叶节点。
$main.NodeInfos = @(
    (Get-UniqueNode $main 20 'ImageSource'),
    (Get-UniqueNode $main 2 'ModbusRead'),
    (Get-UniqueNode $main 4 'MultiCondition'),
    $sideModuleNode,
    $frontModuleNode
)
$imageToRead = @($main.ConnectionInfos | Where-Object { $_.FromNodeId -eq 20 -and $_.ToNodeId -eq 2 })
$readToJudge = @($main.ConnectionInfos | Where-Object { $_.FromNodeId -eq 2 -and $_.ToNodeId -eq 4 })
$falseEdge = @($main.ConnectionInfos | Where-Object { $_.FromNodeId -eq 4 -and $_.Branch -eq 'False' })
$trueEdge = @($main.ConnectionInfos | Where-Object { $_.FromNodeId -eq 4 -and $_.Branch -eq 'True' -and $_.ToNodeId -eq 126 })
if ($imageToRead.Count -ne 1 -or $readToJudge.Count -ne 1 -or $falseEdge.Count -ne 1 -or $trueEdge.Count -ne 1) {
    throw '中心端子顶层主链或True/False分支不符合迁移基线。'
}
$falseEdge[0].ToNodeId = 74
$trueEdge[0].ToNodeId = 75
$main.ConnectionInfos = @($imageToRead[0], $readToJudge[0], $falseEdge[0], $trueEdge[0])

# 删除已收入组合模块的两个被动侧面流程；编号高水位保持不变，防止后续新增编号冲突。
$scheme.ProcessInfos = @($scheme.ProcessInfos | Where-Object { $_.ID -notin @($left.ID, $right.ID) })

# 递归校验节点编号、连线端点、禁用的旧编排节点以及画布矩形。
$allIds = [Collections.Generic.HashSet[int]]::new()
$recursiveNodeCount = 0
$compositeCount = 0
function Test-Scope($Scope, [string]$ScopeName) {
    $scopeIds = [Collections.Generic.HashSet[int]]::new()
    foreach ($node in $Scope.NodeInfos) {
        if (!$scopeIds.Add([int]$node.ID) -or !$allIds.Add([int]$node.ID)) {
            throw "发现重复节点编号 $($node.ID)。"
        }
        $script:recursiveNodeCount++
        if ($node.NodeType -in @('SharedVariable', 'ProcessTrigger', 'WaitProcessComplete')) {
            throw "作用域【${ScopeName}】仍含旧编排节点 $($node.ID).$($node.NodeName)。"
        }
    }
    foreach ($edge in $Scope.ConnectionInfos) {
        if (!$scopeIds.Contains([int]$edge.FromNodeId) -or !$scopeIds.Contains([int]$edge.ToNodeId)) {
            throw "作用域【${ScopeName}】存在悬空连线。"
        }
    }
    Test-NoNodeOverlap $Scope $ScopeName
    foreach ($node in $Scope.NodeInfos | Where-Object NodeType -eq 'CompositeModule') {
        $script:compositeCount++
        $parameter = Get-NodeParameter $node
        Test-Scope $parameter $node.NodeName
    }
}
foreach ($process in $scheme.ProcessInfos) { Test-Scope $process $process.ProcessName }

if ($scheme.ProcessInfos.Count -ne 2 -or $main.NodeInfos.Count -ne 5 -or
    $main.ConnectionInfos.Count -ne 4 -or $compositeCount -ne 2 -or $recursiveNodeCount -ne 78) {
    throw '迁移后的流程、顶层节点、组合模块或递归节点数量不符合预期。'
}
if (($concentricity | ConvertTo-Json -Depth 100 -Compress) -cne
    ((@($original.ProcessInfos | Where-Object ID -eq $concentricity.ID)[0]) | ConvertTo-Json -Depth 100 -Compress)) {
    throw '同心度流程内容被意外修改。'
}

$json = $scheme | ConvertTo-Json -Depth 100
[IO.File]::WriteAllText($destinationFull, $json, [Text.UTF8Encoding]::new($false))
if ((Get-FileHash -LiteralPath $sourceFull -Algorithm SHA256).Hash -ne $sourceHash) {
    throw '转换过程中原方案发生变化。'
}

[pscustomobject]@{
    SourceHash = $sourceHash
    Output = $destinationFull
    TopLevelProcesses = $scheme.ProcessInfos.Count
    MainNodes = $main.NodeInfos.Count
    MainConnections = $main.ConnectionInfos.Count
    CompositeModules = $compositeCount
    RecursiveNodes = $recursiveNodeCount
    SideModuleId = 74
    FrontModuleId = 75
}
