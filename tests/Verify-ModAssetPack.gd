extends SceneTree

## 在不含生产资产的独立工程核验真实包；禁止源目录资源回退掩盖遗漏。
func _initialize() -> void:
	create_timer(45.0).timeout.connect(func():
		push_error("Asset pack verification timed out")
		quit(1))
	var args := OS.get_cmdline_user_args()
	if args.size() != 4 or not ProjectSettings.load_resource_pack(args[1], true):
		push_error("Invalid asset-pack verification arguments or pack")
		quit(1)
		return
	var paths: Array[String] = []
	_collect("res://STS2_Tomorin_Mod", paths)
	_collect("res://scenes", paths)
	paths.sort()
	if args[0] == "reference":
		var output := FileAccess.open(args[3], FileAccess.WRITE)
		output.store_string(JSON.stringify(paths, "  "))
		print("MOD_ASSET_REFERENCE_PASS files=", paths.size())
		quit(0)
		return
	var failures: Array[String] = []
	var reference = JSON.parse_string(FileAccess.get_file_as_string(args[3]))
	if reference == null:
		failures.append("Reference path manifest is invalid")
	else:
		failures.append_array(validate_reference_paths(reference, paths, args[2]))
	var compared := 0
	var compared_audio := 0
	for path in paths:
		if path.get_extension() in ["tscn", "tres", "json", "gdshader", "gdshaderinc"]:
			var source := args[2].path_join(path.trim_prefix("res://"))
			if not FileAccess.file_exists(source) or FileAccess.get_file_as_bytes(path) != FileAccess.get_file_as_bytes(source):
				failures.append("Packed text differs from source: " + path)
			compared += 1
		elif path.get_extension() in ["mp3", "wav", "ogg", "ogv"]:
			var source := args[2].path_join(path.trim_prefix("res://"))
			if not FileAccess.file_exists(source) or FileAccess.get_md5(path) != FileAccess.get_md5(source):
				failures.append("Packed original audio differs from source: " + path)
			compared_audio += 1
	var skeleton = load("res://STS2_Tomorin_Mod/spine/enemies/ShadowTomorin/shadowtomorin.tres")
	if skeleton == null or not skeleton.is_skeleton_data_loaded():
		failures.append("True Shadow native skeleton did not load")
	elif skeleton.find_animation("entrance") == null or skeleton.find_animation("idle-1") == null:
		failures.append("True Shadow entrance/idle-1 native animations missing")
	if not paths.has("res://STS2_Tomorin_Mod/scenes/creature_visuals/enemies/TrueShadowTomorin.tscn"):
		failures.append("True Shadow scene missing")
	var ending_path := "res://scenes/events/custom/sts2_tomorin_mod-stage_ending.tscn"
	var movie_path := "res://STS2_Tomorin_Mod/videos/stage_ending.ogv"
	if not paths.has(ending_path) or not paths.has(movie_path):
		failures.append("Stage ending scene or movie missing")
	else:
		var ending_scene = load(ending_path)
		if ending_scene is not PackedScene:
			failures.append("Stage ending scene did not load")
		else:
			var ending = ending_scene.instantiate()
			if ending.get_node("Aspect/Video").stream is not VideoStreamTheora:
				failures.append("Stage ending movie is not a native Theora stream")
			ending.free()
	var all_kill_movie_path := "res://STS2_Tomorin_Mod/videos/stage_ending_all_kill.ogv"
	if not paths.has(all_kill_movie_path):
		failures.append("Stage All Kill ending movie missing")
	elif load(all_kill_movie_path) is not VideoStreamTheora:
		failures.append("Stage All Kill ending movie is not a native Theora stream")
	failures.append_array(validate_all_kill())
	failures.append_array(validate_affliction_overlays())
	for failure in failures:
		push_error(failure)
	print("MOD_ASSET_PACK_VERIFY_", "PASS" if failures.is_empty() else "FAIL",
		" files=", paths.size(), " compared_source_texts=", compared,
		" compared_original_audio=", compared_audio, " failures=", failures.size())
	quit(0 if failures.is_empty() else 1)

