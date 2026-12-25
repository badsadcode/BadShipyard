using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BadShipyard.Core;

public enum ExportPreset
{
    /// <summary>One still object with its rooms left out, for the horizon and for harbours.</summary>
    Decorative,
    /// <summary>Everything a game needs to sail and board the ship.</summary>
    Arcade,
}

/// <summary>What goes into the files. Every feature can be switched on its own; presets are only starting values.</summary>
public sealed record ExportOptions
{
    public bool Rooms { get; init; } = true;
    /// <summary>Doors, sails and so on as nodes of their own; otherwise the ship is merged into two meshes.</summary>
    public bool MovingParts { get; init; } = true;
    /// <summary>One clip per control.</summary>
    public bool Animations { get; init; } = true;
    /// <summary>Empty nodes where people stand to use things.</summary>
    public bool Interactions { get; init; } = true;
    /// <summary>Mass, buoyancy points and the water cut-out in the JSON.</summary>
    public bool Physics { get; init; } = true;
    public bool Collision { get; init; } = true;
    public bool Lods { get; init; } = true;
    /// <summary>Puts the walkable collision into the main file under a name that Godot turns into a static body by itself.</summary>
    public bool GodotCollision { get; init; }
    /// <summary>One texture file next to all ships instead of a copy inside each.</summary>
    public bool SharedTexture { get; init; }

    /// <summary>A wreck has nothing that moves, floats or can be used.</summary>
    internal ExportOptions Fitting(Ship ship) => ship.Design.IsWreck ? this with { MovingParts = false, Animations = false, Interactions = false, Physics = false } : this;

    public static ExportOptions For(ExportPreset preset) => preset == ExportPreset.Arcade ? new() : new() { Rooms = false, MovingParts = false, Animations = false, Interactions = false, Physics = false, Collision = false };
}

/// <summary>Writes a ship as GLB and JSON. The format is described in docs/format.md.</summary>
public static class Exporter
{
    public const string TextureFile = "badshipyard_atlas.png", NormalFile = "badshipyard_atlas_normal.png", CollisionSuffix = "-colonly";
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    /// <returns>File names and contents.</returns>
    public static IReadOnlyList<(string Name, byte[] Data)> Files(ShipRecipe recipe, ExportOptions options)
    {
        var ship = Ship.Generate(recipe, options.Rooms);
        string name = FileName(recipe.Name);
        var files = new List<(string, byte[])> { (name + ".glb", Model(ship, 0, options)) };
        if (options.Lods) foreach (var lod in ship.Lods.Skip(1)) files.Add(($"{name}_lod{lod.Level}.glb", Model(ship, lod.Level, options)));
        if (options.Collision) files.Add((name + "_collision.glb", Collision(ship)));
        files.Add((name + ".ship.json", System.Text.Encoding.UTF8.GetBytes(Describe(ship, options).ToJsonString(Pretty))));
        if (options.SharedTexture && recipe.Look != Look.LowPoly) { files.Add((TextureFile, Atlas.Color.ToPng())); files.Add((NormalFile, Atlas.Normal.ToPng())); }
        return files;
    }

    public static IReadOnlyList<string> Save(ShipRecipe recipe, ExportOptions options, string folder)
    {
        Directory.CreateDirectory(folder);
        var paths = new List<string>();
        foreach (var (name, data) in Files(recipe, options))
        {
            paths.Add(Path.Combine(folder, name));
            File.WriteAllBytes(paths[^1], data);
        }
        return paths;
    }

