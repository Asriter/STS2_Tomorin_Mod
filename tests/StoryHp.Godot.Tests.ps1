param(
    [string]$GodotPath,
    [string]$OutputPath,
    [int]$TimeoutMilliseconds = 90000
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$main = Join-Path $repo 'STS2_Tomorin_Mod.csproj'
$stage = Join-Path $PSScriptRoot '.artifacts/story-hp-runtime'
if (-not $OutputPath) { $OutputPath = Join-Path $stage 'results' }
New-Item -ItemType Directory -Force -Path $stage, $OutputPath | Out-Null

# 从项目读取真实依赖路径，每次命令均检查退出码。
function Get-ProjectProperty([string]$Name) {
    $value = @(& dotnet msbuild $main -nologo "-getProperty:$Name")
    if ($LASTEXITCODE -ne 0) { throw "无法取得 MSBuild 属性：$Name" }
    return ($value -join '').Trim()
}

# 只生成隔离测试项目的输入，不手改仓库 Godot/.NET 生成物。
function Write-Source([string]$Path, [string]$Text) {
    [System.IO.File]::WriteAllText($Path, $Text, [System.Text.UTF8Encoding]::new($false))
}

$gameData = Get-ProjectProperty 'Sts2DataDir'
if (-not $GodotPath) { $GodotPath = Get-ProjectProperty 'GodotPath' }
if (-not (Test-Path -LiteralPath $GodotPath)) { throw "找不到项目配置的 Godot：$GodotPath" }
Write-Source (Join-Path $stage '.gdignore') ''
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'StoryHpProbe.cs.testcs') -Destination (Join-Path $stage 'StoryHpProbe.cs')
$escapedRepo = [System.Security.SecurityElement]::Escape($repo)
$escapedGame = [System.Security.SecurityElement]::Escape($gameData)
$project = @"
<Project Sdk="Godot.NET.Sdk/4.5.1">
  <PropertyGroup><TargetFramework>net9.0</TargetFramework><CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><NoWarn>STS001;STS002;STS003</NoWarn></PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$escapedRepo/STS2_Tomorin_Mod.csproj" />
    <Compile Include="$escapedRepo/tests/TrueShadowStoryHarness/ModelDbBootstrap.testcs" Link="ModelDbBootstrap.cs" />
    <Compile Include="$escapedRepo/tests/TrueShadowStoryHarness/StoryFixture.testcs" Link="StoryFixture.cs" />
    <Reference Include="sts2"><HintPath>$escapedGame/sts2.dll</HintPath><Private>true</Private></Reference>
    <Reference Include="0Harmony"><HintPath>$escapedGame/0Harmony.dll</HintPath><Private>true</Private></Reference>
    <PackageReference Include="Alchyr.Sts2.BaseLib" Version="*" />
    <PackageReference Include="xunit" Version="2.9.2" />
  </ItemGroup>
</Project>
"@
Write-Source (Join-Path $stage 'StoryHpRuntime.csproj') $project
Write-Source (Join-Path $stage 'project.godot') @'
config_version=5
[application]
config/name="Story HP Verification"
run/main_scene="res://probe.tscn"
[display]
window/size/viewport_width=960
window/size/viewport_height=540
[dotnet]
project/assembly_name="StoryHpRuntime"
[rendering]
renderer/rendering_method="gl_compatibility"
'@
Write-Source (Join-Path $stage 'probe.tscn') @'
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://StoryHpProbe.cs" id="1"]
[node name="Probe" type="Control"]
layout_mode = 3
anchors_preset = 15
anchor_right = 1.0
anchor_bottom = 1.0
script = ExtResource("1")
'@
$buildLog = Join-Path $OutputPath 'build.log'
& dotnet build (Join-Path $stage 'StoryHpRuntime.csproj') "-p:Sts2DataDir=$gameData" -p:BuildProjectReferences=false -v:minimal *> $buildLog
if ($LASTEXITCODE -ne 0) { throw "生命演出探针构建失败：`n$((Get-Content $buildLog -Tail 50) -join [Environment]::NewLine)" }
$stdout = Join-Path $OutputPath 'stdout.log'
$stderr = Join-Path $OutputPath 'stderr.log'
$arguments = @('--path', ('"' + $stage + '"'), '--rendering-method', 'gl_compatibility', '--rendering-driver', 'opengl3',
    '--audio-driver', 'Dummy', '--position', '-32000,-32000', '--log-file', ('"' + (Join-Path $OutputPath 'godot.log') + '"'))
# 仅为隔离探针选择已安装 .NET 9；Godot 默认 LatestMajor 会选到游戏 Harmony 不支持的 .NET 10。
$installedRoot = Split-Path -Parent (Get-Command dotnet).Source
$runtimeVersion = Get-ChildItem -LiteralPath (Join-Path $installedRoot 'shared/Microsoft.NETCore.App') -Directory |
    Where-Object { $_.Name -match '^9\.0\.' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $runtimeVersion) { throw '隔离生命演出探针需要已安装的 .NET 9。' }
$runtimeRoot = Join-Path $stage 'dotnet9-host'
foreach ($component in @('shared/Microsoft.NETCore.App','host/fxr')) {
    $parent = Join-Path $runtimeRoot $component
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    $link = Join-Path $parent $runtimeVersion.Name
    if (-not (Test-Path -LiteralPath $link)) {
        New-Item -ItemType Junction -Path $link -Target (Join-Path (Join-Path $installedRoot $component) $runtimeVersion.Name) | Out-Null
    }
}
Copy-Item -LiteralPath (Join-Path $installedRoot 'dotnet.exe') -Destination $runtimeRoot -Force
# 使用真实渲染器捕获屏幕；隐藏测试进程，保留每个运行的真实退出码。
$previousRuntimeRoot = $env:DOTNET_ROOT
$previousRuntimeRootX64 = $env:DOTNET_ROOT_X64
$previousLookup = $env:DOTNET_MULTILEVEL_LOOKUP
try {
    $env:DOTNET_ROOT = $runtimeRoot
    $env:DOTNET_ROOT_X64 = $runtimeRoot
    $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    $process = Start-Process -FilePath $GodotPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
}
finally {
    $env:DOTNET_ROOT = $previousRuntimeRoot
    $env:DOTNET_ROOT_X64 = $previousRuntimeRootX64
    $env:DOTNET_MULTILEVEL_LOOKUP = $previousLookup
}
try {
    $null = $process.Handle
    if (-not $process.WaitForExit($TimeoutMilliseconds)) {
        Stop-Process -Id $process.Id -Force
        throw '生命演出 Godot 探针超时。'
    }
    $process.WaitForExit()
    Get-Content -LiteralPath $stdout
    Get-Content -LiteralPath $stderr
    if ($process.ExitCode -ne 0) { throw "生命演出 Godot 探针退出码：$($process.ExitCode)" }
    if (-not (Select-String -LiteralPath $stdout -Pattern 'STORY_HP_GODOT_PASS' -Quiet)) {
        throw '生命演出探针未完成有效检查标记。'
    }
    Write-Output "StoryHp Godot exit=$($process.ExitCode) marker=STORY_HP_GODOT_PASS"
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit() }
}