## 验证皆杀入口、四人场景和图标确实从发布包加载。
static func validate_all_kill() -> Array[String]:
	var failures: Array[String] = []
	var prefix := "res://STS2_Tomorin_Mod/"
	var slot_scene = load(prefix + "scenes/encounters/band_all_kill_boss.tscn")
	if slot_scene is not PackedScene:
		failures.append("All Kill encounter scene did not load")
	else:
		var slots = slot_scene.instantiate()
		if slots.get_child_count() != 1 or slots.get_node_or_null("Boss") is not Marker2D:
			failures.append("All Kill needs one stable Boss marker")
		slots.free()

	for member: String in ["anon", "taki", "soyo", "raana"]:
		var visual := prefix + "scenes/creature_visuals/enemies/" + member + "_boss.tscn"
		if not ResourceLoader.exists(visual, "PackedScene"):
			failures.append("All Kill member scene missing: " + visual)
	if not ResourceLoader.exists("res://scenes/backgrounds/sts2_tomorin_mod-taki_boss/sts2_tomorin_mod-taki_boss_background.tscn", "PackedScene"):
		failures.append("All Kill encounter background is missing")

	var icons: Array[String] = [
		"boss_icon/Band_All_Kill_Boss_Icon.png", "boss_icon/Band_All_Kill_Boss_Icon_outline.png",
		"enemy_headIcon/taki_headIcon.png",
		"card_portraits/big/TrueShadowCannotSing.png", "card_portraits/big/TrueShadowPastEchoes.png",
	]
	for name: String in ["AnonEscapePower", "AnonEscapeCountPower", "TakiAddDamagePower", "SoyoTruthVisualPower", "RaanaInterestPower", "RaanaRisingMoodPower", "TomoriFormPower"]:
		icons.append("powers/" + name + ".png")
		icons.append("powers/big/" + name + ".png")
	for name: String in ["SoyoBase", "AnonGuitar", "TakiDrum", "RaanaGuitar",
		"BrokenSoyoBass", "BrokenAnonGuitar", "BrokenTakiDrum", "BrokenRaanaGuitar"]:
		icons.append("relics/" + name + ".png")
		icons.append("relics/big/" + name + ".png")
	for icon in icons:
		if load(prefix + "images/" + icon) is not Texture2D:
			failures.append("All Kill icon did not load: " + icon)

	var shipped_keys := {
		"events": ["FATE_GUIDANCE.pages.INITIAL.options.ChooseTaki.title", "FATE_GUIDANCE.pages.INITIAL.options.ChooseTakiLocked.description"],
		"encounters": ["BAND_ALL_KILL_BOSS.title", "BAND_ALL_KILL_BOSS.loss"],
		"monsters": ["ALL_KILL_SOYO.name", "ALL_KILL_ANON.name", "ALL_KILL_TAKI.name", "ALL_KILL_RAANA.name"],
		"powers": ["ALL_KILL_SOYO_POWER.title", "ALL_KILL_ANON_POWER.title", "ALL_KILL_ANON_SHUFFLE_POWER.title", "ALL_KILL_TAKI_POWER.title", "ALL_KILL_RAANA_POWER.title",
			"ALL_KILL_RAANA_TURN_END_POWER.title", "ALL_KILL_RAANA_TURN_END_POWER.description", "ALL_KILL_RAANA_TURN_END_POWER.smartDescription"],
		"relics": ["BROKEN_SOYO_BASS.description", "BROKEN_ANON_GUITAR.description", "BROKEN_TAKI_DRUM.description", "BROKEN_RAANA_GUITAR.description"],
		"afflictions": ["FOCUS_AFFLICTION.title", "FOCUS_AFFLICTION.extraCardText", "FOCUS_AFFLICTION.description"],
		"cards": ["ISOLATED.description", "BORED.title"],
	}
	for language: String in ["eng", "zhs"]:
		for table_name: String in shipped_keys:
			var locale_path := prefix + "localization/" + language + "/" + table_name + ".json"
			var table = JSON.parse_string(FileAccess.get_file_as_string(locale_path))
			for key: String in shipped_keys[table_name]:
				if table is not Dictionary or String(table.get("STS2_TOMORIN_MOD-" + key, "")).strip_edges().is_empty():
					failures.append("All Kill locale key is missing: " + language + "/" + key)
	return failures

