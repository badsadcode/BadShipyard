using BadShipyard.Core;

namespace BadShipyard.Core.Tests;

public class WearTests
{
    private static Ship Worn(string preset, ulong seed, float wear, Look look = Look.Stylized) => Ships.Of(ShipPreset.Get(preset).Recipe with { Seed = seed, Wear = wear, Look = look });

    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Worn_ships_keep_their_budget_parts_and_floating(string preset, ulong seed)
    {
        var fresh = Ships.Of(preset, seed);
        foreach (var look in Enum.GetValues<Look>())
        {
            var worn = Worn(preset, seed, 1, look);
            Assert.True(worn.Lods[0].Triangles <= worn.Recipe.TriangleBudget);
            Assert.True(worn.Lods[0].Triangles > worn.Lods[1].Triangles && worn.Lods[1].Triangles > worn.Lods[2].Triangles);
            Assert.Equal(fresh.Structure.Parts.Select(p => (p.Id, p.Position)), worn.Structure.Parts.Select(p => (p.Id, p.Position)));
            Assert.Equal(fresh.Water.Mass, worn.Water.Mass);
            foreach (var mesh in worn.Lods.SelectMany(l => l.Meshes.Values))
            {
                Assert.All(mesh.Vertices, v => Assert.True(float.IsFinite(v.Position.LengthSquared()) && float.IsFinite(v.Normal.LengthSquared())));
                if (mesh.Morph is { } morph) Assert.Equal(mesh.Vertices.Length, morph.Length);
            }
        }
    }

    [Fact]
    public void The_same_worn_recipe_gives_the_same_files()
    {
        var recipe = ShipPreset.Get("sloop").Recipe with { Seed = 5, Wear = 0.8f };
        foreach (var (a, b) in Exporter.Files(recipe, new()).Zip(Exporter.Files(recipe, new()))) Assert.Equal(a.Data, b.Data);
    }

    [Fact]
    public void Wear_shows_and_grows()
    {
        double Brightness(float wear) => Worn("sloop", 3, wear).Lods[0].Meshes["hull"].Vertices.Average(v => (v.Color & 255) + (v.Color >> 8 & 255) + (v.Color >> 16 & 255));
        Assert.True(Brightness(0) > Brightness(0.5f) && Brightness(0.5f) > Brightness(1));
    }
}
