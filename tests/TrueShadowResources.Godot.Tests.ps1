param(
    [string]$GodotPath,
    [string]$PackPath,
    [Parameter(Mandatory = $true)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$stageName = if ($PackPath) { 'true-shadow-resource-pack-runtime' } else { 'true-shadow-resource-runtime' }
$stage = Join-Path $PSScriptRoot (Join-Path '.artifacts' $stageName)
New-Item -ItemType Directory -Force -Path $stage, $OutputPath | Out-Null
if ($PackPath) {
    if (Test-Path -LiteralPath (Join-Path $stage 'STS2_Tomorin_Mod')) {
        throw '包检查目录含生产源资源，拒绝可能发生源回退的验证。'
    }
    $imported = Join-Path $stage '.godot/imported'
    if ((Test-Path -LiteralPath $imported) -and @(Get-ChildItem -LiteralPath $imported -File).Count -gt 0) {
        throw '包检查目录含源导入缓存，拒绝可能掩盖资源遗漏的验证。'
    }
}
if (-not $GodotPath) {
    $value = @(& dotnet msbuild (Join-Path $repo 'STS2_Tomorin_Mod.csproj') -nologo -getProperty:GodotPath)
    if ($LASTEXITCODE -ne 0) { throw '无法读取配置的 Spine Godot。' }
    $GodotPath = ($value -join '').Trim()
}

# 原样复制真实源文件及相邻 UID；不修改场景绑定或构造占位类型。
function Copy-Resource([string]$Relative) {
    $destination = Join-Path $stage $Relative
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
    Copy-Item -LiteralPath (Join-Path $repo $Relative) -Destination $destination -Force
    $uid = (Join-Path $repo $Relative) + '.uid'
    if (Test-Path -LiteralPath $uid) { Copy-Item -LiteralPath $uid -Destination ($destination + '.uid') -Force }
}

# 记录工具退出码并拒绝把原生异常退出或错误文本视为通过。
function Invoke-ResourceTool([string]$Name, [string[]]$Arguments, [string]$Marker = '') {
    $log = Join-Path $OutputPath ($Name + '.log')
    $stdout = Join-Path $OutputPath ($Name + '.stdout.log')
    $stderr = Join-Path $OutputPath ($Name + '.stderr.log')
    $quoted = @($Arguments | ForEach-Object { '"' + $_.Replace('"','\"') + '"' })
    $process = Start-Process -FilePath $GodotPath -ArgumentList $quoted -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    $null = $process.Handle
    $deadline = [DateTimeOffset]::Now.AddMinutes(5)
    while (-not $process.WaitForExit(1000)) {
        if ([DateTimeOffset]::Now -gt $deadline) {
            Stop-Process -Id $process.Id -Force
            throw "$Name 资源工具超时。"
        }
    }
    $process.WaitForExit()
    $code = $process.ExitCode
    $nativeLogIndex = [Array]::IndexOf($Arguments, '--log-file')
    $logs = @($stdout,$stderr)
    if ($nativeLogIndex -ge 0) { $logs += $Arguments[$nativeLogIndex + 1] }
    $combined = @($logs | ForEach-Object { if (Test-Path -LiteralPath $_) { Get-Content -LiteralPath $_ } })
    $combined | Set-Content -LiteralPath $log -Encoding utf8
    $combined | Write-Output
    [pscustomobject]@{ program=$GodotPath; arguments=$Arguments; exitCode=$code; log=$log } |
        ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $OutputPath ($Name + '.command.json')) -Encoding utf8
    if ($code -ne 0) { throw "$Name 原生退出码：$code" }
    if (Select-String -LiteralPath $log -Pattern 'ERROR:|SCRIPT ERROR:' -Quiet) { throw "$Name 包含资源加载或脚本错误。" }
    if ($Marker -and -not (Select-String -LiteralPath $log -Pattern $Marker -Quiet)) { throw "$Name 缺少有效完成标记。" }
    Write-Output "$Name exit=$code marker=$Marker"
}

# 干净测试项目不加载根工程 Fmod autoload、编辑器插件或重复外部 Spine 扩展。
[System.IO.File]::WriteAllText((Join-Path $stage 'project.godot'), @'
config_version=5
[application]
config/name="True Shadow Native Resource Verification"
[rendering]
renderer/rendering_method="gl_compatibility"
'@, [System.Text.UTF8Encoding]::new($false))
# 包模式只保留探针与本体脚本路径；生产资源只能来自实际挂载的 PCK。
if (-not $PackPath) {
    foreach ($folder in @('characters/tomorin','enemies/Anon','enemies/Taki','enemies/Soyo','enemies/Raana','enemies/ShadowTomorin')) {
        $relative = 'STS2_Tomorin_Mod/spine/' + $folder
        $destination = Join-Path $stage $relative
        New-Item -ItemType Directory -Force -Path $destination | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $repo $relative) -File | Copy-Item -Destination $destination -Force
    }
    foreach ($scene in @('tomorin.tscn','enemies/anon_boss.tscn','enemies/taki_boss.tscn','enemies/soyo_boss.tscn',
        'enemies/raana_boss.tscn','enemies/ShadowTomorin.tscn','enemies/TrueShadowTomorin.tscn')) {
        Copy-Resource ('STS2_Tomorin_Mod/scenes/creature_visuals/' + $scene)
    }
    foreach ($language in @('eng','zhs')) {
        foreach ($table in @('monsters','powers')) { Copy-Resource "STS2_Tomorin_Mod/localization/$language/$table.json" }
    }
}
Copy-Resource 'src/Core/Nodes/Combat/NCreatureVisuals.cs'
Copy-Resource 'tests/SpineResources.Verify.gd'
Copy-Resource 'tests/SpinePackResources.Verify.gd'
Copy-Resource 'tests/TrueShadowEntrance.Verify.gd'
$importArguments = @('--headless','--editor','--import','--path',$stage,'--quit',
    '--log-file',(Join-Path $OutputPath 'import-godot.log'))
Invoke-ResourceTool 'import' $importArguments
$spineProbe = if ($PackPath) {
    @{Name='spine'; Script='SpinePackResources.Verify.gd'; Marker='SPINE_PACK_RESOURCE_VERIFICATION'}
} else {
    @{Name='spine'; Script='SpineResources.Verify.gd'; Marker='SPINE_RESOURCE_VERIFICATION'}
}
foreach ($probe in @(
    $spineProbe,
    @{Name='entrance'; Script='TrueShadowEntrance.Verify.gd'; Marker='TRUE_SHADOW_ENTRANCE_RESOURCE_PASS'})) {
    $arguments = @('--headless','--path',$stage,'--script',('tests/' + $probe.Script),
        '--log-file',(Join-Path $OutputPath ($probe.Name + '-godot.log')))
    if ($PackPath) {
        if (-not (Test-Path -LiteralPath $PackPath)) { throw "实际 PCK 不存在：$PackPath" }
        $arguments += @('--',('--pack=' + (Resolve-Path -LiteralPath $PackPath).Path),("--source-root=$repo"))
    }
    Invoke-ResourceTool $probe.Name $arguments $probe.Marker
}
Write-Output 'TRUE_SHADOW_RESOURCES_GODOT_PASS boundary=PackedScene-state/native-Spine; CSharp-root-instantiation=separate'
