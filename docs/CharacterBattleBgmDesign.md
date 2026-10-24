# Tomorin 角色歌单 BGM 实现设计

日期：2026-09-29。状态：已实现，并改为每轮不重复的伪随机播放；使用现有实际歌曲清单。

## 1. 已确认的需求

- Tomorin 使用独立歌单。每轮将所有曲目随机打乱，全部播放一遍前不重复；一轮结束再重新打乱。多于一首可用曲目时，也避免上一轮末曲与下一轮首曲相同。
- 地图中也播放角色歌单；地图、普通战斗之间保持同一个播放器连续播放，不停止后再恢复。
- 用户已确认：“下一层”指进入下一章（Act），不是前进一个地图节点。进入下一章时主动切到当前曲目的下一首，从 0 秒播放。
- 用户已确认：仅 Mod Boss 保留专属音乐；原版 Boss 仍使用角色歌单。
- 若 Boss 专曲实际中断了角色歌单，胜利后正常停止 Boss BGM，进入等待下一章状态；奖励/地图期间不重播被打断的角色曲，成功进入下一章才播放它的下一首。
- 若战斗没有切换 BGM（包括普通战斗与沿用歌单的原版 Boss），胜利对播放器不做任何操作，当前曲及其随机轮次持续运行。
- 不记录播放秒数，不做 seek 续播，不持久化歌曲索引。保存退出后重新进入，重新打乱歌单，从新一轮首曲的 0 秒开始。
- Config 新增 `UseModBgm`，默认 `true`。

本版替换旧稿的“战斗结束保存秒数、地图停止、下一战恢复位置”设计。背景音乐的生命周期改为整个 run 会话，战斗只影响 Mod Boss 的优先级。

### 1.1 场景规则

| 场景 | 行为 |
| --- | --- |
| 新局或加载存档，Tomorin 的 run 场景准备完成 | 重新打乱对应歌单，从本轮首曲 0 秒开始 |
| 地图→普通怪/精英/原版 Boss→奖励→地图 | 保持同一曲连续播放，不调用 Stop / Play |
| 同章前进一个地图节点、打开/关闭地图或设置面板 | 不主动切歌、不从头播放 |
| 当前歌曲自然播完 | 播放本轮下一首；本轮耗尽后重新打乱，再从 0 秒播放 |
| 成功进入下一章 Act | 相对当前曲目推进一首，从 0 秒播放；一次转章只推进一次 |
| 进入 Mod Boss 战 | 角色歌单让位，播放 Boss 专曲；Boss 阶段切歌保持 |
| 实际中断角色歌单的 Mod Boss 胜利，仍在当前章节 | 正常停止 Boss BGM，等待下一章；不启动角色歌单，不推进索引 |
| 上述 Boss 胜利后成功进入下一章 | 从被中断曲目的下一首 0 秒开始；仅在转章成功时推进一次，中途不恢复旧曲 |
| 保存退出、死亡结束整局、放弃、返回主菜单 | 停止并清理角色歌单会话 |
| 重新读档，包括直接加载到第二/三/四章 | 重新打乱并从新一轮首曲开始；当前 Act 作为初始基线，不视为刚进入下一章 |
| 联机 | 每端按本地玩家角色和本地配置选择，不使用房主或 Players[0] |
| 其他角色或 UseModBgm=false | 沿用原有音乐流程 |

作为统一章节背景音乐的设计默认，商店、休息点、宝箱、普通事件和奖励画面也继续当前歌单，避免离开地图后频繁恢复原曲；但“Boss 中断后等待下一章”优先于这些通常播放规则，不能在奖励/地图显示时自动重启角色歌曲。终局、失败、主菜单与明确的特殊剧情音乐交回游戏流程。这个边界通过集中 Policy 判断，不按“是否显示地图”粗略覆盖。

活动中的 Mod Boss 战即使打开地图面板，仍保留 Boss 专曲。Boss 胜利和“战斗中打开地图”必须区分；同一会话中在已完成 Boss 奖励房停留仍等待下一章。退游读档是全新播放会话，按已确认的读档规则重新打乱并从新一轮首曲开始，不持久化等待标记，也无需再次播放已完成 Boss 的战斗专曲。

实际曲目以现有 character_playlists.json 为准；本文资源文件名仅作示例。JSON 数组顺序不再决定播放顺序。

## 2. 已核对的现有实现

