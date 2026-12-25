using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using BadShipyard.Cli;
using BadShipyard.Core;
using BadShipyard.Rendering;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const string help = """
    badshipyard presets                       the ships to start from
    badshipyard settings                      every setting with its range
    badshipyard export <ship> [options]       GLB files and JSON
    badshipyard picture <ship> [options]      PNG pictures, no window needed
    badshipyard stats [<ship>] [options]      triangles, weight and floating
    badshipyard recipe <ship> [options]       the recipe as JSON, to edit and use as <ship>

    <ship> is a preset or a recipe file.
    --seed <n>            another ship from the same settings
    --set <name>=<value>  change a setting; may be repeated
    --out <folder>        where files go, "out" if left out

    export:   --preset arcade|decorative   --no-rooms  --no-parts  --no-animations  --no-interactions
              --no-physics  --no-collision  --no-lods  --godot-collision  --shared-texture
              --props separate|merged|slots     loose objects: own nodes, part of the hull, or empty nodes only
    picture:  --view <name>,<name>  or  all    --size 1280x720   --level 0|1|2   --lods
              --section lengthwise|belowdeck   --wire   --no-water   --waves 0..1
              --move <control>=<0..1>          --eye x,y,z --target x,y,z
    """;
try { return Run(args); }
catch (Exception e) when (e is FormatException or ArgumentException or IOException or UnauthorizedAccessException) { Console.Error.WriteLine(e.Message); return 1; }

static int Run(string[] args)
{
    var a = new Arguments(args);
    switch (a.Word(0))
    {
        case "presets":
            foreach (var group in ShipPreset.All.GroupBy(p => p.Group))
            {
                Console.WriteLine(group.Key);
                foreach (var p in group) Console.WriteLine($"  {p.Id,-16}{p.About}");
            }
            return a.Done();
        case "settings":
            foreach (var p in ShipParameters.Numbers) Console.WriteLine($"{p.Key,-16}{p.Min} to {p.Max,-8}{p.Help}");
            foreach (var p in ShipParameters.Choices) Console.WriteLine($"{p.Key,-16}{string.Join("|", p.Options.Select(o => o.Id == "" ? "\"\"" : o.Id))}  {p.Help}");
            foreach (var p in ShipParameters.Colors) Console.WriteLine($"{p.Key,-16}#rrggbb, or empty for the palette's");
            return a.Done();
        case "recipe": { var r = Recipe(a, 1); a.Done(); Console.WriteLine(r.ToJson()); return 0; }
        case "stats": return Stats(a);
        case "export": return Export(a);
        case "picture": return Picture(a);
        default: Console.WriteLine(help); return a.Word(0) is null or "help" or "--help" ? 0 : 1;
    }
}

static ShipRecipe Recipe(Arguments a, int word)
{
    string from = a.Word(word) ?? throw new ArgumentException("Which ship? Give a preset or a recipe file.");
    var recipe = File.Exists(from) ? ShipRecipe.FromJson(File.ReadAllText(from)) : ShipPreset.Get(from).Recipe;
    foreach (string set in a.All("--set"))
    {
        int at = set.IndexOf('=');
        if (at < 0) throw new FormatException($"--set needs name=value, not '{set}'.");
        recipe = ShipParameters.Set(recipe, set[..at], set[(at + 1)..]);
    }
    if (a.Value("--seed") is { } seed) recipe = recipe with { Seed = ulong.TryParse(seed, out ulong s) ? s : throw new FormatException("--seed needs a whole number.") };
    return recipe.Checked();
}

