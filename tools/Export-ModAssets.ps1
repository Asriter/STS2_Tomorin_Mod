param(
    [Parameter(Mandatory = $true)][string]$GodotPath,
    [Parameter(Mandatory = $true)][string]$SourceRoot,
    [Parameter(Mandatory = $true)][string]$OutputPath,
    [string]$ReferencePack
)

# 验证器只访问它自己的空工程与真实 PCK，源目录仅用于明确的字节对比。
function Invoke-PackVerification([string]$mode, [string]$pack) {
    $probeOutput = Join-Path $exportRoot ($mode + '.stdout.log')
    $probeError = Join-Path $exportRoot ($mode + '.stderr.log')
    $probe = Start-Process -FilePath $GodotPath -ArgumentList @(
        '--headless', '--log-file', ('"' + (Join-Path $exportRoot ($mode + '.godot.log')) + '"'),
        '--path', ('"' + $verifyRoot + '"'), '--script', 'Verify-ModAssetPack.gd', '--',
        $mode, ('"' + $pack + '"'), ('"' + $SourceRoot + '"'), ('"' + $referenceManifest + '"')
    ) -WindowStyle Hidden -PassThru -Wait -RedirectStandardOutput $probeOutput -RedirectStandardError $probeError
    Get-Content -LiteralPath $probeOutput
    Get-Content -LiteralPath $probeError
    if ($probe.ExitCode -ne 0) { throw "Godot 资源包核验失败：$($probe.ExitCode)；日志 $exportRoot" }
    if (Select-String -LiteralPath $probeOutput, $probeError -Pattern '(?m)^(?:SCRIPT )?ERROR:' -Quiet) {
        throw "Godot 资源包核验含错误日志：$exportRoot"
    }
    $expectedMarker = if ($mode -eq 'reference') { 'MOD_ASSET_REFERENCE_PASS' } else { 'MOD_ASSET_PACK_VERIFY_PASS' }
    if (-not (Select-String -LiteralPath $probeOutput -Pattern $expectedMarker -Quiet)) {
        throw "Godot 资源包核验没有成功标记：$exportRoot"
    }
}

# 只导出 Mod 资产的独立工程；不加载原项目编辑器插件、游戏占位脚本或外部重复 Spine 扩展。
$ErrorActionPreference = 'Stop'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$SourceRoot = [IO.Path]::GetFullPath($SourceRoot)
$OutputPath = [IO.Path]::GetFullPath($OutputPath)
$exportRoot = Join-Path $SourceRoot ('build/asset-export/' + [Guid]::NewGuid().ToString('N'))

# 保留资源目录相对路径和导入设置；所有导入缓存由 Godot 正常生成，不复制或修改生成代码。
foreach ($assetDirectory in @('STS2_Tomorin_Mod', 'scenes')) {
    $assetSource = Join-Path $SourceRoot $assetDirectory
    $assetTarget = Join-Path $exportRoot $assetDirectory
    [IO.Directory]::CreateDirectory($assetTarget) | Out-Null
    foreach ($assetFile in [IO.Directory]::EnumerateFiles($assetSource, '*', [IO.SearchOption]::AllDirectories)) {
        # 文件枚举始终返回该目录下的绝对路径；兼容 Windows PowerShell 5.1 的 .NET Framework。
        $assetRelative = $assetFile.Substring($assetSource.Length + 1)
        $assetDestination = Join-Path $assetTarget $assetRelative
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($assetDestination)) | Out-Null
        [IO.File]::Copy($assetFile, $assetDestination, $false)
    }
}

# 关闭文本转二进制以保留游戏运行时才能解析的原版 C# 场景绑定。
$projectConfig = @'
config_version=5
[application]
config/name="TomorinAssetExport"
config/features=PackedStringArray("4.5", "GL Compatibility")
[editor]
export/convert_text_resources_to_binary=false
[editor_plugins]
enabled=PackedStringArray("res://addons/raw_audio_export/plugin.cfg")
[rendering]
renderer/rendering_method="gl_compatibility"
'@
[IO.File]::WriteAllText((Join-Path $exportRoot 'project.godot'), $projectConfig, $utf8NoBom)

