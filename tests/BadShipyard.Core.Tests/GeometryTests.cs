using System.Text;

namespace BadShipyard.Core.Tests;

public class GeometryTests
{
    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void Same_recipe_and_seed_give_the_same_files(string preset)
    {
        var recipe = ShipPreset.Get(preset).Recipe with { Seed = 77 };
        var (a, b) = (Exporter.Files(recipe, new()), Exporter.Files(recipe, new()));
        Assert.Equal(a.Count, b.Count);
        foreach (var (x, y) in a.Zip(b)) { Assert.Equal(x.Name, y.Name); Assert.True(x.Data.AsSpan().SequenceEqual(y.Data), x.Name); }
    }

    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void Another_seed_gives_another_ship(string preset)
    {
        Ship a = Ships.Of(preset, 1), b = Ships.Of(preset, 2);
        Assert.NotEqual(a.Water.Mass, b.Water.Mass);
        Assert.NotEqual(a.Lods[0].Meshes["hull"].Bounds, b.Lods[0].Meshes["hull"].Bounds);
    }

    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Hull_is_closed_below_the_water(string preset, ulong seed)
    {
        var ship = Ships.Of(preset, seed);
        foreach (var lod in ship.Lods)
        {
            var b = new MeshBuilder();
            new HullFeature(ship.Design).BuildShell(b, new Detail(lod.Level, lod.Quality, false, true));
            AssertClosed(b.Build(), 0.02f, ship.Recipe.Clinker && ship.Design.Form.HasTransom, $"level {lod.Level}");
        }
    }

    /// <summary>
    /// Points are welded; every edge under water must then belong to faces that run along it in opposite directions, as often one way as the other.
    /// Where laps meet a flat stern a sliver of the stern folds over itself: there only an even number of faces is asked for, which still finds any hole.
    /// </summary>
    private static void AssertClosed(MeshData mesh, float below, bool folds, string what)
    {
        static (int, int, int) Key(Vector3 p) => ((int)MathF.Round(p.X * 5000), (int)MathF.Round(p.Y * 5000), (int)MathF.Round(p.Z * 5000));
        var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
        int wet = 0;
        foreach (var (a, b, c) in mesh.Triangles())
            foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
            {
                if (p.Y > below && q.Y > below || Key(p) == Key(q)) continue;
                wet++;
                edges[(Key(p), Key(q))] = edges.GetValueOrDefault((Key(p), Key(q))) + 1;
            }
        Assert.True(wet > 20, what);
        var open = edges.Where(e => { int back = edges.GetValueOrDefault((e.Key.Item2, e.Key.Item1)); return folds ? (back + e.Value) % 2 != 0 : back != e.Value; }).ToList();
        Assert.True(open.Count == 0, $"{what}: {open.Count} open edges, for example {(open.Count > 0 ? open[0].ToString() : "")}");
    }

    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Budget_holds_and_levels_get_cheaper(string preset, ulong seed)
    {
        var ship = Ships.Of(preset, seed);
        Assert.True(ship.Lods[0].Triangles <= ship.Recipe.TriangleBudget);
        Assert.True(ship.Lods[1].Triangles < ship.Lods[0].Triangles * 0.5f);
        Assert.True(ship.Lods[2].Triangles < ship.Lods[1].Triangles * 0.6f);
        // Every gun behind a port has three moving pieces and a lid.
        Assert.True(ship.Lods[0].DrawCalls <= (ship.Design.Tall is null ? 40 : 90));
        // A ship with several decks is four floors, stairs and a hold full of cargo.
        Assert.True(ship.Walk.TriangleCount < (ship.Design.Tall is null ? 1000 : 2400), $"{ship.Walk.TriangleCount}");
    }

    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void A_small_budget_gives_a_cheaper_ship(string preset)
    {
        var recipe = ShipPreset.Get(preset).Recipe;
        int full = Ships.Of(recipe).Lods[0].Triangles, small = Ships.Of(recipe with { TriangleBudget = full / 2 }).Lods[0].Triangles;
        Assert.True(small <= full / 2, $"{small} of {full / 2}");
    }

    [Fact]
    public void Every_setting_at_its_ends_still_gives_a_sound_ship()
    {
        var wrong = new StringBuilder();
        Parallel.ForEach(Ships.Extremes(), x =>
        {
            string? why = null;
            try { why = Fault(Ship.Generate(x.Recipe)); } catch (Exception e) { why = e.GetType().Name + " " + e.Message; }
            if (why is not null) lock (wrong) wrong.AppendLine($"{x.What}: {why}");
        });
        Assert.True(wrong.Length == 0, wrong.ToString());
    }

    private static string? Fault(Ship ship)
    {
        foreach (var lod in ship.Lods)
            foreach (var (part, mesh) in lod.Meshes)
            {
                if (mesh.TriangleCount == 0) return $"{part} is empty";
                if (mesh.Indices.Any(i => i < 0 || i >= mesh.Vertices.Length)) return $"{part} has a bad index";
                foreach (var v in mesh.Vertices)
                    if (!float.IsFinite(v.Position.LengthSquared()) || MathF.Abs(v.Normal.Length() - 1) > 0.02f || !float.IsFinite(v.Uv.LengthSquared())) return $"{part} at level {lod.Level} has a bad corner at {v.Position}, normal {v.Normal}";
            }
        if (!(ship.Water.Mass > 0) || !float.IsFinite(ship.Water.Stability)) return $"mass {ship.Water.Mass}";
        // Too small a budget is reported, not hidden.
        if (ship.Lods[0].Triangles > ship.Recipe.TriangleBudget && !ship.Notes.Any(n => n.Contains("budget"))) return "over budget without a note";
        return null;
    }
}
