extends Node3D
## Loads what is in ships/, checks it, floats every boat, walks into the sloop's cabin and takes pictures.
## Run: godot --path godot --import   and then   godot --path godot

var failures := 0
var found := 0
var checked := 0
var camera := Camera3D.new()
var sea := MeshInstance3D.new()
var sand := MeshInstance3D.new()

func _ready() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://shots"))
	_scenery()
	var only := OS.get_cmdline_user_args()
	for file in DirAccess.get_files_at("res://ships"):
		if not file.ends_with(".ship.json") or (only.size() > 0 and not file.begins_with(only[0])): continue
		found += 1
		await _check(file)
	_expect(checked == found and found > 0, "only %d of %d ships were checked to the end" % [checked, found])
	print("RESULT %s, %d problems" % ["ok" if failures == 0 else "FAILED", failures])
	get_tree().quit(0 if failures == 0 else 1)

func _expect(ok: bool, text: String) -> void:
	if ok: return
	failures += 1
	print("  PROBLEM ", text)

func _check(file: String) -> void:
	var boat := Boat.new("res://ships/" + file)
	var d := boat.data
	var id := file.trim_suffix(".ship.json")
	add_child(boat)
	print(id)

	var meshes := boat.model.find_children("*", "MeshInstance3D", true, false)
	var triangles := 0
	var materials := {}
	for m: MeshInstance3D in meshes:
		triangles += m.mesh.get_faces().size() / 3
		materials[m.mesh.surface_get_material(0)] = true
	print("  %d meshes, %d triangles, %d materials" % [meshes.size(), triangles, materials.size()])
	_expect(triangles == int(d.levels[0].triangles), "%d triangles, the json says %d" % [triangles, d.levels[0].triangles])
	_expect(materials.size() <= 2, "too many materials")

	for p: Dictionary in d.get("parts", []):
		var node := boat.model.find_child(p.id, true, false) as Node3D
		if node == null: _expect(false, "no node " + p.id); continue
		_expect(node.position.distance_to(Boat._vector(p.position)) < 0.001, p.id + " is somewhere else")
		_expect(node.get_meta("extras", {}).get("ship", {}).get("type", "") == p.type, p.id + " lost its type")
		if p.has("use"): _expect(boat.use_place(p.id) != null, "no place to use " + p.id)
	for c: Dictionary in d.get("controls", []):
		_expect(boat.player.has_animation(c.id), "no clip " + c.id)
		if not boat.player.has_animation(c.id): continue
		_expect(absf(boat.player.get_animation(c.id).length - c.seconds) < 0.01, c.id + " has another length")
		_expect(boat.player.get_animation(c.id).get_track_count() > 0, c.id + " moves nothing")
	if boat.data.has("controls"): _controls(boat)
	_stations(boat)
	_props(boat)

	sea.visible = not d.has("wreck")
	sand.visible = d.has("wreck")
	if d.has("physics"): await _float(boat, id)
	else: _cut_out(boat)
	boat.freeze = true
	boat.transform = Transform3D.IDENTITY
	for c: Dictionary in d.get("controls", []): boat.control(c.id, c.rest)

	var size: float = d.size.length
	await _shot(Vector3(0.8, 0.45, 0.72) * size * 1.35, Vector3(0, size * 0.22, 0), id + "_quarter")
	if d.has("wreck"): await _wreck(boat, id)
	elif boat.use_place("helm"): await _aboard(boat, id)
	elif d.has("collision") and boat.use_place("boarding_port"):
		var stand := boat.use_place("boarding_port").global_position
		await _shot(stand + Vector3(0, 1.62, -0.3), Vector3(0, stand.y + 0.8, size * 0.4), id + "_deck", 65)
	if boat.data.levels.size() > 1 and id.begins_with("longship"):
		for level in 3:
			boat.show_level(level)
			await _shot(Vector3(0.8, 0.35, 0.72) * size * 1.2, Vector3(0, size * 0.2, 0), "%s_lod%d" % [id, level])
	if d.get("props", []).size() > 0: await _swap(boat, id)
	boat.free()
	checked += 1

