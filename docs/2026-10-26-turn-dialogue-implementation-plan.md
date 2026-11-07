# 回合对话 Power 与战斗等待演出实施计划

## 状态与依据

- 状态：实现、完整自动化验证、独立验收及项目文档和 Memory 收尾已完成；完整游戏交互验收作为独立后续项保留。
- 日期：2026-10-26。
- 设计依据：Basic Memory `TomorinMod` 项目中的 v3 最终确认稿。
- 设计标识：`tomorin-mod/designs/回合对话-power-与战斗等待演出设计`。
- 对应任务：Memory `TODO List` 中的“回合对话 Power 与战斗等待演出”。
- 本任务不使用 superpowers；允许在当前工作区实施，保留所有既有及未跟踪改动。

## 评估结论

设计可行，当前未发现必须改变设计合同的接口缺口或严重结构冲突：

- 现有 `BasePowerModel` 可承载隐藏 Single Power，运行状态放在 mutable 实例中。
- 当前安装游戏程序集支持 `AfterApplied`、`AfterRemoved`、`IsVisibleInternal`、`ShouldPlayVfx` 及异步回合 hook。
- `PowerCmd.Apply` 会 await `AfterApplied`，可保持初始演出与战斗命令链一致。
- 项目现有 `CustomAudioController.PlaySfx` / `CustomSfxPlayer.Stop` 可复用，不增加语音播放器或共享音频所有权系统。
- 当前游戏提供 `NRun.GlobalUi`、`NCapstoneContainer.Changed`、子菜单栈和原生动画触发接口，可实现局部遮罩、菜单顺序与动作请求。
- 仓库暂不存在同名 Dialogue 实现，不需要迁移既有 Boss 剧情。

实施注意事项：

- GUI 层级必须同时验证绘制、树顺序和命中，不能仅设置 ZIndex。
- 原版菜单的暂停状态由原版持有，本机制不得主动 Pause/Unpause 战斗。
- 取消和自动移除不得反向等待当前正在阻塞的播放调度任务。
- 全量测试并不等于运行 solution；测试项目未全部纳入主 solution，必须清点脚本、Harness 和 Godot 入口。
- 自动化测试结果与真实游戏验收分开记录；未实际执行的渲染、手柄及保存退出验收不得宣称通过。

## 范围

交付隐藏 Power 基类、不可变脚本定义、局部队列播放与遮罩、施加命令、输入窄拦截、行为测试和接入文档。

不新增实际 Boss 剧情、语音或动画素材，不接入联机同步，不增加全局对话协调器、独立语音系统、动画适配层、媒体自然完成等待或移除后的历史防重账本。

## 任务一：测试入口和基线

执行进度：

- [x] 既有工作区改动已核对并保留。
- [x] `gpt-6-luna` 完成基线构建与全量入口验证，记录在 `.godot/mono/temp/DialogueValidation/baseline`。
- [x] 已按用户补充将完成验收模型改为 `gpt-6-luna`。
- [x] 核心调度、异步播放与 Overlay/InputPatch 实现已集成，主项目构建通过。
- [x] 新增核心行为 Harness 的 Debug、Release 均通过；主代理复跑 Debug 63/63 通过。
- [x] 真实 Godot UI 探针 23 项、net9 Harmony 实际补丁探针 16 项通过；合并入口强制验证两组退出码与标记。
- [x] gpt-6-luna 完整独立复验所有 15 个测试原入口及独立 Harness；核心 Debug/Release 最新各 67 项通过。
- [x] 项目文档和 Memory 状态已更新并读回确认；已移除原实施任务和设计中的实施标志，未执行的完整游戏验收单独保留。

1. 保留当前工作区已有改动；特别是不修改 ScreenBreak 原型的未跟踪文件。
2. 清点 `tests` 下全部 PowerShell、xUnit、可执行 Harness 和 Godot 验证入口，合并包装脚本重复调用的项目。
3. 在实施前运行适用基线，记录既有失败与环境依赖，避免通过删除或放宽无关测试获得通过。
4. 为新增测试建立 `tests/DialogueHarness`，使用可控 UI、音效、原生触发和表现帧时钟替身；优先复用已有 Harness 构建约定。

## 任务二：脚本合同与局部调度

目标文件：

- `Scripts/Dialogue/DialogueDefinitions.cs`
- `Scripts/Powers/Dialogue/BaseTurnDialoguePower.cs`
- `Scripts/Commands/DialoguePowerCmd.cs`

实施内容：

1. 定义 `DialogueSpeaker`、`DialogueTextId`、`DialogueLineDefinition`、`DialogueTurnBlock` 与只读脚本接口。
2. 对脚本集合进行必要快照，避免运行状态写入静态或 canonical 模型；拒绝负值或非有限时长等无效配置，不推导媒体时长。
3. `ApplyOnce<T>` 检查单人模式、当前战斗及 Owner 已有同类 Power，正常 await `PowerCmd.Apply<T>`；不创建 `new TPower()` 作为运行模型。
4. Power 隐藏且不播放施加/移除 VFX；存在标记与剧情计数独立。
5. `AfterApplied` 初始化局部计数、起始 Side、剩余块集合并立即 await 初始匹配队列。
6. `BeforeSideTurnStart` 仅在 Side 改变时推进计数，按计数和 Side 联合匹配，声明顺序播放；不使用 RoundNumber。
7. 同阵营重复观察不推进或重播；空块正常消费，空脚本与仅初始队列脚本可在施加链内完成。
8. 当前段结束保留未来块，全部块完成后在播放清理结束之后自动 Remove。

