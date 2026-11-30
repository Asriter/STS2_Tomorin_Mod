param([string]$GodotPath, [string]$PackPath, [int]$TimeoutMilliseconds = 60000)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$main = Join-Path $repo 'STS2_Tomorin_Mod.csproj'
$stage = Join-Path $PSScriptRoot '.artifacts/stage-ending-runtime'
if ($PackPath) { $stage = Join-Path $PSScriptRoot '.artifacts/stage-ending-pack-runtime' }
$results = Join-Path $stage 'results'
New-Item -ItemType Directory -Force -Path $stage, $results | Out-Null
function Property([string]$name) {
    $value = @(& dotnet msbuild $main -nologo "-getProperty:$name")
    if ($LASTEXITCODE -ne 0) { throw "MSBuild property failed: $name" }
    return ($value -join '').Trim()
}
function Write-Source([string]$path, [string]$source) {
    [IO.File]::WriteAllText($path, $source, [Text.UTF8Encoding]::new($false))
}
$game = Property 'Sts2DataDir'
if (-not $GodotPath) { $GodotPath = Property 'GodotPath' }
Write-Source (Join-Path $stage '.gdignore') ''
foreach ($asset in @('scenes/events/custom/sts2_tomorin_mod-stage_ending.tscn', 'STS2_Tomorin_Mod/videos/stage_ending.ogv', 'STS2_Tomorin_Mod/videos/stage_ending_all_kill.ogv')) {
    if ($PackPath) { continue }
    $destination = Join-Path $stage $asset
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
    Copy-Item -LiteralPath (Join-Path $repo $asset) -Destination $destination -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'StageEndingProbe.cs.testcs') -Destination (Join-Path $stage 'StageEndingProbe.cs') -Force
$repoXml = [Security.SecurityElement]::Escape($repo)
$gameXml = [Security.SecurityElement]::Escape($game)
Write-Source (Join-Path $stage 'StageEndingRuntime.csproj') @"
<Project Sdk="Godot.NET.Sdk/4.5.1">
  <PropertyGroup><TargetFramework>net9.0</TargetFramework><CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><NoWarn>STS001;STS002;STS003</NoWarn></PropertyGroup>
  <ItemGroup>
    <Compile Remove="Scripts/**" />
    <ProjectReference Include="$repoXml/STS2_Tomorin_Mod.csproj" />
    <Reference Include="sts2"><HintPath>$gameXml/sts2.dll</HintPath><Private>true</Private></Reference>
    <Reference Include="0Harmony"><HintPath>$gameXml/0Harmony.dll</HintPath><Private>true</Private></Reference>
    <PackageReference Include="Alchyr.Sts2.BaseLib" Version="*" />
  </ItemGroup>
</Project>
"@
Write-Source (Join-Path $stage 'project.godot') @'
config_version=5
[application]
config/name="Stage Ending Verification"
run/main_scene="res://probe.tscn"
[display]
window/size/viewport_width=960
window/size/viewport_height=540
[dotnet]
project/assembly_name="StageEndingRuntime"
[rendering]
renderer/rendering_method="gl_compatibility"
'@
Write-Source (Join-Path $stage 'probe.tscn') @'
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://StageEndingProbe.cs" id="1"]
[node name="Probe" type="Control"]
layout_mode = 3
anchors_preset = 15
anchor_right = 1.0
anchor_bottom = 1.0
script = ExtResource("1")
'@
$buildLog = Join-Path $results 'build.log'
& dotnet build (Join-Path $stage 'StageEndingRuntime.csproj') -p:BuildProjectReferences=false "-p:RestoreSources=$repo/packages" -p:NuGetAudit=false -v:minimal *> $buildLog
if ($LASTEXITCODE -ne 0) { throw "Stage ending probe build failed:`n$((Get-Content $buildLog -Tail 25) -join [Environment]::NewLine)" }

# Harmony 使用已安装的 .NET 9；避免 Godot 默认选择更高主版本运行时。
$installed = Split-Path -Parent (Get-Command dotnet).Source
$version = Get-ChildItem -LiteralPath (Join-Path $installed 'shared/Microsoft.NETCore.App') -Directory |
    Where-Object { $_.Name -match '^9\.0\.' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $version) { throw 'Stage ending verification requires .NET 9.' }
$runtime = Join-Path $stage 'dotnet9-host'
foreach ($component in @('shared/Microsoft.NETCore.App', 'host/fxr')) {
    $parent = Join-Path $runtime $component
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    $link = Join-Path $parent $version.Name
    if (-not (Test-Path -LiteralPath $link)) {
        New-Item -ItemType Junction -Path $link -Target (Join-Path (Join-Path $installed $component) $version.Name) | Out-Null
    }
}
Copy-Item -LiteralPath (Join-Path $installed 'dotnet.exe') -Destination $runtime -Force
$oldRoot = $env:DOTNET_ROOT; $oldRootX64 = $env:DOTNET_ROOT_X64; $oldLookup = $env:DOTNET_MULTILEVEL_LOOKUP
$stdout = Join-Path $results 'stdout.log'; $stderr = Join-Path $results 'stderr.log'
try {
    $env:DOTNET_ROOT = $runtime; $env:DOTNET_ROOT_X64 = $runtime; $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    $arguments = @('--path', ('"' + $stage + '"'),
        '--rendering-method', 'gl_compatibility', '--rendering-driver', 'opengl3', '--audio-driver', 'Dummy',
        '--position', '-32000,-32000', '--log-file', ('"' + (Join-Path $results 'godot.log') + '"'))
    if ($PackPath) { $arguments += @('--', '--pack', ('"' + [IO.Path]::GetFullPath($PackPath) + '"')) }
    $process = Start-Process -FilePath $GodotPath -ArgumentList $arguments `
        -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
} finally {
    $env:DOTNET_ROOT = $oldRoot; $env:DOTNET_ROOT_X64 = $oldRootX64; $env:DOTNET_MULTILEVEL_LOOKUP = $oldLookup
}
try {
    $null = $process.Handle
    if (-not $process.WaitForExit($TimeoutMilliseconds)) {
        Stop-Process -Id $process.Id -Force
        throw 'Stage ending Godot verification timed out.'
    }
    $process.WaitForExit()
    Get-Content -LiteralPath $stdout
    Get-Content -LiteralPath $stderr
    if ($process.ExitCode -ne 0 -or -not (Select-String -LiteralPath $stdout -Pattern 'STAGE_ENDING_GODOT_PASS' -Quiet)) {
        throw "Stage ending Godot verification failed: exit=$($process.ExitCode)"
    }
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit() }
}
