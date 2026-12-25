namespace BadShipyard.Core.Tests;

/// <summary>Guns, capstans and shrouds: things a crew works at.</summary>
public class CrewTests
{
    private static readonly string[] Decked = ["gunboat", "ferry", "cable-ferry", "barge", "fishing-smack", "schooner", "pinisi", "baghlah", "felucca", "dhow", "sambuk", "junk", "sloop", "ketch"];

    public static TheoryData<string, ulong> Armed
    {
        get
        {
            var data = new TheoryData<string, ulong>();
            foreach (string preset in Decked) foreach (ulong seed in new ulong[] { 1, 7, 42 }) data.Add(preset, seed);
            return data;
        }
    }

    private static Ship Of(string preset, ulong seed) => Ships.Of(ShipPreset.Get(preset).Recipe with { Seed = seed, Guns = 3, Capstan = true });
    private static IEnumerable<string> Guns(Ship ship) => ship.Structure.Parts.Where(p => p.Type == "cannon").Select(p => p.Id);
    private static Dictionary<string, float> Times(Ship ship, IReadOnlyDictionary<string, float> values) =>
        values.ToDictionary(v => v.Key, v => { var c = ship.Structure.Controls.First(c => c.Id == v.Key); return (v.Value - c.Min) / (c.Max - c.Min); });

    [Theory, MemberData(nameof(Armed))]
    public void The_crew_reaches_every_place(string preset, ulong seed)
    {
        var ship = Of(preset, seed);
        var reached = new Walker(ship.Walk).Explore(ship.Structure["boarding_port"].Use!.Stand);
        var missed = ship.Structure.Parts.Where(p => p.Use is { } use && !reached.Any(r => MathF.Abs(r.Y - use.Stand.Y) < 0.25f && Vector2.Distance(new(r.X, r.Z), new(use.Stand.X, use.Stand.Z)) < 0.2f)).Select(p => p.Id).ToList();
        Assert.True(missed.Count == 0, "Not reached: " + string.Join(", ", missed));
        if (Guns(ship).Count() < 3) Assert.Contains(ship.Notes, n => n.Contains("cannon"));
    }

    [Theory, MemberData(nameof(Armed))]
    public void Guns_fire_over_the_rail_wherever_they_turn(string preset, ulong seed)
    {
        var ship = Of(preset, seed);
        var form = ship.Design.Form;
        var masts = Stick.All(ship.Design);
        foreach (string gun in Guns(ship))
        {
            var turn = ship.Structure.Controls.First(c => c.Id == gun + "_turn");
            Assert.True(turn.Max - turn.Min >= 40);
            for (float v = turn.Min; v <= turn.Max; v += 5)
            {
                var pose = new Pose(ship.Structure, Times(ship, new Dictionary<string, float> { [turn.Id] = v }));
                var muzzle = pose[gun + "_muzzle"];
                Vector3 from = muzzle.Translation, way = Vector3.TransformNormal(Vector3.UnitZ, muzzle);
                Assert.Equal(0, way.Y, 3);
                for (float s = 0; s < ship.Design.R.Length; s += 0.2f)
                {
                    var p = from + way * s;
                    float rail = form.RailAt(p.Z);
                    if (p.Z > form.StemZ(p.Y) || p.Z < form.SternZ(p.Y) || MathF.Abs(p.X) > form.HalfBreadth(p.Z, rail)) break;
                    if (MathF.Abs(p.X) > form.HalfBreadth(p.Z, rail) - 0.12f) Assert.True(p.Y > rail + 0.04f, $"{gun} at {v} hits the rail at {p}");
                    Assert.True(masts.All(m => Vector2.Distance(new(p.X, p.Z), new(m.X, m.Z)) > 0.2f), $"{gun} at {v} hits a mast");
                }
            }
        }
    }

    /// <summary>The promise to the animations: the same distances on every ship.</summary>
    [Theory, MemberData(nameof(Armed))]
    public void Places_at_a_gun_fit_the_crew(string preset, ulong seed)
    {
        var ship = Of(preset, seed);
        foreach (string gun in Guns(ship))
        {
            var load = ship.Structure[gun + "_load"].Use!;
            var pose = new Pose(ship.Structure, Times(ship, load.When!));
            var muzzle = pose[gun + "_muzzle"].Translation;
            Assert.Equal(CannonFeature.Loading, Vector2.Distance(new(muzzle.X, muzzle.Z), new(load.Stand.X, load.Stand.Z)), 2);
            // The place turns with the gun and then is where the loader stands, looking at the muzzle.
            Assert.True(Vector3.Distance(pose[gun + "_load"].Translation, load.Stand) < 0.01f);
            Assert.True(Vector3.Dot(Vector3.TransformNormal(Vector3.UnitZ, pose[gun + "_load"]), Vector3.Normalize((muzzle - load.Stand) with { Y = 0 })) > 0.999f);
            Assert.True(Vector3.Dot(Vector3.TransformNormal(Vector3.UnitZ, pose[gun + "_muzzle"]), load.Facing) < -0.999f);

            var rest = new Pose(ship.Structure);
            Assert.Equal(CannonFeature.Axis, rest[gun + "_barrel"].Translation.Y - ship.Structure[gun].Position.Y, 3);
            var fire = ship.Structure[gun + "_fire"].Use!;
            Assert.True(Vector3.Distance(rest[gun + "_fire"].Translation, fire.Stand) < 0.01f);
            var vent = rest[gun + "_vent"].Translation;
            Assert.InRange(Vector2.Distance(new(vent.X, vent.Z), new(fire.Stand.X, fire.Stand.Z)), 0.55f, 0.7f);
            // Nobody at the gun is in the way when it runs back.
            var back = new Pose(ship.Structure, new Dictionary<string, float> { [gun + "_recoil"] = 1 });
            Matrix4x4.Invert(back[gun + "_carriage"], out var home);
            var box = ship.Structure[gun + "_carriage"].Box!.Value;
            foreach (var stand in new[] { fire.Stand, ship.Structure[gun].Use!.Stand })
                Assert.True(MathF.Abs(Vector3.Transform(stand, home).X) > box.Max.X + ShipDesign.PersonRadius, gun);
        }
    }

