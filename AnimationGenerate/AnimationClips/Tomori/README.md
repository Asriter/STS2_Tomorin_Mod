# 高松灯关键帧审阅

当前交付是五个动作的关键帧草案，等待用户确认后才进入视频动画生成。

打开 `review.html` 逐动作查看，或 `compact-review.html` 查看总览。所有图片均为 1254 × 1254 RGBA PNG，未在本地重绘或修改像素。新图由当前会话的内置 image_gen 工具生成，实际附上原始参考图。共 8 个新关键姿态，加 1 张倒地修订；原图作为共用起止帧。

| 动作 | 总时长 | 设计 |
|---|---:|---|
| attack | 1.3 秒 | 收肩吸气 → 双手握麦、前倾唱出 → 回到原姿势 |
| die | 1 秒 | 屈膝失力 → 侧伏、垂头、麦克风落低 → 保持终态 |
| idle_loop | 4 秒 | 小幅呼吸 → 短暂眨眼 → 回到原姿势形成循环 |
| cast | 1 秒 | 一手握麦，另一手向前递出诗句 → 收回 |
| hurt | 0.33 秒 | 短促后缩、闭眼护麦 → 恢复 |

die 主候选使用 `die/drafts/r02/terminal.png`；较柔和的蜷缩侧卧版本保留在 `die/drafts/r01/terminal.png`。r02 更明确地表现失力，避免熟睡的感觉。

尚未提交视频任务、导出 Sprite 或修改 Godot 游戏资源。艺术确认与制作技术验收分开：接地配准、稳定部位尺度测量、少量透明边缘的清理仍须在视频输入前完成。idle 的闭眼只短暂停留；hurt 需要在视频中强调快速后缩。attack 与 hurt 按用户精确秒数保留，24 FPS 的非整数帧差异已在计划中记录。

`prompts-v1.json` 保存第一批完整提示词；`die/drafts/r02/generation.json` 保存倒地修订提示词。`keyframe-manifest-r01.json` 保存路径、哈希与待确认状态。`geometry-review-r01.json` 保存文件检查与视觉复核边界。`animation-plan-v1.json` 保存时间点与后续输入门槛。

参考了 [三角初华模型](https://prts.wiki/w/三角初华) 和 [丰川祥子模型](https://prts.wiki/w/丰川祥子) 的固定地面、演奏手势及动作分段。人物动机依据 [MyGO 官方角色页](https://anime.bang-dream.com/mygo/character/tomori/)、[Ave Mujica 官方角色页](https://anime.bang-dream.com/avemujica/character/tomori/) 和 [官方剧情梗概](https://anime.bang-dream.com/mygo/story/)。本组是结合人物设定的原创动作设计，不是原作动画动作的逐帧复刻。
