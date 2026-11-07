extends SceneTree

## 验证实际部署包中两语言的能力与怪物名称文本均与工作区一致，保留原完成标记兼容全量入口。
func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or not ProjectSettings.load_resource_pack(args[0], true):
		push_error("无法加载待验证的 Mod PCK；需要包路径和仓库路径。")
		quit(1)
		return
	for language in ["eng", "zhs"]:
		for table in ["powers", "monsters"]:
			var relative := "STS2_Tomorin_Mod/localization/%s/%s.json" % [language, table]
			var packed = JSON.parse_string(FileAccess.get_file_as_string("res://" + relative))
			var source = JSON.parse_string(FileAccess.get_file_as_string(args[1].path_join(relative)))
			if packed == null or source == null or packed != source:
				push_error("部署包文本与工作区不一致：" + language + "/" + table)
				quit(1)
				return
	print("TURN_DIALOGUE_DEMO_PCK_PASS")
	quit(0)
