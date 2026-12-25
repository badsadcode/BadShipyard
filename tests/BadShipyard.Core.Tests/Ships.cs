global using System.Numerics;
global using BadShipyard.Core;
global using Xunit;
using System.Collections.Concurrent;

namespace BadShipyard.Core.Tests;

/// <summary>Ships to test on. Generated once each.</summary>
internal static class Ships
{
    private static readonly ConcurrentDictionary<ShipRecipe, Ship> Known = new();
    public static readonly ulong[] Seeds = [1, 2, 3, 7, 42, 1234];

    public static Ship Of(ShipRecipe recipe) => Known.GetOrAdd(recipe, r => Ship.Generate(r));
    public static Ship Of(string preset, ulong seed = 1) => Of(ShipPreset.Get(preset).Recipe with { Seed = seed });

    public static TheoryData<string, ulong> PresetsAndSeeds
    {
        get
        {
            var data = new TheoryData<string, ulong>();
            foreach (var p in ShipPreset.All) foreach (ulong seed in Seeds) data.Add(p.Id, seed);
            return data;
        }
    }

    public static TheoryData<string> Presets => [.. ShipPreset.All.Select(p => p.Id)];

    /// <summary>Every preset with every setting at both ends of its range.</summary>
    public static IEnumerable<(string What, ShipRecipe Recipe)> Extremes()
    {
        foreach (var preset in ShipPreset.All)
        {
            foreach (var p in ShipParameters.Numbers)
                foreach (float v in new[] { p.Min, p.Max }) yield return ($"{preset.Id}, {p.Key}={v}", p.With(preset.Recipe, v).Checked());
            foreach (var p in ShipParameters.Choices)
                foreach (var (id, _) in p.Options) yield return ($"{preset.Id}, {p.Key}={id}", p.With(preset.Recipe, id).Checked());
        }
    }
}
