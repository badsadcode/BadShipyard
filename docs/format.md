# File format, version 1

An export named `sloop` is these files. Options can leave some out.

| File | Content |
|---|---|
| `sloop.glb` | The ship from close by, with moving parts, clips and places to use things |
| `sloop_lod1.glb`, `sloop_lod2.glb` | Coarser meshes under the same node names |
| `sloop_collision.glb` | `walk`: triangles to walk on. `block_1`...: convex pieces for the outside |
| `sloop_collision_props.glb` | The same floor in pieces: `walk` without loose objects, and one shape for each of them |
| `sloop.ship.json` | Everything a game needs to know |

Metres, right-handed, +Y up, bow towards +Z, port is +X. Y = 0 is the waterline and the origin is amidships.

## Nodes

Every part is a node below the ship's root, with its pivot where it really turns. Its `extras.ship` has `id`, `type` and `label`. A node `use_<id>` stands where a person stands to use the part, facing it along +Z, with `verb` in its extras.

Types: hull, boarding, bed, table, galley, door, hatch, container, lantern, flag, boom, yard, gaff, sprit, sail, lookout, rudder, helm, tiller, oar, seat, anchor, rope, capstan, mooring, ramp, awning, pole, cable, cable-end, pulley, shrouds, station, cannon, gunport, carriage, gun, muzzle, vent.

Paddles and sweeps have the type `oar` too. A sweep hangs below the `rudder` part, which is then the swivel it turns on.

A cable ferry has the part `cable`, with `cable_bow` and `cable_stern` at its two ends. The rope is drawn 2.5 m past the ship. To reach the shores, a game hides that one and draws its own through the two ends.

Materials are `ship` and `ship_cloth` (seen from both sides). Colours come from vertex colours times the shared texture.

## Crew at work

A `station` is a place without geometry that belongs to a moving part. Its own node goes along with that part, +Z being where the person looks; its `use_` node stays where the person walks to. All distances below are the same on every ship.

**Capstan.** `capstan` replaces the windlass on ships that have one, and `anchor_drop` turns it. A windlass has the type `capstan` too, so tell them apart by `id`. The six stations `capstan_bar_1` to `capstan_bar_6` are 1.05 m from its middle, with the bars 1.02 m above the deck. Put a sailor below each station and they walk round with it: anticlockwise seen from above to heave in, which is `anchor_drop` going down to 0. One round brings in 1.07 m of rope. The clip is faster than people walk; a crew that takes 16 s for a round moves the control by 0.065 m a second. The deck may rise or fall by up to 0.18 m from the middle of the circle to its edge.

**Cannons.** `cannon_1` and so on turn on a pivot and fire over the rail. Guns below deck are described further down.

- `cannon_1_turn` in degrees, positive to starboard from where the gun points at rest, which may be ahead, astern or to a side. Its range leaves out masts, the helmsman and rails that are too high. It does not know of ropes, sails or rowers.
- `cannon_1_raise` from -5 to 15 degrees. `cannon_1_recoil` from 0, run out, to 0.42 m, run in.
- `cannon_1_muzzle` is the point the shot leaves, along +Z. `cannon_1_vent` is where it is lit. Both follow all three controls.
- Barrel: 1.0 m above the deck, 1.35 m long and 0.09 m more with the knob.
- Places: `use_cannon_1` to aim, on the port side of the gun, and `use_cannon_1_fire` on its starboard side. Both are beside the breech, 0.62 m from the barrel and clear of the recoil.
- `use_cannon_1_load` is 1.5 m in front of the muzzle, looking at it. That place only exists on deck when the gun is run in and often turned inboard. `when` in its extras, and in `use` in the JSON, has the values to set first: `{ "cannon_1_turn": 150, "cannon_1_raise": 0, "cannon_1_recoil": 0.42 }`.
- `use_cannon_1_run` is 1.2 m behind the pivot, looking the way the gun points at rest, for pushing it out after a shot. `when` says run in and not turned. The place is missing where something stands in it, on some small ships.

**Guns behind ports.** On ships with several decks the cannons on the gun deck stand on small wheels, port and starboard by turns, counted from aft. They have `"wheels": true` in their extras and in the JSON. Names of parts, places and controls are the same as above, but the crew works differently at them, and all distances are others. They are the same at every such gun, measured from `cannon_1`, which lies on deck below the pins of the barrel; +Z is out of the port, +X to port of the gun.

