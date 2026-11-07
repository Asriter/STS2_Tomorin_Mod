# 战斗视觉队友

`CompanionCmd` 根据玩家和对象场景召唤纯视觉队友，不创建 `Creature`、宠物、血条、意图、碰撞或战斗目标，不阻塞战斗。不需要 Harmony 补丁。所有接口在 Godot 主线程调用。

```csharp
using STS2_Tomorin_Mod.Commands;

// 当前关卡须先声明此队友；入场预加载完成后，两种重载均只读取缓存。
var companion = CompanionCmd.Summon(player,
    "res://STS2_Tomorin_Mod/scenes/companions/good_ending_anon.tscn");
// PackedScene 重载只接受本体缓存中已加载的同一个场景对象。
// var companion = CompanionCmd.Summon(player, preloadedScene, instanceId: "story-ally");

companion?.PlayAnimation("idle_loop", loop: true);
companion?.Say("我会陪在你身边。", seconds: 3);
// companion?.Say(new LocString("your_table", "YOUR_KEY"), seconds: 3);
companion?.ClearSpeech();
companion?.Dismiss();
```

## 关卡名单与入场预加载（2026-10-29）

队友由关卡脚本预先声明，地图通过选择该 Encounter 来选择其队友名单。未配置名单的关卡默认禁止召唤，包括从其他房间残留在缓存里的场景。资源定义与运行时实例分开：配置类只保存路径，不创建 Godot 节点。

已有自定义遭遇可将基类由 `CustomEncounterModel` 改为 `CompanionEncounterModel`，构造参数保持原样，并增加：

```csharp
using STS2_Tomorin_Mod.Companions;

public override CompanionRoster AllowedCompanions => CompanionCatalog.GoodEnding;
```

也可为每关声明独立名单（建议保存为静态只读配置）：

```csharp
private static readonly CompanionRoster Roster = new(
[
    new CompanionDefinition("story-ally",
        "res://MyMod/scenes/companions/ally.tscn",
        voicePath: "res://MyMod/sound/ally-enter.wav")
]);
public override CompanionRoster AllowedCompanions => Roster;
```

`CompanionEncounterModel.ExtraAssetPaths` 自动合并原遭遇资源与名单资源，保留本体的预加载机制，无需 Harmony 补丁。流程是：

1. 本体生成遭遇，调用 `PreloadManager.LoadRoomCombatAssets`。
2. 名单的 PackedScene、可选语音和原生气泡场景进入本次房间资源集；Godot 随场景加载骨骼、图集、纹理等依赖。
3. `CombatRoom` 等待本体 `WaitForCompletion()` 后才创建战斗界面和启动战斗。
4. `Summon` 先检查当前实际遭遇白名单，再确认本体缓存命中；实例化已缓存的场景，不调用 `ResourceLoader.Load`。PackedScene 重载同样检查白名单、缓存及对象身份，不能绕过限制。
5. `CompanionCmd.TryPlayVoice(player, scenePath)` 播放名单中已缓存的语音；`Say` 也先检查气泡缓存。缺失配置或资源时返回 `null`／`false` 并写日志，禁止同步回退加载。

下一房间的资源保留和卸载继续由本体管理，不增加永久场景／语音缓存。恢复存档时重新读取 Encounter 配置并走相同的原生入场加载流程。`PreloadManager.Enabled = false` 时不会为召唤额外同步加载，属于调试设置下的主动跳过。

当前 `TrueShadowTomorinBoss` 使用四人 `GoodEnding` 名单，从完整遭遇第一条血入场前就加载，覆盖同房间的真影灯转场。普通影灯关卡不继承这份授权。新增地图关卡应在自己的 Encounter 中显式选取名单。

本优化移除了出牌时的资源加载；Godot 创建实例、首次绘制和动画本身仍有运行成本，不保证所有机器上的帧时间完全不变。

本轮验证：80 项真实模型回归与 118 项隔离 Godot 检查通过。Godot 探针使用实际发布 PCK 和真实线程加载接口，覆盖白名单隔离、重复召唤、PackedScene 对象身份、场景／语音／气泡缓存缺失，以及禁止同步加载回退；游戏状态和气泡美术仍使用测试宿主桩。只修改 C# 与文档，已通过 `dotnet build` 部署 DLL，资源包无需变更。日志位于 `.tmp/companion-preload-*.log`。

## 场景约定

使用独立的纯视觉 `.tscn`，不必绑定 C# 脚本或继承本体生物场景。

```text
CompanionRoot (Node2D)           Position：相对玩家根节点／脚底的站位
├─ Visuals                      Sprite2D、AnimatedSprite2D 或 SpineSprite
├─ TalkPos (Marker2D)            必需，气泡位置，相对本场景根节点
└─ AnimationPlayer              可选，用于播放普通 Godot 动画
```

根节点的 `Position`、`Scale`、`ZIndex` 原样保留。召唤时挂到玩家 `NCreature` 下，继承玩家站位、战斗镜头和缩放；不要将站位写成屏幕坐标。嘴部锚点的路径必须是根节点直接子节点 `TalkPos`，可以由 AnimationPlayer 动画驱动。

原生气泡挂到嘴部锚点，跟随移动与缩放。若希望只缩放形象而保持气泡字号，应缩放 `Visuals`，而非场景根节点。场景中的 Control 和气泡子控件关闭鼠标命中及焦点；不要在纯视觉场景中加入自行处理战斗输入的脚本。

## 动画

`bool PlayAnimation(string animationName, bool? loop = null)` 按场景中的实际动画名播放：

