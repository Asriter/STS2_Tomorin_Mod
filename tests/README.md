# 项目测试

PowerShell 检查、xUnit 测试项目、Godot 探针及其测试资源都集中在这个目录。发布脚本调用同目录的 `Verify-ModAssetPack.gd`，在隔离工程中校验实际导出的 PCK。

从仓库根目录运行。需要游戏程序集或 Godot 的入口使用项目配置的 `Sts2DataDir` 和 `GodotPath`。

```powershell
pwsh -NoProfile -File tests/Stage.Tests.ps1
dotnet test tests/StageHarness/StageHarness.csproj
```

导出 PCK 后，可传入实际路径运行剧情、结局及资源回归。

```powershell
pwsh -NoProfile -File tests/TrueShadowEnding.All.Tests.ps1 `
  -PackPath 'D:/path/to/STS2_Tomorin_Mod.pck' `
  -OutputPath 'tests/.artifacts/regression'
```

Godot 探针默认在 `tests/.artifacts/` 下建立隔离项目和保存结果。Git 忽略这些产物以及 `bin/`、`obj/` 和 `TestResults/`。