### 2.1 项目代码

- `Scripts/Audio/CustomAudioController.cs`：一个挂在 SceneTree.Root 的全局 BGM AudioStreamPlayer，适合跨房间连续播放；路径为 `res://STS2_Tomorin_Mod/sound/music/{path}.mp3`。
- `PlayMusic(string)` 每次设置 Stream 并从头 Play；目前没有歌单或播放来源。
- BGM 走 Master 总线，播放器应用 `VolumeBgm²`；`CustomAudioVolumePatch` 同步音乐滑块，Master/后台静音由游戏控制。
- `MusicControllerPatch` 拦截 PlayCustomMusic，先无条件停止自定义播放器，再把非 event 字符串作为本地 MP3。
- StopMusic / StopCustomMusic 的补丁均无条件停止自定义播放器。
- UpdateTrack 补丁仅因数值约等于 7 就停止播放器。新版普通战胜利必须连续播放，因此不能沿用这一行为。
- Boss 音频如 `AnonBgm.mp3.import` 为 `loop=true`；歌单曲目需要 `loop=false`。
- `OblivionisHiddenRevivalPower` 直接调用 `PlayMusic("FullPowerOblivionisBgm")`，这条入口也必须保持 Boss 播放优先级。

本 Mod 已知 Boss：AnonBoss、TakiBoss、SoyoBoss、RaanaBoss、CrychicPhatomBoss、OblivionisBoss、ShadowTomorinBoss。FullPowerOblivionis 属于已有遭遇内的阶段切换。

### 2.2 当前游戏 DLL

已核对安装中的 `sts2.dll`。旁边旧反编译工程仅作为检索线索，方法签名和时序以安装 DLL 为准。

- CombatSetUp 后、IsInProgress 置 true 前，本体可能先调用遭遇 PlayCustomMusic；Mod Boss 优先级必须覆盖战斗准备阶段。
- `UpdateMusic()` 对相同 _currentTrack 会直接返回，不能用它强制恢复已停止的 native BGM。
- `StopCustomMusic()` 重新播放 _currentTrack，但把 Progress 设为 7；地图/商店/进行中的战斗恢复需要再设置真实场景参数。
- `StopMusic()` 还停止 ambience 并卸载 bank，角色接管不可拿它当成“仅关闭原音乐”。
- `RunManager.EnterAct(int, bool)` 为异步 Task：退出旧房间→SetActInternal→新地图/起始房间→淡入→AfterActEntered。
- SetActInternal 设置 CurrentActIndex 并调用 UpdateMusic；更新曲目缓存时，新 Act 的场景可能尚未完成。
- 当前 DLL 有 ActEntered 事件，但 EnterAct 的特定起始分支不触发它；它不能作为覆盖所有加载与转章场景的唯一入口。
- `StageActTransitionPatch` 会把某些 EnterNextAct 请求改成终局流程；因此不能在“请求下一章”时就推进歌单。

## 3. 资源和清单

沿用现有目录：

```text
STS2_Tomorin_Mod/sound/music/
  AnonBgm.mp3
  ...
  TomorinBattle01.mp3
  TomorinBattle02.mp3
  character_playlists.json
```

清单示例：

```json
{
  "version": 1,
  "tomorin": ["TomorinBattle01", "TomorinBattle02"]
}
```

使用文件基名，不带扩展名；统一拼接 music 根路径。校验空字符串、分隔符、绝对路径与 `..`，保持文件名大小写，不扫描目录猜测播放顺序。清单中重复的文件基名按 Ordinal 去重，避免同一首在一轮中重复出现。

Catalog 一次解析为不可变定义；清单错误或角色列表为空时回退原音乐。当前导出配置包含 `*.json`，仍须在最终 PCK 中验证清单可读。

新增歌曲导入设置 `loop=false`；旧 Boss 保留原设置。歌单播放时对 AudioStreamMP3 资源副本关闭 Loop，避免修改 Godot 缓存里的共享资源。自然结束通过 Finished 推进下一首，不一次性加载整张歌单。

## 4. UseModBgm 配置

### 4.1 属性、默认值与作用范围

在现有 `Scripts/TomorinModConfig.cs` 的 SimpleModConfig 中新增：

```csharp
public static bool UseModBgm { get; set; } = true;
```

