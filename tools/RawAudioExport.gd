@tool
extends EditorPlugin

## 独立资产工程仅注册此纯导出插件，保留现有运行时直接读取的原始音频文件。
var exporter: EditorExportPlugin

## 使用 Godot 标准导出 API 附加原文件，同时保留正常 AudioStream 导入结果。
func _enter_tree() -> void:
	exporter = RawAudioPreserver.new()
	add_export_plugin(exporter)

## 释放导出插件引用，避免编辑器退出时残留原生插件。
func _exit_tree() -> void:
	remove_export_plugin(exporter)
	exporter = null

## 只读取源码资产并调用标准 add_file；不处理战斗状态、不修改导入缓存或生成代码。
class RawAudioPreserver extends EditorExportPlugin:
	## 提供稳定名称，供 Godot 区分导出插件。
	func _get_name() -> String:
		return "TomorinRawAudioPreservation"

	## 原生导入会将音频重映射；额外保留 raw 路径以兼容既有 FileAccess/FMOD 读取。
	func _export_file(path: String, _type: String, _features: PackedStringArray) -> void:
		if path.get_extension().to_lower() in ["mp3", "wav", "ogg"]:
			add_file(path, FileAccess.get_file_as_bytes(path), false)