## A place that moves with a gun or a capstan comes to where the person stands.
func _stations(boat: Boat) -> void:
	for p: Dictionary in boat.data.get("parts", []):
		if p.type != "station": continue
		var when: Dictionary = p.use.get("when", {})
		var before := {}
		for id: String in when:
			for c: Dictionary in boat.data.controls: if c.id == id: before[id] = c.rest
			boat.control(id, when[id])
		var place := boat.model.find_child(p.id, true, false) as Node3D
		var stand := boat.use_place(p.id)
		var moved := boat.model.global_transform.affine_inverse() * place.global_transform
		_expect(moved.origin.distance_to(stand.position) < 0.02 and moved.basis.z.dot(stand.basis.z) > 0.999, "%s is at %s, not %s" % [p.id, moved.origin, stand.position])
		for id: String in before: boat.control(id, before[id])

## Loose objects are where the json says, unscaled, and tell the same in the model.
func _props(boat: Boat) -> void:
	var with_mesh := 0
	for p: Dictionary in boat.data.get("props", []):
		var node := boat.model.find_child(p.id, true, false) as Node3D
		if node == null: _expect(false, "no node " + p.id); continue
		_expect(node.position.distance_to(Boat._vector(p.position)) < 0.001 and node.scale.is_equal_approx(Vector3.ONE), p.id + " is somewhere else")
		var tells: Dictionary = node.get_meta("extras", {}).get("prop", {})
		_expect(tells.get("type", "") == p.type and tells.get("mount", "") == p.mount and tells.get("size", []) == p.size, p.id + " lost what it is")
		if node is MeshInstance3D: with_mesh += 1
		for part: String in p.get("parts", []): _expect(boat.model.find_child(part, true, false) != null, "no part " + part)
	print("  %d loose objects, %d with a mesh" % [boat.data.get("props", []).size(), with_mesh])

## Every object gets a plain box of its size with a blue front. The old collision has to be gone.
func _swap(boat: Boat, id: String) -> void:
	for p: Dictionary in boat.data.props:
		var size := Boat._vector(p.size)
		var other := Node3D.new()
		for part: Array in [[Vector3.ONE, Vector3.ZERO, Color.ORANGE_RED], [Vector3(0.8, 0.8, 0.1), Vector3(0, 0, 0.5), Color.DODGER_BLUE]]:
			var box := MeshInstance3D.new()
			box.mesh = BoxMesh.new()
			box.mesh.size = size * part[0]
			box.mesh.material = StandardMaterial3D.new()
			box.mesh.material.albedo_color = part[2]
			box.position = size * part[1] + (Vector3(0, 0, size.z / 2) if p.mount == "wall" else Vector3(0, size.y / 2 * (-1 if p.mount == "ceiling" else 1), 0))
			other.add_child(box)
		boat.swap(p.id, other)
		if boat.walk: _expect(not boat.walk.has_node(NodePath(p.id)), p.id + " left its collision behind")
		boat.show_level(0)
		_expect(not boat.model.find_child(p.id, true, false) is MeshInstance3D or boat.model.find_child(p.id, true, false).mesh == null, p.id + " is still there")
		_expect(other.get_child(0).mesh != null and other.is_visible_in_tree(), p.id + " has lost its replacement")
	await _shot(Vector3(0.5, 0.75, -0.6) * boat.data.size.length, Vector3(0, boat.data.size.length * 0.05, 0), id + "_swapped", 45)
	for k: Dictionary in boat.data.get("decks", []):
		if k.id == "sole": await _shot(Vector3(0.1, k.height + 1.62, k.aft + 1.2), Vector3(0, k.height + 0.7, k.fore), id + "_swapped_cabin", 85)

