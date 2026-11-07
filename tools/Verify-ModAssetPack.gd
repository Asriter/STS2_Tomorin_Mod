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
	for failure in failures:
		push_error(failure)
	print("MOD_ASSET_PACK_VERIFY_", "PASS" if failures.is_empty() else "FAIL",
		" files=", paths.size(), " compared_source_texts=", compared,
		" compared_original_audio=", compared_audio, " failures=", failures.size())
	quit(0 if failures.is_empty() else 1)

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