## 任务三：逐句播放与资源清理

目标文件：`Scripts/Dialogue/TurnDialoguePlayback.cs`。

1. 按 Self / AllPlayers 解析实际说话者，保持文本与角色绑定；每句语音仅调用一次。
2. 使用 LocString 查询并格式化文本；缺表、缺键或格式化失败记录包含 Power、计数、Side、Table/Key 的错误日志，显示设计指定的中文缺失提示。
3. 使用原生气泡并由本句主动结束，不等待气泡 Tween。
4. 可选语音经过资源存在检查后调用现有 sound；可选动作仅请求原生支持的触发。
5. 从本句呈现开始按 Godot 表现帧 delta 计时，不使用媒体长度、文本长度、阻塞等待或后台线程操作 Godot。
6. 定时、点击和移除共用本句完成信号；旧句完成不能跳过下一句，菜单操作不调用快进。
7. 句子结束停止本句发起的 sound、清除气泡、对触发过动作的角色请求 Idle；不等待媒体自然完成。
8. Power 移除、战斗结束、Owner 离开和宿主退出走幂等局部清理；先清理表现与订阅，再结束当前等待。

## 任务四：遮罩、菜单和输入窄拦截

目标文件：

- `Scripts/Dialogue/TurnDialogueOverlay.cs`
- `Scripts/Patch/TurnDialogueInputPatch.cs`

实施内容：

1. 每个 Power 持有自己的宿主、透明全屏 mask 与气泡层；普通战斗/浏览 UI 低于 mask，原版菜单和确认页高于剧情层。
2. 结合 GlobalUi 树顺序、菜单/子菜单变化和命中处理，不仅依赖 ZIndex；结束后撤销自己的临时排序并断开订阅。
3. 只对可用的原生暂停按钮区域让出命中，不转发点击、不放行整个 TopBar。
4. mask 只消费当前次鼠标按下，菜单打开时不快进；表现帧计时、声音和动画仍继续。
5. `_Input` 在菜单关闭时拦截战斗/浏览快捷键和手柄动作，保留原生 pauseAndBack/back；菜单打开时不接管菜单输入。
6. 当前战斗实际持有的剧情 Power 中存在正在播放者时，窄拦截手牌操作、TryManualPlay、药水入队/选目标、结束回合两个入口。
7. 在动作创建或 IsQueued 设置前阻止操作，避免演出结束后延迟执行；不建立静态会话、全局队列或跨 Power 锁。

## 任务五：行为测试和验证

测试仅验证状态关系、配置驱动结果、顺序和调用效果，不断言生产配置必须等于某个具体数字。

覆盖矩阵：

- 获得后独立计数、双方切换递增、同阵营额外回合不变、中途获得不继承全局轮次。
- 初始队列阻塞施加链、同边界不重播、计数/Side 匹配、相同边界多块声明顺序。
- 无队列不创建遮罩，空脚本/初始即完成自动移除，中间段保留未来调度。
- Self 绑定 Owner，AllPlayers 同时呈现且语音不随气泡重复。
- 配置时长驱动推进，媒体早结束或未结束均不改变时序；缺少可选媒体不阻塞。
- 点击与定时竞争只结束当前句，旧回调不影响后继句。
- 菜单点击不快进、计时继续、不改变菜单暂停状态；暂停按钮命中保留。
- 出牌、药水和结束回合在动作入队前被拦截，演出后不补执行。
- 缺文本的精确提示及带定位信息的日志。
- 外部移除、战斗结束、场景退出的清理顺序、等待释放与无残留订阅。
- 重复 ApplyOnce 不调用 Apply、不重置或重播；没有跨战斗历史账本。

验证分层：

1. 运行新增行为 Harness 和相关游戏程序集集成检查。
2. 运行仓库全量已有自动化测试，包括脚本包装入口、独立 Harness 和适用 Godot 探针。
3. 运行 `dotnet build`，要求无编译错误；若新增或修改 Godot 资源，再执行 `dotnet publish` 并检查实际导出结果，不仅依赖顶层退出码。
4. 在代码完成后由用户最新指定的 `gpt-6-luna` SubAgent 独立复跑构建与测试、检查新测试无固定生产配置数字断言；所有 SubAgent 禁止递归派生。
5. 附真实游戏验收清单，分别记录实际执行结果与待人工验证项目；不将替身测试等同真实输入/渲染验收。

## 任务六：文档与 Memory 收尾

1. 更新 `CLAUDE.md` 中的接入规则、单人限制、生命周期和测试入口。
2. 向根目录 `日志.txt` 记录改动、验证命令、结果及剩余限制。
3. 向根目录 `文档.txt` 记录需求、公开接口、脚本编写约定、调用方一次性责任和游戏验收方式。
4. 完成对应工作后，通过 Basic Memory CLI 精确更新设计的实施状态、移除该任务已完成的 TODO 标志；不能提前删除尚未验证的事项。
5. 读取并更新 Memory `TODO List`，移除已完成的当前任务；若真实游戏验收未实际完成，明确保留尚未完成的验收事项而不是声称全部完成。
6. 读回设计与 TODO，确认只修改当前任务内容且未影响其他事项。

## 编码约束与生成物

- 本次新增或修改的类、方法及测试辅助类型均使用 UTF-8 中文注释；不顺带重写无关模块。
- 手写源文件通过补丁工具修改；构建器生成的 `.g.cs`、Godot 元数据及其他自动生成物由对应工具生成，不手动编造。
- 所需工具不可用时停止相关任务并反馈，不伪造构建、测试或模型验证结果。

