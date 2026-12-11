param(
    [string]$ExecutablePath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'bin\x64\Release\机器视觉AI检测系统V1.0.exe')
)

$ErrorActionPreference = 'Stop'

# 用真实程序集验证复用键和引用生命周期；注入空会话避免启动现场模型和相机。
$assembly = [Reflection.Assembly]::LoadFrom($ExecutablePath)
$clientType = $assembly.GetType('TDJS_Vision.Node._3_Detection.TDAI.Yolo8.YoloIsolatedWorkerClient', $true)
$modelType = $assembly.GetType('TDJS_Vision.Node._3_Detection.TDAI.ModelType', $true)
$deviceType = $assembly.GetType('TDJS_Vision.Node._3_Detection.TDAI.DeviceType', $true)
$flags = [Reflection.BindingFlags]'NonPublic,Public,Static,Instance'
$buildKey = $clientType.GetMethod('BuildPoolKey', $flags)
$open = $clientType.GetMethod('Open', $flags)
$registry = $clientType.GetField('SharedWorkers', $flags).GetValue($null)
$poolKeyField = $clientType.GetField('poolKey', $flags)
$referenceField = $clientType.GetField('referenceCount', $flags)
$disposedField = $clientType.GetField('disposed', $flags)
$det = [Enum]::Parse($modelType, 'DET')
$seg = [Enum]::Parse($modelType, 'SEG')
$cpu = [Enum]::Parse($deviceType, 'CPU')
$modelPath = Join-Path $env:TEMP 'tdjs-pool-test.engine'
$classes = [string[]]@('一类', '二类')

function Get-PoolKey {
    param($Kind, [int]$Size, [string[]]$Names)
    $arguments = [object[]]::new(6)
    $arguments[0] = $modelPath
    $arguments[1] = $Kind
    $arguments[2] = $cpu
    $arguments[3] = $Names
    $arguments[4] = $Size
    $arguments[5] = 0
    for ($index = 0; $index -lt $arguments.Length; $index++) {
        $arguments[$index] = $arguments[$index].PSObject.BaseObject
    }
    return $buildKey.Invoke($null, $arguments)
}

$key = Get-PoolKey $det 640 $classes

if ($key -eq (Get-PoolKey $seg 640 $classes) -or
    $key -eq (Get-PoolKey $det 320 $classes) -or
    $key -eq (Get-PoolKey $det 640 ([string[]]@('另一类')))) {
    throw '不同模型类型、输入尺寸或类别配置错误地复用了同一个worker。'
}

$session = [Activator]::CreateInstance($clientType, $true)
$poolKeyField.SetValue($session, $key)
$referenceField.SetValue($session, 1)
$registry.Add($key, $session)
try {
    $openArgs = [object[]]::new(8)
    $openArgs[0] = $modelPath
    $openArgs[1] = $det
    $openArgs[2] = $cpu
    $openArgs[3] = $classes
    $openArgs[4] = 640
    $openArgs[5] = [single]0.2
    $openArgs[6] = [single]0.5
    $openArgs[7] = 0
    for ($index = 0; $index -lt $openArgs.Length; $index++) {
        $openArgs[$index] = $openArgs[$index].PSObject.BaseObject
    }
    $first = $open.Invoke($null, $openArgs)
    $openArgs[5] = [single]0.8
    $openArgs[6] = [single]0.7
    $second = $open.Invoke($null, $openArgs)
    if (-not [object]::ReferenceEquals($session, $first) -or
        -not [object]::ReferenceEquals($first, $second) -or
        $referenceField.GetValue($session) -ne 3) {
        throw '同模型不同阈值的节点没有复用worker并正确增加引用。'
    }

    $first.Dispose()
    $second.Dispose()
    if ($disposedField.GetValue($session) -or $referenceField.GetValue($session) -ne 1 -or
        -not $registry.ContainsKey($key)) {
        throw '一个节点释放时错误地关闭了其他节点仍在使用的worker。'
    }

    $session.Dispose()
    if (-not $disposedField.GetValue($session) -or $registry.ContainsKey($key)) {
        throw '最后一个节点释放后worker未从共享注册表移除。'
    }
}
finally {
    if ($registry.ContainsKey($key)) { [void]$registry.Remove($key) }
}

Write-Host 'YOLO共享worker复用与释放测试通过。'