    /// <summary>Lower case, with nothing in it that a file system or an engine dislikes.</summary>
    public static string FileName(string name)
    {
        var clean = new string([.. name.Trim().ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_')]).Trim('_');
        return clean == "" ? "ship" : clean;
    }

    public static byte[] Model(Ship ship, int level, ExportOptions options)
    {
        options = options.Fitting(ship);
        var glb = new GlbBuilder();
        bool plain = ship.Design.R.Look == Look.LowPoly;
        int? color = plain ? null : glb.Texture("atlas", Atlas.Color.ToPng, options.SharedTexture ? TextureFile : null), normal = plain ? null : glb.Texture("atlas_normal", Atlas.Normal.ToPng, options.SharedTexture ? NormalFile : null);
        int solid = glb.Material("ship", color, normal, false, 0.82f), cloth = glb.Material("ship_cloth", color, normal, true, 0.95f);
        int Paint(Surface surface) => surface == Surface.Cloth ? cloth : solid;
        var meshes = ship.Lods[level].Meshes;
        int root = glb.Node(FileName(ship.Recipe.Name), extras: new JsonObject { ["ship"] = About(ship, level) });

        if (!options.MovingParts)
        {
            var pose = new Pose(ship.Structure);
            foreach (var surface in Enum.GetValues<Surface>())
            {
                var merged = Merge(ship.Structure.Parts.Where(p => p.Surface == surface && meshes.ContainsKey(p.Id)).Select(p => (meshes[p.Id], pose[p.Id])));
                if (merged.TriangleCount > 0) glb.Node(surface == Surface.Cloth ? "cloth" : "body", root, glb.Mesh(surface == Surface.Cloth ? "cloth" : "body", merged, Paint(surface)));
            }
        }
        else
        {
            var nodes = new Dictionary<string, int>();
            var rest = new Pose(ship.Structure);
            foreach (var part in ship.Structure.Parts)
            {
                bool shown = meshes.TryGetValue(part.Id, out var mesh);
                // Places only matter in the closest file; the others are there to swap meshes.
                bool moves = ship.Structure.Controls.Any(c => c.Tracks.Any(t => t.Part == part.Id)) || ship.Structure.Parts.Any(p => p.Parent == part.Id);
                if (!shown && !moves && (level > 0 || !options.Interactions)) continue;
                var (position, rotation, scale, _) = rest.Local(part.Id);
                nodes[part.Id] = glb.Node(part.Id, part.Parent is null ? root : nodes[part.Parent], shown ? glb.Mesh(part.Id, mesh!, Paint(part.Surface), "other_side") : null, position, rotation, scale,
                    new JsonObject { ["ship"] = new JsonObject { ["id"] = part.Id, ["type"] = part.Type, ["label"] = part.Label } });
            }
            if (options.Interactions && level == 0)
                foreach (var part in ship.Structure.Parts)
                    if (part.Use is { } use)
                        glb.Node("use_" + part.Id, root, null, use.Stand, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(use.Facing.X, use.Facing.Z)), null, new JsonObject { ["ship"] = new JsonObject { ["use"] = part.Id, ["verb"] = use.Verb } });
            if (options.Animations && level == 0)
                foreach (var c in ship.Structure.Controls) glb.Animation(c.Id, c.Seconds, c.Tracks.Select(t => (nodes[t.Part], t)));
        }
        if (options.GodotCollision && level == 0) glb.Node("walk" + CollisionSuffix, root, glb.Mesh("walk", ship.Walk, null));
        return glb.Build();
    }

    private static JsonObject About(Ship ship, int level)
    {
        var about = new JsonObject { ["format"] = 1, ["level"] = level, ["length"] = N(ship.Design.R.Length) };
        if (ship.Design.IsWreck) about["wreck"] = WreckName(ship); else about["mass"] = N(ship.Water.Mass);
        return about;
    }

    private static string WreckName(Ship ship) => ship.Recipe.Wreck.ToString().ToLowerInvariant();

    /// <summary>Plain shapes without materials: "walk" for people on board, "block_n" for the ship against the world.</summary>
    public static byte[] Collision(Ship ship)
    {
        var glb = new GlbBuilder();
        glb.Node("walk", null, glb.Mesh("walk", ship.Walk, null));
        for (int i = 0; i < ship.Blocks.Count; i++) glb.Node($"block_{i + 1}", null, glb.Mesh($"block_{i + 1}", ship.Blocks[i], null));
        return glb.Build();
    }

    private static MeshData Merge(IEnumerable<(MeshData Mesh, Matrix4x4 At)> parts)
    {
        var vertices = new List<Vertex>();
        var indices = new List<int>();
        foreach (var (mesh, at) in parts)
        {
            int first = vertices.Count;
            vertices.AddRange(mesh.Vertices.Select(v => v with { Position = Vector3.Transform(v.Position, at), Normal = Geo.Safe(Vector3.TransformNormal(v.Normal, at), Vector3.UnitY) }));
            indices.AddRange(mesh.Indices.Select(i => i + first));
        }
        return new MeshData([.. vertices], [.. indices]);
    }

    // ---------------------------------------------------------------- the JSON beside it

    private static JsonNode N(float v) => JsonValue.Create(Math.Round((double)v, 4) + 0.0);
    private static JsonArray V(Vector3 v) => new(N(v.X), N(v.Y), N(v.Z));

    public static JsonObject Describe(Ship ship, ExportOptions options)
    {
        options = options.Fitting(ship);
        var d = ship.Design;
        string name = FileName(ship.Recipe.Name);
        var json = new JsonObject
        {
            ["format"] = "badshipyard", ["version"] = 1, ["name"] = ship.Recipe.Name, ["model"] = name + ".glb",
            ["axes"] = $"metres, +Y up, bow +Z, port +X, {(d.IsWreck ? "sand" : "waterline")} Y=0",
            ["size"] = new JsonObject { ["length"] = N(d.R.Length), ["beam"] = N(d.R.Beam), ["draft"] = N(d.R.Draft + d.R.Keel), ["freeboard"] = N(d.R.Freeboard) },
            ["levels"] = new JsonArray([.. ship.Lods.Where(l => l.Level == 0 || options.Lods).Select(l => (JsonNode)new JsonObject { ["model"] = l.Level == 0 ? name + ".glb" : $"{name}_lod{l.Level}.glb", ["triangles"] = l.Triangles, ["until"] = N(l.Distance) })]),
        };
        if (d.IsWreck) json["wreck"] = WreckName(ship);
        if (options.Collision && d.IsWreck) json["collision"] = new JsonObject { ["model"] = name + "_collision.glb", ["walk"] = "walk", ["blocks"] = 0 };
        else if (options.Collision) json["collision"] = new JsonObject { ["model"] = name + "_collision.glb", ["walk"] = "walk", ["blocks"] = ship.Blocks.Count, ["person"] = new JsonObject { ["height"] = N(ShipDesign.PersonHeight), ["radius"] = N(ShipDesign.PersonRadius), ["step"] = N(ShipDesign.StepUp) } };
        if (options.Physics)
        {
            var w = ship.Water;
            json["physics"] = new JsonObject
            {
                ["mass"] = N(w.Mass), ["centreOfGravity"] = V(w.CentreOfGravity), ["centreOfBuoyancy"] = V(w.CentreOfBuoyancy), ["inertia"] = V(w.Inertia), ["displacement"] = N(w.Displacement), ["metacentricHeight"] = N(w.Stability),
                ["waterline"] = new JsonObject { ["height"] = 0, ["length"] = N(w.WaterlineLength), ["beam"] = N(w.WaterlineBeam) },
                ["buoyancy"] = new JsonArray([.. w.Points.Select(p => (JsonNode)new JsonObject { ["id"] = p.Id, ["position"] = V(p.Position), ["area"] = N(p.Area), ["height"] = N(p.Height) })]),
                ["waterCutOut"] = new JsonObject { ["aft"] = N(w.CutOutAft), ["fore"] = N(w.CutOutFore), ["heights"] = new JsonArray([.. w.CutOutHeights.Select(N)]), ["halfWidths"] = new JsonArray([.. w.CutOut.Select(row => (JsonNode)new JsonArray([.. row.Select(N)]))]) },
            };
        }
        if (options.MovingParts)
        {
            json["parts"] = new JsonArray([.. ship.Structure.Parts.Select(p =>
            {
                var part = new JsonObject { ["id"] = p.Id, ["type"] = p.Type, ["label"] = p.Label };
                if (p.Parent is not null) part["parent"] = p.Parent;
                part["position"] = V(p.Position);
                part["rotation"] = new JsonArray(N(p.Rotation.X), N(p.Rotation.Y), N(p.Rotation.Z), N(p.Rotation.W));
                if (p.Box is { } box) part["box"] = new JsonObject { ["min"] = V(box.Min), ["max"] = V(box.Max) };
                if (p.Use is { } use) part["use"] = new JsonObject { ["verb"] = use.Verb, ["stand"] = V(use.Stand), ["look"] = V(use.Look), ["facing"] = V(use.Facing) };
                return (JsonNode)part;
            })]);
            json["controls"] = new JsonArray([.. ship.Structure.Controls.Select(c => (JsonNode)new JsonObject
            {
                ["id"] = c.Id, ["label"] = c.Label, ["part"] = c.Part, ["usedAt"] = c.UsedAt ?? c.Part, ["kind"] = c.Kind, ["axis"] = V(c.Axis), ["min"] = N(c.Min), ["max"] = N(c.Max), ["rest"] = N(c.Rest), ["unit"] = c.Unit, ["loop"] = c.Loop,
                ["animation"] = options.Animations ? c.Id : null, ["seconds"] = N(c.Seconds), ["moves"] = new JsonArray([.. c.Tracks.Select(t => t.Part).Distinct().Select(t => (JsonNode)t!)]),
            })]);
            json["decks"] = new JsonArray([.. d.Decks.Select(k => (JsonNode)new JsonObject { ["id"] = k.Id, ["label"] = k.Label, ["height"] = N(k.Height((k.Z0 + k.Z1) / 2)), ["aft"] = N(k.Z0), ["fore"] = N(k.Z1) })]);
        }
        json["recipe"] = JsonNode.Parse(ship.Recipe.ToJson());
        return json;
    }
}