$exportPresets = @'
[preset.0]
name="ModAssets"
platform="Windows Desktop"
runnable=false
advanced_options=false
dedicated_server=false
custom_features=""
export_filter="exclude"
export_files=PackedStringArray()
include_filter="*.json,*.mp3,*.wav,*.ogg,*.ogv"
exclude_filter="addons/*,*.log,*.pck"
export_path=""
script_export_mode=2
[preset.0.options]
binary_format/architecture="x86_64"
texture_format/s3tc_bptc=true
texture_format/etc2_astc=false
shader_baker/enabled=false
dotnet/include_scripts_content=false
dotnet/embed_build_outputs=false
'@
[IO.File]::WriteAllText((Join-Path $exportRoot 'export_presets.cfg'), $exportPresets, $utf8NoBom)

# 只启用已审查的纯音频导出插件，替代原工程附带 FMOD 插件的 raw 音频保留职责。
$audioPluginRoot = Join-Path $exportRoot 'addons/raw_audio_export'
[IO.Directory]::CreateDirectory($audioPluginRoot) | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RawAudioExport.gd') -Destination (Join-Path $audioPluginRoot 'RawAudioExport.gd')
$audioPluginConfig = @'
[plugin]
name="Tomorin Raw Audio Export"
description="Preserves original audio bytes during asset-only export."
author="TomorinMod"
version="1.0"
script="RawAudioExport.gd"
'@
[IO.File]::WriteAllText((Join-Path $audioPluginRoot 'plugin.cfg'), $audioPluginConfig, $utf8NoBom)

$temporaryPack = Join-Path $exportRoot 'STS2_Tomorin_Mod.pck'
$stdout = Join-Path $exportRoot 'export.stdout.log'
$stderr = Join-Path $exportRoot 'export.stderr.log'

# GUI 版编辑器也必须等待其真实退出；导出出错时不覆盖现有部署包。
$exportProcess = Start-Process -FilePath $GodotPath -ArgumentList @(
    '--headless', '--log-file', ('"' + (Join-Path $exportRoot 'export.godot.log') + '"'),
    '--path', ('"' + $exportRoot + '"'), '--export-pack', 'ModAssets', ('"' + $temporaryPack + '"')
) -WindowStyle Hidden -PassThru -Wait -RedirectStandardOutput $stdout -RedirectStandardError $stderr
Get-Content -LiteralPath $stdout
Get-Content -LiteralPath $stderr
if ($exportProcess.ExitCode -ne 0) { throw "Godot 资产导出失败：$($exportProcess.ExitCode)；日志 $exportRoot" }
if (Select-String -LiteralPath $stdout, $stderr -Pattern '(?m)^(?:SCRIPT )?ERROR:' -Quiet) {
    throw "Godot 资产导出包含错误日志；未提交部署：$exportRoot"
}
if (-not (Test-Path -LiteralPath $temporaryPack)) { throw 'Godot 未生成临时资源包。' }

# 每次使用独立进程分别挂载旧包和新包，防止叠加挂载让旧包资源掩盖新包遗漏。
$verifyRoot = Join-Path $exportRoot 'verification'
[IO.Directory]::CreateDirectory($verifyRoot) | Out-Null
Copy-Item -LiteralPath (Join-Path $exportRoot 'project.godot') -Destination (Join-Path $verifyRoot 'project.godot')
$testRoot = Join-Path (Split-Path -Parent $PSScriptRoot) 'tests'
Copy-Item -LiteralPath (Join-Path $testRoot 'Verify-ModAssetPack.gd') -Destination (Join-Path $verifyRoot 'Verify-ModAssetPack.gd')
$referenceManifest = Join-Path $exportRoot 'reference-production-paths.json'
if ([string]::IsNullOrWhiteSpace($ReferencePack)) { $ReferencePack = $OutputPath }
if (Test-Path -LiteralPath $ReferencePack) {
    Invoke-PackVerification 'reference' $ReferencePack
} else {
    [IO.File]::WriteAllText($referenceManifest, '[]', $utf8NoBom)
}
Invoke-PackVerification 'verify' $temporaryPack

# 只有工具有效退出、仍有源码的旧资产零丢失、源文本一致与原生入口骨骼可加载后才提交部署。
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($OutputPath)) | Out-Null
[IO.File]::Copy($temporaryPack, $OutputPath, $true)
Write-Output "MOD_ASSET_EXPORT_PASS path=$OutputPath bytes=$((Get-Item -LiteralPath $OutputPath).Length) staging=$exportRoot"

