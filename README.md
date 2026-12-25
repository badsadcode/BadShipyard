# BadShipyard

Generates boats for games: a hull you can shape, decks and a cabin you can walk through, and sails, rudder, oars, doors and anchor that move. It exports GLB files with a JSON file that says how the ship floats and what can be used where.

The same recipe and seed always give the same ship.

![Eleven kinds of boats and ships](docs/images/fleet.png)

![The same ships with wear at 0, 0.5 and 1](docs/images/wear.png)

![Wrecks: stranded, broken in two, and only ribs left](docs/images/wrecks.png)

![On deck and below](docs/images/aboard.png)

## Run it

You need the .NET 10 SDK. The commands are for the repository folder.

```powershell
dotnet run --project src/BadShipyard.App -c Release
```

```powershell
dotnet run --project src/BadShipyard.Cli -c Release -- export sloop --seed 7 --out out
```

```powershell
dotnet run --project src/BadShipyard.Cli -c Release -- export longship --set wreck=broken --set wear=0.5 --out out
```

```powershell
dotnet test tests/BadShipyard.Core.Tests -c Release
```

The command line also lists `presets` and `settings`, renders a `picture` without a window, prints `stats` and writes a `recipe` to edit. Run it without arguments for all options.

## In the app

![The app](docs/images/app.png)

- Pick a ship, change settings on the left and see the result at once. **Shuffle** changes the seed, **Surprise me** the settings too. A closed lock keeps a setting.
- Drag to turn, right-drag to move, wheel to zoom.
- **Go on board** to walk: W A S D, drag to look, E to use things. Closed doors stop you.
- **Wear** takes a ship from well kept to barely afloat: peeling paint, nailed-on boards, rust and torn sails. It changes the looks only, not how the ship floats.
- **Wreck** turns any ship into decoration: stranded on its side, broken in two, or a skeleton of ribs. Then **Wear** says how long it has been there and **Buried** how deep it lies in the sand.
- The right side plays moving parts and shows interaction points, floating data, collision, a cut-open ship and the triangles.
- Ctrl+Z and Ctrl+Y undo and redo.

## Cost

Seed 1, from `badshipyard stats`. The budget is a setting, and the closest level never goes over it.

| Ship | Budget | Triangles near / middle / far | Draw calls | Collision triangles |
|---|---|---|---|---|
| Rowboat | 5000 | 3373 / 639 / 277 | 5 | 246 |
| Sailing dinghy | 6000 | 5296 / 959 / 405 | 10 | 258 |
| Longship | 16000 | 11906 / 3072 / 960 | 26 | 464 |
| Knarr | 13000 | 8336 / 1546 / 626 | 12 | 296 |
| Sloop | 14000 | 7796 / 1809 / 631 | 16 | 624 |
| Log raft | 7000 | 3340 / 476 / 162 | 2 | 92 |
| Dugout canoe | 4000 | 2300 / 768 / 296 | 4 | 236 |
| Gondola | 8000 | 3534 / 970 / 332 | 2 | 260 |
| Fishing boat | 10000 | 7815 / 1264 / 443 | 10 | 318 |
| Ferry | 8000 | 4250 / 966 / 422 | 8 | 308 |
| Cargo barge | 12000 | 5068 / 1114 / 492 | 5 | 328 |

Wrecks stay within the same budgets and need one or two draw calls.

Every ship uses the same 1024 pixel texture and at most two materials.

## Folders

| Folder | What |
|---|---|
| `src/BadShipyard.Core` | Recipe, shapes, floating, export. No graphics |
| `src/BadShipyard.Rendering` | The water and ship picture for the app and the command line |
| `src/BadShipyard.App`, `src/BadShipyard.Cli` | The two programs |
| `tests` | Closed hulls, reachable decks, headroom, moving parts, floating, files |
| `godot` | Loads exported ships in Godot, floats them and walks into the cabin |
| `docs` | [The file format](docs/format.md), [the fleet we want](docs/fleet.md) and [what could come next](docs/next.md) |

## Check it in Godot

Export ships to `godot/ships`, then run Godot 4 with the project. It prints a report and puts pictures in `godot/shots`.

```powershell
dotnet run --project src/BadShipyard.Cli -c Release -- export sloop --out godot/ships
```

```powershell
godot --path godot --headless --import
```

```powershell
godot --path godot
```

[boat.gd](godot/boat.gd) is a small example of a floating ship with levels of detail, and [water.gdshader](godot/water.gdshader) keeps the sea out of the hull.

## Licence

[MIT](LICENSE)