## A wreck is one still object that lies in the sand and that nobody can walk through.
func _wreck(boat: Boat, id: String) -> void:
	_expect(boat.player == null and not boat.data.has("controls"), "something on a wreck moves")
	var box := AABB()
	for m: MeshInstance3D in boat.model.find_children("*", "MeshInstance3D", true, false): box = box.merge(m.global_transform * m.get_aabb())
	_expect(box.position.y < 0 and box.end.y > 0.1, "does not lie in the sand")
	await get_tree().physics_frame
	await get_tree().physics_frame
	# A ball as wide as a person, rolled in from both sides all along the wreck.
	var hits := 0
	var ball := SphereShape3D.new()
	ball.radius = 0.25
	var roll := PhysicsShapeQueryParameters3D.new()
	roll.shape = ball
	roll.collision_mask = Boat.WALK_LAYER
	for i in 40:
		var z: float = lerpf(-0.4, 0.4, i / 39.0) * boat.data.size.length
		for side: float in [-1.0, 1.0]:
			roll.transform = Transform3D(Basis.IDENTITY, Vector3(side * 15, 0.3, z))
			roll.motion = Vector3(-side * 15, 0, 0)
			if get_world_3d().direct_space_state.cast_motion(roll)[1] < 1.0: hits += 1
	print("  %s, %.1f m high, stops %d of 80 balls" % [boat.data.wreck, box.end.y, hits])
	_expect(hits > 40, "one can walk through it")
	var size: float = boat.data.size.length
	await _shot(Vector3(-0.6, 0.3, -0.6) * size, Vector3(0, size * 0.05, 0), id + "_close", 55)

## Values in the json and poses in the clips have to agree.
func _controls(boat: Boat) -> void:
	for c: Dictionary in boat.data.controls:
		if c.kind != "turn": continue
		var part := boat.model.find_child(c.part, true, false) as Node3D
		boat.control(c.id, c.rest)
		var home := part.quaternion
		var goal: float = minf(c.max, c.rest + 40.0)
		boat.control(c.id, goal)
		var expected := home * Quaternion(Boat._vector(c.axis), deg_to_rad(goal - c.rest))
		_expect(absf(part.quaternion.dot(expected)) > 0.999, "%s turns to %s, not %s" % [c.id, part.quaternion, expected])
		boat.control(c.id, c.rest)
	# Engines thin out keys and take the short way between two rotations, so whatever turns far has to be watched all the way.
	for turning: Array in [["anchor_drop", "windlass"], ["anchor_drop", "capstan"], ["cannon_1_turn", "cannon_1"], ["cannon_2_turn", "cannon_2"]]:
		var part := boat.model.find_child(turning[1], true, false) as Node3D
		if part == null or not boat.player.has_animation(turning[0]): continue
		for c: Dictionary in boat.data.controls:
			if c.id != turning[0]: continue
			var last := Quaternion.IDENTITY
			var axis := Vector3.ZERO
			var first := 0.0
			var steady := true
			# Steps smaller than a degree are lost in the rounding of a quaternion.
			var steps := mini(200, int(c.max - c.min))
			for i in steps + 1:
				boat.control(c.id, lerpf(c.min, c.max, float(i) / steps))
				if i > 0:
					var by := (last.inverse() * part.quaternion).normalized()
					if by.w < 0: by = -by
					if i == 1: axis = by.get_axis(); first = by.get_angle()
					elif absf(by.get_angle() - first) > 0.004 + first * 0.1 or by.get_axis().dot(axis) < 0.99: steady = false
				last = part.quaternion
			_expect(steady and first > 0.001, turning[1] + " does not turn steadily")
			boat.control(c.id, c.rest)
	for sail: MeshInstance3D in boat.model.find_children("sail_*", "MeshInstance3D", true, false):
		_expect(sail.get_blend_shape_count() == 1, sail.name + " cannot fill from the other side")
	if boat.player.has_animation("steer") and boat.player.has_animation("sail_swing"):
		var rudder := boat.model.find_child("rudder", true, false) as Node3D
		boat.control("steer", 20)
		var turned := rudder.quaternion
		boat.control("sail_swing", 10)
		_expect(rudder.quaternion.is_equal_approx(turned), "the sail undoes the rudder")
	if boat.player.has_animation("sail_fill"):
		boat.control("sail_fill", 1)
		var sail := boat.model.find_child("sail_main", true, false) as MeshInstance3D
		_expect(sail.get_blend_shape_value(0) > 0.99, "sail_fill does not fill the sail")

