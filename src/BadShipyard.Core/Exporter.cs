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

/// <summary>What happens to chests, barrels and other loose objects.</summary>
public enum PropExport
{
    /// <summary>Each is a node of its own, which a game can swap.</summary>
    Separate,
    /// <summary>They are part of the hull's mesh: fewer draw calls, and nothing to swap.</summary>
    Merged,
    /// <summary>Left out. Empty nodes say what belongs where.</summary>
    Slots,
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
    /// <summary>Null means separate on ships with moving parts, and merged on still ones.</summary>
    public PropExport? Props { get; init; }

    /// <summary>A wreck has nothing that moves, floats or can be used.</summary>
    internal ExportOptions Fitting(Ship ship) => ship.Design.IsWreck ? this with { MovingParts = false, Animations = false, Interactions = false, Physics = false, Props = PropExport.Merged }
        : this with { Props = Props ?? (MovingParts ? PropExport.Separate : PropExport.Merged) };

    public static ExportOptions For(ExportPreset preset) => preset == ExportPreset.Arcade ? new() : new() { Rooms = false, MovingParts = false, Animations = false, Interactions = false, Physics = false, Collision = false };
}

/// <summary>Writes a ship as GLB and JSON. The format is described in docs/format.md.</summary>
public static class Exporter
{
    public const string TextureFile = "badshipyard_atlas.png", NormalFile = "badshipyard_atlas_normal.png", CollisionSuffix = "-colonly", PropCollision = "_collision_props.glb";
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    /// <returns>File names and contents.</returns>
    public static IReadOnlyList<(string Name, byte[] Data)> Files(ShipRecipe recipe, ExportOptions options)
    {
        var ship = Ship.Generate(recipe, options.Rooms);
        string name = FileName(recipe.Name);
        var files = new List<(string, byte[])> { (name + ".glb", Model(ship, 0, options)) };
        if (options.Lods) foreach (var lod in ship.Lods.Skip(1)) files.Add(($"{name}_lod{lod.Level}.glb", Model(ship, lod.Level, options)));
        if (options.Collision) files.Add((name + "_collision.glb", Collision(ship, options)));
        if (HasPropCollision(ship, options)) files.Add((name + PropCollision, CollisionByProp(ship)));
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
        var lod = ship.Lods[level];
        var meshes = Meshes(ship, lod, options);
        var props = options.Props == PropExport.Merged ? [] : Props(ship, options);
        int root = glb.Node(FileName(ship.Recipe.Name), extras: Root());

        if (!options.MovingParts)
        {
            var pose = new Pose(ship.Structure);
            foreach (var surface in Enum.GetValues<Surface>())
            {
                var merged = Merge(ship.Structure.Parts.Where(p => p.Surface == surface && meshes.ContainsKey(p.Id)).Select(p => (meshes[p.Id], pose[p.Id])));
                if (merged.TriangleCount > 0) glb.Node(surface == Surface.Cloth ? "cloth" : "body", root, glb.Mesh(surface == Surface.Cloth ? "cloth" : "body", merged, Paint(surface)));
            }
            Loose();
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
                    new JsonObject { ["ship"] = Named(part, new JsonObject { ["id"] = part.Id, ["type"] = part.Type, ["label"] = part.Label }) });
            }
            Loose();
            if (options.Interactions && level == 0)
                foreach (var part in ship.Structure.Parts)
                    if (part.Use is { } use)
                        glb.Node("use_" + part.Id, root, null, use.Stand, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(use.Facing.X, use.Facing.Z)), null, new JsonObject { ["ship"] = Named(part, new JsonObject { ["use"] = part.Id, ["verb"] = use.Verb }, true) });
            if (options.Animations && level == 0)
                foreach (var c in ship.Structure.Controls) glb.Animation(c.Id, c.Seconds, c.Tracks.Select(t => (nodes[t.Part], t)));
        }
        if (options.GodotCollision && level == 0) glb.Node("walk" + CollisionSuffix, root, glb.Mesh("walk", options.Props == PropExport.Slots ? ship.BareWalk : ship.Walk, null));
        return glb.Build();

        JsonObject Root()
        {
            var about = new JsonObject { ["ship"] = About(ship, level) };
            if (options.Props == PropExport.Slots) about["slots"] = true;
            return about;
        }

        // Whoever swaps an object finds here what else has to go.
        JsonObject Named(ShipPart part, JsonObject about, bool place = false)
        {
            if (place && part.Use?.When is { } when) about["when"] = When(when);
            if (!place && part.Climb is { } climb) about["climb"] = Steps(climb);
            if (!place && part.Wheeled) about["wheels"] = true;
            if (part.Prop is { } prop && props.Any(p => p.Id == prop)) about["prop"] = prop;
            return about;
        }

        void Loose()
        {
            foreach (var prop in props)
            {
                MeshData? mesh = null;
                if (options.Props == PropExport.Separate)
                {
                    Matrix4x4.Invert(prop.Place, out var home);
                    var pieces = new List<(MeshData, Matrix4x4)> { (lod.Meshes["hull"].Only(prop.Id), home) };
                    // On a still ship nothing moves by itself, so the lid is one with its chest.
                    if (!options.MovingParts) { var pose = new Pose(ship.Structure); pieces.AddRange(Members(ship, prop).Where(p => lod.Meshes.ContainsKey(p.Id)).Select(p => (lod.Meshes[p.Id], pose[p.Id] * home))); }
                    var merged = Merge(pieces);
                    if (merged.TriangleCount > 0) mesh = merged;
                }
                // The coarser files only bring meshes for the nodes of the first one.
                if (mesh is null && level > 0) continue;
                glb.Node(prop.Id, root, mesh is null ? null : glb.Mesh(prop.Id, mesh, solid), prop.Position, prop.Rotation, null, new JsonObject { ["prop"] = About(prop) });
            }
        }
    }

    private static JsonObject When(IReadOnlyDictionary<string, float> values) => new(values.Select(v => KeyValuePair.Create(v.Key, (JsonNode?)N(v.Value))));
    private static JsonObject Steps(Climb climb) => new() { ["first"] = N(climb.First), ["every"] = N(climb.Every), ["steps"] = climb.Steps };

    private static IEnumerable<ShipPart> Members(Ship ship, ShipProp prop) => ship.Structure.Parts.Where(p => p.Prop == prop.Id);

    /// <summary>The loose objects one can see. Without rooms there is no furniture either.</summary>
    private static List<ShipProp> Props(Ship ship, ExportOptions options)
    {
        var near = ship.Lods[0].Meshes;
        var drawn = near["hull"].Props.Select(p => p.Prop).ToHashSet();
        return [.. ship.Structure.Props.Where(p => (p.Empty && options.Rooms) || drawn.Contains(p.Id) || Members(ship, p).Any(m => near.ContainsKey(m.Id)))];
    }

    /// <summary>The meshes of the parts, without the objects that are nodes of their own or left out.</summary>
    private static IReadOnlyDictionary<string, MeshData> Meshes(Ship ship, ShipLod lod, ExportOptions options)
    {
        if (options.Props == PropExport.Merged) return lod.Meshes;
        bool apart = options.Props == PropExport.Slots || !options.MovingParts;
        var gone = ship.Structure.Parts.Where(p => apart && p.Prop is not null).Select(p => p.Id).ToHashSet();
        return lod.Meshes.Where(m => !gone.Contains(m.Key)).ToDictionary(m => m.Key, m => m.Value.Bare());
    }

    private static JsonObject About(ShipProp prop)
    {
        var about = new JsonObject { ["type"] = prop.Type, ["size"] = V(prop.Size), ["mount"] = prop.Mount.ToString().ToLowerInvariant(), ["tags"] = new JsonArray([.. prop.Tags.Select(t => (JsonNode)t!)]), ["seed"] = prop.Seed };
        if (prop.Empty) about["empty"] = true;
        if (prop.On is not null) about["on"] = prop.On;
        if (prop.Uses.Count > 0) about["use"] = new JsonArray([.. prop.Uses.Select(u =>
        {
            var use = new JsonObject { ["kind"] = u.Kind, ["at"] = V(u.At) };
            if (u.Facing is { } facing) use["facing"] = V(facing);
            return (JsonNode)use;
        })]);
        return about;
    }

    private static JsonObject About(Ship ship, int level)
    {
        var about = new JsonObject { ["format"] = 1, ["level"] = level, ["length"] = N(ship.Design.R.Length) };
        if (ship.Design.IsWreck) about["wreck"] = WreckName(ship); else about["mass"] = N(ship.Water.Mass);
        return about;
    }

    private static string WreckName(Ship ship) => ship.Recipe.Wreck.ToString().ToLowerInvariant();

    /// <summary>Plain shapes without materials: "walk" for people on board, "block_n" for the ship against the world.</summary>
    public static byte[] Collision(Ship ship, ExportOptions options)
    {
        var glb = new GlbBuilder();
        glb.Node("walk", null, glb.Mesh("walk", options.Fitting(ship).Props == PropExport.Slots ? ship.BareWalk : ship.Walk, null));
        for (int i = 0; i < ship.Blocks.Count; i++) glb.Node($"block_{i + 1}", null, glb.Mesh($"block_{i + 1}", ship.Blocks[i], null));
        return glb.Build();
    }

    private static bool HasPropCollision(Ship ship, ExportOptions options) => options.Collision && options.Fitting(ship).Props == PropExport.Separate && ship.PropBoxes.Count > 0;

    /// <summary>The same floor in pieces: "walk" without loose objects, and a box for each of them, so that one can be taken away.</summary>
    private static byte[] CollisionByProp(Ship ship)
    {
        var glb = new GlbBuilder();
        glb.Node("walk", null, glb.Mesh("walk", ship.BareWalk, null));
        foreach (var prop in ship.Structure.Props)
        {
            if (!ship.PropBoxes.TryGetValue(prop.Id, out var box)) continue;
            var solids = new Solids();
            solids.Box(box.Min, box.Max);
            Matrix4x4.Invert(prop.Place, out var home);
            glb.Node(prop.Id, null, glb.Mesh(prop.Id, Merge([(solids.ToMesh(), home)]), null), prop.Position, prop.Rotation);
        }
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
        var props = options.Props == PropExport.Merged ? [] : Props(ship, options);
        var json = new JsonObject
        {
            ["format"] = "badshipyard", ["version"] = 1, ["name"] = ship.Recipe.Name, ["model"] = name + ".glb",
            ["axes"] = $"metres, +Y up, bow +Z, port +X, {(d.IsWreck ? "sand" : "waterline")} Y=0",
            ["size"] = new JsonObject { ["length"] = N(d.R.Length), ["beam"] = N(d.R.Beam), ["draft"] = N(d.R.Draft + d.R.Keel), ["freeboard"] = N(d.R.Freeboard) },
            ["levels"] = new JsonArray([.. ship.Lods.Where(l => l.Level == 0 || options.Lods).Select(l => (JsonNode)new JsonObject { ["model"] = l.Level == 0 ? name + ".glb" : $"{name}_lod{l.Level}.glb", ["triangles"] = Triangles(l), ["until"] = N(l.Distance) })]),
        };
        if (d.IsWreck) json["wreck"] = WreckName(ship);
        if (options.Collision && d.IsWreck) json["collision"] = new JsonObject { ["model"] = name + "_collision.glb", ["walk"] = "walk", ["blocks"] = 0 };
        else if (options.Collision) json["collision"] = new JsonObject { ["model"] = name + "_collision.glb", ["walk"] = "walk", ["blocks"] = ship.Blocks.Count, ["person"] = new JsonObject { ["height"] = N(ShipDesign.PersonHeight), ["radius"] = N(ShipDesign.PersonRadius), ["step"] = N(ShipDesign.StepUp) } };
        if (HasPropCollision(ship, options)) json["collision"]!["props"] = name + PropCollision;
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
                if (p.Prop is not null && props.Any(o => o.Id == p.Prop)) part["prop"] = p.Prop;
                part["position"] = V(p.Position);
                part["rotation"] = new JsonArray(N(p.Rotation.X), N(p.Rotation.Y), N(p.Rotation.Z), N(p.Rotation.W));
                if (p.Box is { } box) part["box"] = new JsonObject { ["min"] = V(box.Min), ["max"] = V(box.Max) };
                if (p.Use is { } use) part["use"] = new JsonObject { ["verb"] = use.Verb, ["stand"] = V(use.Stand), ["look"] = V(use.Look), ["facing"] = V(use.Facing) };
                if (p.Use?.When is { } when) part["use"]!["when"] = When(when);
                if (p.Climb is { } climb) part["climb"] = Steps(climb);
                if (p.Wheeled) part["wheels"] = true;
                return (JsonNode)part;
            })]);
            json["controls"] = new JsonArray([.. ship.Structure.Controls.Select(c => (JsonNode)new JsonObject
            {
                ["id"] = c.Id, ["label"] = c.Label, ["part"] = c.Part, ["usedAt"] = c.UsedAt ?? c.Part, ["kind"] = c.Kind, ["axis"] = V(c.Axis), ["min"] = N(c.Min), ["max"] = N(c.Max), ["rest"] = N(c.Rest), ["unit"] = c.Unit, ["loop"] = c.Loop,
                ["animation"] = options.Animations ? c.Id : null, ["seconds"] = N(c.Seconds), ["moves"] = new JsonArray([.. c.Tracks.Select(t => t.Part).Distinct().Select(t => (JsonNode)t!)]),
            })]);
            json["decks"] = new JsonArray([.. d.Decks.Select(k => (JsonNode)new JsonObject { ["id"] = k.Id, ["label"] = k.Label, ["height"] = N(k.Height((k.Z0 + k.Z1) / 2)), ["aft"] = N(k.Z0), ["fore"] = N(k.Z1) })]);
            if (d.Tall is { } tall) json["stairs"] = new JsonArray([.. new[] { tall.ToGunDeck, tall.ToHold }.Concat(tall.Outdoors).Select(f => (JsonNode)new JsonObject
            {
                ["id"] = f.Id, ["label"] = f.Label, ["x"] = N(f.X), ["width"] = N(f.Half * 2), ["top"] = N(f.Top), ["foot"] = N(f.Foot), ["high"] = N(f.High), ["low"] = N(f.Low),
            })]);
        }
        if (options.Props == PropExport.Slots) json["slots"] = true;
        if (options.Props != PropExport.Merged)
            json["props"] = new JsonArray([.. props.Select(p =>
            {
                var about = About(p);
                about.Insert(0, "id", p.Id); about.Insert(1, "label", p.Label);
                about["position"] = V(p.Position);
                about["rotation"] = new JsonArray(N(p.Rotation.X), N(p.Rotation.Y), N(p.Rotation.Z), N(p.Rotation.W));
                var parts = options.MovingParts ? Members(ship, p).Select(m => (JsonNode)m.Id!).ToArray() : [];
                if (parts.Length > 0) about["parts"] = new JsonArray(parts);
                return (JsonNode)about;
            })]);
        if (ship.Design.Tall is not null) json["shipName"] = ship.Design.ShipName;
        json["recipe"] = JsonNode.Parse(ship.Recipe.ToJson());
        return json;

        int Triangles(ShipLod lod) => options.Props == PropExport.Slots ? Meshes(ship, lod, options).Values.Sum(m => m.TriangleCount) : lod.Triangles;
    }
}
