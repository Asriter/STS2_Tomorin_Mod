# 好结局先古遗物

来源：`C:\Users\Asriter\Documents\杀戮尖塔2mod相关\结局相关\好结局遗物`；2026-10-27 确认新增独立先古版本，乐奈、素世分别召唤本人。

| 遗物模型 | 效果 | 获得时赠送的召唤牌 |
|---|---|---|
| `GoodEndingAnonGuitar` | 获得时解除剧情守护、回复生命上限的50%；玩家行动阶段右键，每个个人回合一次，随机生成一张收藏品 | `ShiningLightAhead` 前方闪耀的光芒 |
| `GoodEndingTakiDrum` | 每个个人回合第五张牌额外打出一次；重放不推进张数 | `AnswerAhead` 前方的答案 |
| `GoodEndingRaanaGuitar` | 持有者任意卡牌被消耗时回复生命，包括虚无消耗 | `AsYouWish` 随心所欲 |
| `GoodEndingSoyoBass` | 每次实际出牌获得格挡，每三次获得心之壁，进度跨回合 | `RainKeepsFalling` 雨一直下 |

四件遗物均为 Ancient，分别复用原 `AnonGuitar`、`TakiDrum`、`RaanaGuitar`、`SoyoBase` 的普通、大图及描边图标。原事件遗物继续保留原有效果。素世的格挡与心之壁包含自动打出及重放；立希按首段计数，也包括自动打出的新牌。

遗物流程仅属于打掉第一条血、转场至真影灯后的六回合演出，由 `TrueShadowTomorin` 的剧情行动推进。演出第 1 次敌方行动移除全部玩家的普通爱音吉他和立希鼓，第 2 次移除普通乐奈吉他，第 3 次移除普通素世贝斯，并在同一招清空战斗牌区及玩家增益。前 5 次敌方演出行动完成（`StoryCompletedActionCount == 5`）后的首个玩家侧开始，即演出第 6 个玩家回合，在常规抽牌前依次授予爱音→立希→乐奈→素世的先古遗物。玩家打出对应召唤牌后，演出第 6 次敌方行动再恢复永久卡组副本并加入四张支援牌、洗牌；之后进入正式战斗。整个流程不读取本体 `RoundNumber`；普通影灯、未来结局的第一条血，以及未开启演出的直接真影灯都不执行遗物增删。每件遗物通过 `RelicCmd.Obtain` 获得，在 `AfterObtained` 中触发原版 `Flash()` 并等待对应召唤牌入手，再授予下一件；所有玩家在同一共享回合钩子内串行结算。缺少普通遗物时跳过移除，已持有先古版本时跳过重复发放；发放任务按当前真影灯实例复用，额外回合和重复钩子不重发。

先古遗物发放前，先向每名存活玩家施加隐藏、中性的 `GoodEndingCompanionTurnLockPower`。四种召唤牌分别占一个进度位，只有持有者打出对应原始召唤牌才清除该位，全部完成后自动移除能力并允许结束回合；重放、重复同种牌、他人出牌和后续支援牌不重复推进。已持有的先古遗物不重发牌，也不计入等待条件。按钮、快捷键、排队动作与直接结束回合命令均检查该玩家自己的能力。能力期间仅在必要时临时提高该玩家手牌容量，确保赠卡不因满手落入弃牌堆；能力移除后恢复常规容量。进度存于本体 Power 层数，临时容量使用 SavedProperty，不使用跨玩家静态进度。

结束回合限制的真实本体测试位于 `tests/TrueShadowStoryHarness/GoodEndingTurnLockTests.testcs`，覆盖能力先于遗物施加、多人独立进度、原生结束回合入口拦截与解锁、重放及支援牌排除、满手赠卡与容量恢复、已有遗物跳过等待。完整构建/发布日志位于 `.tmp/companion-turn-lock-*.log`；部署资源包、原包备份与逐文件核验记录位于 `build/companion-turn-lock-release`，仅替换两份能力文本并保留原包其余 1370 项资源，包括源目录中已缺失的旧语音。

