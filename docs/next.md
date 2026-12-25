# What could come next, and where it fits

Nothing here exists yet.

**Other ships.** A ship is a `ShipRecipe`, a `HullForm`, and a list of features chosen in `Feature.For`. A feature describes parts, collision and controls in `Describe` and makes triangles in `Build`. Decks, collision, floating data, export and the app take what features give them, so a new kind of ship is mostly new features and a preset.

- *Trading and war ships:* more decks and masts. `ShipDesign` plans one deck and one cabin today; it would need a list of decks with stairs between them, and a rig with several masts.
- *Steam and motor boats:* a funnel, paddle wheels or a propeller as a looping control like the oars, and an engine room as a cabin plan. Hulls with hard corners would need a crease in `HullForm`.
- *Barges and rafts:* the hull can be boxy, but not truly rectangular or made of logs. A raft would be its own hull feature.

**More for wrecks.** `WreckFeature` makes stranded, broken and skeleton wrecks on flat ground. Oars, shields, steering gear and the anchor are simply gone; they could lie around it. There is no way to climb on or into a wreck by design, and nothing follows a slope.

**Cannons.** A feature that puts a carriage on deck, with controls `cannon_1_turn`, `cannon_1_raise`, `cannon_1_recoil` and a place to use it. Gun ports need holes in the hull side; decks and cabin walls can have holes already, the hull cannot. The muzzle would be a new kind of point in the JSON.

**Simulation preset.** The arcade preset has 4 or 8 buoyancy points. A simulation needs more: watertight rooms with volumes and openings for flooding, sail areas with their centres for wind, resistance ahead and sideways, and weights per part. The hull form can already give volumes at any height and heel, so this is mostly more data in `physics` and tests for it.