static int Stats(Arguments a)
{
    var recipes = a.Word(1) is null ? ShipPreset.All.Select(p => p.Recipe).ToList() : [Recipe(a, 1)];
    a.Done();
    Console.WriteLine($"{"",-16}{"budget",8}{"LOD0",8}{"LOD1",7}{"LOD2",7}{"calls",7}{"solid",7}{"build",9}{"mass",10}{"GM",7}");
    Ship.Generate(recipes[0]);
    foreach (var r in recipes)
    {
        var clock = Stopwatch.StartNew();
        var ship = Ship.Generate(r);
        double ms = clock.Elapsed.TotalMilliseconds;
        Console.WriteLine($"{r.Name,-16}{r.TriangleBudget,8}{ship.Lods[0].Triangles,8}{ship.Lods[1].Triangles,7}{ship.Lods[2].Triangles,7}{ship.Lods[0].DrawCalls,7}{ship.Walk.TriangleCount,7}{ms,6:F0} ms{ship.Water.Mass / 1000,8:F1} t{ship.Water.Stability,5:F2} m");
        foreach (string note in ship.Notes) Console.WriteLine("  " + note);
    }
    return 0;
}

static int Export(Arguments a)
{
    var recipe = Recipe(a, 1);
    var o = ExportOptions.For((a.Value("--preset") ?? "arcade").ToLowerInvariant() switch
    {
        "arcade" => ExportPreset.Arcade, "decorative" => ExportPreset.Decorative,
        "simulation" => throw new ArgumentException("The simulation preset does not exist yet. Use arcade."), var other => throw new ArgumentException($"There is no preset '{other}'."),
    });
    if (a.Flag("--no-rooms")) o = o with { Rooms = false };
    if (a.Flag("--no-parts")) o = o with { MovingParts = false };
    if (a.Flag("--no-animations")) o = o with { Animations = false };
    if (a.Flag("--no-interactions")) o = o with { Interactions = false };
    if (a.Flag("--no-physics")) o = o with { Physics = false };
    if (a.Flag("--no-collision")) o = o with { Collision = false };
    if (a.Flag("--no-lods")) o = o with { Lods = false };
    if (a.Flag("--godot-collision")) o = o with { GodotCollision = true };
    if (a.Flag("--shared-texture")) o = o with { SharedTexture = true };
    if (a.Value("--props") is { } props) o = o with { Props = props.ToLowerInvariant() switch { "separate" => PropExport.Separate, "merged" => PropExport.Merged, "slots" => PropExport.Slots, _ => throw new FormatException("--props is separate, merged or slots.") } };
    string folder = a.Value("--out") ?? "out";
    a.Done();
    foreach (string path in Exporter.Save(recipe, o, folder)) Console.WriteLine($"{path}  {new FileInfo(path).Length / 1024} KB");
    return 0;
}

