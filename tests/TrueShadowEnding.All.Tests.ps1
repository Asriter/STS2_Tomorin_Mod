param(
    [Parameter(Mandatory = $true)][string]$PackPath,
    [Parameter(Mandatory = $true)][string]$OutputPath,
    [string]$GodotPath,
    [switch]$IncludeBuildAndPublish
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$main = Join-Path $repo 'STS2_Tomorin_Mod.csproj'
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Force -Path $OutputPath | Out-Null
$results = [System.Collections.Generic.List[object]]::new()

# 读取配置属性并拒绝把 MSBuild 失败文本作为路径。
function Get-ConfiguredProperty([string]$Name) {
    $lines = @(& dotnet msbuild $main -nologo "-getProperty:$Name")
    if ($LASTEXITCODE -ne 0) { throw "配置属性读取失败：$Name" }
    return ($lines -join '').Trim()
}

# 串行执行一个真实入口，记录原样参数、退出码与有效结果标记；失败后继续收集其余入口。
function Invoke-Verification([string]$Name, [string]$Program, [string[]]$Arguments, [string]$Marker, [string]$RejectPattern = '') {
    $log = Join-Path $OutputPath ($Name + '.log')
    $started = [DateTimeOffset]::Now
    $exitCode = -1
    $failure = $null
    try {
        $stdout = Join-Path $OutputPath ($Name + '.stdout.log')
        $stderr = Join-Path $OutputPath ($Name + '.stderr.log')
        $quoted = @($Arguments | ForEach-Object { '"' + $_.Replace('"','\"') + '"' })
        $resolvedProgram = (Get-Command $Program -ErrorAction Stop).Source
        $process = Start-Process -FilePath $resolvedProgram -ArgumentList $quoted -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
        $null = $process.Handle
        $deadline = [DateTimeOffset]::Now.AddMinutes(15)
        while (-not $process.WaitForExit(1000)) {
            if ([DateTimeOffset]::Now -gt $deadline) {
                Stop-Process -Id $process.Id -Force
                throw "$Name 超过入口超时限制。"
            }
        }
        $process.WaitForExit()
        $exitCode = $process.ExitCode
        $nativeLogIndex = [Array]::IndexOf($Arguments, '--log-file')
        $logs = @($stdout,$stderr)
        if ($nativeLogIndex -ge 0) { $logs += $Arguments[$nativeLogIndex + 1] }
        @($logs | ForEach-Object { if (Test-Path -LiteralPath $_) { Get-Content -LiteralPath $_ } }) |
            Set-Content -LiteralPath $log -Encoding utf8
    }
    catch { $failure = $_.Exception.Message; Add-Content -LiteralPath $log -Value $failure -Encoding utf8 }
    $matches = @()
    if (Test-Path -LiteralPath $log) {
        $matches = @(Select-String -LiteralPath $log -Pattern $Marker | ForEach-Object { $_.Line })
    }
    if ($RejectPattern -and (Select-String -LiteralPath $log -Pattern $RejectPattern -Quiet)) {
        $failure = '日志包含工具级错误，顶层退出码不能视为成功。'
    }
    $passed = $exitCode -eq 0 -and $matches.Count -gt 0 -and -not $failure
    $results.Add([pscustomobject]@{
        name = $Name; program = $Program; arguments = $Arguments; exitCode = $exitCode
        passed = $passed; evidence = $matches; failure = $failure; log = $log
        started = $started.ToString('o'); elapsedSeconds = ([DateTimeOffset]::Now - $started).TotalSeconds
    })
    $results | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $OutputPath 'results.json') -Encoding utf8
    Write-Output "$Name exit=$exitCode passed=$passed log=$log"
}

