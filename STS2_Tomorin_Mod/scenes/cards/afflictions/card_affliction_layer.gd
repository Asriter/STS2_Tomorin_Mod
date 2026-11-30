extends Control

func _enter_tree() -> void:
	_install_layer_order.call_deferred()


func _install_layer_order() -> void:
	if not is_inside_tree() or is_queued_for_deletion():
		return
	var layer := get_parent()
	if layer == null or layer.name != &"OverlayContainer":
		return
	var card_body := layer.get_parent()
	if card_body == null or card_body.get_node_or_null(^"TitleLabel") == null:
		return

	if layer.get_node_or_null(^"TomorinAfflictionLayerOrder") != null:
		return

	var order := AfflictionLayerOrder.new()
	order.name = &"TomorinAfflictionLayerOrder"
	order.overlay_script = get_script()
	layer.add_child(order, false, Node.INTERNAL_MODE_BACK)


class AfflictionLayerOrder extends Node:
	var overlay_script: Script
	var _update_queued := false
	var _original_index: int
	var _original_successor: Node

	func _ready() -> void:
		var layer := get_parent()
		var card_body := layer.get_parent()
		_original_index = layer.get_index()
		if _original_index + 1 < card_body.get_child_count():
			_original_successor = card_body.get_child(_original_index + 1)
		layer.child_order_changed.connect(_queue_update)
		_queue_update()

	func _queue_update() -> void:
		if not _update_queued:
			_update_queued = true
			_update_order.call_deferred()

	func _update_order() -> void:
		_update_queued = false
		var layer := get_parent()
		if layer == null or layer.is_queued_for_deletion():
			return
		var card_body := layer.get_parent()
		if card_body == null or card_body.is_queued_for_deletion():
			return

		# Stay in the card's own draw order, above the banner art and under its text and costs.
		for child in layer.get_children():
			if child.get_script() == overlay_script and not child.is_queued_for_deletion():
				var title_label := card_body.get_node_or_null(^"TitleLabel")
				if title_label != null:
					_move_before(layer, title_label)
				return

		if is_instance_valid(_original_successor) and _original_successor.get_parent() == card_body:
			_move_before(layer, _original_successor)
		elif layer.get_index() != _original_index:
			card_body.move_child(layer, mini(_original_index, card_body.get_child_count() - 1))

		layer.child_order_changed.disconnect(_queue_update)
		layer.remove_child(self)
		queue_free()

	func _move_before(layer: Node, anchor: Node) -> void:
		var current := layer.get_index()
		var target := anchor.get_index()
		if current < target:
			target -= 1
		if current != target:
			layer.get_parent().move_child(layer, target)
