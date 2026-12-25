namespace BadShipyard.Core;

/// <summary>Starting points. A preset is only a recipe: everything in it can be changed afterwards.</summary>
public sealed record ShipPreset(string Id, string Label, string About, ShipRecipe Recipe)
{
    public static readonly ShipPreset[] All =
    [
        new("rowboat", "Rowboat", "One pair of oars, for a harbour or a lake", new ShipRecipe { TriangleBudget = 5000 }),
        new("sailing-dinghy", "Sailing dinghy", "An open boat with a small gaff sail and a tiller", new ShipRecipe
        {
            Name = "Sailing dinghy", Length = 5.4f, Beam = 1.95f, Draft = 0.26f, Freeboard = 0.52f, Keel = 0.16f, SheerBow = 0.3f, SheerStern = 0.12f, Transom = 0.7f, Fullness = 0.5f, Strakes = 7,
            Rig = Rig.Gaff, Steering = Steering.Tiller, OarPairs = 0, MastHeight = 0.95f, TriangleBudget = 6000,
        }),
        new("longship", "Longship", "Rowed and sailed by a crew, with shields along the rail", new ShipRecipe
        {
            Name = "Longship", Length = 21, Beam = 4.7f, Draft = 0.72f, Freeboard = 0.92f, Keel = 0.18f, SheerBow = 1.35f, SheerStern = 1.2f, RockerBow = 0.8f, RockerStern = 0.8f, BowRake = 3, BowCurve = 2.1f, SternRake = 2.7f,
            Transom = 0, Fullness = 0.5f, Bilge = 0.35f, Deadrise = 0.35f, Flare = 0.45f, Strakes = 10, Thwarts = 0, Rig = Rig.Square, OarPairs = 9, Steering = Steering.SteeringOar, Shields = true, Figurehead = Figurehead.BySeed,
            TriangleBudget = 16000,
        }),
        new("knarr", "Knarr", "A broad Norse trader: more room, fewer oars", new ShipRecipe
        {
            Name = "Knarr", Length = 15.5f, Beam = 4.9f, Draft = 0.95f, Freeboard = 1.15f, Keel = 0.18f, SheerBow = 1.05f, SheerStern = 0.95f, RockerBow = 0.75f, RockerStern = 0.75f, BowRake = 2.5f, BowCurve = 2, SternRake = 2.2f,
            Transom = 0, Fullness = 0.75f, Bilge = 0.55f, Deadrise = 0.3f, Flare = 0.3f, Strakes = 10, Thwarts = 0, Rig = Rig.Square, OarPairs = 2, Steering = Steering.SteeringOar, Figurehead = Figurehead.Curl, TriangleBudget = 13000,
        }),
        new("sloop", "Sloop", "One mast, a deck to walk on and a cabin to sleep in", new ShipRecipe
        {
            Name = "Sloop", Length = 13, Beam = 4.5f, Draft = 1.15f, Freeboard = 1.45f, Keel = 0.55f, SheerBow = 0.7f, SheerStern = 0.35f, RockerBow = 0.75f, RockerStern = 1.02f, BowRake = 1.5f, BowCurve = 1.6f, SternRake = 0.55f,
            Transom = 0.72f, Fullness = 0.6f, Bilge = 0.5f, Deadrise = 0.45f, Flare = 0.08f, Strakes = 9, Clinker = false, Layout = Layout.Cabin, Thwarts = 0, Rig = Rig.Gaff, OarPairs = 0, Steering = Steering.Wheel,
            TriangleBudget = 14000,
        }),
    ];

    public static ShipPreset Get(string id) => All.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"There is no preset '{id}'. Available: {string.Join(", ", All.Select(p => p.Id))}.");
}