$gameData = Get-ConfiguredProperty 'Sts2DataDir'
if (-not $GodotPath) { $GodotPath = Get-ConfiguredProperty 'GodotPath' }
if (-not (Test-Path -LiteralPath $GodotPath)) { throw "Godot 不存在：$GodotPath" }
Push-Location $repo
try {
    if ($IncludeBuildAndPublish) {
        Invoke-Verification 'build' 'dotnet' @('build', $main) 'STS2_Tomorin_Mod ->'
        Invoke-Verification 'publish' 'dotnet' @('publish', $main) 'STS2_Tomorin_Mod ->' 'ERROR:|Exception:|Godot.*(?:code|代码|退出).*-[1-9]|exited.*code [1-9]'
    }
    # 包不是可省略项：后续探针必须真正挂载交付产物。
    if (-not (Test-Path -LiteralPath $PackPath)) { throw "待核验发布包不存在：$PackPath" }
    $PackPath = (Resolve-Path -LiteralPath $PackPath).Path
    foreach ($name in @('BandBossRelicRewards','BandMemberEncounter','CardIntent','FateGuidance','FeedTheCat',
        'FixedFirstEvent','GiraffeAncient','RaanaBossBehavior','ScreenBreak','SoyoTaskPowerBehavior','Stage',
        'StageDeviceEnchantments','StageSupplyEvent','TurnDialogue','TurnDialogue.Godot')) {
        $arguments = @('-NoProfile','-File',(Join-Path $PSScriptRoot ($name + '.Tests.ps1')))
        if ($name -in @('ScreenBreak','TurnDialogue.Godot')) { $arguments += @('-GodotPath',$GodotPath) }
        Invoke-Verification ('ps-' + $name) 'pwsh' $arguments 'checks passed|contracts passed|检查通过|PASS|测试运行成功|Test Run Successful|通过!|Passed!'
    }
    Invoke-Verification 'ps-TurnDialogue-Release' 'pwsh' @('-NoProfile','-File',(Join-Path $PSScriptRoot 'TurnDialogue.Tests.ps1'),'-Configuration','Release') '测试运行成功|Test Run Successful|通过!|Passed!'
    # 包装器已覆盖 BandMember、CardIntent、CardIntentModelDb、Dialogue，避免重复运行相同项目。
    foreach ($name in @('AllKillRhythmHarness','AnonDeathHarness','DolorisPassiveHarness','EnemyMaxDamageReceivedHarness','FeedTheCatHarness',
        'OblivionisDeathHarness','StageHarness','TrueShadowStoryHarness')) {
        Invoke-Verification ('xunit-' + $name) 'dotnet' @('test',(Join-Path $PSScriptRoot "$name/$name.csproj"),
            "-p:Sts2DataDir=$gameData",'--logger','console;verbosity=normal') '测试运行成功|Test Run Successful|通过!|Passed!'
    }
    Invoke-Verification 'playlist' 'dotnet' @('run','--project',(Join-Path $PSScriptRoot 'CharacterPlaylistHarness/CharacterPlaylistHarness.csproj'),"-p:Sts2DataDir=$gameData") 'All .* playlist integration checks passed'
    Invoke-Verification 'transition-godot' 'pwsh' @('-NoProfile','-File',(Join-Path $PSScriptRoot 'TrueShadowTransition.Godot.Tests.ps1'),
        '-GodotPath',$GodotPath,'-OutputPath',(Join-Path $OutputPath 'transition-godot')) 'TRUE_SHADOW_TRANSITION_GODOT_PASS'
    foreach ($pack in @($false,$true)) {
        $label = if ($pack) { 'pck' } else { 'source' }
        $arguments = @('-NoProfile','-File',(Join-Path $PSScriptRoot 'TrueShadowResources.Godot.Tests.ps1'),
            '-GodotPath',$GodotPath,'-OutputPath',(Join-Path $OutputPath ('resources-' + $label)))
        if ($pack) { $arguments += @('-PackPath',$PackPath) }
        Invoke-Verification ('resources-' + $label) 'pwsh' $arguments 'TRUE_SHADOW_RESOURCES_GODOT_PASS'
    }
    $playlistResource = Join-Path $PSScriptRoot 'CharacterPlaylistHarness/ResourceCheck'
    Invoke-Verification 'playlist-pck' $GodotPath @('--headless','--path',$playlistResource,'--script',(Join-Path $playlistResource 'verify.gd'),
        '--audio-driver','Dummy','--log-file',(Join-Path $OutputPath 'playlist-pck-godot.log'),'--',$PackPath) 'BGM_PCK_OK'
    $dialogueResource = Join-Path $PSScriptRoot 'DialogueGodotHarness'
    Invoke-Verification 'dialogue-pck' $GodotPath @('--headless','--path',$dialogueResource,'--script',(Join-Path $dialogueResource 'VerifyDemoPack.gd'),
        '--log-file',(Join-Path $OutputPath 'dialogue-pck-godot.log'),'--',$PackPath,$repo) 'TURN_DIALOGUE_DEMO_PCK_PASS'
}
finally { Pop-Location }
$failed = @($results | Where-Object { -not $_.passed })
if ($failed.Count -gt 0) {
    $failed | Select-Object name,exitCode,log | Format-Table | Out-String | Write-Output
    throw "全量验证存在失败入口，详见 $OutputPath/results.json"
}
Write-Output "TRUE_SHADOW_ENDING_ALL_TESTS_PASS entries=$($results.Count); manual-game-validation=separate"
