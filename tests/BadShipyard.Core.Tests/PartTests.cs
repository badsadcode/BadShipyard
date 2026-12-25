namespace BadShipyard.Core.Tests;

public class PartTests
{
    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Controls_are_sound_and_start_from_the_exported_pose(string preset, ulong seed)
    {
        var s = Ships.Of(preset, seed).Structure;
        Assert.Equal(s.Parts.Count, s.Parts.Select(p => p.Id).Distinct().Count());
        Assert.Equal(s.Controls.Count, s.Controls.Select(c => c.Id).Distinct().Count());
        // Two controls on the same property would fight in the exported animations.
        var tracks = s.Controls.SelectMany(c => c.Tracks).Select(t => (t.Part, t.Path)).ToList();
        Assert.Equal(tracks.Count, tracks.Distinct().Count());
        var rest = new Pose(s);
        foreach (var part in s.Parts)
        {
            var (position, rotation, _, _) = rest.Local(part.Id);
            Assert.True(Vector3.Distance(position, part.Position) < 1e-3f, part.Id);
            // Oars start their stroke in the rest pose, everything else rests where it was placed.
            if (part.Type != "oar") Assert.True(MathF.Abs(Quaternion.Dot(rotation, part.Rotation)) > 0.9999f, part.Id);
        }
        foreach (var c in s.Controls)
        {
            Assert.InRange(c.Rest, c.Min, c.Max);
            Assert.Contains(s.Parts, p => p.Id == (c.UsedAt ?? c.Part));
            foreach (var t in c.Tracks) { Assert.Equal(0, t.Times[0]); Assert.Equal(1, t.Times[^1], 1e-5f); Assert.Equal(t.Times.Length, t.Values.Length); }
        }
    }

    [Theory]
    [InlineData("rowboat", "row_port row_starboard anchor_drop")]
    [InlineData("sailing-dinghy", "steer sail_raise sail_swing jib_raise anchor_drop")]
    [InlineData("longship", "steer sail_raise sail_swing row_port row_starboard anchor_drop")]
    [InlineData("sloop", "steer sail_raise sail_swing jib_raise door hatch chest anchor_drop")]
    [InlineData("raft", "steer scull")]
    [InlineData("canoe", "row_port row_starboard")]
    [InlineData("gondola", "steer scull")]
    [InlineData("fishing-boat", "steer sail_raise sail_swing jib_raise anchor_drop")]
    [InlineData("ferry", "ramp_bow ramp_stern row_port row_starboard")]
    [InlineData("barge", "steer anchor_drop")]
    [InlineData("jolly-boat", "steer row_port row_starboard anchor_drop")]
    [InlineData("longboat", "steer sail_raise sail_swing jib_raise row_port row_starboard anchor_drop")]
    [InlineData("whaleboat", "steer row_port row_starboard")]
    [InlineData("mokoro", "pole")]
    [InlineData("punt", "pole")]
    [InlineData("reed-boat", "pole")]
    [InlineData("bamboo-raft", "pole")]
    [InlineData("waka", "row_port row_starboard")]
    [InlineData("cable-ferry", "haul ramp_bow ramp_stern")]
    [InlineData("sampan", "steer scull")]
    [InlineData("kayak", "paddle")]
    [InlineData("coracle", "row_port")]
    [InlineData("gunboat", "steer sail_raise sail_swing row_port row_starboard anchor_drop cannon_1_turn cannon_1_raise cannon_1_recoil")]
    [InlineData("cutter", "steer sail_raise sail_swing jib_raise door anchor_drop")]
    [InlineData("yawl", "steer sail_raise jib_raise door mizzen_raise mizzen_swing mizzen_fill")]
    [InlineData("ketch", "steer sail_raise jib_raise door mizzen_raise mizzen_swing mizzen_fill")]
    [InlineData("schooner", "steer sail_raise jib_raise door fore_raise fore_swing fore_fill")]
    [InlineData("pinisi", "steer sail_raise jib_raise door fore_raise fore_swing fore_fill")]
    [InlineData("lugger", "steer sail_raise sail_swing jib_raise mizzen_raise mizzen_swing mizzen_fill")]
    [InlineData("felucca", "steer sail_raise sail_swing sail_fill")]
    [InlineData("dhow", "steer sail_raise sail_swing sail_fill")]
    [InlineData("sambuk", "steer sail_raise sail_swing mizzen_raise mizzen_swing mizzen_fill")]
    [InlineData("baghlah", "steer sail_raise door mizzen_raise mizzen_swing mizzen_fill")]
    [InlineData("junk", "steer sail_raise sail_swing fore_raise fore_swing fore_fill")]
    [InlineData("pirate-ship", "steer sail_raise sail_swing sail_fill fore_raise fore_swing fore_fill mizzen_raise mizzen_swing mizzen_fill jib_raise jib_swing gunports_port gunports_starboard cannon_12_turn cannon_12_raise cannon_12_recoil anchor_drop door")]
    public void Ships_have_the_moving_parts_they_need(string preset, string controls) =>
        Assert.Superset(controls.Split(' ').ToHashSet(), Ships.Of(preset).Structure.Controls.Select(c => c.Id).ToHashSet());

