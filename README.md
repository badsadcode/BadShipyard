# BadShipyard

Generates boats for games: a hull you can shape, decks and a cabin you can walk through, and sails, rudder, oars, doors and anchor that move. It exports GLB files with a JSON file that says how the ship floats and what can be used where.

The same recipe and seed always give the same ship.

![Forty-eight kinds of boats and ships](docs/images/fleet.png)

![Lugger, felucca, sambuk, junk, ketch and schooner](docs/images/sails.png)

![Boats of bark, hide, reeds and bamboo](docs/images/light.png)

![Ships with wear at 0, 0.5 and 1](docs/images/wear.png)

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

- Pick one of 48 boats and ships, change settings on the left and see the result at once. **Shuffle** changes the seed, **Surprise me** the settings too. A closed lock keeps a setting.
- Drag to turn, right-drag to move, wheel to zoom.
- **Go on board** to walk: W A S D, drag to look, E to use things. Closed doors stop you.
- **Wear** takes a ship from well kept to barely afloat: peeling paint, nailed-on boards, rust and torn sails. It changes the looks only, not how the ship floats.
- **Wreck** turns any ship into decoration: stranded on its side, broken in two, or a skeleton of ribs. Then **Wear** says how long it has been there and **Buried** how deep it lies in the sand.
- The right side plays moving parts and shows interaction points, floating data, collision, a cut-open ship and the triangles.
- **Export** writes chests, barrels, crates and other loose objects as nodes of their own, so a game can swap them for better ones. They can also stay part of the hull, or be left out with empty nodes in their place. [How that works](docs/format.md#loose-objects).
- Ctrl+Z and Ctrl+Y undo and redo.

## Cost

Seed 1, from `badshipyard stats`. The budget is a setting, and the closest level never goes over it. Draw calls are with loose objects merged; as nodes of their own each adds one.

| Ship | Budget | Triangles near / middle / far | Draw calls | Collision triangles |
|---|---|---|---|---|
| Rowboat | 5000 | 3373 / 639 / 288 | 5 | 246 |
| Skiff | 4500 | 3096 / 752 / 306 | 5 | 270 |
| Dory | 5500 | 3774 / 832 / 356 | 7 | 270 |
| Jolly boat | 6000 | 3395 / 927 / 304 | 9 | 258 |
| Longboat | 10000 | 6002 / 1351 / 474 | 18 | 294 |
| Whaleboat | 9000 | 4860 / 1064 / 408 | 11 | 260 |
| Lifeboat | 12000 | 6450 / 1478 / 448 | 13 | 296 |
| Dugout canoe | 4000 | 2300 / 768 / 302 | 4 | 236 |
| Mokoro | 3500 | 2136 / 644 / 262 | 2 | 224 |
| Waka | 10000 | 3816 / 1292 / 440 | 10 | 344 |
| Bark canoe | 4500 | 3704 / 766 / 370 | 3 | 236 |
| Kayak | 3000 | 2316 / 724 / 328 | 2 | 226 |
| Umiak | 7000 | 5322 / 936 / 432 | 6 | 260 |
| Curragh | 6500 | 4986 / 928 / 426 | 7 | 258 |
| Coracle | 3000 | 2998 / 494 / 250 | 2 | 220 |
| Reed boat | 6500 | 5366 / 1610 / 388 | 2 | 200 |
| Log raft | 7000 | 3340 / 476 / 162 | 2 | 92 |
| Bamboo raft | 5500 | 5448 / 812 / 224 | 2 | 28 |
| Timber raft | 9000 | 6754 / 552 / 150 | 2 | 32 |
| Punt | 4500 | 2876 / 570 / 278 | 2 | 280 |
| Pontoon | 5000 | 3490 / 726 / 332 | 1 | 220 |
| Ferry | 8000 | 4250 / 966 / 408 | 8 | 308 |
| Cable ferry | 9000 | 4750 / 916 / 468 | 6 | 212 |
| Cargo barge | 12000 | 5144 / 1208 / 482 | 5 | 400 |
| Faering | 4500 | 3128 / 712 / 306 | 5 | 236 |
| Karve | 12000 | 8296 / 1790 / 660 | 18 | 368 |
| Snekkja | 15000 | 9602 / 2392 / 844 | 20 | 392 |
| Longship | 16000 | 11906 / 3072 / 978 | 26 | 464 |
| Knarr | 13000 | 8336 / 1546 / 642 | 12 | 296 |
| Gondola | 8000 | 3534 / 970 / 338 | 2 | 260 |
| Sampan | 6500 | 3394 / 732 / 314 | 3 | 292 |
| Wasen | 5500 | 2992 / 640 / 272 | 2 | 258 |
| Sailing dinghy | 6000 | 5296 / 959 / 418 | 10 | 258 |
| Fishing boat | 10000 | 7815 / 1264 / 456 | 10 | 318 |
| Fishing smack | 14000 | 10747 / 2042 / 526 | 10 | 414 |
| Gunboat | 14000 | 7427 / 1873 / 572 | 24 | 378 |
| Sloop | 14000 | 7862 / 1809 / 631 | 16 | 624 |
| Cutter | 16000 | 8621 / 1871 / 632 | 18 | 624 |
| Yawl | 16000 | 9307 / 2009 / 697 | 20 | 636 |
| Ketch | 18000 | 10269 / 2109 / 733 | 20 | 656 |
| Schooner | 20000 | 11692 / 2309 / 789 | 23 | 656 |
| Pinisi | 24000 | 12524 / 2479 / 847 | 23 | 706 |
| Lugger | 15000 | 10411 / 1758 / 518 | 13 | 330 |
| Felucca | 11000 | 4621 / 955 / 413 | 8 | 222 |
| Dhow | 14000 | 6919 / 1399 / 566 | 8 | 366 |
| Sambuk | 17000 | 6969 / 1345 / 498 | 10 | 234 |
| Baghlah | 20000 | 9405 / 2119 / 683 | 16 | 718 |
| Chinese junk | 18000 | 11294 / 2270 / 852 | 12 | 544 |
| Pirate ship | 80000 | 60909 / 7888 / 2067 | 78 | 2292 |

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
