namespace BadShipyard.Core.Tests;

public class OnBoardTests
{
    private static readonly Dictionary<Ship, IReadOnlyCollection<Vector3>> Walks = [];

    private static IReadOnlyCollection<Vector3> Reached(Ship ship)
    {
        lock (Walks) return Walks.TryGetValue(ship, out var known) ? known : Walks[ship] = new Walker(ship.Walk).Explore(ship.Structure["boarding_port"].Use!.Stand);
    }

    private static bool Near(IReadOnlyCollection<Vector3> places, Vector3 goal, float reach = 0.3f) =>
        places.Any(p => MathF.Abs(p.Y - goal.Y) < 0.25f && Vector2.Distance(new(p.X, p.Z), new(goal.X, goal.Z)) < reach);

    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Every_place_of_use_can_be_reached_on_foot(string preset, ulong seed)
    {
        var ship = Ships.Of(preset, seed);
        var reached = Reached(ship);
        var missed = ship.Structure.Parts.Where(p => p.Use is { } use && !Near(reached, use.Stand)).Select(p => p.Id).ToList();
        Assert.True(missed.Count == 0, "Not reached: " + string.Join(", ", missed));
    }

    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Every_deck_can_be_walked(string preset, ulong seed)
    {
        var ship = Ships.Of(preset, seed);
        var reached = Reached(ship);
        foreach (var deck in ship.Design.Decks)
        {
            float z = (deck.Z0 + deck.Z1) / 2, half = deck.Half(z);
            Assert.True(reached.Any(p => p.Z > deck.Z0 && p.Z < deck.Z1 && MathF.Abs(p.Y - deck.Height(p.Z)) < 0.12f && MathF.Abs(p.X) < half), deck.Id);
        }
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3), InlineData(7), InlineData(42), InlineData(1234)]
    public void Cabin_has_the_headroom_asked_for(ulong seed)
    {
        foreach (float headroom in new[] { 1.9f, 2.2f })
        {
            var ship = Ships.Of(ShipPreset.Get("sloop").Recipe with { Seed = seed, Headroom = headroom });
            var c = Assert.IsType<CabinPlan>(ship.Design.Cabin);
            var walker = new Walker(ship.Walk);
            var inside = Reached(ship).Where(p => MathF.Abs(p.Y - c.Sole) < 0.05f && p.Z > c.HatchEnd && p.Z < c.Front).ToList();
            Assert.True(inside.Count > 50, $"{inside.Count} places in the cabin");
            Assert.True(inside.Min(p => walker.Headroom(p)) >= headroom - 0.13f, $"{inside.Min(p => walker.Headroom(p))}");
            Assert.True(inside.Average(p => walker.Headroom(p)) >= headroom - 0.05f);
        }
    }

    /// <summary>Straight down beside the planking there must be a floor, or one falls through the ship.</summary>
    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Floors_reach_the_sides(string preset, ulong seed)
    {
        var ship = Ships.Of(preset, seed);
        var walker = new Walker(ship.Walk);
        foreach (var deck in ship.Design.Decks.Where(d => d.Id != "sole"))
            for (int i = 1; i < 20; i++)
            {
                float z = Geo.Lerp(deck.Z0, deck.Z1, i / 20f), y = deck.Height(z), x = MathF.Min(deck.Half(z), ship.Design.Form.Inside(z, y)) - 0.03f;
                if (x < 0.05f) continue;
                foreach (int side in new[] { 1, -1 })
                    if (!deck.Openings.Any(o => z >= o.MinZ && z <= o.MaxZ && x * side >= o.MinX && x * side <= o.MaxX))
                        Assert.True(walker.Column(x * side, z).Any(s => s.Up && MathF.Abs(s.Y - y) < 0.06f), $"{deck.Id}, z {z:F2}, x {x * side:F2}");
            }
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3), InlineData(7), InlineData(42), InlineData(1234)]
    public void Whoever_goes_below_can_come_up_again(ulong seed)
    {
        var ship = Ships.Of("sloop", seed);
        var up = new Walker(ship.Walk).Explore(ship.Structure["berth_port"].Use!.Stand);
        Assert.True(Near(up, ship.Structure["boarding_port"].Use!.Stand));
    }

    /// <summary>Walls lean out a little; at the stern of the sloop people once walked up one and were stuck on the rail.</summary>
    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Nobody_walks_up_the_side_of_a_decked_ship(string preset, ulong seed)
    {
        var ship = Ships.Of(preset, seed);
        if (ship.Design.Cabin is null) return;
        var walker = new Walker(ship.Walk);
        foreach (var at in walker.Explore(ship.Structure["boarding_port"].Use!.Stand))
            Assert.True(at.Y < ship.Design.Form.RailAt(at.Z) - 0.05f || MathF.Abs(at.X) < ship.Design.Cabin.Half + ShipDesign.PersonRadius + 0.05f, $"on the rail at {at}");
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3), InlineData(7), InlineData(42), InlineData(1234)]
    public void From_the_stern_one_can_step_down_into_the_cockpit(ulong seed)
    {
        var ship = Ships.Of("sloop", seed);
        var helm = ship.Structure["helm"].Use!.Stand;
        foreach (float x in new[] { -0.8f, -0.4f, 0, 0.4f, 0.8f })
        {
            float z = ship.Design.Cabin!.CockpitAft - 0.3f;
            var person = new Passenger(ship, new(x, ship.Design.DeckY(z), z));
            Assert.Equal(x, person.Feet.X, 3);
            for (int i = 0; i < 40; i++) person.Move(new(0, 0.03f), new Pose(ship.Structure));
            Assert.True(person.Feet.Y < helm.Y + 0.35f, $"still at {person.Feet}");
        }
    }

    [Theory, InlineData(1), InlineData(42)]
    public void Decks_of_a_big_ship_have_headroom_and_ways_up_and_down(ulong seed)
    {
        var ship = Ships.Of("pirate-ship", seed);
        var d = ship.Design;
        Assert.NotNull(d.Tall);
        Assert.Empty(d.Notes);
        var walker = new Walker(ship.Walk);
        foreach (var deck in d.Decks)
        {
            var places = Reached(ship).Where(p => p.Z > deck.Z0 && p.Z < deck.Z1 && MathF.Abs(p.Y - deck.Height(p.Z)) < 0.03f).ToList();
            Assert.True(places.Count > 1000, $"{places.Count} places on the {deck.Label}");
            Assert.True(places.Count(p => walker.Headroom(p) > d.R.Headroom - 0.06f) > places.Count * 0.8f, deck.Id);
            // From there one gets back to the rail. Between the crates one could be stuck, but not in the middle.
            if (deck.Id is not ("hold" or "quarterdeck")) continue;
            Assert.True(Near(walker.Explore(places.MinBy(p => MathF.Abs(p.X) + MathF.Abs(p.Z - d.MidZ))), ship.Structure["boarding_port"].Use!.Stand), deck.Id);
        }
        Assert.All(Reached(ship), p => Assert.True(p.Y < d.TopAt(p.Z) - 0.05f || d.Tall!.Outdoors.Any(f => MathF.Abs(p.Z - f.Top) < 3.2f), $"on the rail at {p}"));
    }

    [Fact]
    public void Every_seed_gives_a_big_ship_its_decks()
    {
        for (ulong seed = 1; seed <= 200; seed++) Assert.NotNull(new ShipDesign(ShipPreset.Get("pirate-ship").Recipe with { Seed = seed }).Tall);
    }

    [Fact]
    public void Seeds_use_all_colours()
    {
        foreach (string preset in new[] { "sloop", "longship" })
            foreach (var group in Enumerable.Range(1, 300).Select(s => new ShipDesign(ShipPreset.Get(preset).Recipe with { Seed = (ulong)s }).Colors.Name).GroupBy(n => n))
                Assert.InRange(group.Count(), 30, 120);
    }

    [Fact]
    public void A_closed_door_stops_people_and_an_open_one_does_not()
    {
        var ship = Ships.Of("sloop");
        var c = ship.Design.Cabin!;
        var open = new Pose(ship.Structure, new Dictionary<string, float> { ["door"] = 1, ["hatch"] = 1 });
        Vector3 Go(Pose pose)
        {
            var person = new Passenger(ship, new Vector3(0, c.CockpitSole, c.Aft - 0.6f));
            for (int i = 0; i < 200; i++) person.Move(new Vector2(0, 0.03f), pose);
            return person.Feet;
        }
        Assert.True(Go(new Pose(ship.Structure)).Z < c.Aft);
        Assert.Equal(c.Sole, Go(open).Y, 0.05f);
    }

    [Fact]
    public void People_find_what_is_in_front_of_them()
    {
        var ship = Ships.Of("sloop");
        foreach (string id in new[] { "helm", "cabin_door", "windlass", "chest_lid", "berth_port" })
        {
            var use = ship.Structure[id].Use!;
            var person = new Passenger(ship, use.Stand);
            Assert.Equal(id, person.Within(Vector3.Normalize(use.Look - person.Eye))?.Id);
        }
    }
}