与 LoadModBoss / RandomLoadModBoss 同级，通过已有 BaseLib 配置系统自动生成布尔开关并保存。新安装默认开启；旧配置缺少该键时采用 true；已有 false 必须尊重，不能每次进入 run 强制覆盖。

该开关控制本次新增的“Tomorin 地图及战斗歌单替换”。关闭后恢复本功能之前的音乐行为，既有 Mod Boss 专曲和阶段切歌继续有效。它与 LoadModBoss 独立，其他角色不因开启此开关获得角色歌单。此作用范围需要在设置说明中写明。

配置偏好会持久化；歌曲索引和播放秒数不会持久化。两者不能混淆。

### 4.2 本地化

在 eng/zhs 的 `settings_ui.json` 增加：

| 键 | zhs | eng |
| --- | --- | --- |
| STS2_TOMORIN_MOD-USE_MOD_BGM.title | 使用角色歌单 BGM | Use character playlist BGM |

按 BaseLib 现有悬浮说明键约定补充描述，内容为：
“为 Tomorin 在地图与非 Mod Boss 战中播放角色歌单；进入下一章切换下一首。关闭不影响 Mod Boss 专属音乐。”

实现时核对 BaseLib 的说明键后缀，不自行假定新格式。项目已有 ConfigHoverTipsByDefault。

### 4.3 即时生效

已确认安装中的 BaseLib.ModConfig 支持 ConfigChanged 和 OnConfigReloaded。初始化时保留已注册的同一个 TomorinModConfig 实例，订阅两者，覆盖开关点击、重载与恢复默认。订阅一次即可，不随每场战斗新增。

建议初始化顺序：
1. 构造配置实例并让 BaseLib 完成载入，注册到 ModConfigRegistry。
2. 会话订阅配置变化，读取载入后的 UseModBgm。
3. 场景准备好后执行 Reconcile；构造配置期间不创建音频节点。

配置事件只通知 Reconcile，按前后 bool 去重：
- true→false：停止角色歌单、使旧 Finished 无效，恢复当前场景原音乐。一般情况下清空歌单索引；若 Boss 已实际中断歌单，保留本会话的中断基准与等待标记，直到下一章成功或退出 run。若当前是 Mod Boss，不停止 Boss 音乐。
- false→true：通常符合角色和场景条件时，重新打乱并从新一轮首曲 0 秒开始；处于 Boss 或等待下一章状态时不立即播放。曾被 Boss 中断则下一章播放中断曲的下一首；若启用前从未开始角色歌单，则下一章重新打乱并从新一轮首曲开始。配置回调不能绕过 Boss 胜利后的等待。
- 值未变化或改了其他配置：不重启、不切歌。
- 菜单中修改：只更新偏好，不提前播放音乐。
- 关闭期间的章节变化仅更新 Act 基线，不累积之后要补切的次数。

音频操作保持主线程；不需要轮询配置，也不需要联机同步本地音乐偏好。

## 5. 播放策略与来源优先级

新增纯逻辑 CharacterPlaylistPolicy，根据 run、角色、配置、场景/转章状态计算目标：
`OriginalMusic`、`EncounterMusic`、`CharacterPlaylist` 或 `Stopped`；会话另持有 `AwaitingNextAct` 等待状态，不能仅根据当前音频 owner 推断是否应该恢复歌单。

优先顺序：
1. 非交互模式、节点未准备、run 已退出/失败/终局：不启动角色音乐。
2. 明确特殊剧情音乐：在其有效期间让位，结束后当前角色曲从 0 秒重新开始。
3. 准备中或进行中的 Mod Boss：使用 Boss 音乐，Boss 内部阶段更换保持最高播放优先级。
4. Boss 中断后尚未成功进入下一章：角色歌单保持停止，不因当前房间回到地图/奖励就恢复。若正在进行同章另一个 Mod Boss，它仍可正常播放自己的专曲，等待状态保留。
5. UseModBgm=true，本地角色为 Tomorin，处于正常 run 场景且没有等待：使用对应歌单。
6. 其余保持原流程；音频准备失败也回退原流程。

本 Mod Boss 使用集中类型集合；其他 Mod Boss 默认采用 `RoomType.Boss` 且实际遭遇类型程序集不是游戏本体程序集的判定。提供显式排除登记以覆盖特殊第三方实现。不能排除所有 CustomEncounterModel，否则会误伤普通怪；不能用 HasBgm 判定 Mod Boss，否则会误伤原版 Boss。

