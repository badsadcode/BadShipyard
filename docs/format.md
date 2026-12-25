# File format, version 1

An export named `sloop` is these files. Options can leave some out.

| File | Content |
|---|---|
| `sloop.glb` | The ship from close by, with moving parts, clips and places to use things |
| `sloop_lod1.glb`, `sloop_lod2.glb` | Coarser meshes under the same node names |
| `sloop_collision.glb` | `walk`: triangles to walk on. `block_1`...: convex pieces for the outside |
| `sloop.ship.json` | Everything a game needs to know |

Metres, right-handed, +Y up, bow towards +Z, port is +X. Y = 0 is the waterline and the origin is amidships.

## Nodes

Every part is a node below the ship's root, with its pivot where it really turns. Its `extras.ship` has `id`, `type` and `label`. A node `use_<id>` stands where a person stands to use the part, facing it along +Z, with `verb` in its extras.

Types: hull, boarding, bed, table, galley, door, hatch, container, lantern, flag, boom, yard, gaff, sprit, sail, rudder, helm, tiller, oar, seat, anchor, rope, capstan, mooring, ramp, awning, pole, cable, cable-end, pulley.

Paddles and sweeps have the type `oar` too. A sweep hangs below the `rudder` part, which is then the swivel it turns on.

A cable ferry has the part `cable`, with `cable_bow` and `cable_stern` at its two ends. The rope is drawn 2.5 m past the ship. To reach the shores, a game hides that one and draws its own through the two ends.

Materials are `ship` and `ship_cloth` (seen from both sides). Colours come from vertex colours times the shared texture.

## Controls

`controls` lists what can be moved. Each has a clip of the same name. The clip is a range, not a movie: jump to the time that matches the value.

    time = (value - min) / (max - min) * seconds

- `kind`: `turn` in degrees, `slide` in metres, `stretch` and `fill` from 0 to 1. `row_port`, `row_starboard`, `scull`, `paddle`, `pole` and `haul` have `loop` true: play them.
- `pole` pushes off the ground about 1.4 m below the water. One round of `haul` turns the pulleys once, which is about 1.1 m of cable.
- `ramp_bow` and `ramp_stern` fold down in degrees. The ramps are not part of the collision file: give them their own body in a game that lets things drive over them.
- `rest` is the value the ship is exported with.
- `moves` lists all nodes that follow. `usedAt` is the part where a person works it.
- Positive `steer` turns the ship to starboard.
- `fill` moves the wind to the other side of the sail, with the blend shape `other_side`.
- The main mast has `sail_raise`, `sail_swing` and `sail_fill`, whatever its rig. A second mast has the same three under its own name: `mizzen_raise` if it stands behind the main mast, `fore_raise` if ahead of it. Its parts end the same way: `sail_mizzen`, `boom_mizzen`.
- Jibs move together: `jib_raise`, `jib_swing`, `jib_fill`. A topsail goes up last and comes down first with the sail under it.

## Floating

`physics` has `mass` in kilograms, `centreOfGravity`, `inertia`, `waterline` and `buoyancy` points. For every point, each physics step:

    depth = clamp(waterY - point.y, 0, height)
    force = 1025 * gravity * area * depth, straight up at the point

These add up to the weight at the waterline, so the ship floats level at Y = 0. Damping is up to the game.

`waterCutOut` says how wide the inside is: `halfWidths[height][station]`, stations evenly spaced from `aft` to `fore`. Do not draw water closer to the middle than that and the hull stays dry. For a raft all widths are 0, because water may stand between its logs.

## Wrecks

With `wreck` set to `stranded`, `broken` or `skeleton` in the JSON, the model is one still object: a mesh `body` and, with a sail, `cloth`. There are no parts, controls, decks or physics, whatever the export options say.

- Y = 0 is the sand, not the waterline. The wreck goes on for up to 0.6 m below it, so the ground may be a little uneven.
- `walk` in the collision file is the wreck as it looks from afar, with its holes and without loose things lying around. There are no `block_n` pieces. Use it for a static body.

## The rest

- `levels`: model, triangles and `until`, the distance in metres up to which it is meant. Past the last one the ship is too small to matter.
- `decks`: floors one can stand on. `collision.person` is the size the ship was checked for: 1.8 m tall, radius 0.25 m, steps up to 0.35 m.
- `recipe`: the full recipe. The same recipe gives the same files.

With "Collision inside the model, for Godot" the main GLB also has `walk-colonly`, which Godot imports as a static body. Leave it off for a ship that is a rigid body: the two would push each other.
