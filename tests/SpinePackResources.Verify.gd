extends SceneTree
## 仅从实际 PCK 读取原生骨骼、动画时间轴和附件；不读取或回退任何源 JSON。

const ROOT := "res://STS2_Tomorin_Mod/"
const MODELS := {
	"tomorin": "characters/tomorin/tomorin.tres",
	"anon": "enemies/Anon/anon.tres",
	"taki": "enemies/Taki/taki.tres",
	"soyo": "enemies/Soyo/soyo.tres",
	"raana": "enemies/Raana/raana.tres",
	"shadowtomorin": "enemies/ShadowTomorin/shadowtomorin.tres",
}
const SCENES := {
	"tomorin": "tomorin.tscn",
	"anon": "enemies/anon_boss.tscn",
	"taki": "enemies/taki_boss.tscn",
	"soyo": "enemies/soyo_boss.tscn",
	"raana": "enemies/raana_boss.tscn",
	"shadowtomorin": "enemies/ShadowTomorin.tscn",
}
var failures: Array[String] = []
var checks := 0
var sampled_frames := 0
var checked_animations := 0

## 设置挂载和原生采样的总超时，任何脚本异常不能以缺少结果的退出冒充通过。
func _initialize() -> void:
	create_timer(30.0).timeout.connect(func():
		push_error("PCK 原生 Spine 检查未完成")
		quit(1))
	call_deferred("_verify")

## 收集所有实际断言并以非零退出码报告任一失败。
func _check(condition: bool, message: String) -> void:
	checks += 1
	if not condition:
		failures.append(message)
		push_error(message)

## 原生皮肤条目分别暴露查找键和附件自身名称；按实际槽位及附件自身名称建立包内集合。
func _native_attachments(data, slot_index: int) -> Dictionary:
	var result := {}
	for skin in data.get_skins():
		for item in skin.get_attachments():
			if item.get_slot_index() != slot_index:
				continue
			var attachment = item.get_attachment()
			if attachment != null:
				result[attachment.get_attachment_name()] = true
	return result

## 直接检查当前原生帧附件确实存在于包内皮肤，而不是源文件中的预期名称。
func _sample_attachment(actor: SpineSprite, attachments: Dictionary) -> String:
	var attachment = actor.get_skeleton().find_slot("frame").get_attachment()
	if attachment == null:
		return ""
	var attachment_name: String = attachment.get_attachment_name()
	return attachment_name if attachments.has(attachment_name) else ""

## 在每个实际导入附件关键帧区间取样，采样时间和数量完全来自原生时间轴。
func _verify_animation(character: String, actor: SpineSprite, animation, attachments: Dictionary) -> void:
	var state = actor.get_animation_state()
	var action: String = animation.get_name()
	var duration: float = animation.get_duration()
	_check(not action.is_empty() and duration > 0.0, character + ": 原生动画名称和时长有效 " + action)
	state.clear_tracks()
	var entry = state.set_animation(action, false, 0)
	_check(entry != null and not entry.get_loop(), character + ": 原生非循环轨道 " + action)
	if entry == null:
		return
	var native_timelines := 0
	var valid := true
	for timeline in animation.get_timelines():
		if timeline.get_type() != "AttachmentTimeline":
			continue
		native_timelines += 1
		var frames = timeline.get_frames()
		var stride: int = timeline.get_frame_entries()
		var frame_count: int = timeline.get_frame_count()
		_check(stride > 0 and frame_count > 0 and frames.size() == stride * frame_count,
			character + ": 导入附件时间轴结构有效 " + action)
		if stride <= 0 or frame_count <= 0 or frames.size() != stride * frame_count:
			valid = false
			continue
		for index in range(frame_count):
			var start: float = frames[index * stride]
			var end: float = frames[(index + 1) * stride] if index + 1 < frame_count else duration
			valid = valid and end >= start
			entry.set_track_time((start + end) / 2.0)
			actor.update_skeleton(0.0)
			valid = valid and not _sample_attachment(actor, attachments).is_empty()
			sampled_frames += 1
	_check(native_timelines > 0 and valid, character + ": 包内所有导入帧均有原生附件 " + action)
	if action == "die":
		entry.set_track_time(duration + maxf(duration * 0.001, 0.001))
		actor.update_skeleton(0.0)
		var terminal := _sample_attachment(actor, attachments)
		entry.set_track_time(duration * 2.0 + 1.0)
		actor.update_skeleton(0.0)
		_check(not terminal.is_empty() and terminal == _sample_attachment(actor, attachments),
			character + ": 死亡动画保持包内最终附件")
	checked_animations += 1

