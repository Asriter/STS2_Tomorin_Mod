# 整屏刀痕与破碎原型

采用一次完整 Viewport 快照，依次播放刀光、画面两侧错位、裂纹扩散、44 块画面碎片、全黑一秒和淡入当前画面。UI 与场景在同一张截图中。演出完成后不保留刀痕。

刀光、刀痕、碎片边缘及破碎闪光统一使用深紫色。

## 游戏内测试

1. `dotnet publish`，然后启动或重启游戏以加载新的 DLL 与资源包。
2. 在主菜单或战斗中按反引号键（`` ` ``）打开原版控制台。
3. 输入 `tomorin_screenbreak` 并回车。控制台自动收起，随后只截取一帧。
4. 确认斩击声随刀光从左向右扫过，碎裂声与画面散开同步，黑屏前收尾。检查 UI 错位、裂纹与碎片边界、全黑一秒，以及恢复后 UI 可正常操作。

按 Esc 随时取消。演出结束后可重复执行命令；`tomorin_screenbreak status` 查看状态，`tomorin_screenbreak cancel` 可通过代码调用控制台时取消。测试命令是本地视觉效果，不改动卡牌、血量、战斗随机数、存档或其他客户端。

## 接入自己的卡牌或敌人行动

```csharp
using STS2_Tomorin_Mod.Vfx;

await ScreenBreakFx.PlayAsync(NRun.Instance!, cancellationToken);
```

请从 Godot 主线程调用，并传入适当的生命周期宿主。特效挂在宿主所属 Viewport 的末尾，监听宿主离树；宿主销毁、视口调整大小、CancellationToken 或 Esc 都会取消并清理。重复调用返回同一段演出的 Task，不叠加多份截图。调用方应按自身行动逻辑处理 `OperationCanceledException`。

真影灯完整首领遭遇在第一阶段结束后的破屏 `Blackout` 内同时换敌和切换星空背景；淡入恢复时显示新背景，再继续独立入场与对话。星空使用去除人物后的 `STS2_Tomorin_Mod/images/rooms/TrueShadowTomorinRoom.png`，与旧背景一起由遭遇背景场景预加载，初始隐藏，保持比例并按旧背景宽度覆盖画面。黑屏前取消或黑屏失效时不切换背景。修改图片或场景后运行 `dotnet publish`；转场回归使用 `tests/TrueShadowTransition.Godot.Tests.ps1`，恢复画面位于 `tests/.artifacts/true-shadow-transition-runtime/results/starfield-after-transition.png`。

未新增 Harmony Patch，也未修改现有 Patch 或初始化方法。命令继承 `AbstractConsoleCmd`，由游戏现有的模组命令扫描自动发现。

## 实现与时序

- `Scripts/Vfx/ScreenBreakFx.cs`：普通 CanvasLayer/Control/Polygon2D，负责一次 `FramePostDraw` 截图、输入拦截、演出与资源释放。
- `Scripts/Vfx/ScreenBreakLayout.cs`：先沿主斩线分成两半，再用固定的本地种子递归切割凸多边形；裂纹与碎片使用同一分区。
- `STS2_Tomorin_Mod/shaders/screen_break.gdshader`：读取固定截图，生成推进中的刀光、黑色切口、画面错位和发光边缘；不读取活动屏幕。
- `Scripts/Commands/ScreenBreakConsoleCmd.cs`：原版控制台测试入口。

刀光 0.16 秒、裂纹 0.50 秒、碎裂 0.72 秒、完全黑屏至少 1.00 秒、恢复 0.28 秒。使用单调真实时间，不受游戏快进或 Engine.TimeScale 影响。底层 SceneTree 不暂停；调用方等待演出 Task 来控制自己的行动时序。恢复阶段显示当时的真实画面。

`STS2_Tomorin_Mod/sound/sfx/screen_break.wav` 是一条 1.35 秒的立体声音效，进入 `Slash` 时播放一次，约 0.66 秒时响起碎裂声。播放器挂在特效节点下，使用游戏的 SFX 总线，取消演出时停止。缺少音效的旧资源包仍能完成转场。修改音效或 Shader 后需运行 `dotnet publish`。

## 验证

运行 `powershell -ExecutionPolicy Bypass -File tests/ScreenBreak.Tests.ps1`。

脚本在 `tests/.artifacts/screenbreak-runtime` 构造独立 Godot 项目，复制实际生产代码与 Shader，使用真实渲染器验证截图包含场景和独立 UI 层、三倍 TimeScale 下黑屏覆盖与真实时长、恢复到已更新画面、输入拦截、重复播放、Esc/Token/宿主退出/调整窗口大小后的清理；同时检查四种屏幕比例下的碎片覆盖与主斩线边界。默认使用 OpenGL；增加 `-RenderingMethod mobile` 可验证与项目一致的 Vulkan Mobile 路径。图像和日志位于 `tests/.artifacts/screenbreak-runtime/results`。独立场景验证不代替实际游戏内的最终美术验收。

2026-10-25 验证记录：主项目构建通过；Vulkan Mobile 实测通过 1076 项检查，黑屏 1.048 秒；生成的 PCK 可加载，包内 Shader 与源码一致。`dotnet publish` 的 Godot 子进程在导出完成后报告 Spine 扩展重复注册/退出警告（MSB3073），因此另行检查了实际生成的资源包。DLL、PCK、清单已部署至游戏模组目录并逐一核对 SHA256；旧版本备份位于 `tests/.artifacts/screenbreak-runtime/results/previous-deployment`。未启动实际游戏进行战斗画面的美术验收。