## Dropped from half a metre and heeled over, it has to find its waterline again.
func _float(boat: Boat, id: String) -> void:
	_cut_out(boat)
	boat.transform = Transform3D(Basis(Vector3.FORWARD, 0.25), Vector3(0, 0.5, 0))
	for i in 60 * 14: await get_tree().physics_frame
	var heel := rad_to_deg(boat.global_basis.y.angle_to(Vector3.UP))
	print("  floats %.3f m from its waterline, %.2f degrees off level" % [boat.position.y, heel])
	_expect(absf(boat.position.y) < 0.04 and heel < 1.0, "does not float at its waterline")

func _aboard(boat: Boat, id: String) -> void:
	var cabin: Dictionary
	for k: Dictionary in boat.data.decks:
		if k.id == "sole": cabin = k
	var tall := cabin.is_empty()
	var eyes := Vector3(0, 1.62, 0)
	var helm := boat.use_place("helm").global_position
	await _shot(helm + eyes + Vector3(0, 0, -0.1), helm + Vector3(0, 1.2, 4), id + "_helm", 70)

	var person := CharacterBody3D.new()
	var shape := CollisionShape3D.new()
	var capsule := CapsuleShape3D.new()
	capsule.radius = boat.data.collision.person.radius
	capsule.height = boat.data.collision.person.height
	shape.shape = capsule
	shape.position.y = capsule.height / 2
	person.add_child(shape)
	person.collision_layer = 0
	person.collision_mask = Boat.WALK_LAYER
	person.floor_snap_length = 0.4
	add_child(person)
	if tall:
		await _below(boat, person, id)
		person.free()
		return
	person.global_position = boat.use_place("cabin_door").global_position + Vector3(0, 0.05, 0)
	boat.control("door", 95)
	boat.control("hatch", 99)
	await get_tree().physics_frame
	var bed := boat.use_place("berth_port").global_position
	var reached := await _walk(person, Vector3(0, 0, bed.z))
	print("  walks down: %s, feet at %.2f, cabin floor at %.2f" % [reached, person.global_position.y, cabin.height])
	_expect(reached and absf(person.global_position.y - cabin.height) < 0.06, "nobody gets into the cabin")
	await _shot(Vector3(0.1, cabin.height + 1.62, cabin.aft + 1.7), Vector3(0, cabin.height + 0.9, cabin.fore), id + "_cabin", 75)
	reached = await _walk(person, Vector3(0, 0, boat.use_place("cabin_door").global_position.z))
	print("  walks up again: %s, feet at %.2f" % [reached, person.global_position.y])
	_expect(reached and person.global_position.y > cabin.height + 0.5, "nobody gets out of the cabin")
	person.free()

## A big ship: from the rail through the captain's door, then down both stairs into the hold and back up on deck.
func _below(boat: Boat, person: CharacterBody3D, id: String) -> void:
	boat.control("door", 95)
	var hold: Dictionary
	for k: Dictionary in boat.data.decks:
		if k.id == "hold": hold = k
	var gun: Dictionary = boat.data.stairs[0]
	var deep: Dictionary = boat.data.stairs[1]
	var side := 1.6
	var past := 0.8
	person.global_position = boat.use_place("cabin_door").global_position + Vector3(0, 0.05, 0)
	await get_tree().physics_frame
	var start := person.global_position
	_expect(await _walk(person, start + Vector3(0, 0, -1.8)), "nobody gets into the captain's cabin")
	_expect(await _walk(person, start), "nobody gets out of the captain's cabin")
	var way: Array[Vector3] = [Vector3(side, 0, start.z), Vector3(side, 0, gun.top - 0.7), Vector3(0, 0, gun.top - 0.7), Vector3(0, 0, gun.foot + 0.6),
		Vector3(side, 0, gun.foot + 0.6), Vector3(side, 0, deep.top + 0.5), Vector3(0, 0, deep.top + 0.5), Vector3(0, 0, deep.foot - 0.5), Vector3(past, 0, deep.foot - 0.5), Vector3(past, 0, deep.top + 0.4), Vector3(0, 0, deep.top + 0.9)]
	var ok := true
	for at in way: ok = ok and await _walk(person, at)
	print("  walks down to the hold: %s, feet at %.2f, hold at %.2f" % [ok, person.global_position.y, hold.height])
	_expect(ok and absf(person.global_position.y - hold.height) < 0.06, "nobody gets into the hold")
	await _shot(person.global_position + Vector3(0, 1.62, 0), Vector3(0, hold.height + 0.9, hold.fore), id + "_hold", 75)
	way.reverse()
	for at in way: ok = ok and await _walk(person, at)
	print("  walks up on deck again: %s, feet at %.2f" % [ok, person.global_position.y])
	_expect(ok and absf(person.global_position.y - start.y) < 0.3, "nobody gets out of the hold")

