# 战斗 Spine 资源

2026-10-23 从 `C:\Users\Asriter\Documents\ai_spine生成\AnimationGenerate\Godot` 导入以下资源。原工程保留，项目中只复制运行所需的 PNG、atlas、Spine JSON、资源定义和导入设置。

| 项目角色 | 原工程资源 | 项目资源（相对 `STS2_Tomorin_Mod/spine/`） |
|---|---|---|
| Tomorin | `assets/Tomori/spine42-v1/` | `characters/tomorin/tomorin.tres` |
| Anon | `assets/Anon/spine42-v2/` | `enemies/Anon/anon.tres` |
| Taki | `assets/Taki/spine42-v2/` | `enemies/Taki/taki.tres` |
| Soyo | `assets/Soyo/spine42-v1/` | `enemies/Soyo/soyo.tres` |
| Raana | `assets/Rana/spine42-v1/` | `enemies/Raana/raana.tres` |
| 独立影灯（2026-10-26 更新） | `assets/ShadowTomori/spine42-v14/` | `enemies/ShadowTomorin/shadowtomorin.tres` |

游戏内 `scenes/creature_visuals/enemies/ShadowTomorin.tscn` 继续引用 `characters/tomorin/tomorin.tres`，与玩家灯共用模型。独立影灯资源仅导入备用，未接入该首领。

六套资源均为 Spine 4.2 整帧附件动画。灯及四名队员提供 `idle_loop`、`attack`、`cast`、`hurt`、`die`；独立影灯 v14 提供 `idle-1`、`entrance`、`attack`、`cast`、`hurt`、`die`，默认待机为 `idle-1`。使用项目现有 Spine 运行库。复制并重定向 `.import`，保留原工程的纹理设置，尤其是立希 v2 的 `process/fix_alpha_border=false`。

独立影灯 v14 完整导入 41 页图集，保留新版配色、刀光和入场人物尺寸校正；资源文件逐一核对源包验证报告中的 SHA256。既有资源 UID 与 `shadowtomorin.tres` 路径保持稳定。更新未切换游戏内影灯首领的模型引用。

灯保留原 `tomorin.tres` UID，更新其 atlas 与 skeleton 引用。战斗场景按新资源的脚底原点定位；爱音、立希、素世、乐奈按待机首帧的实际附件高度设置固定缩放，与 Tomorin 的约 278 像素待机高度一致，保持各自宽高比例。敌人朝向玩家，选中范围、中心点和意图位置同步适配这一尺寸。游戏内影灯沿用灯的模型与相同缩放。旧静态图片继续供已有商店、休息点及其他场景使用。

`Tomorin.GenerateAnimator` 将普通待机、低血量待机、战后休息统一映射到 `idle_loop`；`PowerUp` 使用 `cast`。攻击、施法、受击结束后回待机，死亡保持末帧。四名敌人沿用游戏默认五动作状态机。

敌人攻击命令显式使用 `Attack` 触发器并等待 0.3 秒后命中；四名敌人的纯辅助行动在效果开始前使用 `Cast`。影灯在每个通过执行条件的卡牌单元开始前，对无 `Attack` 标签的单元播放 `Cast`，攻击单元由实际伤害命令触发攻击；这一路径不在准备或投影阶段播放，也不会为不可打出的牌播放。

受击沿用原生伤害流程的 `Hit` → `hurt`，死亡沿用原生死亡流程的 `Dead` → `die`。`TomorinSkillAnimationPatch` 等待真实 `BeforeCardPlayed` 钩子完成后，在牌效开始前为仍存活的 Tomorin 播放 `Cast`，覆盖手动出牌、自动出牌和每次重放，并按卡牌实际持有者筛选。

爱音例外：`AnonDeathAnimationPatch` 在 `NCreature.StartDeathAnim` 入口跳过不移除实体的首次锁血转阶段，以及存活状态下的死亡表现请求（包含逃走）。这会一起跳过死亡动作、死亡等待与交互禁用；只有真正死亡并移除时才播放 `die`。普通伤害和灾厄均遵循同一规则，其他敌人不受影响。

验证命令（使用项目配置的 Spine 版 Godot 4.5.1）：

```powershell
dotnet build
& '<GodotPath>' --headless --path . --editor --import
& '<GodotPath>' --headless --path . --script tests/SpineResources.Verify.gd
dotnet publish
```

资源回归会实际加载六套资源、采样全部动画帧、核对时长及死亡末帧、验证攻击回待机，并检查战斗场景模型引用，包含影灯共用灯模型的约束。