- Barrel 0.612 m above the deck, muzzle 1.218 m ahead, end of the knob 1.03 m behind. The muzzle shows 0.25 to 0.45 m outside the ship. The opening is 0.78 m wide and 0.70 m high, its lower edge 0.28 m above the deck.
- `cannon_1_turn` only goes 8 degrees to each side, which is what the port allows. `cannon_1_raise` goes from -5 to 15 degrees. `cannon_1_recoil` rolls the whole gun back by up to 1.0 m.
- `use_cannon_1` to aim is at x 0.68, z -0.816, and `use_cannon_1_fire` at x -0.68, z -0.816, both level with the vent. The gun rolls back between the two.
- `use_cannon_1_load` is at x 0.50, z 0.168: beside the barrel, 5 cm behind the muzzle, looking across it. `when` says run in and straight. The gun is not turned for loading. The muzzle is then about 0.35 m from the ship's side.
- `use_cannon_1_run`, for pushing it out, is 0.37 m behind the knob of a gun that is run in, at z -2.40. It belongs to the carriage and rolls along with it. On a few ships something stands there and the place is missing at one or two guns.
- `gunports_port` and `gunports_starboard` open and shut the lids of one side, from 0 to 100 degrees. They are open at rest. A gun that is run out sticks through its port, so run in before closing.
- Cannons from NoorArmory fit here, tried in Godot. Its "Ship's cannon" (`cannon`, style `naval`) has the same measurements: put it into `cannon_1_carriage` without any offset, take the meshes off `cannon_1_carriage` and `cannon_1_barrel`, and turn its `elevate` along with `cannon_1_raise` (0 there is level). Muzzle and vent then stay within a millimetre of `cannon_1_muzzle` and `cannon_1_vent`. Its pirate cannon goes in the same way, but its muzzle is 0.23 m further back.
- `cannon_1_ropes` is a place without a mesh for the rope that stops the recoil, 0.30 m above the deck where it passes behind the carriage. It turns with the gun, but does not roll back with it. NoorArmory's `gun_tackle` goes there without an offset. Export it for the gun you use: the ropes are cut to its length. If they come attached to a gun (`attachment_ropes`), move them here. They are one stiff piece, so a game that shows the recoil has to bend or hide them.
- Shot racks and match tubs belong beside each gun: see the empty places under loose objects.