## 验证包内生产场景仍绑定正确原生模型；不实例化本体 C# 根节点。
func _verify_scene(character: String) -> void:
	var packed: PackedScene = load(ROOT + "scenes/creature_visuals/" + SCENES[character])
	_check(packed != null, character + ": 包内实际战斗场景加载")
	if packed == null:
		return
	var scene := packed.get_state()
	var expected = load(ROOT + "spine/" + MODELS["tomorin" if character == "shadowtomorin" else character])
	var found := false
	for node in range(scene.get_node_count()):
		if scene.get_node_name(node) != &"Visuals":
			continue
		found = true
		_check(scene.get_node_type(node) == &"SpineSprite", character + ": 包内生产 SpineSprite")
		var actual = null
		for property in range(scene.get_node_property_count(node)):
			if scene.get_node_property_name(node, property) == &"skeleton_data_res":
				actual = scene.get_node_property_value(node, property)
		_check(actual != null and actual == expected, character + ": 包内生产场景模型绑定正确")
	_check(found, character + ": 包内实际 Visuals 节点存在")

## 挂载实际包后枚举所有原生动画并检查实际附件及攻击接回待机；入口自然完成另由同入口专用探针验证。
func _verify() -> void:
	var mounted := false
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--pack="):
			mounted = ProjectSettings.load_resource_pack(argument.trim_prefix("--pack="), true)
	_check(mounted, "必须挂载实际交付 PCK，禁止回退源资源")
	if not mounted:
		quit(1)
		return
	for character in MODELS:
		var data = load(ROOT + "spine/" + MODELS[character])
		_check(data != null and data.is_skeleton_data_loaded(), character + ": 包内原生骨骼加载")
		if data == null or not data.is_skeleton_data_loaded():
			continue
		var actor := SpineSprite.new()
		actor.skeleton_data_res = data
		actor.update_mode = SpineConstant.UpdateMode_Manual
		root.add_child(actor)
		var slot = data.find_slot("frame")
		_check(slot != null and not data.get_skins().is_empty(), character + ": 包内原生帧槽与皮肤可用")
		if slot == null:
			actor.free()
			continue
		var idle_action := "idle-1" if character == "shadowtomorin" else "idle_loop"
		for required_action in [idle_action, "attack", "cast", "hurt", "die"]:
			_check(data.find_animation(required_action) != null, character + ": 包内必要片段 " + required_action)
		if character == "shadowtomorin":
			_check(data.find_animation("entrance") != null, character + ": 包内 entrance 真实存在")
		var animations = data.get_animations()
		_check(not animations.is_empty(), character + ": 包内原生动画集合非空")
		var attachments := _native_attachments(data, slot.get_index())
		_check(not attachments.is_empty(), character + ": 包内原生帧附件集合非空")
		for animation in animations:
			_verify_animation(character, actor, animation, attachments)
		var state = actor.get_animation_state()
		state.clear_tracks()
		var attack = state.set_animation("attack", false, 0)
		state.add_animation(idle_action, 0.0, true, 0)
		actor.update_skeleton(0.0)
		actor.update_skeleton(attack.get_animation().get_duration() + 0.001)
		actor.update_skeleton(0.001)
		var idle = state.get_current(0)
		_check(idle != null and idle.get_animation().get_name() == idle_action and idle.get_loop(),
			character + ": 包内攻击轨道接回实际循环待机")
		actor.free()
		_verify_scene(character)
	var report := {"checks": checks, "sampled_frames": sampled_frames, "animations": checked_animations, "failures": failures}
	print("SPINE_PACK_RESOURCE_VERIFICATION ", JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)