func _walk(person: CharacterBody3D, goal: Vector3) -> bool:
	for i in 600:
		var way := (goal - person.global_position) * Vector3(1, 0, 1)
		if way.length() < 0.1: return true
		var ahead := way.normalized() * 1.6
		# A step up: if the way is blocked at the feet but free a step higher, lift the person.
		# Far enough to stand over the step and not only against its edge.
		var small := ahead / 60.0
		var over := way.normalized() * 0.26
		var step := Vector3(0, 0.35, 0)
		if person.is_on_floor() and person.test_move(person.global_transform, small) and not person.test_move(person.global_transform, step) and not person.test_move(person.global_transform.translated(step), over):
			person.global_position += step + over
			person.apply_floor_snap()
		person.velocity = ahead + Vector3(0, 0.0 if person.is_on_floor() else person.velocity.y - 9.8 / 60, 0)
		person.move_and_slide()
		await get_tree().physics_frame
	return false

func _shot(eye: Vector3, target: Vector3, name_: String, angle := 40.0) -> void:
	camera.fov = angle
	camera.look_at_from_position(eye, target, Vector3.UP if absf((target - eye).normalized().y) < 0.99 else Vector3.BACK)
	for i in 6: await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("res://shots/%s.png" % name_)

func _cut_out(boat: Boat) -> void:
	var material := sea.material_override as ShaderMaterial
	if not boat.data.has("physics"):
		material.set_shader_parameter("cut_range", Vector4(0, 0.001, -99, -98))
		return
	var cut: Dictionary = boat.data.physics.waterCutOut
	var image := Image.create_empty(cut.halfWidths[0].size(), cut.halfWidths.size(), false, Image.FORMAT_RF)
	for y in cut.halfWidths.size():
		for x in cut.halfWidths[y].size(): image.set_pixel(x, y, Color(cut.halfWidths[y][x], 0, 0))
	material.set_shader_parameter("cut_out", ImageTexture.create_from_image(image))
	material.set_shader_parameter("cut_range", Vector4(cut.aft, cut.fore, cut.heights[0], cut.heights[-1]))
	material.set_shader_parameter("to_ship", Projection.IDENTITY)

func _scenery() -> void:
	var plane := PlaneMesh.new()
	plane.size = Vector2(600, 600)
	sea.mesh = plane
	var material := ShaderMaterial.new()
	material.shader = load("res://water.gdshader")
	sea.material_override = material
	add_child(sea)
	sand.mesh = plane
	var beach := StandardMaterial3D.new()
	beach.albedo_color = Color(0.80, 0.68, 0.50)
	sand.material_override = beach
	sand.visible = false
	add_child(sand)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-42, 64, 0)
	sun.shadow_enabled = true
	sun.light_energy = 1.1
	sun.directional_shadow_max_distance = 80
	add_child(sun)
	var world := WorldEnvironment.new()
	world.environment = Environment.new()
	world.environment.background_mode = Environment.BG_SKY
	world.environment.sky = Sky.new()
	world.environment.sky.sky_material = ProceduralSkyMaterial.new()
	world.environment.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	add_child(world)
	add_child(camera)
	camera.near = 0.05
	camera.far = 1000
