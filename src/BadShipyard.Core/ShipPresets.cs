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
        new("raft", "Log raft", "Logs tied together, a floor of boards and a long oar", new ShipRecipe
        {
            Name = "Log raft", Hull = HullKind.Raft, Length = 5.2f, Beam = 3, Draft = 0.26f, Freeboard = 0.14f, Keel = 0.03f, SheerBow = 0, SheerStern = 0, RockerBow = 0, RockerStern = 0, BowRake = 0, SternRake = 0, Transom = 0.95f, BowWidth = 0.95f,
            Clinker = false, Thwarts = 0, OarPairs = 0, Anchor = false, Steering = Steering.Sweep, Load = Load.Cargo, TriangleBudget = 7000,
        }),
        new("canoe", "Dugout canoe", "One hollowed trunk, moved with paddles", new ShipRecipe
        {
            Name = "Dugout canoe", Hull = HullKind.Dugout, Length = 5.8f, Beam = 0.92f, Draft = 0.17f, Freeboard = 0.27f, Keel = 0.03f, SheerBow = 0.24f, SheerStern = 0.2f, RockerBow = 0.75f, RockerStern = 0.75f, BowRake = 0.75f, BowCurve = 1.8f,
            SternRake = 0.65f, Transom = 0, Fullness = 0.55f, Bilge = 0.6f, Deadrise = 0.12f, Flare = 0.15f, Clinker = false, Thwarts = 3, OarPairs = 3, Paddles = true, Anchor = false, TriangleBudget = 4000,
        }),
        new("gondola", "Gondola", "Long and narrow, rowed by one person standing at the stern", new ShipRecipe
        {
            Name = "Gondola", Length = 10.8f, Beam = 1.6f, Draft = 0.22f, Freeboard = 0.46f, Keel = 0.03f, SheerBow = 1, SheerStern = 1.1f, RockerBow = 1.08f, RockerStern = 1.08f, BowRake = 1.5f, BowCurve = 2, SternRake = 1.6f, Transom = 0,
            Fullness = 0.35f, Bilge = 0.75f, Deadrise = 0.05f, Flare = 0.3f, Strakes = 7, Clinker = false, Thwarts = 2, OarPairs = 0, Steering = Steering.Sweep, Anchor = false, Figurehead = Figurehead.Ferro, Palette = "Tarred", HullColor = "#26252a", TrimColor = "#2f2b2c", TriangleBudget = 8000,
        }),
        new("fishing-boat", "Fishing boat", "A small sailing boat with nets, pots and the catch", new ShipRecipe
        {
            Name = "Fishing boat", Length = 8.2f, Beam = 2.9f, Draft = 0.5f, Freeboard = 0.78f, Keel = 0.22f, SheerBow = 0.55f, SheerStern = 0.2f, BowRake = 0.8f, BowCurve = 1.7f, SternRake = 0.3f, Transom = 0.62f, Fullness = 0.6f, Bilge = 0.55f,
            Deadrise = 0.3f, Strakes = 8, Thwarts = 2, Rig = Rig.Gaff, OarPairs = 0, Steering = Steering.Tiller, Load = Load.Fishing, TriangleBudget = 10000,
        }),
        new("ferry", "Ferry", "A flat deck with a ramp at both ends and a roof for the passengers", new ShipRecipe
        {
            Name = "Ferry", Hull = HullKind.FlatBottom, Layout = Layout.Flat, Length = 10.5f, Beam = 3.7f, Draft = 0.32f, Freeboard = 0.85f, Keel = 0.04f, SheerBow = 0, SheerStern = 0, RockerBow = 0.95f, RockerStern = 0.95f, BowRake = 0.6f, SternRake = 0.6f,
            Transom = 0.85f, BowWidth = 0.85f, Fullness = 1, Deadrise = 0, Flare = 0.1f, Strakes = 6, Clinker = false, Bulwark = 0.5f, Thwarts = 0, OarPairs = 2, Anchor = false, Ramps = true, Awning = true, TriangleBudget = 8000,
        }),
        new("barge", "Cargo barge", "A wide flat-bottomed hold full of goods", new ShipRecipe
        {
            Name = "Cargo barge", Hull = HullKind.FlatBottom, Length = 14.5f, Beam = 4.2f, Draft = 0.55f, Freeboard = 0.7f, Keel = 0.05f, SheerBow = 0.3f, SheerStern = 0.25f, RockerBow = 1, RockerStern = 0.95f, BowRake = 1.1f, SternRake = 0.4f,
            Transom = 0.75f, BowWidth = 0.6f, Fullness = 1, Deadrise = 0, Flare = 0.1f, Strakes = 7, Clinker = false, Thwarts = 0, OarPairs = 0, Steering = Steering.Tiller, Load = Load.Cargo, TriangleBudget = 12000,
        }),
    ];

    public static ShipPreset Get(string id) => All.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"There is no preset '{id}'. Available: {string.Join(", ", All.Select(p => p.Id))}.");
}