    [Fact]
    public void Turning_the_helm_to_starboard_turns_the_rudder_blade_to_starboard()
    {
        foreach (string preset in new[] { "sailing-dinghy", "longship", "sloop", "raft", "gondola", "fishing-boat", "barge", "jolly-boat", "whaleboat", "lifeboat", "karve", "timber-raft", "sampan", "wasen", "fishing-smack", "gunboat", "yawl", "schooner", "lugger", "felucca", "sambuk", "baghlah", "junk", "pirate-ship" })
        {
            var s = Ships.Of(preset).Structure;
            var pose = new Pose(s, new Dictionary<string, float> { ["steer"] = 1 });
            // The blade trails aft of the hinge; to turn to starboard (-X) its end has to go there.
            var tail = Vector3.TransformNormal(-Vector3.UnitZ, pose["rudder"]);
            Assert.True(tail.X < -0.2f, $"{preset}: {tail}");
        }
    }

    public static TheoryData<string, string> Rigs()
    {
        var data = new TheoryData<string, string>();
        foreach (var rig in Enum.GetNames<Rig>().Where(r => r is not (nameof(Rig.None) or nameof(Rig.Square)))) foreach (var second in Enum.GetNames<SecondMast>()) data.Add(rig, second);
        return data;
    }

    /// <summary>Whatever the rig: sails hang clear of water and heads, get smaller when stowed, and no two of them touch at rest.</summary>
    [Theory, MemberData(nameof(Rigs))]
    public void Sails_hang_clear_of_the_sea_the_people_and_each_other(string rig, string second)
    {
        foreach (string preset in new[] { "lugger", "ketch", "sambuk", "junk" })
        {
            var ship = Ships.Of(ShipPreset.Get(preset).Recipe with { Rig = Enum.Parse<Rig>(rig), SecondMast = Enum.Parse<SecondMast>(second), Seed = 7 });
            var s = ship.Structure;
            var pose = new Pose(s);
            string what = $"{rig} {second} on {preset}";
            var sails = s.Parts.Where(p => p.Type == "sail").ToList();
            Assert.Equal(second == "None" ? 1 : 2, sails.Count(p => p.Id is "sail_main" or "sail_mizzen" or "sail_fore"));
            var points = sails.ToDictionary(p => p.Id, p => ship.Lods[0].Meshes[p.Id].Triangles().SelectMany(t => new[] { t.Item1, t.Item2, t.Item3 }).Select(v => Vector3.Transform(v, pose[p.Id])).ToList());
            foreach (var (id, at) in points)
            {
                Assert.True(at.Min(p => p.Y) > 1, $"{what}: {id} in the water");
                foreach (var p in at.Where(p => MathF.Abs(p.X) < 0.3f && p.Z < ship.Design.Decks.Max(d => d.Z1) && p.Z > ship.Design.Decks.Min(d => d.Z0)))
                    Assert.True(p.Y > ship.Design.FloorAt(p.Z) + 0.9f, $"{what}: {id} on deck at {p}");
            }
            if (second == "None") return;
            var other = points.First(p => p.Key is "sail_mizzen" or "sail_fore").Value;
            float closest = points["sail_main"].Min(a => other.Min(b => Vector3.Distance(a, b)));
            Assert.True(closest > 0.1f, $"{what}: sails {closest:F2} m apart");
        }
    }

