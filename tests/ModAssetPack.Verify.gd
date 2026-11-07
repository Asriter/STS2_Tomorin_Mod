extends SceneTree

## 在空工程中验证资源删除与真正导出遗漏的区别，参数为可写的临时源码目录。
func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 1:
		quit(1)
		return
	var source_root := args[0]
	DirAccess.make_dir_recursive_absolute(source_root)
	var kept := FileAccess.open(source_root.path_join("kept.wav"), FileAccess.WRITE)
	kept.store_string("source fixture")
	kept.close()
	var orphan := FileAccess.open(source_root.path_join("deleted.wav.import"), FileAccess.WRITE)
	orphan.store_string("orphaned import fixture")
	orphan.close()
	var validator = load("res://Verify-ModAssetPack.gd")
	var empty: Array[String] = []
	var present: Array[String] = ["res://kept.wav", "res://kept.wav.import", "res://kept.wav.remap"]
	var removed: Array[String] = ["res://deleted.wav", "res://deleted.wav.import", "res://deleted.wav.remap"]
	if not validator.validate_reference_paths(removed, empty, source_root).is_empty():
		push_error("Deleted source and orphaned import/remap must be allowed")
		quit(1)
		return
	if validator.validate_reference_paths(present, empty, source_root).size() != 3:
		push_error("Missing exported assets with existing source must fail, including import/remap")
		quit(1)
		return
	if not validator.validate_reference_paths(present, present, source_root).is_empty():
		push_error("Retained exported assets must pass")
		quit(1)
		return
	print("MOD_ASSET_REMOVAL_TEST_PASS cases=3 paths=9")
	quit(0)
