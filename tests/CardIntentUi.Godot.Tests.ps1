param([string]$GodotPath, [string]$TemariDll)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$main = Join-Path $repo 'STS2_Tomorin_Mod.csproj'
$stage = Join-Path $PSScriptRoot '.artifacts/card-intent-ui-compat'
New-Item -ItemType Directory -Force -Path $stage | Out-Null

function Get-ProjectProperty([string]$name) {
    $value = @(& dotnet msbuild $main -nologo "-getProperty:$name")
    if ($LASTEXITCODE -ne 0) { throw "Cannot resolve $name" }
    return ($value -join '').Trim()
}
function Write-Source([string]$path, [string]$text) {
    [System.IO.File]::WriteAllText((Join-Path $stage $path), $text, [System.Text.UTF8Encoding]::new($false))
}

$gameData = Get-ProjectProperty 'Sts2DataDir'
if (-not $GodotPath) { $GodotPath = Get-ProjectProperty 'GodotPath' }
if (-not $TemariDll) { $TemariDll = Join-Path (Get-ProjectProperty 'Sts2Path') 'mods/STS2_Temari_Mod/STS2_Temari_Mod.dll' }
if (-not (Test-Path -LiteralPath $TemariDll)) { throw 'This coexistence regression requires the real Temari mod DLL.' }
$TemariDll = (Resolve-Path -LiteralPath $TemariDll).Path

# Compile and copy only to the local build output: never run PostBuildEvent or publish/deployment targets.
& dotnet msbuild $main -t:Compile,CopyFilesToOutputDirectory -nologo -v:quiet *> (Join-Path $stage 'mod-compile.log')
if ($LASTEXITCODE -ne 0) { throw "Mod compilation failed; see $stage/mod-compile.log" }
$modDll = Join-Path (Get-ProjectProperty 'TargetDir') 'STS2_Tomorin_Mod.dll'
$baseLibDll = Join-Path (Get-ProjectProperty 'Sts2Path') 'mods/BaseLib/BaseLib.dll'
$references = @{
    STS2_Tomorin_Mod = $modDll
    sts2 = Join-Path $gameData 'sts2.dll'
    '0Harmony' = Join-Path $gameData '0Harmony.dll'
    BaseLib = $baseLibDll
}
$referenceXml = ($references.GetEnumerator() | ForEach-Object {
    '<Reference Include="' + $_.Key + '"><HintPath>' + [System.Security.SecurityElement]::Escape($_.Value) + '</HintPath><Private>true</Private></Reference>'
}) -join "`n"
Write-Source '.gdignore' ''
Write-Source 'IntentUiProbe.csproj' @"
<Project Sdk="Godot.NET.Sdk/4.5.1">
  <PropertyGroup><TargetFramework>net9.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies></PropertyGroup>
  <ItemGroup>$referenceXml</ItemGroup>
</Project>
"@
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'CardIntentUiProbe.cs.testcs') -Destination (Join-Path $stage 'IntentUiProbe.cs')
Write-Source 'project.godot' @'
config_version=5
[application]
config/name="Card Intent Mod Coexistence Regression"
run/main_scene="res://probe.tscn"
[dotnet]
project/assembly_name="IntentUiProbe"
[rendering]
renderer/rendering_method="gl_compatibility"
'@
Write-Source 'probe.tscn' @'
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://IntentUiProbe.cs" id="1"]
[node name="Probe" type="Node"]
script = ExtResource("1")
'@
& dotnet build (Join-Path $stage 'IntentUiProbe.csproj') --nologo -v:quiet *> (Join-Path $stage 'probe-build.log')
if ($LASTEXITCODE -ne 0) { throw "Probe compilation failed; see $stage/probe-build.log" }

# Pin the isolated probe to .NET 9, which is supported by the game's Harmony runtime.
$installedRoot = Split-Path -Parent (Get-Command dotnet).Source
$runtimeVersion = Get-ChildItem -LiteralPath (Join-Path $installedRoot 'shared/Microsoft.NETCore.App') -Directory |
    Where-Object { $_.Name -match '^9\.0\.' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $runtimeVersion) { throw 'The probe requires .NET 9.' }
$runtimeRoot = Join-Path $stage 'dotnet9-host'
foreach ($component in @('shared/Microsoft.NETCore.App', 'host/fxr')) {
    $parent = Join-Path $runtimeRoot $component
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    $link = Join-Path $parent $runtimeVersion.Name
    if (-not (Test-Path -LiteralPath $link)) {
        New-Item -ItemType Junction -Path $link -Target (Join-Path (Join-Path $installedRoot $component) $runtimeVersion.Name) | Out-Null
    }
}
Copy-Item -LiteralPath (Join-Path $installedRoot 'dotnet.exe') -Destination $runtimeRoot -Force
$previousRoot = $env:DOTNET_ROOT
$previousRootX64 = $env:DOTNET_ROOT_X64
$previousLookup = $env:DOTNET_MULTILEVEL_LOOKUP
try {
    $env:DOTNET_ROOT = $runtimeRoot
    $env:DOTNET_ROOT_X64 = $runtimeRoot
    $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    $output = Join-Path $stage 'stdout.log'
    $arguments = @('--headless', '--path', ('"' + $stage + '"'), '--log-file',
        ('"' + (Join-Path $stage 'godot.log') + '"'), '--quit-after', '240', '--', ('"' + $TemariDll + '"'))
    $process = Start-Process -FilePath $GodotPath -ArgumentList $arguments -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput $output -RedirectStandardError (Join-Path $stage 'stderr.log')
    $null = $process.Handle
    if (-not $process.WaitForExit(30000)) {
        Stop-Process -Id $process.Id -Force
        throw 'Card intent coexistence regression timed out.'
    }
    $process.WaitForExit()
    if ($process.ExitCode -ne 0 -or -not (Select-String -LiteralPath $output -Pattern 'CARD_INTENT_UI_PASS checks=25;' -Quiet)) {
        throw "Card intent coexistence regression failed:`n$((Get-Content $output -Tail 35) -join [Environment]::NewLine)"
    }
    Select-String -LiteralPath $output -Pattern 'CARD_INTENT_UI_PASS' | ForEach-Object { Write-Output $_.Line }
}
finally {
    $env:DOTNET_ROOT = $previousRoot
    $env:DOTNET_ROOT_X64 = $previousRootX64
    $env:DOTNET_MULTILEVEL_LOOKUP = $previousLookup
}