    /// <summary>With yards turned as far as they go: no sail in the water, in a face, or through that of another mast.</summary>
    [Theory, InlineData(1), InlineData(7), InlineData(42)]
    public void Sails_of_a_big_ship_keep_clear(ulong seed)
    {
        var ship = Ships.Of("pirate-ship", seed);
        var s = ship.Structure;
        var d = ship.Design;
        foreach (float turn in new[] { 0f, 0.5f, 1 })
        {
            var pose = new Pose(s, new Dictionary<string, float> { ["sail_swing"] = turn, ["fore_swing"] = turn, ["mizzen_swing"] = turn });
            var points = s.Parts.Where(p => p.Type == "sail").ToDictionary(p => p.Id, p => ship.Lods[0].Meshes[p.Id].Vertices.Select(v => Vector3.Transform(v.Position, pose[p.Id])).ToList());
            Assert.Equal(11, points.Count);
            foreach (var (id, at) in points)
                foreach (var p in at)
                {
                    Assert.True(p.Y > 3, $"{id} at {p}");
                    if (p.Z > d.Decks[0].Z0 && p.Z < d.Decks[0].Z1 && MathF.Abs(p.X) < d.Form.HalfBreadth(p.Z, d.DeckY(p.Z))) Assert.True(p.Y > d.FloorAt(p.Z) + 1.9f, $"{id} hits heads at {p}");
                }
            string Mast(string id) => id.StartsWith("sail_fore") ? "fore" : id.StartsWith("sail_mizzen") ? "mizzen" : id.StartsWith("sail_main") ? "main" : "jib";
            foreach (var (one, a) in points) foreach (var (two, b) in points)
                if (string.CompareOrdinal(Mast(one), Mast(two)) < 0) Assert.True(a.Min(p => b.Min(q => Vector3.DistanceSquared(p, q))) > 0.01f, $"{one} touches {two} at {turn}");
        }
    }

    [Fact]
    public void A_big_ship_wears_its_name()
    {
        string NameOf(string name, ulong seed) => Ship.Generate(ShipPreset.Get("pirate-ship").Recipe with { Name = name, Seed = seed }).Design.ShipName;
        Assert.Equal("Żółta Gęś 2", NameOf("Żółta Gęś 2", 1));
        Assert.Equal("ZOLTA GES 2", NameBoard.Plain("Żółta Gęś 2"));
        Assert.Equal("", NameBoard.Plain("海"));
        // A preset's name says what the ship is, so the seed finds one.
        Assert.NotEqual("Pirate ship", NameOf("Pirate ship", 1));
        Assert.True(Enumerable.Range(1, 12).Select(i => NameOf("Pirate ship", (ulong)i)).Distinct().Count() > 4);
        // Any name fits on the board, and stays on the stern.
        var ship = Ship.Generate(ShipPreset.Get("pirate-ship").Recipe with { Name = "The Unreasonably Long And Winding Name Of A Ship", TriangleBudget = 120000 });
        Assert.All(ship.Lods[0].Meshes["hull"].Vertices.Where(v => v.Position.Z < ship.Design.Form.SternZ(v.Position.Y) - 0.02f && v.Position.Y > 0.5f && v.Position.Y < ship.Design.DeckY(-ship.Design.R.Length / 2)),
            v => Assert.True(MathF.Abs(v.Position.X) < ship.Design.Form.HalfBreadth(ship.Design.Form.SternZ(v.Position.Y) + 0.003f, v.Position.Y) + 0.6f));
    }

    [Theory, InlineData(31), InlineData(34), InlineData(45)]
    public void The_bow_keeps_clear_of_the_water_and_the_sails(float length)
    {
        var ship = Ship.Generate(ShipPreset.Get("pirate-ship").Recipe with { Length = length });
        Assert.NotNull(ship.Design.Tall);
        var form = ship.Design.Form;
        var ahead = ship.Lods[0].Meshes["hull"].Vertices.Select(v => v.Position).Where(p => p.Z > form.StemZ(p.Y) + 0.5f).ToList();
        Assert.NotEmpty(ahead);
        Assert.All(ahead, p => Assert.True(p.Y > 1, $"in the water at {p}"));
        // Only the bowsprit and its rope reach further than the figurehead.
        foreach (string id in ship.Structure.Parts.Where(p => p.Id.EndsWith("jib")).Select(p => p.Id))
        {
            var pose = new Pose(ship.Structure);
            Assert.True(ship.Lods[0].Meshes[id].Vertices.Min(v => Vector3.Transform(v.Position, pose[id]).Y) > ship.Design.DeckY(length / 2) + 2.4f, id);
        }
    }