本地角色从有效 run 玩家集合通过 LocalContext 解析；缺少本地身份时暂不接管，不用 Players[0]。地图没有 CombatState 时仍可通过 run 识别角色。

Mod Boss 的排除绑定遭遇和准备/战斗阶段，不按存活怪物数量猜测，防止复活时切回角色歌单。明确胜利后解除活动 Boss owner，但若它中断过角色歌单，则转入 AwaitingNextAct 而非 CharacterPlaylist；失败进入 run 结束流程时不重新启动歌单。胜利分支按“是否实际替换过正在播放的角色歌单”判定，不能仅按 Boss 房间类型决定停止所有音乐。

## 6. 简化后的会话和切歌状态

### 6.1 最小状态

会话保留：
- run session 身份、本地玩家身份、playlistId；
- 当前 TrackIndex；
- Boss 中断记录（中断的 TrackIndex、ActIndex、遭遇/战斗 token），以及 AwaitingNextAct 标志；
- LastCommittedActIndex / 初始化标志；
- 章节转换 token 和是否转换中；
- 当前 owner（None / Encounter / CharacterPlaylist）；
- generation、场景/战斗 token、失败曲目集合、native 恢复上下文。

删除旧稿的 PlaylistCursor、PositionSeconds、GetPlaybackPosition、Seek / Play(savedPosition) 及任何游标存档设计。

“无需记录进度”不等于无需当前曲目索引：随机循环仍需内存中的 TrackIndex、当前轮剩余索引队列和待切歌标志。它们只活在当前会话内，退出后丢弃。

同一个 run 内地图与普通战斗切换不改变 owner/generation，不解绑 Finished，不调用 Play；音乐连续性直接由已有全局播放器提供。CombatId 只验证战斗/Boss 通知，不作为整张歌单 Finished 的有效期，否则离开战斗就会误废弃地图中的循环。

### 6.2 自然结束

有效 Finished：
```text
确认 run/session + owner + generation 仍有效
→ 确认当前仍应播放角色歌单
→ 标记需要下一首；读取当前轮剩余队列的队首（耗尽时重新洗牌）
→ 从 0 秒播放；成功启动后才从剩余队列移除该曲并更新 TrackIndex
```

Stop、Boss 抢占、普通胜利或关闭开关不推进索引。自然结束 handler 使用可解除 delegate，旧回调不影响新曲。异常资源最多尝试清单长度次，避免递归/无限循环。

### 6.2.1 每轮无重复的伪随机队列

- 每个本地播放会话持有独立 `System.Random`，使用 Fisher–Yates 洗牌。不使用游戏的战斗/地图 RNG，不影响游戏种子或联机逻辑。
- `SelectTrack` 只查看候选，重复协调不会取走下一首；成功启动音频后，`Played` 才从剩余队列移除曲目。自然结束与成功转章均通过 `Advance` 请求队列中的下一首。
- 已开始播放的曲目即计入本轮已播放，即使随后被 Boss 或转章提前中断。普通胜利不取下一首；Boss 中断保留剩余队列，胜利后仍等待下一章。
- 一轮剩余曲目耗尽才重新洗牌。若新首曲与刚播放的末曲相同，且至少有两首可用曲目，则与其余位置中的随机一项交换。
- 剧情音乐结束后的同曲从头恢复属于已有中断恢复行为，不消耗队列。读档、正常关闭后重新开启配置会创建新轮次；Boss 等待期间开关配置保留冻结的轮次。
- 清单重复文件名去重；加载失败曲目在本会话中排除，不让坏资源导致无限重试。每次播放请求最多尝试清单长度次；全部失败回退原音乐。
- 随机顺序、剩余队列、曲目索引与随机数状态均不写入存档。只有一首时按该首循环。

### 6.3 转章推进

