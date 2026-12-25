class_name Boat
extends RigidBody3D
## A BadShipyard export as a floating body. Everything it knows comes from the .ship.json beside the model.
## Nodes, meshes and shapes are made in _init and _ready, on the main thread.

const WATER_DENSITY := 1025.0
const HULL_LAYER := 1
const WALK_LAYER := 2

var data: Dictionary
var model: Node3D
var player: AnimationPlayer
var walk: AnimatableBody3D
## Height of the water at a place. Replace it to float on waves.
var water_height := func(_place: Vector3) -> float: return 0.0

var _levels: Array[Dictionary] = []
## The ship's own meshes. Whatever a game adds below the model is not touched when the level changes.
var _own: Array[Node] = []
var _level := 0

func _init(json_path: String) -> void:
	data = JSON.parse_string(FileAccess.get_file_as_string(json_path))
	var folder := json_path.get_base_dir() + "/"
	model = load(folder + data.model).instantiate()
	add_child(model)
	# Exported with "collision inside the model": that body would push against the hull around it. Here the shapes come from the collision file.
	for body: StaticBody3D in model.find_children("*", "StaticBody3D", true, false): body.free()
	player = model.find_child("AnimationPlayer", true, false)
	# Godot adds the rest pose of all other parts to every clip. Without that, one control does not undo another.
	for c: Dictionary in data.get("controls", []):
		if player == null or not player.has_animation(c.id): continue
		var clip := player.get_animation(c.id)
		for track in range(clip.get_track_count() - 1, -1, -1):
			var path := clip.track_get_path(track)
			if not String(path.get_name(path.get_name_count() - 1)) in c.moves: clip.remove_track(track)
	_own = model.find_children("*", "MeshInstance3D", true, false)

	# The coarser files only lend their meshes to the nodes of the first one, so moving parts keep working.
	for level: Dictionary in data.levels:
		var meshes := {}
		var other: Node3D = model if _levels.is_empty() else load(folder + level.model).instantiate()
		for node: MeshInstance3D in other.find_children("*", "MeshInstance3D", true, false):
			meshes[String(node.name)] = node.mesh
		if other != model: other.free()
		_levels.append(meshes)

	if data.has("collision"):
		walk = AnimatableBody3D.new()
		walk.sync_to_physics = false
		walk.collision_layer = WALK_LAYER
		walk.collision_mask = 0
		add_child(walk)
		var shapes: Node3D = load(folder + data.collision.model).instantiate()
		# With loose objects there is a second file, where each of them has a shape of its own.
		if data.collision.has("props"):
			shapes.find_child(data.collision.walk, true, false).free()
			var pieces: Node3D = load(folder + data.collision.props).instantiate()
			for node: MeshInstance3D in pieces.find_children("*", "MeshInstance3D", true, false):
				var piece := CollisionShape3D.new()
				piece.name = node.name
				piece.transform = node.transform
				piece.shape = node.mesh.create_trimesh_shape() if node.name == data.collision.walk else node.mesh.create_convex_shape()
				walk.add_child(piece)
			pieces.free()
		for node: MeshInstance3D in shapes.find_children("*", "MeshInstance3D", true, false):
			var shape := CollisionShape3D.new()
			var on_board: bool = node.name == data.collision.walk
			shape.shape = node.mesh.create_trimesh_shape() if on_board else node.mesh.create_convex_shape()
			(walk if on_board else self).add_child(shape)
		shapes.free()

	if data.has("physics"):
		var p: Dictionary = data.physics
		mass = p.mass
		center_of_mass_mode = CENTER_OF_MASS_MODE_CUSTOM
		center_of_mass = _vector(p.centreOfGravity)
		inertia = _vector(p.inertia)
		collision_layer = HULL_LAYER
		collision_mask = HULL_LAYER
		can_sleep = false

func _physics_process(_delta: float) -> void:
	if freeze or not data.has("physics"): return
	var g: float = ProjectSettings.get_setting("physics/3d/default_gravity")
	var points: Array = data.physics.buoyancy
	var up := global_basis.y
	for p: Dictionary in points:
		var at := to_global(_vector(p.position))
		var depth := clampf(water_height.call(at) - at.y, 0.0, p.height)
		if depth <= 0.0: continue
		var arm := at - global_position
		var speed := linear_velocity + angular_velocity.cross(at - to_global(center_of_mass))
		# Lift, and drag that takes the bounce out of it: about one part in three of critical damping.
		var lift: float = WATER_DENSITY * g * p.area * depth
		var drag: float = -speed.y * 0.7 * sqrt(WATER_DENSITY * g * p.area * mass / points.size())
		apply_force(Vector3.UP * (lift + drag), arm)
	# Water resists going sideways far more than going ahead.
	var local := global_basis.inverse() * linear_velocity
	apply_central_force(global_basis * Vector3(-local.x * 0.8, 0, -local.z * 0.08) * mass)
	apply_torque(-up * angular_velocity.dot(up) * inertia.y * 0.5)

## Moves a control to a value between its own min and max: control("steer", 20) is 20 degrees to starboard.
func control(id: String, value: float) -> void:
	for c: Dictionary in data.controls:
		if c.id != id: continue
		var time := inverse_lerp(c.min, c.max, clampf(value, c.min, c.max))
		player.play(id)
		player.seek(time * c.seconds, true)
		player.pause()

func use_place(part: String) -> Node3D: return model.find_child("use_" + part, true, false)

## Takes a loose object away, with its lid and its collision, and puts another one there if given.
func swap(id: String, other: Node3D = null) -> void:
	for prop: Dictionary in data.get("props", []):
		if prop.id != id: continue
		for gone: String in [id] + prop.get("parts", []):
			for level: Dictionary in _levels: level.erase(gone)
			var node := model.find_child(gone, true, false)
			if node is MeshInstance3D: node.mesh = null
		var shape := walk.get_node_or_null(id) if walk else null
		if shape: shape.free()
		if other: model.find_child(id, true, false).add_child(other)

func show_level(level: int) -> void:
	_level = level
	for node: MeshInstance3D in _own:
		node.mesh = _levels[level].get(String(node.name))

func level_for(distance: float) -> int:
	for i in data.levels.size():
		if distance < data.levels[i].until: return i
	return data.levels.size() - 1

static func _vector(a: Array) -> Vector3: return Vector3(a[0], a[1], a[2])
