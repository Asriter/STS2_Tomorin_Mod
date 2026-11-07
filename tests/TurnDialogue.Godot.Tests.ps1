param(
    [string]$GodotPath,
    [int]$TimeoutMilliseconds = 60000
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$harness = Join-Path $PSScriptRoot 'DialogueGodotHarness'
$output = Join-Path $repo '.godot/mono/temp/DialogueValidation/final'

New-Item -ItemType Directory -Force -Path $output | Out-Null
$mainProject = Join-Path $repo 'STS2_Tomorin_Mod.csproj'
$dataOutput = & dotnet msbuild $mainProject -nologo -getProperty:Sts2DataDir
$dataExitCode = $LASTEXITCODE
$sts2DataDir = ($dataOutput -join '').Trim()
if ($dataExitCode -ne 0 -or [string]::IsNullOrWhiteSpace($sts2DataDir)) {
    throw '无法取得 MSBuild 属性 Sts2DataDir。'
}

$harmonyLog = Join-Path $output 'DialogueHarmonyHarness.log'
& dotnet run --project (Join-Path $PSScriptRoot 'DialogueHarmonyHarness/DialogueHarmonyHarness.csproj') `
    "-p:Sts2DataDir=$sts2DataDir" *> $harmonyLog
$harmonyExitCode = $LASTEXITCODE
if ($harmonyExitCode -ne 0) {
    throw ('DialogueHarmonyHarness 失败，退出码 ' + $harmonyExitCode + ': ' +
        ((Get-Content -LiteralPath $harmonyLog -Tail 30) -join [Environment]::NewLine))
}
if (-not (Select-String -LiteralPath $harmonyLog -Pattern 'TURN_DIALOGUE_HARMONY_PASS' -Quiet)) {
    throw "DialogueHarmonyHarness 未输出 TURN_DIALOGUE_HARMONY_PASS。`n$(Get-Content -LiteralPath $harmonyLog -Tail 30)"
}
Write-Output "DialogueHarmonyHarness exit=$harmonyExitCode marker=TURN_DIALOGUE_HARMONY_PASS"

if ([string]::IsNullOrWhiteSpace($GodotPath)) {
    $godotOutput = & dotnet msbuild $mainProject -nologo -getProperty:GodotPath
    $godotExitCode = $LASTEXITCODE
    $GodotPath = ($godotOutput -join '').Trim()
    if ($godotExitCode -ne 0 -or [string]::IsNullOrWhiteSpace($GodotPath)) {
        throw 'Unable to read MSBuild property: GodotPath'
    }
}
if (-not (Test-Path -LiteralPath $GodotPath)) { throw "找不到 Godot 可执行文件：$GodotPath" }
$buildLog = Join-Path $output 'build.log'
& dotnet build (Join-Path $harness 'DialogueGodotHarness.csproj') `
    -v:minimal *> $buildLog
$buildCode = $LASTEXITCODE
if ($buildCode -ne 0) {
    throw ('DialogueGodotHarness build failed: ' + ((Get-Content $buildLog -Tail 35) -join [Environment]::NewLine))
}

$stdout = Join-Path $output 'stdout.log'
$stderr = Join-Path $output 'stderr.log'
$godotLog = Join-Path $output 'godot.log'
$arguments = @(
    '--path', ('"' + $harness + '"'),
    '--rendering-method', 'gl_compatibility',
    '--rendering-driver', 'opengl3',
    '--audio-driver', 'Dummy',
    '--position', '-32000,-32000',
    '--log-file', ('"' + $godotLog + '"')
)
$process = Start-Process -FilePath $GodotPath -ArgumentList $arguments -WindowStyle Hidden -PassThru `
    -RedirectStandardOutput $stdout -RedirectStandardError $stderr
try {
    # 等待真实渲染器与输入探针退出，超时只终止本次隔离 Godot 进程。
    $null = $process.Handle
    if (-not $process.WaitForExit($TimeoutMilliseconds)) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        throw "Godot 剧情探针超过超时限制：$TimeoutMilliseconds ms"
    }
    $process.WaitForExit()
    Get-Content -LiteralPath $stdout -ErrorAction SilentlyContinue
    Get-Content -LiteralPath $stderr -ErrorAction SilentlyContinue
    if ($process.ExitCode -ne 0) {
        throw ('Godot dialogue probe failed: ' + ((Get-Content $godotLog -Tail 35) -join [Environment]::NewLine))
    }
    if (-not (Select-String -LiteralPath $stdout -Pattern 'TURN_DIALOGUE_GODOT_UI_PASS' -Quiet)) {
        throw "Godot 未输出 TURN_DIALOGUE_GODOT_UI_PASS。`n$(Get-Content -LiteralPath $godotLog -Tail 35)"
    }
    Write-Output "Godot UI probe exit=$($process.ExitCode) marker=TURN_DIALOGUE_GODOT_UI_PASS"
}
finally {
    if ($null -ne $process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        $process.WaitForExit()
    }
}