2026-11-07 演出发放节奏：每件先古遗物获得时调用原版 `Flash()`，停顿 0.5 秒后再次触发该遗物的生效特效并发放对应召唤牌；等待入手动画完成，再停顿 0.5 秒才继续下一件。第六次敌方演出恢复永久卡组副本后，四张先古支援牌也按爱音→立希→乐奈→素世逐张加入抽牌堆，每张触发对应已持有遗物的原版 `Flash()`，入堆后停顿 0.5 秒，全部完成再洗牌。停顿使用 Godot 主线程计时器，快速/瞬间模式及时间缩放不压缩剧情停顿；测试与非交互模拟跳过等待。

仅在进行中的战斗实际获得遗物时，`GoodEndingRelic.AfterObtained()` 将对应新战斗副本加入持有者手牌，满手牌遵循本体进入弃牌堆的规则。该赠牌效果不出现在遗物描述中，不加入永久牌组，也不在后续开战时重新发牌。剧情发放使用原生命令，例如：

```csharp
await RelicCmd.Obtain<GoodEndingAnonGuitar>(player);
```

四张牌均为先古、0 费技能、不可升级，使用 TokenCardPool 注册，由遗物生成。打出后依次清除持有者指定追忆并通过 `CompanionCmd.Summon` 召唤纯视觉队友、播放循环待机与对应语音。

2026-10-27 补充：四张牌使用后从本局移除，不进入弃牌堆或消耗牌堆。统一覆写 `GetResultLocationForCardPlay()` 返回 `PileType.None`，由本体在整次出牌（包括全部重放）结束后执行移除；额外赋予的消耗不改变该默认结算目标，也不会触发“消耗牌”效果。这些牌本来就是遗物生成的临时战斗副本，永久牌组中没有对应原牌。

| 卡牌 | 清除能力 | 队友场景后缀 | 语音（`sound/sfx/mygo/`） |
|---|---|---|---|
| 前方闪耀的光芒 | `TrueShadowDrawPower` 追忆：空白 | `anon` | `a-1.wav` |
| 前方的答案 | `TrueShadowEnergyPower` 追忆：无力 | `taki` | `taki-1.wav` |
| 随心所欲 | `TrueShadowDamagePower` 追忆：失声 | `raana` | `r-1.mp3`（现有实际文件） |
| 雨一直下 | `TrueShadowSevenCardsPower` 追忆：终止 | `soyo` | `s-1.wav` |

场景位于 `STS2_Tomorin_Mod/scenes/companions/good_ending_{member}.tscn`。根节点 Position 配置相对玩家的站位，`TalkPos` 为后续说话接口锚点。每人使用独立 `good-ending:{member}` ID，重复召唤复用已有节点，战斗结束清理。召唤不增加战斗单位；测试/非交互模拟仍清除能力，但跳过视觉音频。

2026-11-07：召唤牌播放队友入场语音时，同时在该队友的 `TalkPos` 显示原版对话气泡。文本从 `powers` 表的 `STS2_TOMORIN_MOD-SHADOW_TOMORI_DIALOGUE_POWER.{member}_1` 读取，四人分别为 `anon`、`taki`、`raana`、`soyo`，随当前语言切换。气泡至少展示 3 秒，语音更长时使用已缓存音频的实际长度，不阻塞战斗；语音不可用时仍展示文本。沿用已有气泡预加载与队友清理机制，无新增资源。

爱音右键沿用 Temari 的 `ProtectiveHeadphonesClickPatch` / `ActivateHeadphonesAction` 结构。历史记录在 Basic Memory 项目 `Tuskimura_Temari_Mod` 的本地文件 `D:/Game/Slayer_Spire/Tuskimura_Temari_Mod/docs/TemariMechanics.md`（2026-09-27 耳机交互调整）。当前 MCP 被约束到另一项目，检索采用该项目登记的本地 Memory 路径与实际源代码。