    [Theory, InlineData("sloop"), InlineData("longship"), InlineData("rowboat")]
    public void A_mermaid_only_sits_on_a_big_ship(string preset) =>
        Assert.Contains(Ship.Generate(ShipPreset.Get(preset).Recipe with { Figurehead = Figurehead.Mermaid }).Notes, n => n.Contains("mermaid"));

    [Theory, InlineData(1), InlineData(7), InlineData(42)]
    public void Boom_passes_over_the_lanterns(ulong seed)
    {
        var ship = Ships.Of("pirate-ship", seed);
        var s = ship.Structure;
        Vector3[] Points(string id, Pose pose) => [.. ship.Lods[0].Meshes[id].Vertices.Select(v => Vector3.Transform(v.Position, pose[id]))];
        var rest = new Pose(s);
        var lanterns = s.Parts.Where(p => p.Id.StartsWith("stern_lantern")).ToDictionary(p => p.Id, p => Points(p.Id, rest));
        Assert.Equal(3, lanterns.Count);
        string boom = s.Parts.Single(p => p.Type == "boom" && p.Id.Contains("mizzen")).Id;
        for (float turn = 0; turn <= 1; turn += 0.05f)
        {
            var mesh = Points(boom, new Pose(s, new Dictionary<string, float> { ["mizzen_swing"] = turn }));
            // Lowest line of the boom, from the mast to its end.
            Vector3 a = mesh.MaxBy(p => p.Z), b = mesh.Where(p => p.Y < a.Y + 2.2f).MinBy(p => p.Z);
            foreach (var (id, at) in lanterns) foreach (var p in at)
            {
                var line = b - a;
                float k = Math.Clamp(((p.X - a.X) * line.X + (p.Z - a.Z) * line.Z) / (line.X * line.X + line.Z * line.Z), 0, 1);
                var near = a + line * k;
                if (MathF.Abs(near.X - p.X) < 0.2f && MathF.Abs(near.Z - p.Z) < 0.2f) Assert.True(near.Y > p.Y + 0.1f, $"The boom at {turn} is {near.Y - p.Y:F2} over {id}");
            }
        }
    }

    [Fact]
    public void An_open_door_leaves_the_doorway()
    {
        var s = Ships.Of("sloop").Structure;
        var (min, max) = s["cabin_door"].Box!.Value;
        var middle = (min + max) / 2;
        var way = Vector3.Transform(middle, new Pose(s, new Dictionary<string, float> { ["door"] = 1 })["cabin_door"]) - Vector3.Transform(middle, new Pose(s)["cabin_door"]);
        Assert.True(way.Z < -0.25f, $"The door opens into the cockpit, not {way}");
    }

    [Theory, InlineData("ramp_bow", 1), InlineData("ramp_stern", -1)]
    public void Ramps_close_the_ends_and_fold_down_to_the_shore(string id, int sign)
    {
        var s = Ships.Of("ferry").Structure;
        var tip = new Vector3(0, s[id].Box!.Value.Max.Y, 0);
        Vector3 up = Vector3.Transform(tip, new Pose(s)[id]), down = Vector3.Transform(tip, new Pose(s, new Dictionary<string, float> { [id] = 1 })[id]);
        Assert.True(up.Y > s[id].Position.Y + 0.8f, $"up {up}");
        Assert.True((down.Z - s[id].Position.Z) * sign > 1 && down.Y < s[id].Position.Y, $"down {down}");
    }

