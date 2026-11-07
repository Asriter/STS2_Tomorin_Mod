# 回合对话 Power

## 接入方式

本机制只提供单人战斗演出能力，不附带任何 Boss 剧情或新媒体资源。

1. 创建一个具体能力，继承 `STS2_Tomorin_Mod.Powers.Dialogue.BaseTurnDialoguePower`。
2. 覆写 `DialogueScript`，返回按声明顺序排列的 `DialogueTurnBlock` 集合。
3. 在剧情触发点正常 `await DialoguePowerCmd.ApplyOnce<TConcreteDialoguePower>(choiceContext, owner, applier, cardSource)`。
4. 调用方负责保证同一战斗只安排一次施加；不要使用后台任务或不等待的调用。

具体能力仍由游戏 `ModelDb` 与 `PowerCmd.Apply<T>` 创建运行实例，不能在游戏初始化后通过构造器创建模板模型。基类自身为抽象能力，不需要添加图标、本地化说明或实际剧情。

`ApplyOnce` 在 Owner 已持有同类能力时返回现有对象，不重播初始剧情、不重置局部计数。播放完毕后能力可能已经自动移除，因此返回对象不代表 Owner 此刻仍持有它。移除后不维护历史防重账本。

## 脚本合同

| 类型或字段 | 语义 |
| --- | --- |
| `DialogueSpeaker.Self` | 由能力实际 Owner 说话，不替换成当前玩家。 |
| `DialogueSpeaker.AllPlayers` | 当前战斗中有效玩家同时显示本句，相同语音只播放一次。 |
| `DialogueTextId(Table, Key)` | 本地化表和键。 |
| `DialogueInstruction` | 队列指令的公共基类，由 Power 统一调度。 |
| `DialogueLineDefinition` | 包含 Speaker、TextId、可选 VoiceId、显式 PauseSeconds、可选 AnimationTrigger。 |
| `DialogueBgmInstruction(BgmId)` | 独立的切换 BGM 指令，执行后立即推进下一条指令。 |
| `DialogueTurnBlock(TurnIndex, Instructions)` | 仅按相对回合计数配置，包含不可变指令快照，不需要初始阵营；原有 Lines 构造继续可用。 |
| `Instructions` / `Lines` | Instructions 是实际执行的完整队列；Lines 保留为只含台词的兼容查询。 |
| `TurnIndex` | 从获得能力时开始计算的独立阵营切换次数，不是游戏 RoundNumber。 |
| `Side` | 可空的兼容过滤条件；默认 null，不限制阵营。旧三参数构造仍可显式限制阵营。 |
| `PauseSeconds` | 整句展示时间，不是语音结束后的额外等待。 |

初始计数为 0，在 `AfterApplied` 内立即播放。每次真实交换回合权，局部计数递增 1：0 → 1 → 2 → …，不受初始阵营影响；同阵营额外回合或重复钩子不推进、不重播。同一计数的多个匹配块按声明顺序拼接。

优先使用 `new DialogueTurnBlock(turnIndex, lines)`，无需推算获得时是哪一方或后续是哪一方。只有旧三参数接入主动指定 Side 时才会额外过滤，基类不修复此类显式配置的不可达脚本。空台词块会被正常消费，空脚本会在施加链内完成并移除，不创建遮罩。

中间段结束只隐藏遮罩，保留未来配置块；全部块完成后才通过 `PowerCmd.Remove(this)` 自动移除。运行中的计数、进度、取消令牌和 UI 不存入 canonical 模型或静态脚本。

## 队列中的切歌指令

在 `BaseTurnDialoguePower.DialogueScript` 的指令列表中直接插入 `DialogueBgmInstruction`：

```csharp
protected override IReadOnlyList<DialogueTurnBlock> DialogueScript =>
[
    new(0,
    [
        new DialogueLineDefinition(DialogueSpeaker.Self,
            new DialogueTextId("powers", "第一句文本键"), null, 5, null),
        new DialogueBgmInstruction("曲目名"),
        new DialogueLineDefinition(DialogueSpeaker.Self,
            new DialogueTextId("powers", "第二句文本键"), null, 5, null)
    ]),
    new(2, [new DialogueBgmInstruction("另一首曲目")])
];
```

获得 Power 时播放第一句，等它自然结束或被点击结束后切歌，再播放第二句。
局部阵营切换次数到 2 时执行另一条独立切歌指令，无需配置台词。
混合队列中的台词请显式写 `new DialogueLineDefinition(...)`，以便与其他指令区分；原有纯台词脚本无需修改。