新入口为 `GoodEndingGuitarInputPatch` 和 `ActivateGoodEndingGuitarAction(player, relicIndex, turnNumber)`。保留左键详情，右键只在按下时提交；选择卡牌、目标、叠层界面、剧情播放及其他动作执行时不提交。原生 ActionTypes 自动发现 `NetActivateGoodEndingGuitarAction`；网络只传递索引与回合，执行时再检查身份、遗物、个人回合和使用次数，随机结果由战斗 RNG 决定。

验证入口：

```powershell
dotnet test tests/TrueShadowStoryHarness/TrueShadowStoryHarness.csproj -p:Sts2DataDir="D:/SteamLibrary/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64"
dotnet publish --no-restore
pwsh -NoProfile -File tests/Companion.Godot.Tests.ps1
```

本次实际发布过程及验证产物位于 `build/good-ending-release`；项目内临时构建和发布日志位于 `.tmp/good-ending-api`。完整发布在独立暂存目录完成；部署采用基于原包的增量资源包，保留旧包中源码已缺失的 `tomori/t-15.wav` 等资源。资源验证从实际 PCK 加载四名成员与四份语音，不依赖源资源回退。实机鼠标操作、四人同时站位观感与真实多人游玩仍需游戏内验收。

## 独立支援牌（2026-10-27）

以下四张牌注册于 TokenCardPool、先古稀有度、不可升级，供其他逻辑显式生成。对外名字和普通/大图/测试图均与对应召唤牌一致；各自移除同一种追忆。现有遗物继续赠送原召唤版。

| 类名 | 对外名字 | 费用、结算与效果 |
|---|---|---|
| `ShiningLightAheadSupport` | 前方闪耀的光芒 | 1费技能，抽3张牌并获得2能量，正常弃置，可重复使用 |
| `AnswerAheadSupport` | 前方的答案 | 0费技能，获得10能量，保留、消耗；按用户确认不附加抽牌 |
| `AsYouWishSupport` | 随心所欲 | X费攻击，独立等概率随机执行X+2次，可重复抽中：对选定敌人造成24伤害、回复12生命、获得5力量、5敏捷、12心之壁、20格挡；正常弃置 |
| `RainKeepsFallingSupport` | 雨一直下 | 0费技能，抽5张牌，对选定敌人施加100缠绕、10虚弱、10易伤；消耗 |

缠绕使用原生 `ConstrictPower`。力量、敏捷及格挡等遵循本体修正，乐奈使用 `ResolveEnergyXValue()` 读取包含 X 修正的本次已支付费用；每次重放重新随机。选定目标死亡后，乐奈后续伤害项跳过，其余收益继续，伤害不转移到其他敌人。

每次打出只通过 `CompanionCmd.Find(player, originalCard.CompanionInstanceId)` 查找已召唤的本人，再调用 `NCompanion.PlayAttackAnimation()`；无队友时玩法照常生效。四名现有 Spine 队友播放一次 `attack`，通过原生轨道队列回到循环 `idle_loop`。同时修复 `MegaSprite.Dispose()` 会释放场景节点的托管包装这一生命周期问题：队友长期保留其 Sprite 包装，临时状态/轨道包装仍按调用释放。

外部生成示例：

```csharp
var card = combatState.CreateCard<ShiningLightAheadSupport>(player);
await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
```

生产实现：`Scripts/Cards/GoodEnding/GoodEndingSupportCards.cs`。共53项真实游戏程序集回归通过，包含六种随机分支、X=0、重复结果、目标隔离、卡图复用及追忆清除；Godot真实资源探针共89项通过，覆盖四名成员攻击轨道、待机队列和同一节点重复动作。支援牌本轮发布、备份及部署证据位于 `build/good-ending-support`，详细日志位于 `.tmp/good-ending-api/support-*.log`。真实游戏中的卡面排版与鼠标/联机游玩仍需实机验收。
