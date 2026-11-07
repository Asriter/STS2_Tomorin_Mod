param([string]$GodotPath, [string]$ModPack, [int]$TimeoutMilliseconds = 45000)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'STS2_Tomorin_Mod.csproj'
$harness = Join-Path $PSScriptRoot 'CompanionGodotHarness'
$output = Join-Path $repo '.godot/mono/temp/CompanionValidation'
New-Item -ItemType Directory -Force -Path $output | Out-Null

function Get-ProjectProperty([string]$name) {
    $value = & dotnet msbuild $project -nologo "-getProperty:$name"
    if ($LASTEXITCODE -ne 0) { throw "Unable to read $name" }
    return ($value -join '').Trim()
}
$data = Get-ProjectProperty 'Sts2DataDir'
if (-not $GodotPath) { $GodotPath = Get-ProjectProperty 'GodotPath' }
if (-not $ModPack) { $ModPack = Join-Path (Get-ProjectProperty 'ModsPath') 'STS2_Tomorin_Mod/STS2_Tomorin_Mod.pck' }
if (-not (Test-Path -LiteralPath $ModPack)) { throw "Publish the mod first: missing $ModPack" }

$buildLog = Join-Path $output 'build.log'
& dotnet build (Join-Path $harness 'CompanionGodotHarness.csproj') "-p:Sts2DataDir=$data" -v:minimal *> $buildLog
if ($LASTEXITCODE -ne 0) { throw ((Get-Content $buildLog -Tail 35) -join [Environment]::NewLine) }
$stdout = Join-Path $output 'stdout.log'
$stderr = Join-Path $output 'stderr.log'
$process = Start-Process -FilePath $GodotPath -ArgumentList @(
    '--headless', '--path', ('"' + $harness + '"'), '--audio-driver', 'Dummy',
    '--log-file', ('"' + (Join-Path $output 'godot.log') + '"'), '--', ('"' + $ModPack + '"')
) -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
try {
    $null = $process.Handle
    if (-not $process.WaitForExit($TimeoutMilliseconds)) { throw 'Companion Godot probe timed out.' }
    $process.WaitForExit()
    Get-Content -LiteralPath $stdout
    Get-Content -LiteralPath $stderr
    if ($process.ExitCode -ne 0 -or -not (Select-String -LiteralPath $stdout -Pattern 'COMPANION_GODOT_PASS' -Quiet) -or
        (Select-String -LiteralPath $stdout,$stderr -Pattern '(?m)^(?:SCRIPT )?ERROR:' -Quiet)) {
        throw "Companion probe failed. Logs: $output"
    }
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit() }
    $process.Dispose()
}
