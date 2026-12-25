using System.Text.Json.Nodes;

namespace BadShipyard.Core.Tests;

public class WreckTests
{
    public static TheoryData<string, Wreck> Wrecks
    {
        get
        {
            var data = new TheoryData<string, Wreck>();
            foreach (var p in ShipPreset.All) foreach (var w in Enum.GetValues<Wreck>().Where(w => w != Wreck.None)) data.Add(p.Id, w);
            return data;
        }
    }

    private static Ship Of(string preset, Wreck wreck, ulong seed, float buried = 0.3f, float wear = 0.4f) => Ships.Of(ShipPreset.Get(preset).Recipe with { Seed = seed, Wreck = wreck, Buried = buried, Wear = wear });

    private static IEnumerable<Vector3> Corners(Ship ship, int level = 0) => ship.Lods[level].Meshes["hull"].Vertices.Select(v => v.Position);

    [Theory, MemberData(nameof(Wrecks))]
    public void Wrecks_keep_their_budget_and_get_cheaper_with_distance(string preset, Wreck wreck)
    {
        foreach (ulong seed in Ships.Seeds)
            foreach (var look in Enum.GetValues<Look>())
            {
                var ship = Ships.Of(ShipPreset.Get(preset).Recipe with { Seed = seed, Wreck = wreck, Look = look });
                Assert.True(ship.Lods[0].Triangles <= ship.Recipe.TriangleBudget);
                Assert.True(ship.Lods[1].Triangles < ship.Lods[0].Triangles * 0.6f, $"seed {seed}: {ship.Lods[1].Triangles} of {ship.Lods[0].Triangles}");
                Assert.True(ship.Lods[2].Triangles < ship.Lods[1].Triangles * 0.7f, $"seed {seed}: {ship.Lods[2].Triangles} of {ship.Lods[1].Triangles}");
                Assert.All(ship.Lods, l => Assert.True(l.DrawCalls <= 2));
                foreach (var v in ship.Lods.SelectMany(l => l.Meshes.Values).SelectMany(m => m.Vertices)) Assert.True(float.IsFinite(v.Position.LengthSquared()) && MathF.Abs(v.Normal.Length() - 1) < 0.02f);
            }
    }

    [Theory, MemberData(nameof(Wrecks))]
    public void They_lie_in_the_sand_and_not_above_it(string preset, Wreck wreck)
    {
        foreach (ulong seed in Ships.Seeds)
            foreach (float buried in new[] { 0, 0.3f, 1 })
            {
                var ship = Of(preset, wreck, seed, buried);
                float low = Corners(ship).Min(p => p.Y), high = Corners(ship).Max(p => p.Y);
                Assert.True(low < 0 && high > 0.1f, $"seed {seed}, buried {buried}: {low} to {high}");
            }
    }

    [Fact]
    public void Deeper_in_the_sand_shows_less()
    {
        foreach (var wreck in new[] { Wreck.Stranded, Wreck.Skeleton })
            Assert.True(Corners(Of("longship", wreck, 4, 0.8f)).Max(p => p.Y) < Corners(Of("longship", wreck, 4, 0.1f)).Max(p => p.Y) - 0.3f);
    }

    /// <summary>From far away a wreck has to keep its outline, or it jumps when the level changes.</summary>
    [Theory, MemberData(nameof(Wrecks))]
    public void All_levels_have_the_same_size(string preset, Wreck wreck)
    {
        var ship = Of(preset, wreck, 3);
        var hull = ship.Lods.Select(l => Corners(ship, l.Level).ToList()).ToList();
        float height = hull[0].Max(p => p.Y);
        for (int level = 1; level < 3; level++) Assert.InRange(hull[level].Max(p => p.Y), height * 0.8f, height * 1.15f);
        // Nothing may lie somewhere else, such as a fallen mast: every coarse corner has a fine one near it, or lies between two.
        foreach (ulong seed in Ships.Seeds)
        {
            ship = Of(preset, wreck, seed);
            var near = Corners(ship).ToList();
            float reach = ship.Design.R.Length * 0.06f;
            // What lies deep in the sand is never seen.
            Assert.All(Corners(ship, 2).Where(p => p.Y > -1), p => Assert.True(near.Any(q => Vector3.Distance(p, q) < reach), $"seed {seed}: {p}"));
        }
    }

    [Theory, MemberData(nameof(Wrecks))]
    public void Files_hold_one_still_object(string preset, Wreck wreck)
    {
        var recipe = ShipPreset.Get(preset).Recipe with { Seed = 5, Wreck = wreck };
        var files = Exporter.Files(recipe, new());
        foreach (var (a, b) in files.Zip(Exporter.Files(recipe, new()))) Assert.True(a.Data.AsSpan().SequenceEqual(b.Data), a.Name);
        var json = JsonNode.Parse(files.Single(f => f.Name.EndsWith(".ship.json")).Data)!.AsObject();
        Assert.Equal(wreck.ToString().ToLowerInvariant(), (string?)json["wreck"]);
        foreach (string none in new[] { "physics", "parts", "controls", "decks" }) Assert.False(json.ContainsKey(none), none);
        Assert.Equal(0, (int)json["collision"]!["blocks"]!);
        Assert.Equal(recipe, ShipRecipe.FromJson(json["recipe"]!.ToJsonString()));
        Assert.True(Ships.Of(recipe).Walk.TriangleCount > 50);
    }
}
