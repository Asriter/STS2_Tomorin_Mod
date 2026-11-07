extends SceneTree
## Run with the project's Spine-enabled Godot 4.5.1:
## godot --headless --path . --script tests/SpineResources.Verify.gd

const ROOT := "res://STS2_Tomorin_Mod/"
const MODELS := {
	"tomorin": ["characters/tomorin/tomorin.tres", "tomori.spine-json"],
	"anon": ["enemies/Anon/anon.tres", "anon.spine-json"],
	"taki": ["enemies/Taki/taki.tres", "taki.spine-json"],
	"soyo": ["enemies/Soyo/soyo.tres", "soyo.spine-json"],
	"raana": ["enemies/Raana/raana.tres", "rana.spine-json"],
	"shadowtomorin": ["enemies/ShadowTomorin/shadowtomorin.tres", "shadowtomori.spine-json"],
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

func _initialize() -> void:
	create_timer(30.0).timeout.connect(func():
		push_error("Spine resource verification did not complete")
		quit(1))
	call_deferred("_verify")

func _check(condition: bool, message: String) -> void:
	checks += 1
	if not condition:
		failures.append(message)
		push_error(message)

func _verify() -> void:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--pack="):
			_check(ProjectSettings.load_resource_pack(argument.trim_prefix("--pack=")), "Load exported pack")
	for character in MODELS:
		var path: String = ROOT + "spine/" + MODELS[character][0]
		var data = ResourceLoader.load(path)
		_check(data != null and data.is_skeleton_data_loaded(), character + ": native skeleton load")
		if data == null or not data.is_skeleton_data_loaded():
			continue
		_check(data.get_version().begins_with("4.2"), character + ": Spine 4.2 reader")
		var source = JSON.parse_string(FileAccess.get_file_as_string(path.get_base_dir().path_join(MODELS[character][1])))
		var actor := SpineSprite.new()
		actor.skeleton_data_res = data
		actor.update_mode = SpineConstant.UpdateMode_Manual
		root.add_child(actor)
		var state = actor.get_animation_state()
		var idle_action := "idle-1" if character == "shadowtomorin" else "idle_loop"
		for required_action in [idle_action, "attack", "cast", "hurt", "die"]:
			_check(source.animations.has(required_action), character + ": required clip " + required_action)
		if character == "shadowtomorin":
			_check(source.animations.has("entrance"), "shadowtomorin: entrance clip")
		for action in source.animations:
			state.clear_tracks()
			var entry = state.set_animation(action, false, 0)
			_check(entry != null, character + ": " + action)
			if entry == null:
				continue
			var timeline: Array = source.animations[action].slots.frame.attachment
			var correct := true
			for index in range(timeline.size() - 1):
				var key: Dictionary = timeline[index]
				entry.set_track_time((float(key.get("time", 0.0)) + float(timeline[index + 1].get("time", 0.0))) / 2.0)
				actor.update_skeleton(0.0)
				var attachment = actor.get_skeleton().find_slot("frame").get_attachment()
				correct = correct and attachment != null and attachment.get_attachment_name() == key.name
				sampled_frames += 1
			_check(correct, character + ": " + action + " atlas attachments")
			var duration := float(timeline[-1].get("time", 0.0))
			_check(abs(entry.get_animation().get_duration() - duration) < 0.00001, character + ": " + action + " duration")
			if action == "die":
				entry.set_track_time(duration + 2.0)
				actor.update_skeleton(0.0)
				_check(actor.get_skeleton().find_slot("frame").get_attachment().get_attachment_name() == timeline[-1].name, character + ": death holds final frame")
		state.clear_tracks()
		state.set_animation("attack", false, 0)
		state.add_animation(idle_action, 0.0, true, 0)
		actor.update_skeleton(0.0)
		actor.update_skeleton(2.0)
		actor.update_skeleton(0.01)
		_check(state.get_current(0).get_animation().get_name() == idle_action, character + ": return to idle")
		if character == "shadowtomorin":
			state.clear_tracks()
			var entrance_entry = state.set_animation("entrance", false, 0)
			var entrance_duration: float = entrance_entry.get_animation().get_duration()
			state.add_animation(idle_action, 0.0, true, 0)
			actor.update_skeleton(0.0)
			actor.update_skeleton(entrance_duration + 0.01)
			actor.update_skeleton(0.01)
			_check(state.get_current(0).get_animation().get_name() == idle_action, "shadowtomorin: entrance returns to idle-1")
		actor.free()
		var packed: PackedScene = load(ROOT + "scenes/creature_visuals/" + SCENES[character])
		_check(packed != null, character + ": combat scene loads")
		if packed == null:
			continue
		var scene := packed.get_state()
		var expected = load(ROOT + "spine/" + MODELS["tomorin" if character == "shadowtomorin" else character][0])
		var found_visuals := false
		for node in range(scene.get_node_count()):
			if scene.get_node_name(node) != &"Visuals":
				continue
			found_visuals = true
			_check(scene.get_node_type(node) == &"SpineSprite", character + ": combat SpineSprite")
			var actual = null
			for property in range(scene.get_node_property_count(node)):
				if scene.get_node_property_name(node, property) == &"skeleton_data_res":
					actual = scene.get_node_property_value(node, property)
			_check(actual == expected, character + ": correct combat model (ShadowTomorin shares Tomorin)")
		_check(found_visuals, character + ": Visuals node exists")
	var report := {"checks": checks, "sampled_frames": sampled_frames, "failures": failures}
	var output := FileAccess.open("res://.tmp/spine-import/resource-verification.json", FileAccess.WRITE)
	if output:
		output.store_string(JSON.stringify(report, "  "))
	print("SPINE_RESOURCE_VERIFICATION ", JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)