推荐在当前已核对的 `RunManager.EnterAct(int, bool)` 外围包装返回 Task：
- 原调用开始前记录 session、旧章、新章与唯一转换 token；只有已初始化同一会话且目标章不同，才作为候选。
- 转章期间不依据 SetActInternal 的中间状态启动新歌；旧角色播放可先停止但不记秒数，generation 失效，避免迟到 Finished 再推进。
- 等待原 Task 成功完成，再确认 session 未变、CurrentActIndex 确为目标章。
- 完成一次 `CommitActTransition(token)`：保留本轮剩余队列，标记下一次播放取下一首。Boss 中断不重新洗牌；成功转章后继续使用中断时保留的剩余队列。提交后才清除 AwaitingNextAct 和中断记录，然后从 0 秒播放。开关关闭则只清理等待并更新章节基线，不启动歌曲；没有播放过歌单则新建洗牌轮次。
- 重复事件/同章调用不推进；初始启动与读档只建立基线，重新打乱并从新一轮首曲开始。
- 异常或取消不提交索引，保留原异常语义；原本处于 AwaitingNextAct 的会话继续等待，不恢复旧曲。仅原本在连续播放、且被转章过程临时停止的会话可在有效旧场景从当前曲目 0 秒恢复。
- Stage 成功进入算一次正常转章；改成终局且没有实际新 Act 时不切歌。

Harmony 对异步方法的普通 Postfix 只表示拿到 Task，不表示转章完成。必须等待其完成再提交；不要只在 EnterNextAct Prefix 或 UpdateMusic Postfix 里无条件消耗下一首。

初次加载的实际曲目启动需等房间/地图有效；SetRunState 只绑定身份并建立 Act 基线，不因旧房间/中间加载态提前播放。房间加载完成和初次 UpdateTrack 可作幂等 Reconcile 入口；实现时用当前 DLL 验证具体房间加载签名。

自然结束与转章按主线程顺序线性处理：进入转换状态前已处理的 Finished 算已切过的当前曲；之后迟到回调无效。本次章节提交只推进一次。

示例：本轮洗牌结果为 B、D、A、C，当前播放 D，进入第二章应播放 A；转章不会重新洗牌，也不按 Act 固定映射曲目。歌曲只有一首时，转章重新从该曲 0 秒开始。

### 6.4 Boss 中断、胜利等待与下一章

进入 Mod Boss并实际替换当前角色曲时：记录中断的 TrackIndex、ActIndex 与战斗 token，停止角色播放器并使其旧 Finished 无效，不记录秒数；Boss 音乐取得 owner。Boss 内部复活换曲不修改中断记录或角色索引。

胜利时先置 AwaitingNextAct，再停止该 Boss 的 BGM、释放 Encounter owner。角色歌单保持停止，TrackIndex 保持冻结；不能在 CombatEnded、Progress=7、房间 Reset、奖励关闭、地图显示或 Reconcile 中重新 Play。原版结算音乐若由本体正常流程播放，沿用原流程，本功能不主动恢复旧角色曲。

只有下一章成功提交才取本轮剩余队列中的下一首并播放；队列为空时开始新一轮。若最终 Boss 后进入终局而没有下一章，则不再恢复角色歌单。若同章仍有其他节点/连续 Mod Boss，也维持等待，不提前恢复；新的 Boss 专曲按正常规则播放，但不能覆盖最初被冻结的角色曲索引。

未替换过角色歌单的战斗，胜利处理为播放状态上的 no-op：不 Stop、不重新 Play、不修改索引、不解绑 Finished。自然播完时仍可正常进入下一首，即使此时正在结算画面。

示例（A/B/C 为本轮已打乱后的播放顺序，X 为 Boss 专曲）：

```text
未中断：A → 普通战（A 继续）→ 胜利/奖励/地图（A 继续，播完自动 B）
被中断：A → Mod Boss（X）→ 胜利（停止 X，等待）→ 下一章（B 从头）
```

重复胜利通知只处理一次；迟到的上一场 CombatEnded 必须验证战斗 token，不能停止已经在下一章播放的新曲。Boss 专曲准备失败而从未实际替换角色播放时，不建立虚假的中断记录；如果失败处理已停止角色播放，则记录为实际中断，后续遵循等待规则。

## 7. 模块和补丁变更

