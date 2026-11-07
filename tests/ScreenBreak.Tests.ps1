param(
    [string]$GodotPath = 'E:/Resources/sts2/godot4.5.1_spineRuntime/godot-4.2-4.5.1-stable-mono.exe',
    [ValidateSet('gl_compatibility', 'mobile')][string]$RenderingMethod = 'gl_compatibility'
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $repo 'local-tests/screenbreak-runtime'
$output = Join-Path $repo 'output/screenbreak'
function Write-Utf8File([string]$Path, [string]$Content) {
    [System.IO.File]::WriteAllText($Path, $Content, [System.Text.UTF8Encoding]::new($false))
}
New-Item -ItemType Directory -Force -Path $stage, $output | Out-Null
Write-Utf8File (Join-Path $stage '.gdignore') ''
Write-Utf8File (Join-Path $output '.gdignore') ''
Copy-Item -LiteralPath (Join-Path $repo 'Scripts/Vfx/ScreenBreakFx.cs') -Destination $stage
Copy-Item -LiteralPath (Join-Path $repo 'Scripts/Vfx/ScreenBreakLayout.cs') -Destination $stage
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ScreenBreakProbe.cs.testcs') -Destination (Join-Path $stage 'ScreenBreakProbe.cs')
$shaderDirectory = Join-Path $stage 'STS2_Tomorin_Mod/shaders'
New-Item -ItemType Directory -Force -Path $shaderDirectory | Out-Null
Copy-Item -LiteralPath (Join-Path $repo 'STS2_Tomorin_Mod/shaders/screen_break.gdshader') -Destination $shaderDirectory
$project = @'
<Project Sdk="Godot.NET.Sdk/4.5.1">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
'@
Write-Utf8File (Join-Path $stage 'ScreenBreakRuntime.csproj') $project
$settings = @'
config_version=5
[application]
config/name="Screen Break Verification"
run/main_scene="res://probe.tscn"
[display]
window/size/viewport_width=960
window/size/viewport_height=540
[dotnet]
project/assembly_name="ScreenBreakRuntime"
[rendering]
renderer/rendering_method="gl_compatibility"
textures/default_filters/use_nearest_mipmap_filter=false
'@
Write-Utf8File (Join-Path $stage 'project.godot') $settings
$scene = @'
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://ScreenBreakProbe.cs" id="1"]
[node name="Probe" type="Control"]
layout_mode = 3
anchors_preset = 15
anchor_right = 1.0
anchor_bottom = 1.0
script = ExtResource("1")
'@
Write-Utf8File (Join-Path $stage 'probe.tscn') $scene
& dotnet build (Join-Path $stage 'ScreenBreakRuntime.csproj') --ignore-failed-sources -v:quiet
if ($LASTEXITCODE -ne 0) { throw 'Screen break runtime build failed.' }

# A real renderer is required: --headless uses the dummy renderer and cannot verify a screen capture.
# Keep this short-lived verification window hidden/off-screen and never touch the running game.
$driver = if ($RenderingMethod -eq 'mobile') { 'vulkan' } else { 'opengl3' }
$arguments = @('--path', ('"' + $stage + '"'), '--rendering-method', $RenderingMethod, '--rendering-driver', $driver, '--audio-driver', 'Dummy', '--position', '-32000,-32000', '--log-file', ('"' + (Join-Path $output 'godot.log') + '"'), '--', ('"--output=' + $output + '"'))
$process = Start-Process -FilePath $GodotPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $output 'stdout.log') -RedirectStandardError (Join-Path $output 'stderr.log')
$null = $process.Handle # Keep the process handle so Windows PowerShell can retrieve its exit code.
if (-not $process.WaitForExit(20000)) {
    Stop-Process -Id $process.Id
    throw 'Screen break rendering verification timed out.'
}
$process.WaitForExit()
Get-Content -LiteralPath (Join-Path $output 'stdout.log')
Get-Content -LiteralPath (Join-Path $output 'stderr.log')
if ($process.ExitCode -ne 0 -or -not (Select-String -LiteralPath (Join-Path $output 'stdout.log') -Pattern 'SCREEN_BREAK_PASS' -Quiet)) {
    throw "Screen break rendering verification failed (exit code: $($process.ExitCode))."
}
