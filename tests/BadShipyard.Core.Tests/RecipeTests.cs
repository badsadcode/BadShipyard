namespace BadShipyard.Core.Tests;

public class RecipeTests
{
    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void Json_gives_the_same_recipe_back(string preset)
    {
        var recipe = ShipPreset.Get(preset).Recipe with { Seed = ulong.MaxValue, HullColor = "#123456" };
        Assert.Equal(recipe, ShipRecipe.FromJson(recipe.ToJson()));
    }

    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void Presets_are_within_the_ranges(string preset) => Assert.Equal(ShipPreset.Get(preset).Recipe, ShipPreset.Get(preset).Recipe.Checked());

    [Fact]
    public void Numbers_are_brought_into_range_and_nonsense_is_refused()
    {
        Assert.Equal(45, ShipRecipe.FromJson("""{ "length": 4000 }""").Length);
        foreach (string bad in new[] { "", "null", "[1", """{ "rig": "jetEngine" }""", """{ "palette": "none such" }""", """{ "hullColor": "blueish" }""", """{ "version": 2 }""" })
            Assert.Throws<FormatException>(() => ShipRecipe.FromJson(bad));
    }

    [Fact]
    public void Settings_from_text_reach_the_recipe()
    {
        var r = ShipParameters.Set(new ShipRecipe(), "LENGTH", "7.5");
        Assert.Equal(7.5f, r.Length);
        Assert.Equal(Rig.Gaff, ShipParameters.Set(r, "rig", "gaff").Rig);
        Assert.Throws<FormatException>(() => ShipParameters.Set(r, "length", "99"));
        Assert.Throws<FormatException>(() => ShipParameters.Set(r, "cannons", "12"));
    }

    [Fact]
    public void A_cabin_that_does_not_fit_is_explained()
    {
        var ship = Ships.Of(ShipPreset.Get("rowboat").Recipe with { Layout = Layout.Cabin });
        Assert.Null(ship.Design.Cabin);
        Assert.Contains(ship.Notes, n => n.StartsWith("No cabin", StringComparison.Ordinal));
    }
}
