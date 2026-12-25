namespace BadShipyard.Core.Tests;

public class LoadTests
{
    /// <summary>Goods stand along the sides, so one can always walk from one end of the floor to the other.</summary>
    [Theory, InlineData("raft"), InlineData("barge"), InlineData("fishing-boat")]
    public void Goods_leave_a_way_through(string preset)
    {
        foreach (ulong seed in Ships.Seeds)
        {
            var ship = Ships.Of(preset, seed);
            var bare = Ships.Of(ShipPreset.Get(preset).Recipe with { Seed = seed, Load = Load.None });
            Assert.True(ship.Walk.Triangles().Count() > bare.Walk.Triangles().Count() + 24, $"{preset} {seed} carries nothing");
            var deck = ship.Design.Decks[0];
            var reached = new Walker(ship.Walk).Explore(ship.Structure["boarding_port"].Use!.Stand);
            Assert.True(reached.Min(p => p.Z) < deck.Z0 + 0.6f && reached.Max(p => p.Z) > deck.Z1 - 0.6f, $"{preset} {seed}");
        }
    }

    /// <summary>Lumps like nets and sacks are open to view from all sides, and an inside-out one looks hollow.</summary>
    [Fact]
    public void The_near_model_of_a_loaded_raft_faces_outward()
    {
        // A closed skin that faces out encloses a positive volume; a raft is made of nothing but closed things.
        var recipe = ShipPreset.Get("raft").Recipe;
        foreach (ulong seed in Ships.Seeds)
        {
            float full = Volume(Ships.Of(recipe with { Seed = seed })), bare = Volume(Ships.Of(recipe with { Seed = seed, Load = Load.None }));
            Assert.True(full > bare + 0.2f, $"{seed}: {full} {bare}");
        }
        static float Volume(Ship ship) => ship.Lods[0].Meshes["hull"].Triangles().Sum(t => Vector3.Dot(t.Item1, Vector3.Cross(t.Item2, t.Item3)) / 6);
    }
}