| 文件 | 职责 |
| --- | --- |
| 新增 Scripts/Audio/CharacterPlaylistCatalog.cs | JSON 清单和路径验证 |
| 新增 Scripts/Audio/CharacterPlaylistPolicy.cs | 配置/角色/场景/Boss 纯决策 |
| 新增 Scripts/Audio/CharacterPlaylistSession.cs | run 生命周期、当前索引、章节幂等提交 |
| 新增 Scripts/Audio/RunMusicBridge.cs | 集中处理 native 仅停音乐与场景恢复 |
| 修改 Scripts/Audio/CustomAudioController.cs | 来源管理、随机轮次切歌、安全停止、资源加载 |
| 新增 Scripts/Patch/CharacterPlaylistLifecyclePatch.cs | run/房间准备、转章 Task、退出清理 |
| 修改现有四个 MusicController*Patch.cs | 根据 owner 路由，普通战结算不停止角色歌单 |
| 新增 MusicControllerUpdateMusicPatch.cs | 保持章节缓存更新并抑制 native 叠播 |
| 修改 Scripts/TomorinModConfig.cs | UseModBgm=true |
| 修改 Scripts/MainFile.cs | 配置事件与 run/战斗事件的一次性订阅 |
| 修改 eng/zhs/settings_ui.json | 新开关标题和说明 |
| 新增 tests/CharacterPlaylistHarness/ | 状态机、转章、配置和回调测试 |

建议接口草图（设计 API，尚未实现）：

```csharp
enum CustomBgmOwner { None, Encounter, CharacterPlaylist }

// Audio
bool TryPlayPlaylistTrack(PlaylistDefinition playlist, int trackIndex);
bool TryPlayEncounterMusic(string trackId);
void StopOwnedMusic(CustomBgmOwner expectedOwner);

// Session
void BindRun(IRunState run);
void Reconcile();
void OnConfigChanged();
void CommitActTransition(ActTransitionToken token);
void ResetRun();
```

不再使用 BattleMusic 命名承载整个 run 的播放逻辑。现有文档文件名保留，便于继续引用。

### 7.1 原补丁的具体调整

- PlayCustomMusic Prefix：移除开头无条件 Stop。普通/原版 Boss 的 native 请求在有效歌单接管时抑制，不重启角色音乐；Mod Boss 请求让位并正常播放；失败则放行原请求。
- StopCustomMusic：角色仍应连续播放时保留角色 Stream，抑制或及时停止本体恢复的 FMOD BGM；被中断的 Boss 胜利时结束 Encounter 来源并进入 AwaitingNextAct，不协调为立即播放角色曲；关闭功能后的恢复调用用 bypass 标记避免重入。
- StopMusic：区分仅 native 停止与 run 真正退出。角色歌单仍有效时不因本体清音乐就一概停掉全局播放器；退出、转章、Boss 接管由会话明确处理。
- UpdateTrack：Progress=7 不能再停角色歌单；未发生替换的胜利保持播放，实际中断歌单的 Mod Boss 胜利停止 Boss owner 并进入等待。仍校验 label、当前战斗确已结束与匹配的战斗 token，其他同值参数不触发清理。
- UpdateMusic：让本体维护 bank 与 _currentTrack；有效角色接管时停止 native 音乐，保持当前自定义 Stream。该 Postfix 不推进索引，转章完成的提交点才切下一首。
- CombatManager.Reset：清除活动战斗绑定，正常房间移动不停止角色歌单，不重置 TrackIndex；等待下一章标记与中断基准属于 run 会话，不随战斗 Reset 清除。run 退出单独 ResetRun。
- 直接 PlayMusic 的兼容入口按 Encounter 来源执行，覆盖 Oblivionis 阶段曲。

Try 播放采用准备/提交两阶段：确认资源与节点可用后再停止 native；提交失败时恢复正确原音乐。停止函数直接检查已有播放器，不通过 getter 为一次 Stop 创建新节点。

## 8. 原音乐恢复、异常与音量

仅通过 bridge 的 `_proxy.stop_music` 停原生 BGM，不静音 Master、不停止环境音/SFX、不卸载 bank。字段或节点访问失败时放弃角色接管，记录一次诊断。

正常地图/普通战切换不需要恢复 native。只有关闭开关、失去适用角色、全部歌曲失败或退出接管范围才恢复：
- 普通地图/商店/休息点：恢复 _currentTrack 并重设当前场景参数。
- 原版专曲 Boss 战：恢复记录的 Encounter.CustomBgm；不能误恢复普通地图音乐。
- Mod Boss：保留/继续其当前阶段音乐，配置变化不得从头重播 Boss。
- Boss 胜利后的等待：正常停止 Boss 专曲，本功能不调用“恢复角色歌单”；奖励/地图的常规协调不能解除等待。原版结算流程如自行播放音乐则照常处理。
- 死亡、放弃、终局、退出控制器：只清理角色播放，由目标场景接管，不重启旧章节曲。