static func validate_affliction_overlays() -> Array[String]:
	var failures: Array[String] = []
	var entry_prefix := "res://scenes/cards/overlays/afflictions/sts2_tomorin_mod-"
	var shared_prefix := "res://STS2_Tomorin_Mod/scenes/cards/afflictions/"
	var layer_script_path := shared_prefix + "card_affliction_layer.gd"
	var designs := {
		"memory_vortex": ["crychic_discard_curse", "crychic_draw_less_curse", "crychic_energy_curse",
			"crychic_exhaust_curse", "crychic_damage_curse"],
		"focus": ["focus_affliction"],
	}
	for design: String in designs:
		var shared_path := shared_prefix + design + ".tscn"
		for entry: String in designs[design]:
			var entry_path := entry_prefix + entry + ".tscn"
			var scene := load(entry_path) as PackedScene
			if scene == null:
				failures.append("Native affliction overlay did not load: " + entry_path)
				continue
			var shared := scene.get_state().get_node_instance(0)
			if shared == null or shared.resource_path != shared_path:
				failures.append("Affliction overlay has the wrong shared scene: " + entry_path)
			var overlay := scene.instantiate()
			if overlay is not Control:
				failures.append("Affliction overlay root must be a Control: " + entry_path)
			else:
				var layer_script := overlay.get_script() as Script
				if layer_script == null or layer_script.resource_path != layer_script_path:
					failures.append("Affliction overlay lacks the shared draw order script: " + entry_path)
				var has_visible_texture := false
				var nodes: Array[Node] = [overlay]
				while not nodes.is_empty():
					var node: Node = nodes.pop_back()
					if node is Control and node.mouse_filter != Control.MOUSE_FILTER_IGNORE:
						failures.append("Affliction overlay intercepts card input: " + entry_path + "/" + str(node.name))
					if node is Sprite2D and node.texture != null and node.visible and node.modulate.a > 0.0:
						has_visible_texture = true
					nodes.append_array(node.get_children())
				if not has_visible_texture:
					failures.append("Affliction overlay lacks an initial visible texture: " + entry_path)
			overlay.free()
	return failures

## 源码已删除的资产允许下线；仍存在于源码中的旧资产不能在导出时丢失。
static func validate_reference_paths(reference: Array, paths: Array[String], source_root: String) -> Array[String]:
	var failures: Array[String] = []
	for path: String in reference:
		if paths.has(path):
			continue
		# .import/.remap 的存续取决于原始资产，不能让残留的导入配置阻止删除。
		var source_path := path.trim_suffix(".import").trim_suffix(".remap")
		var source := source_root.path_join(source_path.trim_prefix("res://"))
		if FileAccess.file_exists(source):
			failures.append("Existing production asset was lost: " + path)
		else:
			print("MOD_ASSET_REMOVED_SOURCE path=", path)
	return failures

## 只比较原包运行时两个资产根；导入缓存由相同资源的 Godot 导入器生成并通过原生骨骼加载验证。
func _collect(path: String, paths: Array[String]) -> void:
	for filename in DirAccess.get_files_at(path):
		paths.append(path.path_join(filename))
	for dirname in DirAccess.get_directories_at(path):
		_collect(path.path_join(dirname), paths)
