[CmdletBinding()]
param(
    [string]$ModBuildDirectory = ""
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($ModBuildDirectory)) {
    $ModBuildDirectory = Join-Path $PSScriptRoot "../.godot/mono/temp/bin/Debug"
}
$modDirectory = (Resolve-Path -LiteralPath $ModBuildDirectory).Path
if (-not (Test-Path -LiteralPath (Join-Path $modDirectory "STS2_Tomorin_Mod.dll"))) {
    throw "Build the mod with dotnet build before running this regression."
}

$project = Join-Path $PSScriptRoot "AndroidRelicRegistrationHarness/AndroidRelicRegistrationHarness.csproj"
& dotnet build $project "-p:ModBuildDirectory=$modDirectory" --nologo
if ($LASTEXITCODE -ne 0) { throw "The Android relic registration harness did not build." }

$harness = Join-Path $PSScriptRoot "AndroidRelicRegistrationHarness/bin/Debug/net9.0/AndroidRelicRegistrationHarness.dll"
$scenarios = @("Windows", "Linux", "macOS", "android-queue", "original-order", "late-registration", "android-modeldb", "desktop-modeldb")
foreach ($scenario in $scenarios) {
    & dotnet $harness $scenario
    if ($LASTEXITCODE -ne 0) { throw "Android relic registration regression failed: $scenario" }
}

Write-Host "Android relic registration regression passed: $($scenarios.Count) isolated scenarios."
