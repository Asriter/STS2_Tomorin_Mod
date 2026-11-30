# 真影灯剧情与转场测试

`TrueShadowStoryHarness.csproj` 引用真实 `sts2.dll` 和生产项目。它运行真实 `PowerCmd`、`CreatureCmd`、`DamageCmd`、战斗 Hook、MoveState、Stage 路由与 SavedActMap 恢复；不复制生产战斗算法。Harmony 只隔离存档读取、窗口动画、两处日志原生 I/O 和 v0.113.0 新增的抽牌音频单例读取，并在指定用例启用实际 CardIntent 玩家侧协调补丁。原生攻击的 `AttackCommand.Results` 用于核对被保护抵消后的真实命中次数。

新增断言基于注入配置、配置关系和状态不变量，不锁定当前生产数值。`StoryFixture.BeginSide` 按真实顺序先更新 `CurrentSide`，再运行玩家/敌人边界 Hook。

`ShadowTomorinRelicSequenceTests` 按真实演出行动验证遗物时机：打掉第一条血并进入真影灯演出后，前三次敌方行动分别移除爱音和立希、乐奈、素世的普通遗物；五次敌方演出行动结束后的第六个玩家回合才发放先古遗物及召唤牌。测试使用不同的战斗总回合数，并明确验证普通影灯和未启用演出的真影灯不执行遗物增删。`GoodEndingTurnLockTests` 从同一真实剧情边界检验隐藏能力和多人独立解锁；卡组恢复测试在该玩家回合实际执行四张召唤牌效果、出牌钩子及移除，再进入第六次敌方行动恢复卡组。

`StoryFractionHpTests` 验证九段真实结算、小数仅在生命到达1后推进、多人进度隔离及爱音先古遗物解除守护并治疗。守护跨玩家/敌人回合保留；第五招已有守护先将伤害抵消时，缓冲依本体规则保留。`tests/StoryHp.Godot.Tests.ps1` 另外验证真实0.2秒补时、两处原生生命文字及零生命变化时的主动刷新。规则说明见 `docs/StoryHpPresentation.md`。

真影灯第三段剧情行动清空四个战斗牌区时，同时通过 `PowerCmd.Remove` 清除每名玩家当前的全部增益。按 `TypeForCurrentAmount` 判断，保留减益与负力量、负敏捷，不清除敌人增益；后续剧情给予的保命和缓冲照常施加。测试覆盖单人、多人及空战斗牌区。测试观察能力使用中性 `PowerType.None`，避免被真实清除流程移除而丢失后续攻击、洗牌观测。

```powershell
dotnet test tests/TrueShadowStoryHarness/TrueShadowStoryHarness.csproj "-p:Sts2DataDir=<主项目配置路径>"
pwsh -NoProfile -File tests/TrueShadowTransition.Godot.Tests.ps1 -OutputPath <日志目录>
pwsh -NoProfile -File tests/TrueShadowResources.Godot.Tests.ps1 -OutputPath <源资源日志目录>
pwsh -NoProfile -File tests/TrueShadowResources.Godot.Tests.ps1 -PackPath <实际发布包> -OutputPath <包资源日志目录>
pwsh -NoProfile -File tests/TrueShadowEnding.All.Tests.ps1 -PackPath <实际发布包> -OutputPath <日志目录>
```

`TrueShadowTransition.Godot.Tests.ps1` 在 `tests/.artifacts/true-shadow-transition-runtime` 生成隔离 Godot 项目，使用真实 OpenGL 渲染器、生产 ScreenBreakFx、真实 SceneTree/TreeExiting 与生产转场编排命令。它控制视觉挂载、入场完成和对话输出边界，测试外部特效等待、Blackout 换敌、换敌前取消重试、已换敌取消补完、真正退出不提交完成与防重复。它不代表完整游戏场景的视觉验收。`TrueShadowEntrance.Verify.gd` 另外加载实际生产 PackedScene 和原生 Spine 资源，监听非循环 entrance 的自然完成信号，并验证接回循环 idle-1；支持挂载实际 PCK。资源包装器原样复制真实源到独立项目导入；包验证另用空项目，仅有探针与本体脚本路径，禁止从源资源或其导入缓存回退。源验证保留源JSON逐帧名称匹配；包验证使用SpinePackResources.Verify.gd，直接枚举包内原生动画及附件关键帧，不将导入二进制误作JSON读取，也不回读源JSON。两者均避免根工程autoload及外部扩展影响；只读取实际PackedScene状态，不实例化C#游戏根节点。所有原生进程显式等待并核对退出码及stdout/stderr/引擎日志。

为兼容游戏附带 Harmony，Godot 编排探针仅对子进程选择已安装 .NET 9。包装器在隔离项目中生成运行时目录联接，不修改系统运行时或 Godot 安装配置。

全量入口串行执行原有 15 个 PowerShell 入口、未被包装器覆盖的 xUnit 项目、Release 对话测试、角色音频、转场编排、源资源和实际 PCK 探针。每个入口记录实际参数数组、退出码、有效完成标记及日志到 `results.json`；任何入口失败最终返回失败。`-IncludeBuildAndPublish` 可额外运行构建和发布，正常使用前仍需核查发布工具自身日志及产物，不能把残留旧包当成发布成功。

尚须单独记录完整游戏中的倒地血条/交互、角色尺寸、入场与对话观感、保存退出及最终胜利。受控边界测试与资源探针不能代替这些结果。