曲目名对应 `res://STS2_Tomorin_Mod/sound/music/曲目名.mp3`，不含路径和扩展名。
切歌指令不会显示气泡、播放语音、请求动作或等待音乐结束；同回合的多个块也按声明顺序统一执行。
Power 被移除、持有者死亡或战斗退出后，尚未执行的切歌指令会随队列取消。
已经切换的音乐继续交由现有音频控制器管理，后续台词结束或 Power 移除不会回滚曲目。
资源缺失或加载失败会记录带 Power、TurnIndex 和 Side 的警告，然后继续后续指令。
仅修改 C# 执行 `dotnet build`；新增音乐资源后需 `dotnet publish`。

## 等待与表现

- 逐句使用 `await` 等待本句完成信号，Godot 主线程继续渲染和处理原版菜单。
- 定时由 Godot 表现帧 delta 驱动，不使用阻塞休眠，不操作 `SceneTree.Paused`，不读取语音或动画长度。
- 点击遮罩只结束当前句；定时与点击竞争不能把同次操作传给后继句。
- 台词结束或移除时主动清理气泡、停止该句发起的音效并发送原生 Idle，不等待媒体自然完成。
- 语音复用 `CustomAudioController.TryPlaySfx` 和共享 `CustomSfxPlayer`，支持带扩展名的 WAV／MP3 路径；旧的不带扩展名编号仍按 MP3 解析。本机制不创建独立播放器，也不隔离其他能力对共享 sound 的使用。
- 动作仅调用原生 `NCreature.SetAnimationTrigger`，缺失触发按原生无动作处理，不增加动画适配器。
- 缺少可选语音或动作不会跳过文本或改变时长。
- 缺表、缺键或文本格式化失败均记录含 Power、TurnIndex、Side、Table/Key 的错误日志，并精确显示“文本缺失！！！！”。

## UI 与输入

普通战斗和浏览 UI 低于透明遮罩，剧情气泡高于遮罩，原版菜单及确认页高于剧情层。绘制顺序与 GUI 命中顺序同时处理，不能只依赖 ZIndex。

遮罩只为可用的原生暂停按钮区域让出命中，不放行整个 TopBar。原版暂停和返回入口保留；菜单打开后，对话计时、语音和动画继续，菜单操作不快进。

演出期间，手动出牌、药水使用及结束回合在创建或入队动作之前被阻止，避免对话结束后补执行。活动状态只查询当前战斗实际持有的剧情能力，不存在静态全局会话、全局队列或跨能力锁。

对话结束不会主动解除菜单暂停。保存退出沿用原版生命周期，不添加逐句存档或恢复系统。联机和非交互模拟不启动本地等待。

## 生命周期

外部移除、持有者死亡或离开、战斗结束以及宿主退出都会取消本地播放。先清理本能力的声音、动作请求、气泡、遮罩和事件订阅，再唤醒当前等待。`AfterRemoved` 不反向等待当前播放任务或动作队列。

`TurnDialogueLifecyclePatch` 在原生保存退出和战斗房间退树之前清理当前房间实际持有的剧情能力，因此尚未创建遮罩和段落间关闭遮罩的 Power 也不会留下订阅。该入口只取消局部等待，不改变原版退出流程。

共享 sound 节点属于现有音频控制器，不被能力销毁。只释放本能力自己创建的 UI。

## 验证入口

- `tests/TurnDialogue.Tests.ps1`：执行生产核心源码的异步行为 Harness。
- `tests/DialogueHarness`：配置驱动的计数、顺序、取消、生命周期与文本错误测试。
- `tests/TurnDialogue.Godot.Tests.ps1`：真实 Godot 控件树、GUI 输入和实际 Harmony 安装的探针；游戏对象使用测试替身，不启动完整游戏。
- `dotnet build`：验证实际安装游戏程序集和 Harmony 入口的编译兼容性。

测试不固定断言生产脚本的配置数字；输入脚本决定预期，重点检查前后状态关系、对象身份、声明顺序和调用效果。测试替身不等于真实游戏渲染或输入验收。

`TurnDialogue.Godot.Tests.ps1` 先执行 `tests/DialogueHarmonyHarness` 的 .NET 9 托管进程，真实安装两个生产 Patch 并检查入口副作用；再启动真实 Godot 验证 UI。两组进程退出码和独立通过标记都是入口成功条件。这样不依赖 Godot 默认选择的 CoreCLR 是否受现有 Harmony 支持，也不会把安装失败后的跳过算作通过。