不能只调用 UpdateMusic（同曲目会 no-op）；可以采用 guarded StopCustomMusic 后重设正确参数，或 bridge 等价执行，且处理 _currentTrack 为空。恢复前先释放 owner 并使旧回调失效，避免递归接管。

缺单曲跳过；全部不可用回退原流程，在当前会话标记禁用并限制重试。音量为零是合法状态，不视为失败。采用每轮洗牌播放；不新增热重载、跨曲淡入淡出或音乐网络同步。

保留现有音量路径：Master 管总音量与后台静音，ApplyBgmVolume 应用音乐分类的平方曲线。不保存/改变用户音量来模拟接管。

日志仅记录曲目标识、索引、切换原因、Act 提交、配置变化、Boss 让位与失败回退；移除播放秒数记录，不逐帧刷日志。

## 9. 自动测试与游戏验收

| 类别 | 验证内容 |
| --- | --- |
| 连续播放 | 地图→普通战→奖励→地图，播放器 Play 次数不增加，Stream 不变化 |
| 房间 | 精英、原版 Boss、事件战斗、商店/休息/宝箱、地图面板不误停或切歌 |
| 自然结束 | A→B→A；单曲；重复曲目；旧 Finished 不生效 |
| 章节 | 真实下一 Act 消耗本轮下一首；同章重复调用不切；每个地图节点不切 |
| 时序 | EnterAct 异步成功才提交；异常/取消不提交；重复 ActEntered 不多推进 |
| 初始/读档 | 直接加载第二/三/四章仍从新一轮随机首曲；退出重载索引重置 |
| Stage | Glory→Stage 成功切一次；进入终局不算转章 |
| Boss | 仅 Mod Boss 让位；胜利停止专曲，奖励/地图不重播角色曲；下一章播放中断曲的下一首；复活阶段切歌正常 |
| 胜利分流 | 按实际中断记录判定；普通战与原版 Boss 胜利不 Stop/Play，结算时自然 Finished 仍有效 |
| 等待边界 | 重复结算、地图显示、Reset 不解除等待；转章失败继续等待；最终 Boss 无下一章不恢复；同章连续 Boss 不覆盖角色曲基准 |
| 迟到回调 | 被中断角色曲的旧 Finished 不推进索引；上一场迟到 CombatEnded 不停止下一章歌曲 |
| 配置默认 | 全新配置 true，旧配置缺键 true，保存 false 后重新启动仍 false |
| 配置切换 | 歌单中关闭恢复正确原音乐；开启从新一轮随机首曲；恢复默认生效；改其他配置不重播 |
| 配置/Boss | Boss 中切开关不停止/重播专曲；等待期间重启开关不能抢先恢复角色曲，下一章按最新配置处理 |
| 联机 | 各客户端依本地角色/开关；无本地身份不误选 Players[0] |
| 故障 | 清单错误、单曲/全部缺失、bridge 失败、重复停止不崩溃或无限循环 |
| 清理 | 普通 Combat Reset 保持音乐；退出 run 释放引用、回调和索引 |
| 非交互 | 不创建音频节点，不触碰 FMOD |

实测两首短音频验证真实 Finished、导入循环和章节切歌，再用正式歌曲完整验收。特别检查：
1. 地图中启动音乐，进入普通战没有短暂停顿或从头播放。
2. 歌曲自然播到第二首后进下一章，进入第三首，而非固定按 Act 序号选歌。
3. A 曲被 Mod Boss 专曲中断，胜利停止专曲；在奖励/地图等待不重播 A，下一章只播放 B 一次；另验证 Oblivionis 复活与 Boss 战中开地图。
4. 保存退出后加载到非第一章，重新打乱，从本轮首曲开始。
5. UseModBgm 在地图、普通战、原版 Boss、Mod Boss 中分别开关，原音乐恢复正确。
6. 音乐滑块、Master、后台静音、环境音与 SFX 正常。
7. 导出 PCK 后运行验证清单、MP3 和设置本地化，不只在编辑器中测试。

## 10. 实现顺序与交付

1. 补齐实际曲目与清单，沿用 music 目录；新增曲目关闭导入循环。
2. 加入 UseModBgm 和本地化，接通配置加载/变更通知。
3. 实现 Catalog/Policy 和纯会话状态；先验证未中断战斗胜利连续播放、Boss 中断后的等待、读档首曲、转章只取一次下一首。
4. 扩展播放器来源与 Finished；不实现秒数捕获或 seek。
5. 实现 native bridge，迁移现有补丁，接入章节异步提交与 Boss 优先级。
6. 执行自动测试、游戏听音和导出验收。