    [Fact]
    public void Paddles_and_sweeps_reach_the_water()
    {
        foreach (var (preset, part, control) in new[] { ("canoe", "row_port", "row_port"), ("raft", "sweep", "scull"), ("gondola", "sweep", "scull"), ("waka", "row_port", "row_port"), ("bark-canoe", "row_port", "row_port"), ("coracle", "row_port", "row_port"), ("kayak", "paddle", "paddle"), ("sampan", "sweep", "scull"), ("wasen", "sweep", "scull"), ("timber-raft", "sweep", "scull") })
        {
            var ship = Ships.Of(preset);
            var s = ship.Structure;
            var oar = s.Parts.First(p => p.Type == "oar" && (part == "sweep" || s.Controls.First(c => c.Id == control).Tracks.Any(t => t.Part == p.Id)));
            var corners = ship.Lods[0].Meshes[oar.Id].Triangles().SelectMany(t => new[] { t.Item1, t.Item2, t.Item3 }).ToList();
            float lowest = Enumerable.Range(0, 24).Min(i =>
            {
                var at = new Pose(s, new Dictionary<string, float> { [control] = i / 24f })[oar.Id];
                return corners.Min(p => Vector3.Transform(p, at).Y);
            });
            Assert.True(lowest < -0.1f, $"{preset}: {lowest}");
        }
    }

    [Theory, InlineData("punt"), InlineData("mokoro"), InlineData("reed-boat"), InlineData("bamboo-raft")]
    public void A_pole_stays_on_the_ground_while_it_pushes_and_clear_of_the_hull(string preset)
    {
        var ship = Ships.Of(preset);
        var bounds = ship.Lods[0].Meshes["pole"].Bounds;
        float First(float t) => Vector3.Transform(new(0, bounds.Min.Y, 0), new Pose(ship.Structure, new Dictionary<string, float> { ["pole"] = t })["pole"]).Y;
        for (int i = 0; i <= 11; i++) Assert.InRange(First(i / 20f), -1.55f, -1.25f);
        Assert.True(First(0.8f) > -0.8f);
        for (int i = 0; i <= 20; i++)
        {
            var at = new Pose(ship.Structure, new Dictionary<string, float> { ["pole"] = i / 20f })["pole"];
            for (int k = 0; k <= 40; k++)
            {
                var p = Vector3.Transform(new(0, Geo.Lerp(bounds.Min.Y, bounds.Max.Y, k / 40f), 0), at);
                var form = ship.Design.Form;
                if (p.Y < 0) Assert.True(MathF.Abs(p.X) > form.HalfBreadth(p.Z, p.Y) - 0.01f, $"at {i / 20f}: {p}");
            }
        }
    }

    /// <summary>Looking straight down into an open boat one sees wood, not water.</summary>
    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void No_boat_has_a_hole_in_its_bottom(string preset)
    {
        var ship = Ships.Of(preset);
        if (ship.Design.R.Hull == HullKind.Raft || ship.Design.Cabin is not null) return;
        for (int level = 0; level < 3; level++)
        {
            var form = ship.Design.Form;
            for (int i = 0; i <= 40; i++)
            {
                float z = Geo.Lerp(form.Point(0.12f, 1).Z, form.Point(0.88f, 1).Z, i / 40f);
                foreach (float x in new[] { 0.003f, 0.03f, 0.08f, -0.05f })
                {
                    if (MathF.Abs(x) > form.Inside(z, form.RailAt(z)) - 0.03f) continue;
                    // Faces that look down are not drawn for the one who looks from above.
                    var faces = Faces(ship.Lods[level].Meshes["hull"], x, z);
                    Assert.True(faces.Any(f => f.Up), $"level {level}, {x:F3} {z:F2} of {form.Point(0, 1).Z:F2}..{form.Point(1, 1).Z:F2}: {string.Join(" ", faces.OrderByDescending(f => f.Y).Take(5))}");
                }
            }
        }

        static List<(float Y, bool Up)> Faces(MeshData mesh, float x, float z)
        {
            var found = new List<(float, bool)>();
            foreach (var (a, b, c) in mesh.Triangles())
            {
                float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
                if (MathF.Abs(d) < 1e-9f) continue;
                float u = ((b.Z - c.Z) * (x - c.X) + (c.X - b.X) * (z - c.Z)) / d, v = ((c.Z - a.Z) * (x - c.X) + (a.X - c.X) * (z - c.Z)) / d;
                if (u < 0 || v < 0 || u + v > 1) continue;
                found.Add((u * a.Y + v * b.Y + (1 - u - v) * c.Y, Vector3.Cross(b - a, c - a).Y > 0));
            }
            return found;
        }
    }
}