2026-10-26 验证记录：主项目构建无错误，172 条警告与实施基线一致；新增核心 Debug/Release 各 67 项通过，Harmony 16 项通过，Godot UI 23 项通过。`gpt-6-luna` 独立复跑了全部 15 个 PowerShell 原入口、其余独立 xUnit 与可执行 Harness、真实 Godot 资源及渲染检查；均完成验证。完整日志位于 `.godot/mono/temp/DialogueValidation/final`。本机缺少系统 PowerShell 7 时使用项目忽略目录内的隔离工具，没有修改系统 PATH。

没有修改 Mod 的 Godot 场景或媒体资源，隔离测试工程不属于 Mod 发布资源，所以本次仅部署构建出的 DLL，没有重新导出 `.pck`。

## 双方与跨回合演示

实现计划：将演示 Power 施加给存活敌人；初始块保留玩家两句并追加敌人一句；首次阵营交换后再播放敌人一句；验证逐句快进、段落间释放输入及最终移除；构建并发布包含新文本的 PCK。不接入正式 Boss。

在单人战斗中打开开发控制台，输入 `tomorin_dialogue`。命令自动收起控制台，把 `DemoTurnDialoguePower` 施加给战斗列表中第一个存活敌人。获得时（局部回合 0）玩家连续说两句、该敌人回应一句。初始对话结束后恢复战斗操作，Power 留待首次阵营交换；交换后该敌人再说一句，结束后自动移除能力。每句等待 8 秒，点击只结束当前句。全部完成后可再次运行命令重播；等待后续期间重复运行不会重置进度。

玩家台词为“等一下……这首歌，我还想再听一次。”和“嗯，这次我会好好唱到最后。”；敌人初始回应“那就让我听听，你的歌声吧。”，交换回合权后说“现在，轮到我回应了。”。演示没有语音与动作资源依赖。敌人提前死亡或离场时按基类生命周期取消，不由其他敌人接替。

配置位置：

- `Scripts/Powers/Dialogue/DemoTurnDialoguePower.cs`：使用双参数 `DialogueTurnBlock(TurnIndex, Lines)`，不配置阵营；`Lines` 声明顺序就是播放顺序。`TurnIndex = 0` 表示获得时，`TurnIndex = 1` 表示首次交换回合权。无论在哪一方获得，计数都会在每次真实交换时递增，同阵营额外回合不递增。
- `STS2_Tomorin_Mod/localization/{zhs,eng}/powers.json`：修改 `.line1`、`.line2` 和 `.enemy_line1`、`.enemy_line2` 键的字符串即修改台词；两种语言都需要维护。
- `DialogueTextId("powers", "完整文本键")`：第一个参数是 JSON 表文件名（不带扩展名），第二个是其中的完整键，不自动补前缀。
- `Speaker` 用 `Self` 表示持有者，用 `AllPlayers` 表示所有有效玩家；`PauseSeconds` 是该句等待秒数，`VoiceId` 与 `AnimationTrigger` 不使用时设为 `null`。

正式代码中使用原生异步施加链，不需要启动后台任务：

```csharp
await DialoguePowerCmd.ApplyOnce<DemoTurnDialoguePower>(choiceContext, enemy);
```

这里的 `enemy` 是对话中发言的敌人。施加时的 `await` 只等待初始块播放或取消；后续块由阵营切换钩子自己的 `await` 等待，不阻塞玩家正常结束回合。两段之间没有遮罩和输入锁；后续段结束后能力自动移除。本入口只防止仍持有时重复施加，不阻止移除后重播。修改本地化后必须 `dotnet publish` 才会更新游戏读取的 PCK，只有 `dotnet build` 不足以更新台词。

## 真实游戏验收清单

以下项目需要实际运行后单独记录结果，不能仅凭 Harness 通过勾选：

- [ ] 在双方阵营各自施加测试剧情，观察初始 await 与双方回合开始边界的等待。
- [ ] 验证同阵营额外回合不重复播放，中途获得不继承全局轮次。
- [ ] 验证正常气泡和缺失文本提示、Self 说话位置及 AllPlayers 同时呈现。
- [ ] 验证现有 Mod sound 与原生动作，点击后声音停止并请求 Idle。
- [ ] 验证鼠标、快捷键和手柄不能提交战斗动作，演出后没有延迟动作。
- [ ] 验证暂停按钮、菜单、设置、图鉴与退出确认均位于剧情层之上。
- [ ] 验证菜单操作不快进，菜单期间计时继续，对话结束不解除菜单暂停。
- [ ] 验证外部移除、战斗结束、Owner 离开和保存退出不会留下声音、节点或等待。