**The ship's name.** Ships with several decks have a board with their name on the stern, and `shipName` in the JSON says what it is. It is the name of the recipe. If that is the name of a preset, like "Pirate ship", the seed picks a name. The board has capitals, digits and `- ' . &`; accents are left off, and other letters become spaces. The two ports beside the rudder are only for show.

**Three masts.** The names are those of ships with two masts: the main mast has `sail_raise`, `sail_swing` and `sail_fill`, the others `fore_...` and `mizzen_...`. One control moves all sails or yards of a mast. The sails are nodes of their own: `sail_main`, `sail_main_topsail`, `sail_main_topgallant`, and the same with `fore`; the mizzen has `sail_mizzen` and `sail_mizzen_topsail`. `lookout`, `lookout_fore` and `lookout_mizzen` are places to stand on the platforms above the shrouds. The steps end below them, so a game has to bring the climber over the edge. The platforms have collision.

**Shrouds.** `shrouds_port`, `shrouds_starboard`, and the same with `fore` or `mizzen` for a second mast, are the ropes with steps. The node is on the rail at the middle rope, with +Y up along it and +Z looking inboard: a climber is outside and moves along +Y. `climb` in the extras and the JSON says where the steps are:

    "climb": { "first": 0.55, "every": 0.43, "steps": 17 }

Metres along +Y; `steps` counts those wide enough for two feet. `use_shrouds_port` is on deck by the rail. Worn ships have lost some steps, and a small triangle budget draws none, but the numbers stay.

## Loose objects

Chests, barrels, bedding and the like can be swapped for better models. The format is shared with other generators; `on` and `parts` are additions for ships. Each is a node `prop_<name>` below the root, without scale. Its `extras.prop` says what belongs there, and `props` in the JSON says the same, with `id`, `label`, `position` and `rotation`:

    "prop": { "type": "chest", "size": [0.76, 0.43, 0.43], "mount": "floor", "tags": ["wood"], "seed": 1344564134 }

- `type`: what it is, not which style.
- `size`: the room it may fill in metres, along the node's own X, Y and Z. It is about the size of the object that is there now.
- `mount`: `floor`, `wall`, `ceiling`, or `surface` for something that stands on something else. Then `on` names the object or built-in part below it.
- The origin is the middle of the base; for `wall` and `ceiling` it is where the object touches. The front looks along +Z, +Y is up. A lantern hangs 5 cm below the roof, on its hook.
- `tags`: material and purpose. `seed`: from 0 to 2147483647, the same for the same recipe.
- `empty`: the ship has no model for this one, only the place for it. The game brings a model along, or leaves the place empty. There is no collision either. The app and `badshipyard picture --placeholders` show plain blue shapes there, which are never exported.
- `use`, if there is something to do, in the node's own coordinates. A replacement may move these places:

  | `kind` | `at` | `facing` |
  |---|---|---|
  | `sit` | On the seat | Where the sitter looks |
  | `sleep` | On the mattress, in the middle | Where the feet point |
  | `open` | At the front of the lid | The side people come from |
  | `fire` | In the stove. It is closed, so no flames are seen | To the aisle |
  | `light` | In the window of a lantern | |

- `connect`, the lower end of a chimney over a fire, is part of the shared format, but no ship has it yet: the stove has no pipe, and nothing above it goes through the deck.
- `parts`, only in the JSON: parts that belong to the object, such as `chest_lid`. They are not below its node, and carry `prop` with its name, in the JSON and in their `extras.ship`. So do their `use_` nodes.

| `type` | `mount` | Where |
|---|---|---|
| `chest` | floor | Sea chest in the cabin, whose lid is the part `chest_lid`. Rowers' chests, tagged `seat`: keep their height |
| `bedding` | surface | On the bunks. The pillow is at the back |
| `chart`, `book` | surface | On the chart table |
| `stove` | surface | On the galley, with its pot |
| `lantern` | ceiling, floor | In the cabin, and on posts at the stern: `stern_lantern`, on big ships also `stern_lantern_port` and `stern_lantern_starboard` |
| `crate`, `barrel`, `sacks` | floor, surface | Cargo. Crates may be stacked |
| `fish_crate`, `net_pile`, `lobster_pot`, `rope_coil` | floor, surface | Fishing gear. Fish crates may be stacked. `fish_crate` and `lobster_pot` are single ones |
| `shield` | wall | Along the rail of longships |
| `shot_rack`, `match_tub` | floor | Empty places beside each gun behind a port, `prop_shot_rack_1` for `cannon_1`: a rack along the ship's side, its length along Z, and a tub within reach of the gunner. Models with these names from NoorArmory fit as they are. At the ends of the deck a gun may have none |

Not loose objects:
- what the ship needs: helm, tiller, rudder, windlass, capstan, cannons, anchor, oars, paddles, pole, mast, rigging, cleats, ramps;
- what is built in and follows the hull: bunks, chart table, galley, thwarts, cockpit benches, stairs, doors;
- what is shaped to this one ship: awning, figurehead, pennant, the net drying over the rail.

To swap one: take the mesh from its node and from its `parts`, remove its shape, and put the new model below the node. Do the same in the coarser files. `swap` in `godot/boat.gd` does it.

For collision, use `collision.props` from the JSON instead of `collision.model`. It has `walk` without the objects, and a box for each object that stands in the way, under the object's name and in its place. The convex `block_n` pieces are only in `collision.model`. Bedding, lanterns, shields and what stands on tables have no collision.

`--props slots`, or "Left out" in the app, leaves the objects out of the models and out of `walk`. The nodes stay, empty, and so do nodes and clips of lids and lanterns. The root's extras and the JSON then have `"slots": true`. `--props merged` makes them part of the hull's mesh again, as in exports from before there were loose objects. That saves a draw call for each, up to about 40 on a longship. A still ship (`--no-parts`) has them merged unless asked otherwise. If they are separate there, a lid is part of its chest. A wreck has no loose objects.

## Controls

`controls` lists what can be moved. Each has a clip of the same name. The clip is a range, not a movie: jump to the time that matches the value.

    time = (value - min) / (max - min) * seconds

- `kind`: `turn` in degrees, `slide` in metres, `stretch` and `fill` from 0 to 1. `row_port`, `row_starboard`, `scull`, `paddle`, `pole` and `haul` have `loop` true: play them.
- `pole` pushes off the ground about 1.4 m below the water. One round of `haul` turns the pulleys once, which is about 1.1 m of cable.
- `ramp_bow` and `ramp_stern` fold down in degrees. The ramps are not part of the collision file: give them their own body in a game that lets things drive over them.
- `rest` is the value the ship is exported with.
- Godot fills every clip with the rest pose of all other moving parts when it imports one, so that a second control undoes the first. Remove the tracks of nodes that are not in `moves`, as `godot/boat.gd` does.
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
- `stairs`: only on ships with several decks. `x` and `width` across the ship, `top` and `foot` are where they begin and end along Z, `high` and `low` the heights there. The way down to the gun deck and the one to the hold come first.
- `decks`: floors one can stand on. `collision.person` is the size the ship was checked for: 1.8 m tall, radius 0.25 m, steps up to 0.35 m.
- `recipe`: the full recipe. The same recipe gives the same files.

With "Collision inside the model, for Godot" the main GLB also has `walk-colonly`, which Godot imports as a static body. Leave it off for a ship that is a rigid body: the two would push each other.
