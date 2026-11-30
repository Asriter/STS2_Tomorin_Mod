# 第四层结局

真影灯完成正式战斗的最后一条生命后进入终曲：阻止当次死亡，沿用 Anon 的无限生命显示，切换为基础伤害 999999 的单段攻击意图，并向每位存活玩家手中生成一张先古「诗超绊」。该牌零费、保留、消耗，复用原诗超绊卡图，效果为原生强制击杀全体敌人。终曲期间免疫普通生命损失与灾厄，不重复发牌；手牌已满或上限被降低时仍预留终结牌位置。终结牌可绕过真影灯的封手与七牌限制；若第七张牌触发终曲，不立即强制结束玩家回合。

对应验证位于 `tests/TrueShadowStoryHarness/TrueShadowFinaleTests.testcs`，覆盖伤害、Kill、DoomKill 入口，多人满手发牌、不重复触发、999999 实际攻击与全体强制击杀。完整七段伤害门推进仍由 `TrueShadowStoryTests` 验证。

Stage 最终 Boss 的正常奖励和转层准备流程结束后，进入 `StageEnding` 自定义事件，替代建筑师事件。Glory 未进入 Stage 时仍使用原版结局。结局事件根据本局 Stage 最终 Boss 选择影片，读档后同样使用本局房间记录。

场景位于 `scenes/events/custom/sts2_tomorin_mod-stage_ending.tscn`。房间淡入完成后自动播放完整影片，按 16:9 等比适配窗口；影片期间隐藏顶部栏、遗物栏与队伍栏，并暂停本体和模组背景音乐。视频结束后保留末帧，用不受游戏倍速影响的 0.5 秒线性渐黑，再通过原版事件同步器触发 `RunManager.WinRun()`，保留胜利记录、进度和原版结算界面。

结局 1「重组乐队」与结局 2「直面未来」共用 `STS2_Tomorin_Mod/videos/stage_ending.ogv`，来源为 `E:\Resources\tomori_animation\normal\output\A+C_生图组件_本地合成_V1.mp4`（14.6 秒）。结局 3「皆杀」播放 `STS2_Tomorin_Mod/videos/stage_ending_all_kill.ogv`，来源为引用对话中的 `Tomorin_第三结局_皆杀_V3.mp4`（15.17 秒）。两支影片均为 1920×1080、30 fps、含立体声音轨的 Ogg Theora / Vorbis。更换视频后需要 `dotnet publish` 更新 PCK。场景保持纯 Godot 资产，通过 BaseLib `ISceneConversions` / `NodeFactory` 在实例化时转换为 `NStageEnding`。

`StageEndingVictoryRoomPatch` 为结局事件扩展 `AbstractRoom.IsVictoryRoom`。退出场景会取消渐黑回调并还原 HUD。缺失视频时记录错误后渐黑进入结算。

结算界面与游戏历史根据胜利记录中的 Stage 最终 Boss 共用结局文案。编辑 `STS2_Tomorin_Mod/localization/zhs/game_over_screen.json` 或 `eng/game_over_screen.json` 中的 `.title` 和 `.description`，分别对应标题和正文。`NORMAL` 对应重组乐队，`FUTURE` 对应直面未来，`ALL_KILL` 对应皆杀。胜利页在原版统计和进阶解锁提示上方显示正文，游戏历史显示相同的标题和正文。直面未来与皆杀的胜利结算中，角色循环播放待机动画。修改本地化后运行 `dotnet publish` 更新 PCK。

验证入口：`tests/StageEnding.Godot.Tests.ps1`，覆盖真实影片解码、末帧、渐黑时序、单次完成、退出取消和胜利房间识别。传入 `-PackPath <发布后的 PCK>` 会在不复制源场景/视频的独立工程中挂载真实包，排除源目录回退。

`tests/StageHarness/StageEndingLifecycleTests.testcs` 验证 Stage 转层进入规范结局事件、未进入 Stage 的 Glory 保留原流程，以及影片完成选项仅在本地玩家上调用原版 `WinRun()`。音乐回归同时检查自定义胜利房间不会重启角色歌单。