    [Theory, InlineData("pinisi"), InlineData("schooner"), InlineData("baghlah"), InlineData("sloop"), InlineData("dhow")]
    public void A_crew_can_walk_the_capstan_round(string preset)
    {
        var ship = Of(preset, 1);
        var s = ship.Structure;
        var at = s["capstan"].Position;
        var walker = new Walker(ship.Walk);
        Vector3 feet = s["capstan_bar_1"].Use!.Stand;
        for (int i = 1; i <= 72; i++)
        {
            float a = MathF.PI + MathF.Tau * i / 72;
            var goal = at + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * CapstanFeature.Walk;
            feet = Assert.NotNull(walker.Step(feet, new(goal.X - feet.X, goal.Z - feet.Z)));
        }
        Assert.DoesNotContain(s.Parts, p => p.Id == "windlass");
        // Weighing the anchor moves a bar the way its crew looks.
        var anchor = s.Controls.First(c => c.Id == "anchor_drop");
        Assert.Equal("capstan", anchor.UsedAt);
        Vector3 low = new Pose(s, new Dictionary<string, float> { [anchor.Id] = 0.002f })["capstan_bar_1"].Translation, home = new Pose(s)["capstan_bar_1"].Translation;
        Assert.True(Vector3.Dot(home - low, s["capstan_bar_1"].Use!.Facing) > 0);
        Assert.True(Vector3.Distance(home, s["capstan_bar_1"].Use!.Stand) < 0.01f);
    }

    [Fact]
    public void A_capstan_without_an_anchor_still_turns() =>
        Assert.Contains(Ship.Generate(ShipPreset.Get("pinisi").Recipe with { Anchor = false }).Structure.Controls, c => c.Id == "capstan_turn");

    /// <summary>The numbers for climbing meet the ropes that are drawn.</summary>
    [Theory, InlineData("sloop", 2), InlineData("schooner", 4), InlineData("longship", 2), InlineData("gunboat", 2), InlineData("junk", 0), InlineData("rowboat", 0)]
    public void Steps_in_the_shrouds_are_where_they_are_said_to_be(string preset, int climbs)
    {
        var ship = Ships.Of(ShipPreset.Get(preset).Recipe with { TriangleBudget = 40000 });
        var parts = ship.Structure.Parts.Where(p => p.Climb is not null).ToList();
        Assert.Equal(climbs, parts.Count);
        var corners = ship.Lods[0].Meshes["hull"].Vertices.Select(v => v.Position).ToList();
        foreach (var p in parts)
        {
            Assert.NotNull(p.Use);
            Vector3 up = Vector3.Transform(Vector3.UnitY, p.Rotation), look = Vector3.Transform(Vector3.UnitZ, p.Rotation);
            // From outside, leaning in to the mast.
            Assert.True(look.X * p.Position.X < 0 && up.X * p.Position.X < 0 && up.Y > 0.9f);
            for (int i = 0; i < p.Climb!.Steps; i++)
            {
                var step = p.Position + up * (p.Climb.First + i * p.Climb.Every);
                // A step is a rope from the first shroud to the last, with corners only at its ends.
                Assert.True(corners.Count(c => MathF.Abs(c.Y - step.Y) < 0.05f && MathF.Abs(c.X - step.X) < 0.3f && MathF.Abs(c.Z - step.Z) < 1.6f) >= 4, $"{p.Id} step {i}");
            }
        }
    }

    [Fact]
    public void Exports_tell_how_to_load_and_climb()
    {
        var files = Exporter.Files(ShipPreset.Get("gunboat").Recipe, new ExportOptions()).ToDictionary(f => f.Name, f => f.Data);
        var parts = System.Text.Json.Nodes.JsonNode.Parse(files["gunboat.ship.json"])!["parts"]!.AsArray();
        System.Text.Json.Nodes.JsonNode Part(string id) => parts.First(p => (string)p!["id"]! == id)!;
        Assert.Equal(CannonFeature.Recoil, (float)Part("cannon_1_load")["use"]!["when"]!["cannon_1_recoil"]!, 3);
        Assert.Equal("cannon_1_barrel", (string)Part("cannon_1_muzzle")["parent"]!);
        Assert.True((int)Part("shrouds_port")["climb"]!["steps"]! > 5);
        string glb = System.Text.Encoding.UTF8.GetString(files["gunboat.glb"]);
        foreach (string text in new[] { "use_cannon_1_load", "\"when\"", "\"climb\"", "cannon_1_muzzle" }) Assert.Contains(text, glb);
    }

    [Fact]
    public void What_does_not_fit_is_explained()
    {
        Assert.Contains(Ship.Generate(ShipPreset.Get("rowboat").Recipe with { Guns = 1 }).Notes, n => n.StartsWith("No cannon"));
        Assert.Contains(Ship.Generate(ShipPreset.Get("longship").Recipe with { Capstan = true }).Notes, n => n.StartsWith("No capstan"));
    }
}
