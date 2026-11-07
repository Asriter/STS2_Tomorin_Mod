# 影灯真结局回合对话

`Scripts/Powers/Dialogue/ShadowTomoriDialoguePower.cs` 继承 `BaseTurnDialoguePower`。
由影灯持有，在真结局的第一回合敌方回合开始时施加：

```csharp
await DialoguePowerCmd.ApplyOnce<ShadowTomoriDialoguePower>(choiceContext, shadowTomori.Creature);
```

施加立即播放 turn 0，每次双方交换回合权后加 1。应由真结局流程调用；当前没有将它自动施加到普通影灯战斗。
准确边界依据《真结局翻译文本》，同一回合中允许双方交叉发言。

测试入口：给任意敌人施加 `DialogueTestPower`。该敌人下一次参与自身回合时，
在 `AfterSideTurnStart` 内等待 `ApplyOnce<ShadowTomoriDialoguePower>`，由该敌人持有并说出影灯台词。
测试 Power 保留在敌人身上；后续自身回合不会重置仍在运行的对话，整段播放完并移除后会在自身回合开始钩子再次施加。
玩家回合、施加给玩家、敌人死亡或未参与本次回合时不触发。仍遵循单人交互战斗限制。

| 文稿位置 | Power turn | 依次播放的语音（相对 sound/sfx） |
| --- | --- | --- |
| 第一回合敌方 | 0 | shadow/shadow-1.wav、shadow-2.wav |
| 第二回合玩家 | 1 | tomori/t-2.wav |
| 第二回合敌方 | 2 | shadow/shadow-3.wav 至 shadow-5.wav |
| 第三回合玩家 | 3 | shadow/shadow-6.wav、shadow-7.wav、tomori/t-3.wav |
| 第三回合敌方 | 4 | shadow/shadow-8.wav |
| 第四回合玩家 | 5 | tomori/t-4.wav、shadow/shadow-9.wav、tomori/t-5.wav |
| 第四回合敌方 | 6 | shadow/shadow-10.wav |
| 第五回合玩家 | 7 | tomori/t-6.wav 至 t-13.wav |
| 第五回合敌方 | 8 | shadow/shadow-11.wav |
| 第六回合玩家 | 9 | tomori/t-14.wav、t-15.wav、shadow/shadow-12.wav |
| 第六回合敌方 | 10 | 无台词，保留正常回合切换 |
| 第七回合玩家 | 11 | mygo/a-1.wav、taki-1.wav、r-1.mp3、s-1.wav |
| 第七回合敌方 | 12 | shadow/shadow-13.wav、shadow-14.wav |

共 32 句。文稿第 n 回合的玩家侧对应 `2n-3`，敌方侧对应 `2n-2`。
灯的前置反驳及其 `tomori/t-1.wav` 留给前置演出；影灯一、二、三段不在本 Power 中。
移除卡组、九连击、特殊血量、缓冲及队友登场等演出说明由战斗流程处理。

中文原稿和日文译稿分别配置在 `localization/zhs/powers.json` 与 `localization/jpn/powers.json`。
新增键统一使用 `STS2_TOMORIN_MOD-SHADOW_TOMORI_DIALOGUE_POWER.` 前缀。
未提供英文稿，`eng` 中新增台词使用日文作为其他语言的回退；已有英文条目保持原样。
去除了“读作”等演出注释和星号编辑标记，“高松灯／高松燈”使用原生红色标签，未增加逐字或波浪动画。

影灯台词使用 `Self`，灯使用 `AllPlayers`。现有呈现端只有持有者和玩家两种气泡位置，
因此队友四句使用玩家侧气泡并带本地化姓名（爱音、立希、乐奈、素世）；不创建额外战斗角色。
说话位置不影响台词调度回合。

`VoiceId` 使用带扩展名的相对子路径，支持本批 WAV 与 MP3；旧的不带扩展名音效编号仍按 MP3 解析。
每句展示时间预先配置为 WAV 录音长度加 0.75 秒，最短 4 秒；乐奈的短 MP3 配置为 4 秒。
运行时仍使用显式时长和逐句快进，不读取媒体长度。语音结束不自动推进，点击会停止当前句语音。

验证入口：`tests/TurnDialogue.Tests.ps1` 包含生产 Power 的完整回合调度、混合说话人、
无台词 turn 10、文本与语音存在性、WAV 长度和等待时长检查。
`tests/CharacterPlaylistHarness` 检查生产音频控制器的 WAV、MP3、旧编号及缺失语音行为。
更新文本和语音后运行 `dotnet publish`，将资源与 DLL 一起部署。

2026-10-26 验证：对话 Harness 77 项、音频 Harness 36 项、Harmony 16 项、真实 Godot UI 23 项均通过；
`dotnet build` 为 0 错误，部署 DLL 的 SHA-256 与本次构建一致。
`dotnet publish` 已写出游戏 mods 目录中的 PCK；Godot 导出完成后因扩展退出清理返回 -1 警告。
随后使用独立 Godot 进程直接挂载该 PCK，验证三份语言表的 32 句文本及所有对应语音均可加载，
语音长度均短于配置时长，并确认原版游戏使用 `jpn` 语言目录。
日志位于 `.godot/mono/temp/ShadowDialogueValidation/`；尚未在完整游戏中验收真结局触发流程。