1. 有根节点直接子节点 `AnimationPlayer` 时，优先使用它，支持 `library/animation`。
2. 否则使用 `Visuals`：支持 `AnimatedSprite2D` 和本体 `MegaSprite` 绑定的原生 `SpineSprite`。
3. 普通静态形象也可召唤，播放动画返回 `false`。

`loop == null` 保留 AnimationPlayer / SpriteFrames 的当前资源配置，Spine 默认单次。显式 `true/false` 覆盖循环设置；Godot 动画资源复制到本次召唤实例后才修改，不污染其他队友。重复播放会从头开始。缺少动画、宿主已失效时返回 `false`。单次播放结束保持末帧，不自动切回待机；需要时由调用方再次播放待机。

## 说话与生命周期

`Say(string | LocString, seconds = 3, side = DialogueSide.Left, color = VfxColor.White)` 返回本体 `NSpeechBubbleVfx?`，使用本体的出现、文字和消失动画。新句立即隐藏并释放旧句；本体按自己的动画时间销毁气泡，`seconds` 是传给原生效果的时长，不是动作队列等待时间。空文本和非正／非有限时长抛出参数异常。`CurrentSpeech` 返回当前仍有效的气泡。

`Summon` 在非交互模拟、无战斗、无玩家视觉节点或玩家已死亡时返回 `null`；场景根节点不是 Node2D 或缺少 TalkPos 时抛出参数异常并清理实例。没有自动保存或跨房间恢复。玩家／房间节点释放时，队友及气泡一起释放。旧句柄在房间切换、战斗结束或持有者进入另一场战斗后不能再播放动画或说话。

同一玩家与 `instanceId` 重复召唤返回已有队友；默认 ID 是场景资源路径。无路径或未进入关卡预加载缓存的内存 PackedScene 不再允许临时召唤。同一场景需要多个队友时传入不同 ID。相同 ID 已存在时保留现有场景。`CompanionCmd.Find(player, instanceId)` 查询已有队友，`Dismiss` 幂等，移除后同帧可重新召唤。

这是本地表现接口，不同步网络事件。联机时应由已有同步的战斗／剧情入口在各端调用，控制台演示只影响本机。

## 游戏内演示

新增场景需要 `dotnet publish`。进入已配置并预加载队友的战斗后打开控制台：

```text
tomorin_companion summon
tomorin_companion anim idle_loop loop
tomorin_companion say 我会陪在你身边。
tomorin_companion dismiss
```

演示选取当前关卡名单中的第一名队友，不再临时加载固定示例场景。修改对应 `.tscn` 根节点的 `position` 即可改变站位，无需修改 C#。

### 好结局队友站位（2026-10-27）

五人从左到右为爱音、素世、灯、立希、乐奈；爱音／灯／乐奈位于前排，素世／立希向后抬高 90 个场景单位，形成 M 型。后排场景设置 `show_behind_parent = true`，运行时包装沿用这一设置，遮挡关系不依赖召唤顺序；保留正常 Z 层级，避免后排被战斗背景盖住。灯的位置不变。

| 成员 | 相对灯的 Position | Visuals 缩放 |
|---|---|---|
| 爱音 | `(-360, 0)` | `(0.575582, 0.575582)` |
| 素世 | `(-180, -90)` | `(0.62614, 0.62614)` |
| 灯 | `(0, 0)` | 原场景 `(0.607, 0.607)` |
| 立希 | `(180, -90)` | `(0.577975, 0.577975)` |
| 乐奈 | `(360, 0)` | `(0.620549, 0.620549)` |

各人的源动画裁切高度不同，沿用现有角色场景的等高参数，使首帧待机显示高度均约 278 个场景单位。队友改用正 X 缩放，与灯保持相同朝向；嘴部锚点调整为 `(30, -235)`。所有位置与尺寸仍直接配置在各自 `.tscn` 中。

本轮已从实际 PCK 渲染五人预览，并通过现有 89 项 Godot 检查。部署只替换这五份队友场景及必要的运行时后排配置；原包其余 1380 项资源逐一核对保留。预览、包核验日志、原包备份和部署哈希记录位于 `build/companion-layout-release`。

## 验证

```powershell
dotnet build
dotnet publish
pwsh -NoProfile -File tests/Companion.Godot.Tests.ps1
```

隔离 Godot 探针直接链接生产实现，验证站位、资源隔离、真实 Godot 动画、输入配置、生命周期与失败清理，并从实际发布 PCK 加载演示场景，通过本体 MegaSprite 验证原生 Spine 轨道。游戏状态和气泡美术边界使用桩；原生气泡 API 兼容性由生产构建检查，完整游戏内观感与操作使用上述控制台入口验收。

### 本轮验证与部署（2026-10-26）

- 生产构建通过，隔离 Godot 探针通过 45 项检查。
- 完整 `dotnet publish` 被已有资源保护检查阻止：源码缺少旧发布包中的 `sound/sfx/tomori/t-15.wav` 及其 `.import`，本轮没有补回或删除这些无关资源。
- 本轮部署采用增量包：保留旧包全部 1367 个文件并逐一核对 MD5，只新增队友示例场景；新包再次通过 45 项检查后部署，DLL/PCK 均与验证产物核对哈希。
- 原 PCK 备份位于 `build/companion-release/STS2_Tomorin_Mod.before-companion.pck`，原包索引和增量校验日志同在该目录。未来完整发布仍需先处理上述已有音频缺失。
- 尚未在正式游戏战斗中手动验收气泡观感及操作。
