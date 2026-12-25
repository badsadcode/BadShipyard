# What could come next, and where it fits

Nothing here exists yet.

**Other ships.** [The fleet](fleet.md) lists them all, grouped by what they need. A ship is a `ShipRecipe`, a `HullForm`, and a list of features chosen in `Feature.For`. A feature describes parts, collision and controls in `Describe` and makes triangles in `Build`. Decks, collision, floating data, export and the app take what features give them, so a new kind of ship is mostly new features and a preset.

- *Trading and war ships:* the layout `decks` (`TallPlan`) gives a hold, a gun deck, a main deck and a raised deck at each end, with stairs. `ShipRig` puts three masts on it, `GunportFeature` and `BroadsideFeature` a row of guns along each side. Missing are other hulls and sterns on the same plan, a lateen mizzen, a second gun deck, and wrecks with more than one deck.
- *Steam and motor boats:* a funnel, paddle wheels or a propeller as a looping control like the oars, and an engine room as a cabin plan.
- *Several hulls:* outriggers and catamarans. `RaftFeature` shows how something else than a `HullForm` skin can be the hull, but decks and floating data still ask one `HullForm`.

**More for wrecks.** `WreckFeature` makes stranded, broken and skeleton wrecks on flat ground. Oars, shields, steering gear and the anchor are simply gone; they could lie around it. There is no way to climb on or into a wreck by design, and nothing follows a slope.

**Guns.** The guns behind ports have the measurements of the "Ship's cannon" of NoorArmory, and there are places for its ropes, shot racks and match tubs. More places, for powder kegs, buckets or rammers, take one line each in `BroadsideFeature.Things` and a shape in `Placeholders`.

**Simulation preset.** The arcade preset has 4 or 8 buoyancy points. A simulation needs more: watertight rooms with volumes and openings for flooding, sail areas with their centres for wind, resistance ahead and sideways, and weights per part. The hull form can already give volumes at any height and heel, so this is mostly more data in `physics` and tests for it.
