extends SceneTree
## 验证实际生产场景与原生 Spine 轨道；可通过 --pack= 挂载发布包，不固定等待动画时长。

const SCENE := "res://STS2_Tomorin_Mod/scenes/creature_visuals/enemies/TrueShadowTomorin.tscn"
const SKELETON := "res://STS2_Tomorin_Mod/spine/enemies/ShadowTomorin/shadowtomorin.tres"
var failures: Array[String] = []
var checks := 0
var completions := 0
var source_root := ""

## 统一设置超时，避免缺失原生完成信号使验收进程挂起。
func _initialize() -> void:
	create_timer(30.0).timeout.connect(func():
		push_error("真影灯原生入场轨道未完成")
		quit(1))
	call_deferred("_verify")

## 保存真实断言结果并让最终退出码反映任意失败。
func _check(condition: bool, message: String) -> void:
	checks += 1
	if not condition:
		failures.append(message)
		push_error(message)

## 从实际 PackedScene 读取指定节点属性，不在测试复制场景配置。
func _property(scene: SceneState, node_name: StringName, property_name: StringName):
	for node in range(scene.get_node_count()):
		if scene.get_node_name(node) == node_name:
			for property in range(scene.get_node_property_count(node)):
				if scene.get_node_property_name(node, property) == property_name:
					return scene.get_node_property_value(node, property)
	return null

## 只计数真正入口片段的非循环完成事件，待机循环不能冒充入场完成。
func _on_completed(_sprite, _state, entry) -> void:
	if entry.get_animation().get_name() == "entrance" and not entry.get_loop():
		completions += 1

## 加载真实生产场景资源，并在表现帧中等待入口自然完成和切回待机。
func _verify() -> void:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--pack="):
			_check(ProjectSettings.load_resource_pack(argument.trim_prefix("--pack="), true), "发布包挂载成功")
		if argument.begins_with("--source-root="):
			source_root = argument.trim_prefix("--source-root=")
	if not source_root.is_empty():
		for language in ["eng", "zhs"]:
			for table in ["monsters", "powers"]:
				var relative := "STS2_Tomorin_Mod/localization/%s/%s.json" % [language, table]
				var actual = JSON.parse_string(FileAccess.get_file_as_string("res://" + relative))
				var expected = JSON.parse_string(FileAccess.get_file_as_string(source_root.path_join(relative)))
				_check(actual != null and actual == expected, "发布包本地化与源配置一致：" + relative)
	var packed := load(SCENE) as PackedScene
	_check(packed != null, "实际真影灯场景可加载")
	if packed == null:
		quit(1)
		return
	var scene := packed.get_state()
	var data = _property(scene, &"Visuals", &"skeleton_data_res")
	_check(data != null and data == load(SKELETON), "实际场景绑定独立敌人骨骼")
	_check(_property(scene, &"Visuals", &"preview_animation") == "idle-1", "实际场景待机名正确")
	var scale_value = _property(scene, &"Visuals", &"scale")
	# 独立骨骼原画已朝左，正 X 缩放保留从右向左的入场方向。
	_check(scale_value is Vector2 and scale_value.x > 0.0 and scale_value.y > 0.0, "原生左向模型不被二次镜像")
	var left = _property(scene, &"Bounds", &"offset_left")
	var right = _property(scene, &"Bounds", &"offset_right")
	var top = _property(scene, &"Bounds", &"offset_top")
	var bottom = _property(scene, &"Bounds", &"offset_bottom")
	var center = _property(scene, &"CenterPos", &"position")
	var intent = _property(scene, &"IntentPos", &"position")
	_check(center is Vector2 and left < center.x and center.x < right and top < center.y and center.y < bottom,
		"中心挂点位于实际包围盒内")
	_check(intent is Vector2 and intent.y < top, "意图挂点位于实际包围盒上方")
	if data == null:
		quit(1)
		return
	_check(data.is_skeleton_data_loaded(), "独立原生骨骼成功加载")
	var actor := SpineSprite.new()
	actor.skeleton_data_res = data
	actor.update_mode = SpineConstant.UpdateMode_Manual
	root.add_child(actor)
	actor.animation_completed.connect(_on_completed)
	var state = actor.get_animation_state()
	var entrance = state.set_animation("entrance", false, 0)
	_check(entrance != null and not entrance.get_loop(), "真实 entrance 轨道为非循环")
	if entrance == null:
		quit(1)
		return
	state.add_animation("idle-1", 0.0, true, 0)
	_check(completions == 0, "首次表现帧前不能声称入口完成")
	while completions == 0:
		await process_frame
		actor.update_skeleton(actor.get_process_delta_time())
	while state.get_current(0).get_animation().get_name() != "idle-1":
		await process_frame
		actor.update_skeleton(actor.get_process_delta_time())
	_check(completions == 1, "真实入口完成信号只发生一次")
	_check(state.get_current(0).get_loop(), "入口自然完成后切回循环 idle-1")
	actor.queue_free()
	var report := {"checks": checks, "failures": failures, "entrance_completions": completions}
	print("TRUE_SHADOW_ENTRANCE_RESOURCE_PASS " if failures.is_empty() else "TRUE_SHADOW_ENTRANCE_RESOURCE_FAIL ", JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)