实际新增 MP3、JSON 与本地化后必须 `dotnet publish`；仅 `dotnet build` 不更新 PCK。Godot 导出目标使用 WarnAndContinue，不能只检查 publish 退出码，还要检查导出日志、PCK 更新时间和游戏实际加载结果。

本次只更新设计文档，未执行构建、发布或运行验收。现有其他工作区改动保持。

## 11. 依据

项目现有 CustomAudioController、四个音乐补丁、TomorinModConfig、MainFile、StageActTransitionPatch、settings_ui，以及本机游戏 DLL 与 BaseLib DLL。BaseLib 配置结构也参考旁边源码工程，ConfigChanged / OnConfigReloaded 已用安装 DLL 核对。

Godot 4.5.1 随附 XML API 文档确认自然 Finished 与 Stop 的区别、AudioStreamMP3.Loop 行为；新版无需读取播放秒数。参考：
- [AudioStreamPlayer](https://docs.godotengine.org/en/4.5/classes/class_audiostreamplayer.html)
- [AudioStreamMP3](https://docs.godotengine.org/en/4.5/classes/class_audiostreammp3.html)


## 12. 实现与验证记录（2026-09-29）

已接入 `CharacterPlaylistCatalog`、`CharacterPlaylistState/Policy`、`CharacterPlaylistSession` 和 `RunMusicBridge`；现有四处音乐补丁已按来源路由。`UseModBgm` 默认为 true，配置说明采用已核对的 BaseLib `.hover.desc` 后缀。通过 `RoomEntered`、`CombatEnded`、`SetRunState` 与异步 `EnterAct` 完成回调绑定生命周期；普通胜利不停止播放器。旧会话/旧播放器回调与旧控制器退出不能影响新会话。

首次实现时用户授权暂用 Boss 曲占位，当时清单如下；当前实际歌曲已由用户替换，以资源目录中的 JSON 为准：

```json
{
  "version": 1,
  "tomorin": ["AnonBgm"]
}
```

替换步骤：
1. 把 MP3 放入 `STS2_Tomorin_Mod/sound/music/`。
2. 修改同目录 `character_playlists.json` 的tomorin 数组，填写需要参与随机播放的文件基名（数组顺序不决定播放顺序），不带 `.mp3`，保留大小写。不要填路径。
3. 新歌建议设置 Godot 导入 `loop=false`；运行时也会在资源副本上关闭 Loop。占位 Boss 原资源的循环设置保持不变。
4. 执行 `dotnet publish`，让歌曲、清单和本地化进入 PCK；重启游戏以重新载入清单。

只有一首时，自然结束会从头再次播放；进入下一章也从该曲 0 秒开始。以后填入多首无需改 C#。索引只保留在内存，不写入存档。

验证：工作区构建通过（现有项目警告仍存在）；`tests/CharacterPlaylistHarness` 的 34 个集成场景通过，运行真实的生产音频/会话/补丁代码和 Harmony，游戏与音频设备由独立测试程序集模拟。另在 Godot 4.5.1 中加载实际导出 PCK，确认Tomorin 占位歌曲、清单和中英文配置说明可读，并验证自然结束信号与 Boss 原资源 Loop 不被修改。

游戏内 FMOD 实际听感、联机和第三方 Mod 的组合尚未人工验收。
本次 DLL 和 PCK 已写入游戏 Mod 目录。Godot 编辑器导出阶段仍报告无法加载 sts2 程序集，并返回 -1（MSBuild 将其记为警告）；因此未以 publish 退出码判定成功，而是额外挂载实际安装目录中的 PCK，读取资源并运行音频结束信号检查（BGM_PCK_OK），同时核对已安装 DLL 与构建输出的哈希。

### 伪随机修订验证

新增多轮无重复、轮次交界不连播同曲、多种随机种子、随机首曲、转章/Boss/配置共用剩余队列、失败转章不消耗曲目、坏资源排除等检查。共 34 项检查通过；其中轮次测试覆盖 50 个种子、1/2/3/7/17 首曲目和连续 8 轮。实际游戏听感仍需游戏内验收。