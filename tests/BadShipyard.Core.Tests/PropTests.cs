using System.Text.Json.Nodes;

namespace BadShipyard.Core.Tests;

public class PropTests
{
    private static readonly HashSet<string> Types = ["barrel", "bedding", "book", "chart", "chest", "crate", "fish_crate", "lantern", "lobster_pot", "match_tub", "net_pile", "rope_coil", "sacks", "shield", "shot_rack", "stove"];

    private static IEnumerable<Vector3> Corners(Ship ship, ShipProp prop, int level)
    {
        Assert.True(Matrix4x4.Invert(prop.Place, out var home));
        var meshes = ship.Lods[level].Meshes;
        var pose = new Pose(ship.Structure);
        var own = meshes["hull"].Only(prop.Id).Vertices.Select(v => Vector3.Transform(v.Position, home));
        var members = ship.Structure.Parts.Where(p => p.Prop == prop.Id && meshes.ContainsKey(p.Id)).SelectMany(p => meshes[p.Id].Vertices.Select(v => Vector3.Transform(v.Position, pose[p.Id] * home)));
        return own.Concat(members);
    }

    /// <summary>What a game puts in place of an object fits only if its size and origin are true.</summary>
    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Objects_fill_the_room_they_say(string preset, ulong seed)
    {
        var ship = Ships.Of(preset, seed);
        var s = ship.Structure;
        var ids = s.Parts.Select(p => p.Id).Concat(s.Props.Select(p => p.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        foreach (var prop in s.Props)
        {
            Assert.Contains(prop.Type, Types);
            Assert.True(prop.Seed >= 0 && MathF.Min(prop.Size.X, MathF.Min(prop.Size.Y, prop.Size.Z)) > 0, prop.Id);
            Assert.All(prop.Uses, u => Assert.True(u.Kind is "sit" or "sleep" or "open" or "fire" or "light" && (u.Facing is not null || u.Kind == "light"), prop.Id));
            // One uses a thing at a place that is part of it.
            Assert.All(prop.Uses, u => Assert.True(MathF.Abs(u.At.X) <= prop.Size.X / 2 && MathF.Abs(u.At.Z) <= prop.Size.Z / 2 && (prop.Mount == Mount.Ceiling ? -u.At.Y : u.At.Y) is var up && up >= 0 && up <= prop.Size.Y, prop.Id));
            Assert.InRange(prop.Rotation.Length(), 0.999f, 1.001f);
            Assert.Equal(prop.Mount == Mount.Surface, prop.On is not null);
            if (prop.On is { } on) Assert.Contains(on, ids);

            var corners = Corners(ship, prop, 0).ToList();
            if (prop.Empty) { Assert.Empty(corners); continue; }
            Assert.NotEmpty(corners);
            Vector3 min = corners.Aggregate(Vector3.Min), max = corners.Aggregate(Vector3.Max);
            Vector3 low = new(-prop.Size.X / 2, prop.Mount switch { Mount.Wall => -prop.Size.Y / 2, Mount.Ceiling => -prop.Size.Y, _ => 0 }, prop.Mount == Mount.Wall ? 0 : -prop.Size.Z / 2), high = low + prop.Size;
            // Hoops and corner posts stand out a little, nets are wavy and sink into the floor, and the post of a lantern goes into the rail.
            float more = 0.05f, below = prop.Type == "net_pile" ? 0.16f : prop.Id == "prop_stern_lantern" ? 0.11f : more;
            Assert.True(min.X > low.X - more && min.Y > low.Y - below && min.Z > low.Z - more && max.X < high.X + more && max.Y < high.Y + more && max.Z < high.Z + more, $"{prop.Id} {min} {max}, says {low} {high}");
            Assert.True(max.X - min.X > prop.Size.X * 0.7f && (max.Y - min.Y > prop.Size.Y * 0.6f || prop.Type == "chart") && max.Z - min.Z > prop.Size.Z * 0.7f, $"{prop.Id} is only {max - min}, says {prop.Size}");
        }
        Assert.All(s.Parts.Where(p => p.Prop is not null), p => Assert.Contains(s.Props, o => o.Id == p.Prop));
        // Cargo looks to the way through the middle, shields look out to the sea.
        foreach (var prop in s.Props)
        {
            float front = Vector3.Transform(Vector3.UnitZ, prop.Rotation).X * MathF.Sign(prop.Position.X);
            if (prop.Tags.Contains("cargo") || prop.Tags.Contains("fishing") || prop.Type == "stove") Assert.True(front < -0.9f, prop.Id);
            if (prop.Type == "shield") Assert.True(front > 0.5f && Vector3.Transform(Vector3.UnitY, prop.Rotation).Y > 0.5f, prop.Id);
        }
    }

    [Fact]
    public void Any_setting_leaves_the_objects_sound()
    {
        foreach (var (what, recipe) in Ships.Extremes().Where((_, i) => i % 5 == 0))
        {
            var s = Ship.Generate(recipe).Structure;
            Assert.True(s.Props.All(p => p.Size.X > 0 && p.Size.Y > 0 && p.Size.Z > 0), what);
            Assert.True(s.Props.Select(p => p.Id).Distinct().Count() == s.Props.Count, what);
        }
    }

    [Fact]
    public void Ships_carry_what_one_expects()
    {
        Assert.Superset(new HashSet<string> { "bedding", "book", "chart", "chest", "lantern", "stove" }, Ships.Of("sloop").Structure.Props.Select(p => p.Type).ToHashSet());
        Assert.Superset(new HashSet<string> { "chest", "shield" }, Ships.Of("longship").Structure.Props.Select(p => p.Type).ToHashSet());
        var seat = Ships.Of("longship").Structure.Props.First(p => p.Type == "chest");
        Assert.Equal("sit", Assert.Single(seat.Uses).Kind);
        Assert.Superset(new HashSet<string> { "crate", "barrel" }, Ships.Seeds.SelectMany(s => Ships.Of("barge", s).Structure.Props).Select(p => p.Type).ToHashSet());
        Assert.Equal(["fire", "light", "light", "open", "sleep", "sleep"], Ships.Of("sloop").Structure.Props.SelectMany(p => p.Uses).Select(u => u.Kind).Order());
        Assert.Equal("prop_chest", Ships.Of("sloop").Structure["chest_lid"].Prop);
        Assert.Empty(Ships.Of(ShipPreset.Get("sloop").Recipe with { Wreck = Wreck.Broken }).Structure.Props);
    }

    /// <summary>Taking the objects apart neither loses nor moves a triangle.</summary>
    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void Hull_and_objects_add_up(string preset)
    {
        var ship = Ships.Of(preset);
        foreach (var lod in ship.Lods)
        {
            var hull = lod.Meshes["hull"];
            var pieces = ship.Structure.Props.Select(p => hull.Only(p.Id)).Append(hull.Bare()).ToList();
            Assert.Equal(hull.TriangleCount, pieces.Sum(p => p.TriangleCount));
            Assert.Equal(Sorted(hull.Triangles()), Sorted(pieces.SelectMany(p => p.Triangles())));
        }
        var walk = Solids.From(ship.BareWalk).TriangleCount;
        Assert.True(ship.PropBoxes.Count == 0 ? walk == ship.Walk.TriangleCount : walk < ship.Walk.TriangleCount);
        Assert.All(ship.PropBoxes.Keys, k => Assert.Contains(ship.Structure.Props, p => p.Id == k));

        static List<string> Sorted(IEnumerable<(Vector3, Vector3, Vector3)> triangles) => [.. triangles.Select(t => t.ToString()).Order(StringComparer.Ordinal)];
    }

    /// <summary>One can still walk everywhere when all objects are gone.</summary>
    [Theory, InlineData("sloop"), InlineData("longship")]
    public void The_floor_without_objects_is_whole(string preset)
    {
        var ship = Ships.Of(preset);
        var start = ship.Structure["boarding_port"].Use!.Stand;
        // Places seen from above: with crates one can also stand on top of them.
        HashSet<(float, float)> Places(MeshData walk) => [.. new Walker(walk).Explore(start).Select(p => (MathF.Round(p.X, 2), MathF.Round(p.Z, 2)))];
        HashSet<(float, float)> full = Places(ship.Walk), bare = Places(ship.BareWalk);
        Assert.True(full.Count(bare.Contains) >= full.Count * 0.97f, $"{bare.Count} places, {full.Count} with objects, {full.Count(bare.Contains)} in both");
        foreach (var part in ship.Structure.Parts.Where(p => p.Prop is not null && p.Use is not null)) Assert.True(new Walker(ship.BareWalk).Fits(part.Use!.Stand + new Vector3(0, 0.01f, 0)), part.Id);
    }

    [Theory, InlineData("raft"), InlineData("barge"), InlineData("fishing-boat"), InlineData("lugger")]
    public void A_floor_without_cargo_is_that_of_an_empty_ship(string preset)
    {
        foreach (ulong seed in Ships.Seeds)
        {
            var empty = Ships.Of(ShipPreset.Get(preset).Recipe with { Seed = seed, Load = Load.None });
            Assert.Equal(empty.Walk.Triangles(), Ships.Of(preset, seed).BareWalk.Triangles());
        }
    }

    private static JsonNode Model(byte[] glb) => JsonNode.Parse(glb.AsSpan(20, BitConverter.ToInt32(glb, 12)))!;
    private static Dictionary<string, JsonNode> Nodes(JsonNode model) => ((JsonArray)model["nodes"]!).ToDictionary(n => (string)n!["name"]!, n => n!);

    [Theory, InlineData("sloop"), InlineData("barge"), InlineData("longship"), InlineData("fishing-boat"), InlineData("rowboat"), InlineData("pirate-ship")]
    public void Exports_agree_about_the_objects(string preset)
    {
        var recipe = ShipPreset.Get(preset).Recipe;
        var ship = Ships.Of(recipe);
        foreach (var way in Enum.GetValues<PropExport>())
            foreach (bool moving in new[] { true, false })
            {
                var files = Exporter.Files(recipe, new ExportOptions { Props = way, MovingParts = moving }).ToDictionary(f => f.Name, f => f.Data);
                var about = JsonNode.Parse(files.Single(f => f.Key.EndsWith(".ship.json", StringComparison.Ordinal)).Value)!;
                var model = Model(files[(string)about["model"]!]);
                var nodes = Nodes(model);
                foreach (var level in (JsonArray)about["levels"]!)
                {
                    var file = Model(files[(string)level!["model"]!]);
                    int count = ((JsonArray)file["meshes"]!).Sum(m => (int)file["accessors"]![(int)m!["primitives"]![0]!["indices"]!]!["count"]! / 3);
                    Assert.Equal((int)(double)level["triangles"]!, count);
                    // Coarser files only bring meshes for nodes that the first file has.
                    if (way != PropExport.Merged) Assert.All(Nodes(file).Keys.Where(k => k.StartsWith("prop_", StringComparison.Ordinal)), k => Assert.Contains(k, nodes.Keys));
                }
                Assert.Equal(way == PropExport.Slots, about["slots"] is not null);
                Assert.Equal(way == PropExport.Slots, nodes[Exporter.FileName(recipe.Name)]["extras"]!["slots"] is not null);
                bool split = way == PropExport.Separate && ship.PropBoxes.Count > 0;
                Assert.Equal(split, about["collision"]!["props"] is not null);
                if (way == PropExport.Merged) { Assert.Null(about["props"]); Assert.DoesNotContain(nodes.Keys, k => k.StartsWith("prop_", StringComparison.Ordinal)); continue; }

                var props = (JsonArray)about["props"]!;
                Assert.Equal(ship.Structure.Props.Count, props.Count);
                foreach (var p in props)
                {
                    var node = nodes[(string)p!["id"]!];
                    Assert.Null(node["scale"]);
                    foreach (var (key, value) in (JsonObject)node["extras"]!["prop"]!) Assert.True(JsonNode.DeepEquals(value, p[key]), key);
                    foreach (var part in p["parts"] as JsonArray ?? [])
                    {
                        Assert.Equal((string)p["id"]!, (string)about["parts"]!.AsArray().Single(o => (string)o!["id"]! == (string)part!)!["prop"]!);
                        Assert.Equal((string)p["id"]!, (string)nodes[(string)part!]["extras"]!["ship"]!["prop"]!);
                        Assert.Equal((string)p["id"]!, (string)nodes["use_" + (string)part!]["extras"]!["ship"]!["prop"]!);
                        // A seat is only a place; a lid or a lantern has a mesh that goes with its object.
                        if (!((string)part!).StartsWith("seat_", StringComparison.Ordinal)) Assert.Equal(way == PropExport.Separate, nodes[(string)part!]["mesh"] is not null);
                    }
                    if (way == PropExport.Slots || p["empty"] is not null) Assert.Null(node["mesh"]); else Assert.True(node["mesh"] is not null || p["parts"] is not null, (string)p["id"]!);
                }
                if (split) Assert.Equal(ship.PropBoxes.Keys.Append("walk").Order(), Nodes(Model(files[(string)about["collision"]!["props"]!])).Keys.Order());
            }
    }

    /// <summary>What the game puts beside the guns is in nobody's way, and lies inside the ship on its floor.</summary>
    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Places_beside_the_guns_are_free(string preset, ulong seed)
    {
        var ship = Ships.Of(preset, seed);
        var s = ship.Structure;
        var guns = s.Parts.Where(p => p.Type == "cannon" && p.Wheeled).ToList();
        var places = s.Props.Where(p => p.Empty).ToList();
        Assert.Equal(guns.Count, s.Parts.Count(p => p.Type == "ropes"));
        if (guns.Count == 0) { Assert.Empty(places); Assert.Empty(Placeholders.For(ship)); return; }
        // At the ends of the room one or two guns may have to do without.
        Assert.InRange(places.Count, 2 * (guns.Count - 2), 2 * guns.Count);
        var walker = new Walker(ship.Walk);
        Vector2 Flat(Vector3 p) => new(p.X, p.Z);
        foreach (var p in places)
        {
            // Three circles along it are close enough to its shape.
            foreach (float along in new[] { -0.45f, 0, 0.45f })
            {
                var at = Vector3.Transform(new(0, 0, along * p.Size.Z), p.Place);
                Assert.True(MathF.Abs(at.X) + p.Size.X / 2 < ship.Design.Form.Inside(at.Z, at.Y + 0.02f) + 0.03f, p.Id + " sticks in the planking");
                foreach (var part in s.Parts.Where(o => o.Use is { } use && MathF.Abs(use.Stand.Y - at.Y) < 1))
                    Assert.True(Vector2.Distance(Flat(part.Use!.Stand), Flat(at)) > ShipDesign.PersonRadius + p.Size.X / 2 - 0.02f, $"{p.Id} is in the way of {part.Id}");
                foreach (var other in places.Where(o => o.Id != p.Id)) Assert.True(Vector2.Distance(Flat(other.Position), Flat(at)) > 0.3f, $"{p.Id} and {other.Id}");
            }
            if (p.Type == "match_tub") Assert.True(walker.Fits(p.Position + new Vector3(0, 0.02f, 0)), p.Id + " stands in something");
        }
        // Stand-ins for all of them, and none in the ship itself.
        var shapes = Placeholders.For(ship);
        Assert.Equal(guns.Select(g => g.Id + "_ropes").Append("hull").Order(), shapes.Keys.Order());
        Assert.DoesNotContain(ship.Lods[0].Meshes.Keys, k => k.EndsWith("_ropes", StringComparison.Ordinal));
    }

    [Fact]
    public void Empty_places_are_for_ships_with_rooms()
    {
        var recipe = ShipPreset.Get("pirate-ship").Recipe;
        foreach (bool rooms in new[] { true, false })
            Assert.Equal(rooms, Exporter.Describe(Ship.Generate(recipe, rooms), new ExportOptions { Rooms = rooms })["props"]!.AsArray().Any(p => p!["empty"] is not null));
    }

    [Fact]
    public void Without_rooms_there_is_no_furniture()
    {
        var props = Exporter.Describe(Ship.Generate(ShipPreset.Get("sloop").Recipe, false), new ExportOptions { Rooms = false })["props"]!.AsArray();
        Assert.Equal("prop_stern_lantern", (string)Assert.Single(props)!["id"]!);
    }
}
