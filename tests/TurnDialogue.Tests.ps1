param([string]$Configuration = "Debug")

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "DialogueHarness/DialogueHarness.csproj"

# 仅执行链接生产核心的独立行为测试，不构建游戏或启动 Godot。
dotnet test $project --configuration $Configuration --logger "console;verbosity=normal"
if ($LASTEXITCODE -ne 0) {
    throw "TurnDialogue behavior harness failed (exit $LASTEXITCODE)."
}
