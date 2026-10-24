# AnimationGenerate Memory

## 当前制作规则

- 角色：Tomori（高松灯）；源图由用户提供，原附件保持不变。
- 当前阶段：先生成并展示动作关键帧，等待用户确认后再进入视频动画生成。
- 本次仅制作用户指定的五个动作：attack 1.3 秒、die 1 秒、idle_loop 4 秒、cast 1 秒、hurt 0.33 秒。默认动作集合不追加到本任务。
- 计划帧率 24 FPS。attack = 31.2 个标准帧时长，hurt = 7.92 个标准帧时长；后续导出使用帧持续权重保持用户要求的精确总时长，不能静默四舍五入。
- 除 die 外，开始和结束直接引用同一份 `_shared/neutral-source.png`；idle_loop 为循环动作，其余为一次性动作。die 最后保持倒地终态。
- 所有生成候选保存在各动作 `drafts/r01`；选用以 manifest 为准，禁止扫描目录并把所有 PNG 当成有效输入。
- 当前几何尺寸未测量，尚未通过视频输入检查；不得将相同画布误判为相同角色尺度。
- 未提交视频 API 任务，未导出 Sprite，也未创建或验证 Godot 测试项目。Godot 目录仅预留。
- 角色卡保持 Generating，直至 Sprite 定稿、Godot 验证完成且用户验收通过，才移入 Over。
- 保留现有代码和素材；本次新增目录与文件不覆盖其他工作。

## 2026-10-22（Asia/Shanghai）初始化记录

- 创建 CharacterCards/New、Generating、Over，以及 Tomori 的 AnimationClips、AnimationVideo、AnimationFrame 制作目录。
- 将附件逐字节复制到 New 后移入 Generating/Tomori-source.png，并复制为共享 neutral-source.png。
- 原图、Generating 原卡、共享母版的 SHA256 均为 `4865d7ae0b948c27c22ec416e09229e3bb2da4da2b0fd4041757741abecaccc0`。
- 规划 8 张新增关键姿态：attack anticipation / peak；die collapse / terminal；idle_loop breath / blink；cast peak；hurt peak。
- 已建立 animation-plan-v1.json 与 keyframe-manifest-r01.json。新增关键姿态状态为 awaiting_generation，艺术验收状态为 pending_user_review。
- 这些记录表示制作计划和原图准备完成，不表示关键帧、视频、Sprite 或 Godot 资源已经完成。

## 2026-10-22（Asia/Shanghai）关键帧审阅交付

- 内置 image_gen 已生成 8 个关键姿态，另补 1 张 die 终态修订，共 9 张；实际图像均为 1254 × 1254 RGBA，透明通道范围 0–255。原图及所有生成文件保留。
- 生图实际附上共享母版。提示词保存于 `AnimationClips/Tomori/prompts-v1.json`，倒地修订提示词保存于 `die/drafts/r02/generation.json`。各文件 SHA256 已写入 manifest 与 geometry-review。
- 默认审阅 die 终态为 `die/drafts/r02/terminal.png`：侧伏、垂头、麦克风落低。原 `r01/terminal.png` 蜷缩侧卧版本保留为备选，不删除或覆盖。
- 原图直接复用于 attack、idle_loop、cast、hurt 的起止，文件哈希一致。所有新姿态仍为 pending_user_review / selected=false；没有将艺术候选标成生产通过。
- 已目视复核全部候选：角色身份、服装和道具总体连续，attack 与 cast 轮廓区分清楚；hurt 后续视频需要加强瞬间后缩，idle 眨眼应短暂停留。倒地接触点、稳定部位尺度及透明边缘仍须生产前量化/校准。
- `review.html` 为完整审阅页，`compact-review.html` 为总览；`README.md` 记录交付与来源。页面仅引用 PNG，不用代码绘制角色。没有在本地修改图像像素。
- 浏览器实际查看了 PRTS 初华/祥子正面 Spine 模型及技能/攻击中段；采用固定地面和演奏分段表现，未下载原作动画或使用其骨骼资源。
- 视频任务列表仍为空；没有生成视频、Sprite、运行图集或修改游戏资源。下一步等待用户确认五个动作姿态，再完成几何输入门槛并核实视频 API 配置。