static int Picture(Arguments a)
{
    var recipe = Recipe(a, 1);
    var ship = Ship.Generate(recipe);
    foreach (string note in ship.Notes) Console.WriteLine(note);
    string folder = a.Value("--out") ?? "out";
    string[] size = (a.Value("--size") ?? "1280x720").Split('x');
    if (size.Length != 2 || !int.TryParse(size[0], out int width) || !int.TryParse(size[1], out int height) || width < 16 || height < 16 || width > 8192 || height > 8192) throw new FormatException("--size looks like 1280x720.");
    var controls = new Dictionary<string, float>();
    foreach (string move in a.All("--move"))
    {
        string[] pair = move.Split('=');
        if (pair.Length != 2 || !float.TryParse(pair[1], out float t) || ship.Structure.Controls.All(c => c.Id != pair[0])) throw new FormatException($"--move needs control=0..1. Controls: {string.Join(", ", ship.Structure.Controls.Select(c => c.Id))}.");
        controls[pair[0]] = Math.Clamp(t, 0, 1);
    }
    string views = a.Value("--view") ?? "quarter";
    if (a.Value("--eye") is { } eye)
    {
        views = "custom";
        Custom.Camera = (Point(eye), Point(a.Value("--target") ?? "0,1,0"));
    }
    if (ship.Design.IsWreck && views.Split(',').Any(Cameras.OnBoard.Contains)) throw new ArgumentException($"Nobody stands on a wreck. Views: {string.Join(", ", Cameras.Outside)}.");
    var names = views == "all" ? ship.Design.IsWreck ? Cameras.Outside : Cameras.Outside.Concat(ship.Design.Cabin is null ? Cameras.OnBoard.Take(2) : Cameras.OnBoard) : views.Split(',');
    int[] levels = a.Flag("--lods") ? [0, 1, 2] : [int.Parse(a.Value("--level") ?? "0")];
    var section = (a.Value("--section") ?? "whole").ToLowerInvariant() switch { "whole" => Section.Whole, "lengthwise" => Section.Lengthwise, "belowdeck" => Section.BelowDeck, _ => throw new FormatException("--section is lengthwise or belowdeck.") };
    bool wire = a.Flag("--wire"), water = !a.Flag("--no-water");
    float waves = float.Parse(a.Value("--waves") ?? "0.35");
    string tag = a.Value("--tag") ?? "";
    a.Done();
    Directory.CreateDirectory(folder);
    using var snapshot = new Snapshot();
    snapshot.Show(ship);
    foreach (string name in names)
        foreach (int level in levels)
        {
            var (from, to) = name == "custom" ? Custom.Camera : Cameras.Get(ship, name);
            bool aboard = Cameras.OnBoard.Contains(name) || name == "custom";
            if (aboard)
            {
                // Doors stand open for whoever is on board, and the eye moves with the ship.
                foreach (string id in new[] { "door", "hatch" }) if (ship.Structure.Controls.Any(c => c.Id == id)) controls.TryAdd(id, 1);
                var ride = Waves.Ride(ship, 3, waves);
                (from, to) = (Vector3.Transform(from, ride), Vector3.Transform(to, ride));
            }
            var (picture, stats) = snapshot.Take(new View(0, width, height, from, to) { Mode = wire ? ViewMode.Wireframe : ViewMode.Shaded, Level = level, Section = section, Water = water, Waves = waves, Time = 3, Controls = controls, Angle = aboard ? 1.15f : View.FieldOfView });
            string path = Path.Combine(folder, $"{Exporter.FileName(recipe.Name)}_{name}{(tag == "" ? "" : "_" + tag)}{(levels.Length > 1 ? $"_lod{level}" : "")}.png");
            File.WriteAllBytes(path, picture.ToPng());
            Console.WriteLine($"{path}  {stats.Triangles} triangles, {stats.DrawCalls} draw calls");
        }
    return 0;

    static Vector3 Point(string text)
    {
        var p = text.Split(',').Select(float.Parse).ToArray();
        return p.Length == 3 ? new(p[0], p[1], p[2]) : throw new FormatException("A point looks like 1,2.5,-3.");
    }
}

internal static class Custom { public static (Vector3, Vector3) Camera; }

/// <summary>Words, --flags and --name value pairs. Anything not asked for is a mistake worth reporting.</summary>
internal sealed class Arguments(string[] args)
{
    private readonly HashSet<int> _used = [];
    public string? Word(int index)
    {
        if (index >= args.Length || args[index].StartsWith("--", StringComparison.Ordinal) && index > 0) return null;
        _used.Add(index);
        return args[index];
    }
    public bool Flag(string name) { int i = Array.IndexOf(args, name); if (i >= 0) _used.Add(i); return i >= 0; }
    public string? Value(string name) => All(name).LastOrDefault();
    public IEnumerable<string> All(string name)
    {
        for (int i = 0; i < args.Length; i++)
            if (args[i] == name)
            {
                if (i + 1 >= args.Length) throw new ArgumentException($"{name} needs a value.");
                _used.Add(i); _used.Add(i + 1);
                yield return args[i + 1];
            }
    }
    public int Done()
    {
        var left = args.Where((_, i) => !_used.Contains(i)).ToList();
        return left.Count == 0 ? 0 : throw new ArgumentException($"I do not know what to do with: {string.Join(" ", left)}");
    }
}
