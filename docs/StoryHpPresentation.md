# 真影灯九连斩与生命小数演出

真影灯剧情第四招使用同一条原生 `AttackCommand` 完整结算配置中的九段伤害，格挡、缓冲、重定向和伤害钩子均沿用本体。`StorySlashPacer` 在每次实际伤害之前补足距上一刀不足的0.2秒；已有原生伤害等待计入间隔，不再叠加完整0.2秒。每刀触发 `Attack` 且动画等待参数为0，不等动画轨道完成。受击钩子本身若耗时超过0.2秒，继续按结算顺序等待，不能并发修改战斗状态。

`StoryLockHpPower` 在所有阵营持续限制持有者的正常生命损失，不再于玩家回合开始自动移除。它仍只保护实际持有者，不治疗、不复活或保护被重定向后的其他实体。持续保命先将伤害降为零时，原生缓冲会保留层数。

只有获授权的剧情连斩实际命中回调能推进小数显示，每刀至多一次、每名玩家独立记录。生命仍高于1时保持普通整数，不计入小数；第一次到达1显示 `1`，后续刀依次显示 `0.1`、`0.01`。例如237血受到九次100基础伤害且没有其他修正时，第三刀到1，第九刀显示 `0.000001`，真实生命仍为1。配置下限不是1时不启用小数显示。其他治疗令生命高于1后清除小数进度，其他攻击不推进连斩的小数计数。

战斗血条 `NHealthBar.RefreshText` 与顶部栏 `NTopBarHp.UpdateHealth` 仅替换生命文字，保留原生颜色、格挡、死亡与血条宽度。两类视图按Creature使用弱引用登记，Power主动刷新它们，因此真实生命不变化的后续命中仍会更新文字。通过实际节点类型调用原生 `MegaLabel.SetTextAutoSize`，避开仓库同名MegaLabel源码与游戏程序集的类型冲突。移除Power或正常战斗结束时清除显示；正常战斗生命周期仍由本体清理能力。

实际获得先古版本 `GoodEndingAnonGuitar` 时，先移除持有者的 `StoryLockHpPower`，再执行 `CreatureCmd.Heal(MaxHp * 0.5m)`，最后沿用原有闪光和赠送同伴牌。治疗保留原有生命，按原生整数生命规则截断并限制在上限内；100上限、当前1点时变为51点。没有该Power时仍可正常获得并治疗；其他玩家不受影响。普通事件版本 `AnonGuitar` 不变。

验证入口：

```powershell
dotnet test tests/TrueShadowStoryHarness/TrueShadowStoryHarness.csproj "-p:Sts2DataDir=D:/SteamLibrary/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64"
pwsh -NoProfile -File tests/StoryHp.Godot.Tests.ps1
dotnet publish --no-restore
```

托管回归运行真实游戏模型和伤害管线，覆盖九刀、高血量、格挡、缓冲、多人隔离、重定向、重复回调、跨回合保留、移除及治疗。Godot探针使用真实SceneTree计时、本体MegaLabel及两处UI补丁；只隔离完整房间布局装配和语言主题初始化，不代表完整游戏场景的视觉验收。

2026-10-27 验证完成：72项托管回归、27项Godot检查通过；八个实际刀间隔均约0.201秒，两处原生文字可同步显示 `0.00000001/38`，移除能力后无需生命变化即可恢复 `1/38`。正常构建及完整资源导出成功。游戏部署采用基于原包的四份本地化替换，逐文件验证其余1368项资源字节不变，避免覆盖源码中已缺失的旧资源。部署信息及原文件备份位于 `build/story-hp-release/deployment.json` 和 `build/story-hp-release/backup`；Godot截图及日志位于 `local-tests/story-hp-runtime/results`。真实游戏中的角色攻击轨道观感和完整战斗流程仍需实机验收。
