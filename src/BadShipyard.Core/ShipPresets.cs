namespace BadShipyard.Core;

/// <summary>Starting points. A preset is only a recipe: everything in it can be changed afterwards.</summary>
/// <param name="Group">Heading in the gallery. Presets of one group stand next to each other in <see cref="All"/>.</param>
public sealed record ShipPreset(string Id, string Label, string Group, string About, ShipRecipe Recipe)
{
    private const string RowingBoats = "Rowing boats", LightBoats = "Canoes and light boats", FlatBoats = "Rafts and flat boats", Norse = "Norse ships", Astern = "Sculled from the stern", UnderSail = "Under sail", OtherSails = "Lug, lateen and junk sails", Big = "Big ships";

    public static readonly ShipPreset[] All =
    [
        new("rowboat", "Rowboat", RowingBoats, "One pair of oars, for a harbour or a lake", new ShipRecipe { TriangleBudget = 5000 }),
        new("skiff", "Skiff", RowingBoats, "Flat bottom, straight sides and a pointed bow: the simplest boat there is", new ShipRecipe
        {
            Name = "Skiff", Hull = HullKind.FlatBottom, Length = 4.2f, Beam = 1.45f, Draft = 0.14f, Freeboard = 0.36f, Keel = 0.05f, SheerBow = 0.16f, SheerStern = 0.04f, RockerBow = 0.8f, RockerStern = 0.7f, BowRake = 0.35f, BowCurve = 1, SternRake = 0.12f,
            Transom = 0.75f, Fullness = 0.5f, Deadrise = 0, Flare = 0.4f, Strakes = 8, Clinker = false, Thwarts = 3, Palette = "Harbour blue", TriangleBudget = 4500,
        }),
        new("dory", "Dory", RowingBoats, "High ends, a narrow stern and sides that lean far out, for the open sea", new ShipRecipe
        {
            Name = "Dory", Hull = HullKind.FlatBottom, Length = 5.4f, Beam = 1.6f, Draft = 0.18f, Freeboard = 0.5f, Keel = 0.04f, SheerBow = 0.42f, SheerStern = 0.34f, RockerBow = 1.05f, RockerStern = 1, BowRake = 0.95f, BowCurve = 1, SternRake = 0.6f,
            Transom = 0.2f, Fullness = 0.35f, Deadrise = 0, Flare = 1, Strakes = 6, Thwarts = 3, OarPairs = 2, Palette = "Oiled oak", HullColor = "#d8a441", TrimColor = "#2f5a4c", TriangleBudget = 5500,
        }),
        new("jolly-boat", "Jolly boat", RowingBoats, "The small workboat a larger ship carries", new ShipRecipe
        {
            Name = "Jolly boat", Length = 5.2f, Beam = 1.95f, Draft = 0.27f, Freeboard = 0.52f, Keel = 0.1f, SheerBow = 0.24f, SheerStern = 0.14f, RockerBow = 0.7f, BowRake = 0.35f, BowCurve = 2.4f, Transom = 0.72f, Fullness = 0.75f, Bilge = 0.6f, Deadrise = 0.2f, Flare = 0.2f,
            Strakes = 7, Clinker = false, Thwarts = 4, OarPairs = 2, Steering = Steering.Tiller, Palette = "Lime white", TriangleBudget = 6000,
        }),
        new("longboat", "Longboat", RowingBoats, "A large ship's boat with four pairs of oars and a sail", new ShipRecipe
        {
            Name = "Longboat", Length = 8.8f, Beam = 2.5f, Draft = 0.42f, Freeboard = 0.66f, Keel = 0.14f, SheerBow = 0.36f, SheerStern = 0.2f, RockerBow = 0.7f, BowRake = 0.55f, BowCurve = 2.2f, SternRake = 0.25f, Transom = 0.66f, Fullness = 0.7f, Bilge = 0.55f, Deadrise = 0.25f,
            Flare = 0.2f, Strakes = 8, Clinker = false, Thwarts = 6, OarPairs = 4, Rig = Rig.Gaff, MastHeight = 0.8f, Steering = Steering.Tiller, Palette = "Tarred", TriangleBudget = 10000,
        }),
        new("whaleboat", "Whaleboat", RowingBoats, "Light, fast and pointed at both ends, steered with a long oar", new ShipRecipe
        {
            Name = "Whaleboat", Length = 8.4f, Beam = 1.95f, Draft = 0.28f, Freeboard = 0.52f, Keel = 0.05f, SheerBow = 0.46f, SheerStern = 0.42f, RockerBow = 0.7f, RockerStern = 0.7f, BowRake = 1, BowCurve = 1.9f, SternRake = 0.95f, Transom = 0, Fullness = 0.4f, Bilge = 0.4f,
            Deadrise = 0.2f, Flare = 0.4f, Strakes = 7, Thwarts = 5, OarPairs = 4, Steering = Steering.SteeringOar, Anchor = false, Palette = "Lime white", HullColor = "#e9e2d0", TrimColor = "#33506b", TriangleBudget = 9000,
        }),
        new("lifeboat", "Lifeboat", RowingBoats, "Deep and buoyant, with lines along the sides for people in the water", new ShipRecipe
        {
            Name = "Lifeboat", Length = 9.2f, Beam = 2.9f, Draft = 0.5f, Freeboard = 0.85f, Keel = 0.16f, SheerBow = 0.55f, SheerStern = 0.5f, RockerBow = 0.7f, RockerStern = 0.7f, BowRake = 0.9f, BowCurve = 2.2f, SternRake = 0.85f, Transom = 0, Fullness = 0.7f, Bilge = 0.6f,
            Deadrise = 0.25f, Flare = 0.25f, Strakes = 10, Thwarts = 5, OarPairs = 4, Lifelines = true, Steering = Steering.SteeringOar, Palette = "Lime white", HullColor = "#ece6d6", TrimColor = "#c2542f", TriangleBudget = 12000,
        }),
        new("canoe", "Dugout canoe", LightBoats, "One hollowed trunk, moved with paddles", new ShipRecipe
        {
            Name = "Dugout canoe", Hull = HullKind.Dugout, Length = 5.8f, Beam = 0.92f, Draft = 0.17f, Freeboard = 0.27f, Keel = 0.03f, SheerBow = 0.24f, SheerStern = 0.2f, RockerBow = 0.75f, RockerStern = 0.75f, BowRake = 0.75f, BowCurve = 1.8f,
            SternRake = 0.65f, Transom = 0, Fullness = 0.55f, Bilge = 0.6f, Deadrise = 0.12f, Flare = 0.15f, Clinker = false, Thwarts = 3, OarPairs = 3, Paddles = true, Anchor = false, TriangleBudget = 4000,
        }),
        new("mokoro", "Mokoro", LightBoats, "A slim, low dugout for shallow water, moved with a pole", new ShipRecipe
        {
            Name = "Mokoro", Hull = HullKind.Dugout, Length = 6.2f, Beam = 0.9f, Draft = 0.14f, Freeboard = 0.2f, Keel = 0.03f, SheerBow = 0.12f, SheerStern = 0.1f, RockerBow = 1, RockerStern = 1, BowRake = 1.2f, BowCurve = 1.2f, SternRake = 1, Transom = 0, Fullness = 0.75f,
            Bilge = 0.7f, Deadrise = 0.05f, Flare = 0.1f, Clinker = false, Thwarts = 2, OarPairs = 0, Anchor = false, Steering = Steering.Pole, Palette = "Tarred", TriangleBudget = 3500,
        }),
        new("waka", "Waka", LightBoats, "A long canoe for a whole crew, with carved and painted ends", new ShipRecipe
        {
            Name = "Waka", Hull = HullKind.Dugout, Length = 14.5f, Beam = 1.9f, Draft = 0.36f, Freeboard = 0.52f, Keel = 0.04f, SheerBow = 0.5f, SheerStern = 0.75f, RockerBow = 0.7f, RockerStern = 0.7f, BowRake = 1.2f, BowCurve = 1.8f, SternRake = 1.1f, Transom = 0,
            Fullness = 0.95f, Bilge = 0.6f, Deadrise = 0.12f, Flare = 0.15f, Clinker = false, Thwarts = 10, OarPairs = 9, Paddles = true, Anchor = false, Figurehead = Figurehead.Curl, Palette = "Oiled oak", HullColor = "#7a2a20", TrimColor = "#33241d", TriangleBudget = 10000,
        }),
        new("bark-canoe", "Bark canoe", LightBoats, "Birch bark sewn over cedar ribs, light enough to carry", new ShipRecipe
        {
            Name = "Bark canoe", Cover = Cover.Bark, Length = 5, Beam = 0.94f, Draft = 0.15f, Freeboard = 0.3f, Keel = 0.03f, SheerBow = 0.36f, SheerStern = 0.36f, RockerBow = 0.5f, RockerStern = 0.5f, BowRake = 0.45f, BowCurve = 3, SternRake = 0.45f, Transom = 0, Fullness = 0.45f,
            Bilge = 0.75f, Deadrise = 0.05f, Flare = 0.1f, Strakes = 6, Clinker = false, Thwarts = 3, OarPairs = 2, Paddles = true, Anchor = false, Palette = "Oiled oak", TriangleBudget = 4500,
        }),
        new("kayak", "Kayak", LightBoats, "Skin over a frame, closed all around the one who sits in it", new ShipRecipe
        {
            Name = "Kayak", Cover = Cover.Hide, Layout = Layout.Covered, Length = 5.3f, Beam = 0.74f, Draft = 0.14f, Freeboard = 0.17f, Keel = 0.03f, SheerBow = 0.2f, SheerStern = 0.13f, RockerBow = 0.8f, RockerStern = 0.7f, BowRake = 1.1f, BowCurve = 1.4f, SternRake = 0.8f, Transom = 0,
            Fullness = 0.3f, Bilge = 0.5f, Deadrise = 0.25f, Flare = 0.25f, Strakes = 5, Clinker = false, Thwarts = 0, OarPairs = 1, Anchor = false, Palette = "Oiled oak", TriangleBudget = 3000,
        }),
        new("umiak", "Umiak", LightBoats, "A large open boat of walrus hide, for families and for hunting", new ShipRecipe
        {
            Name = "Umiak", Cover = Cover.Hide, Length = 8.2f, Beam = 1.9f, Draft = 0.2f, Freeboard = 0.52f, Keel = 0.03f, SheerBow = 0.3f, SheerStern = 0.24f, RockerBow = 0.3f, RockerStern = 0.3f, BowRake = 0.9f, BowCurve = 1.2f, SternRake = 0.7f, Transom = 0,
            Fullness = 0.8f, Bilge = 0.8f, Deadrise = 0, Flare = 0.6f, Strakes = 6, Clinker = false, Thwarts = 5, OarPairs = 5, Paddles = true, Anchor = false, Palette = "Oiled oak", TriangleBudget = 7000,
        }),
        new("curragh", "Curragh", LightBoats, "Tarred canvas over laths, light on the waves of the Atlantic", new ShipRecipe
        {
            Name = "Curragh", Cover = Cover.Hide, Length = 6.6f, Beam = 1.35f, Draft = 0.17f, Freeboard = 0.42f, Keel = 0.03f, SheerBow = 0.52f, SheerStern = 0.1f, RockerBow = 1.05f, RockerStern = 0.7f, BowRake = 1.5f, BowCurve = 1.6f, SternRake = 0.25f, Transom = 0.5f, Fullness = 0.55f,
            Bilge = 0.6f, Deadrise = 0.1f, Flare = 0.25f, Strakes = 6, Clinker = false, Thwarts = 4, OarPairs = 3, Anchor = false, Palette = "Oiled oak", HullColor = "#2e2a28", TrimColor = "#8c6a42", TriangleBudget = 6500,
        }),
        new("coracle", "Coracle", LightBoats, "A round basket with a skin, for one person and one paddle", new ShipRecipe
        {
            Name = "Coracle", Hull = HullKind.Bowl, Cover = Cover.Hide, Length = 1.6f, Beam = 1.4f, Draft = 0.16f, Freeboard = 0.28f, Keel = 0.03f, SheerBow = 0.04f, SheerStern = 0.04f, BowRake = 0, SternRake = 0, Transom = 0, Bilge = 0.75f, Deadrise = 0, Flare = 0.05f,
            Strakes = 6, Clinker = false, Thwarts = 1, OarPairs = 1, Paddles = true, Anchor = false, Palette = "Oiled oak", HullColor = "#38322d", TrimColor = "#a37c4c", TriangleBudget = 3000,
        }),
        new("reed-boat", "Reed boat", LightBoats, "Bundles of reeds tied together, with ends that bend up", new ShipRecipe
        {
            Name = "Reed boat", Cover = Cover.Reeds, Length = 5.8f, Beam = 1.7f, Draft = 0.26f, Freeboard = 0.3f, Keel = 0.03f, SheerBow = 0.5f, SheerStern = 0.42f, RockerBow = 1.05f, RockerStern = 1.05f, BowRake = 1.2f, BowCurve = 1.8f, SternRake = 1.1f, Transom = 0, Fullness = 0.6f,
            Bilge = 0.6f, Deadrise = 0.05f, Flare = 0.1f, Strakes = 4, Clinker = false, Thwarts = 0, OarPairs = 0, Anchor = false, Steering = Steering.Pole, Palette = "Oiled oak", TriangleBudget = 6500,
        }),
        new("raft", "Log raft", FlatBoats, "Logs tied together, a floor of boards and a long oar", new ShipRecipe
        {
            Name = "Log raft", Hull = HullKind.Raft, Length = 5.2f, Beam = 3, Draft = 0.26f, Freeboard = 0.14f, Keel = 0.03f, SheerBow = 0, SheerStern = 0, RockerBow = 0, RockerStern = 0, BowRake = 0, SternRake = 0, Transom = 0.95f, BowWidth = 0.95f,
            Clinker = false, Thwarts = 0, OarPairs = 0, Anchor = false, Steering = Steering.Sweep, Load = Load.Cargo, TriangleBudget = 7000,
        }),
        new("bamboo-raft", "Bamboo raft", FlatBoats, "Two layers of bamboo with a bent-up bow, for quiet rivers", new ShipRecipe
        {
            Name = "Bamboo raft", Hull = HullKind.Raft, Cover = Cover.Bamboo, Length = 7.4f, Beam = 1.7f, Draft = 0.15f, Freeboard = 0.12f, Keel = 0.03f, SheerBow = 0, SheerStern = 0, RockerBow = 0, RockerStern = 0, BowRake = 0, SternRake = 0, Transom = 0.95f, BowWidth = 0.95f, Clinker = false,
            Thwarts = 0, OarPairs = 0, Anchor = false, Steering = Steering.Pole, Palette = "Oiled oak", TriangleBudget = 5500,
        }),
        new("timber-raft", "Timber raft", FlatBoats, "A long float of tree trunks on its way down the river", new ShipRecipe
        {
            Name = "Timber raft", Hull = HullKind.Raft, Length = 15, Beam = 5.5f, Draft = 0.34f, Freeboard = 0.16f, Keel = 0.03f, SheerBow = 0, SheerStern = 0, RockerBow = 0, RockerStern = 0, BowRake = 0, SternRake = 0, Transom = 0.95f, BowWidth = 0.95f, Clinker = false, Thwarts = 0,
            OarPairs = 0, Anchor = false, Steering = Steering.Sweep, Palette = "Tarred", TriangleBudget = 9000,
        }),
        new("punt", "Punt", FlatBoats, "Long, flat and square at both ends, pushed along with a pole", new ShipRecipe
        {
            Name = "Punt", Hull = HullKind.FlatBottom, Length = 7.2f, Beam = 1.15f, Draft = 0.14f, Freeboard = 0.32f, Keel = 0.03f, SheerBow = 0.06f, SheerStern = 0.06f, RockerBow = 0.95f, RockerStern = 0.95f, BowRake = 1, SternRake = 1, Transom = 0.8f, BowWidth = 0.75f, Fullness = 1,
            Deadrise = 0, Flare = 0.15f, Strakes = 5, Clinker = false, Thwarts = 3, OarPairs = 0, Anchor = false, Steering = Steering.Pole, Palette = "Oiled oak", TriangleBudget = 4500,
        }),
        new("pontoon", "Pontoon", FlatBoats, "A floating box with a level deck: a landing stage or a piece of a bridge", new ShipRecipe
        {
            Name = "Pontoon", Hull = HullKind.FlatBottom, Layout = Layout.Flat, Length = 8, Beam = 3.8f, Draft = 0.45f, Freeboard = 0.6f, Keel = 0.03f, SheerBow = 0, SheerStern = 0, RockerBow = 0.35f, RockerStern = 0.35f, BowRake = 0.15f, SternRake = 0.15f, Transom = 0.95f, BowWidth = 0.95f,
            Fullness = 1, Deadrise = 0, Flare = 0, Strakes = 9, Clinker = false, Bulwark = 0.15f, Thwarts = 0, OarPairs = 0, Anchor = false, Palette = "Tarred", TriangleBudget = 5000,
        }),
        new("ferry", "Ferry", FlatBoats, "A flat deck with a ramp at both ends and a roof for the passengers", new ShipRecipe
        {
            Name = "Ferry", Hull = HullKind.FlatBottom, Layout = Layout.Flat, Length = 10.5f, Beam = 3.7f, Draft = 0.32f, Freeboard = 0.85f, Keel = 0.04f, SheerBow = 0, SheerStern = 0, RockerBow = 0.95f, RockerStern = 0.95f, BowRake = 0.6f, SternRake = 0.6f,
            Transom = 0.85f, BowWidth = 0.85f, Fullness = 1, Deadrise = 0, Flare = 0.1f, Strakes = 6, Clinker = false, Bulwark = 0.5f, Thwarts = 0, OarPairs = 2, Anchor = false, Ramps = true, Awning = true, TriangleBudget = 8000,
        }),
        new("cable-ferry", "Cable ferry", FlatBoats, "Pulls itself across the river along a rope", new ShipRecipe
        {
            Name = "Cable ferry", Hull = HullKind.FlatBottom, Layout = Layout.Flat, Length = 12, Beam = 4.6f, Draft = 0.36f, Freeboard = 0.95f, Keel = 0.04f, SheerBow = 0, SheerStern = 0, RockerBow = 0.95f, RockerStern = 0.95f, BowRake = 0.7f, SternRake = 0.7f,
            Transom = 0.9f, BowWidth = 0.9f, Fullness = 1, Deadrise = 0, Flare = 0.1f, Strakes = 10, Clinker = false, Bulwark = 0.55f, Thwarts = 0, OarPairs = 0, Anchor = false, Ramps = true, Cable = true, Palette = "Sea green", TriangleBudget = 9000,
        }),
        new("barge", "Cargo barge", FlatBoats, "A wide flat-bottomed hold full of goods", new ShipRecipe
        {
            Name = "Cargo barge", Hull = HullKind.FlatBottom, Length = 14.5f, Beam = 4.2f, Draft = 0.55f, Freeboard = 0.7f, Keel = 0.05f, SheerBow = 0.3f, SheerStern = 0.25f, RockerBow = 1, RockerStern = 0.95f, BowRake = 1.1f, SternRake = 0.4f,
            Transom = 0.75f, BowWidth = 0.6f, Fullness = 1, Deadrise = 0, Flare = 0.1f, Strakes = 7, Clinker = false, Thwarts = 0, OarPairs = 0, Steering = Steering.Tiller, Load = Load.Cargo, TriangleBudget = 12000,
        }),
        new("faering", "Faering", Norse, "A small Norse boat with two pairs of oars", new ShipRecipe
        {
            Name = "Faering", Length = 5.2f, Beam = 1.4f, Draft = 0.2f, Freeboard = 0.36f, Keel = 0.08f, SheerBow = 0.5f, SheerStern = 0.48f, RockerBow = 0.8f, RockerStern = 0.8f, BowRake = 0.95f, BowCurve = 2.2f, SternRake = 0.9f, Transom = 0, Fullness = 0.4f, Bilge = 0.3f,
            Deadrise = 0.4f, Flare = 0.6f, Strakes = 4, Thwarts = 3, OarPairs = 2, Anchor = false, Palette = "Oiled oak", TriangleBudget = 4500,
        }),
        new("karve", "Karve", Norse, "A broad, short longship for the coast, for people as well as goods", new ShipRecipe
        {
            Name = "Karve", Length = 13, Beam = 3.8f, Draft = 0.6f, Freeboard = 0.85f, Keel = 0.16f, SheerBow = 1.05f, SheerStern = 1, RockerBow = 0.8f, RockerStern = 0.8f, BowRake = 2.2f, BowCurve = 2.2f, SternRake = 2, Transom = 0, Fullness = 0.6f, Bilge = 0.45f,
            Deadrise = 0.3f, Flare = 0.4f, Strakes = 9, Thwarts = 0, Rig = Rig.Square, OarPairs = 5, Steering = Steering.SteeringOar, Figurehead = Figurehead.Curl, TriangleBudget = 12000,
        }),
        new("snekkja", "Snekkja", Norse, "Narrow and fast, with a dragon at the bow", new ShipRecipe
        {
            Name = "Snekkja", Length = 17.5f, Beam = 3.1f, Draft = 0.5f, Freeboard = 0.74f, Keel = 0.14f, SheerBow = 1.3f, SheerStern = 1.2f, RockerBow = 0.8f, RockerStern = 0.8f, BowRake = 2.9f, BowCurve = 2.1f, SternRake = 2.6f, Transom = 0, Fullness = 0.4f, Bilge = 0.3f,
            Deadrise = 0.35f, Flare = 0.5f, Strakes = 8, Thwarts = 0, Rig = Rig.Square, OarPairs = 6, Steering = Steering.SteeringOar, Shields = true, Figurehead = Figurehead.Dragon, TriangleBudget = 15000,
        }),
        new("longship", "Longship", Norse, "Rowed and sailed by a crew, with shields along the rail", new ShipRecipe
        {
            Name = "Longship", Length = 21, Beam = 4.7f, Draft = 0.72f, Freeboard = 0.92f, Keel = 0.18f, SheerBow = 1.35f, SheerStern = 1.2f, RockerBow = 0.8f, RockerStern = 0.8f, BowRake = 3, BowCurve = 2.1f, SternRake = 2.7f,
            Transom = 0, Fullness = 0.5f, Bilge = 0.35f, Deadrise = 0.35f, Flare = 0.45f, Strakes = 10, Thwarts = 0, Rig = Rig.Square, OarPairs = 9, Steering = Steering.SteeringOar, Shields = true, Figurehead = Figurehead.BySeed,
            TriangleBudget = 16000,
        }),
        new("knarr", "Knarr", Norse, "A broad Norse trader: more room, fewer oars", new ShipRecipe
        {
            Name = "Knarr", Length = 15.5f, Beam = 4.9f, Draft = 0.95f, Freeboard = 1.15f, Keel = 0.18f, SheerBow = 1.05f, SheerStern = 0.95f, RockerBow = 0.75f, RockerStern = 0.75f, BowRake = 2.5f, BowCurve = 2, SternRake = 2.2f,
            Transom = 0, Fullness = 0.75f, Bilge = 0.55f, Deadrise = 0.3f, Flare = 0.3f, Strakes = 10, Thwarts = 0, Rig = Rig.Square, OarPairs = 2, Steering = Steering.SteeringOar, Figurehead = Figurehead.Curl, TriangleBudget = 13000,
        }),
        new("gondola", "Gondola", Astern, "Long and narrow, rowed by one person standing at the stern", new ShipRecipe
        {
            Name = "Gondola", Length = 10.8f, Beam = 1.6f, Draft = 0.22f, Freeboard = 0.46f, Keel = 0.03f, SheerBow = 1, SheerStern = 1.1f, RockerBow = 1.08f, RockerStern = 1.08f, BowRake = 1.5f, BowCurve = 2, SternRake = 1.6f, Transom = 0,
            Fullness = 0.35f, Bilge = 0.75f, Deadrise = 0.05f, Flare = 0.3f, Strakes = 7, Clinker = false, Thwarts = 2, OarPairs = 0, Steering = Steering.Sweep, Anchor = false, Figurehead = Figurehead.Ferro, Palette = "Tarred", HullColor = "#26252a", TrimColor = "#2f2b2c", TriangleBudget = 8000,
        }),
        new("sampan", "Sampan", Astern, "Flat-bottomed with a wide raised stern and a roof to live under", new ShipRecipe
        {
            Name = "Sampan", Hull = HullKind.FlatBottom, Length = 6.8f, Beam = 1.9f, Draft = 0.2f, Freeboard = 0.42f, Keel = 0.03f, SheerBow = 0.36f, SheerStern = 0.5f, RockerBow = 1.05f, RockerStern = 1.05f, BowRake = 1.3f, SternRake = 0.9f, Transom = 0.62f, BowWidth = 0.32f,
            Fullness = 0.75f, Deadrise = 0, Flare = 0.45f, Strakes = 6, Clinker = false, Thwarts = 0, OarPairs = 0, Anchor = false, Steering = Steering.Sweep, Awning = true, Palette = "Tarred", SailColor = "#b9935c", SailPattern = SailPattern.Plain, TriangleBudget = 6500,
        }),
        new("wasen", "Wasen", Astern, "A Japanese river boat of bare wood with a long raking bow", new ShipRecipe
        {
            Name = "Wasen", Hull = HullKind.FlatBottom, Length = 8.2f, Beam = 1.6f, Draft = 0.17f, Freeboard = 0.42f, Keel = 0.03f, SheerBow = 0.42f, SheerStern = 0.16f, RockerBow = 1.1f, RockerStern = 0.7f, BowRake = 2, BowCurve = 1, SternRake = 0.35f, Transom = 0.72f, Fullness = 0.6f,
            Deadrise = 0, Flare = 0.4f, Strakes = 4, Clinker = false, Thwarts = 2, OarPairs = 0, Anchor = false, Steering = Steering.Sweep, Palette = "Oiled oak", HullColor = "#c39a66", TrimColor = "#8a5f38", TriangleBudget = 5500,
        }),
        new("sailing-dinghy", "Sailing dinghy", UnderSail, "An open boat with a small gaff sail and a tiller", new ShipRecipe
        {
            Name = "Sailing dinghy", Length = 5.4f, Beam = 1.95f, Draft = 0.26f, Freeboard = 0.52f, Keel = 0.16f, SheerBow = 0.3f, SheerStern = 0.12f, Transom = 0.7f, Fullness = 0.5f, Strakes = 7,
            Rig = Rig.Gaff, Steering = Steering.Tiller, OarPairs = 0, MastHeight = 0.95f, TriangleBudget = 6000,
        }),
        new("fishing-boat", "Fishing boat", UnderSail, "A small sailing boat with nets, pots and the catch", new ShipRecipe
        {
            Name = "Fishing boat", Length = 8.2f, Beam = 2.9f, Draft = 0.5f, Freeboard = 0.78f, Keel = 0.22f, SheerBow = 0.55f, SheerStern = 0.2f, BowRake = 0.8f, BowCurve = 1.7f, SternRake = 0.3f, Transom = 0.62f, Fullness = 0.6f, Bilge = 0.55f,
            Deadrise = 0.3f, Strakes = 8, Thwarts = 2, Rig = Rig.Gaff, OarPairs = 0, Steering = Steering.Tiller, Load = Load.Fishing, TriangleBudget = 10000,
        }),
        new("fishing-smack", "Fishing smack", UnderSail, "A decked fishing ship with tan sails, for days at sea", new ShipRecipe
        {
            Name = "Fishing smack", Layout = Layout.Flat, Length = 13.5f, Beam = 4.1f, Draft = 1.05f, Freeboard = 1.2f, Keel = 0.45f, SheerBow = 0.85f, SheerStern = 0.35f, RockerBow = 0.6f, RockerStern = 0.9f, BowRake = 0.7f, BowCurve = 2.2f, SternRake = 0.7f, Transom = 0.55f, Fullness = 0.65f,
            Bilge = 0.5f, Deadrise = 0.45f, Flare = 0.12f, Strakes = 9, Clinker = false, Bulwark = 0.6f, Thwarts = 0, Rig = Rig.Gaff, OarPairs = 0, Steering = Steering.Tiller, Load = Load.Fishing, Palette = "Tarred", TriangleBudget = 14000,
        }),
        new("gunboat", "Gunboat", UnderSail, "Low and open, rowed or sailed, with a gun on the foredeck", new ShipRecipe
        {
            Name = "Gunboat", Layout = Layout.Flat, Length = 13.5f, Beam = 4, Draft = 0.6f, Freeboard = 0.95f, Keel = 0.2f, SheerBow = 0.3f, SheerStern = 0.25f, RockerBow = 0.7f, RockerStern = 0.8f, BowRake = 0.7f, BowCurve = 2, SternRake = 0.35f, Transom = 0.68f, Fullness = 0.65f,
            Bilge = 0.6f, Deadrise = 0.2f, Flare = 0.1f, Strakes = 8, Clinker = false, Bulwark = 0.6f, Thwarts = 0, Rig = Rig.Gaff, Headsails = 0, MastHeight = 0.85f, OarPairs = 6, Guns = 1, Steering = Steering.Tiller, Palette = "Lime white", HullColor = "#2f3a44", TrimColor = "#d8b45a", TriangleBudget = 14000,
        }),
        new("sloop", "Sloop", UnderSail, "One mast, a deck to walk on and a cabin to sleep in", new ShipRecipe
        {
            Name = "Sloop", Length = 13, Beam = 4.5f, Draft = 1.15f, Freeboard = 1.45f, Keel = 0.55f, SheerBow = 0.7f, SheerStern = 0.35f, RockerBow = 0.75f, RockerStern = 1.02f, BowRake = 1.5f, BowCurve = 1.6f, SternRake = 0.55f,
            Transom = 0.72f, Fullness = 0.6f, Bilge = 0.5f, Deadrise = 0.45f, Flare = 0.08f, Strakes = 9, Clinker = false, Layout = Layout.Cabin, Thwarts = 0, Rig = Rig.Gaff, OarPairs = 0, Steering = Steering.Wheel,
            TriangleBudget = 14000,
        }),
        new("cutter", "Cutter", UnderSail, "One tall mast, two jibs and a topsail: made to be fast", new ShipRecipe
        {
            Name = "Cutter", Length = 14, Beam = 4.3f, Draft = 1.35f, Freeboard = 1.45f, Keel = 0.6f, SheerBow = 0.6f, SheerStern = 0.3f, RockerBow = 0.7f, RockerStern = 0.95f, BowRake = 0.45f, BowCurve = 1.8f, SternRake = 1.1f, Transom = 0.6f, Fullness = 0.55f,
            Bilge = 0.42f, Deadrise = 0.55f, Flare = 0.06f, Strakes = 9, Clinker = false, Layout = Layout.Cabin, Thwarts = 0, Rig = Rig.Gaff, Headsails = 2, Topsails = true, MastHeight = 1.08f, OarPairs = 0, Steering = Steering.Wheel, TriangleBudget = 16000,
        }),
        new("yawl", "Yawl", UnderSail, "Like a cutter, with a very small second sail behind the helm", new ShipRecipe
        {
            Name = "Yawl", Length = 13.5f, Beam = 4.3f, Draft = 1.25f, Freeboard = 1.42f, Keel = 0.55f, SheerBow = 0.65f, SheerStern = 0.32f, RockerBow = 0.75f, RockerStern = 1, BowRake = 1.2f, BowCurve = 1.8f, SternRake = 1, Transom = 0.62f, Fullness = 0.58f,
            Bilge = 0.45f, Deadrise = 0.5f, Flare = 0.08f, Strakes = 9, Clinker = false, Layout = Layout.Cabin, Thwarts = 0, Rig = Rig.Gaff, SecondMast = SecondMast.Jigger, Headsails = 2, OarPairs = 0, Steering = Steering.Wheel, TriangleBudget = 16000,
        }),
        new("ketch", "Ketch", UnderSail, "The second mast is shorter and stands in the cockpit, ahead of the helm", new ShipRecipe
        {
            Name = "Ketch", Length = 17, Beam = 5, Draft = 1.4f, Freeboard = 1.6f, Keel = 0.6f, SheerBow = 0.9f, SheerStern = 0.45f, RockerBow = 0.75f, RockerStern = 0.95f, BowRake = 1.5f, BowCurve = 1.7f, SternRake = 0.8f, Transom = 0.66f, Fullness = 0.65f,
            Bilge = 0.52f, Deadrise = 0.42f, Flare = 0.08f, Strakes = 10, Clinker = false, Layout = Layout.Cabin, CabinLength = 0.27f, Thwarts = 0, Rig = Rig.Gaff, SecondMast = SecondMast.Mizzen, Headsails = 2, MastHeight = 0.95f, OarPairs = 0, Steering = Steering.Wheel, TriangleBudget = 18000,
        }),
        new("schooner", "Schooner", UnderSail, "Two tall masts, the taller one aft, and three jibs over a long bow", new ShipRecipe
        {
            Name = "Schooner", Length = 21, Beam = 5.4f, Draft = 1.6f, Freeboard = 1.6f, Keel = 0.7f, SheerBow = 0.95f, SheerStern = 0.4f, RockerBow = 0.8f, RockerStern = 0.95f, BowRake = 2.6f, BowCurve = 1.9f, SternRake = 1.6f, Transom = 0.58f, Fullness = 0.58f,
            Bilge = 0.45f, Deadrise = 0.5f, Flare = 0.08f, Strakes = 10, Clinker = false, Layout = Layout.Cabin, CabinLength = 0.24f, Thwarts = 0, Rig = Rig.Gaff, SecondMast = SecondMast.Foremast, Headsails = 3, Topsails = true, MastHeight = 0.86f, OarPairs = 0, Steering = Steering.Wheel,
            TriangleBudget = 20000,
        }),
        new("pinisi", "Pinisi", UnderSail, "A big trader from Sulawesi: two masts, seven sails and a high bow", new ShipRecipe
        {
            Name = "Pinisi", Length = 26, Beam = 7, Draft = 1.9f, Freeboard = 2, Keel = 0.5f, SheerBow = 2, SheerStern = 1.1f, RockerBow = 0.85f, RockerStern = 0.9f, BowRake = 4.4f, BowCurve = 1.4f, SternRake = 2, Transom = 0.68f, Fullness = 0.72f,
            Bilge = 0.55f, Deadrise = 0.35f, Flare = 0.12f, Strakes = 12, Clinker = false, Layout = Layout.Cabin, CabinLength = 0.27f, Thwarts = 0, Rig = Rig.Gaff, SecondMast = SecondMast.Foremast, Headsails = 3, Topsails = true, MastHeight = 0.74f, OarPairs = 0, Steering = Steering.Wheel, Capstan = true,
            Palette = "Lime white", TriangleBudget = 24000,
        }),
        new("lugger", "Lugger", OtherSails, "Tan sails that reach ahead of their masts. Quick to set, loved by fishermen and smugglers", new ShipRecipe
        {
            Name = "Lugger", Layout = Layout.Flat, Length = 12, Beam = 3.7f, Draft = 0.95f, Freeboard = 1.1f, Keel = 0.4f, SheerBow = 0.6f, SheerStern = 0.35f, RockerBow = 0.6f, RockerStern = 0.8f, BowRake = 0.35f, BowCurve = 1.8f, SternRake = 0.4f, Transom = 0.6f, Fullness = 0.62f,
            Bilge = 0.5f, Deadrise = 0.45f, Flare = 0.1f, Strakes = 8, Bulwark = 0.55f, Thwarts = 0, Rig = Rig.Lug, SecondMast = SecondMast.Mizzen, OarPairs = 0, Steering = Steering.Tiller, Load = Load.Fishing, Palette = "Tarred", TriangleBudget = 15000,
        }),
        new("felucca", "Felucca", OtherSails, "The sailing boat of the Nile, shallow and wide under one huge lateen sail", new ShipRecipe
        {
            Name = "Felucca", Layout = Layout.Flat, Length = 10.5f, Beam = 3.2f, Draft = 0.45f, Freeboard = 0.85f, Keel = 0.15f, SheerBow = 0.55f, SheerStern = 0.25f, RockerBow = 0.8f, RockerStern = 0.75f, BowRake = 1.2f, BowCurve = 1.8f, SternRake = 0.4f, Transom = 0.6f, Fullness = 0.6f,
            Bilge = 0.58f, Deadrise = 0.2f, Flare = 0.18f, Strakes = 8, Clinker = false, Bulwark = 0.5f, Thwarts = 0, Rig = Rig.Lateen, Headsails = 0, OarPairs = 0, Steering = Steering.Tiller, Palette = "Lime white", SailPattern = SailPattern.Plain, TriangleBudget = 11000,
        }),
        new("dhow", "Dhow", OtherSails, "A cargo boat of the Indian Ocean with a long raking bow and one settee sail", new ShipRecipe
        {
            Name = "Dhow", Layout = Layout.Flat, Length = 14, Beam = 4.2f, Draft = 0.95f, Freeboard = 1.2f, Keel = 0.3f, SheerBow = 0.95f, SheerStern = 0.6f, RockerBow = 0.85f, RockerStern = 0.75f, BowRake = 3.2f, BowCurve = 1.15f, SternRake = 0.6f, Transom = 0.55f, Fullness = 0.6f,
            Bilge = 0.5f, Deadrise = 0.4f, Flare = 0.12f, Strakes = 9, Clinker = false, Bulwark = 0.6f, Thwarts = 0, Rig = Rig.Settee, Headsails = 0, OarPairs = 0, Steering = Steering.Tiller, Load = Load.Cargo, Palette = "Oiled oak", SailPattern = SailPattern.Plain, TriangleBudget = 14000,
        }),
        new("sambuk", "Sambuk", OtherSails, "A pearl diver's dhow with a low curved bow, a high stern and two masts", new ShipRecipe
        {
            Name = "Sambuk", Layout = Layout.Flat, Length = 18, Beam = 4.8f, Draft = 1.15f, Freeboard = 1.35f, Keel = 0.35f, SheerBow = 0.8f, SheerStern = 1.3f, RockerBow = 0.9f, RockerStern = 0.8f, BowRake = 4.2f, BowCurve = 2.1f, SternRake = 1.3f, Transom = 0.6f, Fullness = 0.62f,
            Bilge = 0.52f, Deadrise = 0.38f, Flare = 0.12f, Strakes = 10, Clinker = false, Bulwark = 0.65f, Thwarts = 0, Rig = Rig.Settee, SecondMast = SecondMast.Mizzen, Headsails = 0, OarPairs = 0, Steering = Steering.Tiller, Palette = "Sea green", HullColor = "#8a5a34", SailPattern = SailPattern.Plain, TriangleBudget = 17000,
        }),
        new("baghlah", "Baghlah", OtherSails, "The largest of the dhows, a deep-sea trader with a cabin under a high stern", new ShipRecipe
        {
            Name = "Baghlah", Length = 24, Beam = 6.8f, Draft = 1.9f, Freeboard = 2, Keel = 0.4f, SheerBow = 1.2f, SheerStern = 1.6f, RockerBow = 0.9f, RockerStern = 0.8f, BowRake = 4.6f, BowCurve = 1.25f, SternRake = 1.6f, Transom = 0.72f, Fullness = 0.7f,
            Bilge = 0.55f, Deadrise = 0.35f, Flare = 0.1f, Strakes = 12, Clinker = false, Layout = Layout.Cabin, CabinLength = 0.25f, Bulwark = 0.55f, Thwarts = 0, Rig = Rig.Settee, SecondMast = SecondMast.Mizzen, Headsails = 0, OarPairs = 0, Steering = Steering.Wheel, Palette = "Oiled oak", HullColor = "#6d4527",
            TrimColor = "#2f6f73", SailPattern = SailPattern.Plain, TriangleBudget = 20000,
        }),
        new("junk", "Chinese junk", OtherSails, "Flat bow, high stern and battened sails that fold like a blind", new ShipRecipe
        {
            Name = "Chinese junk", Layout = Layout.Flat, Length = 18, Beam = 5.4f, Draft = 1.1f, Freeboard = 1.4f, Keel = 0.15f, SheerBow = 1.1f, SheerStern = 1.9f, RockerBow = 1, RockerStern = 0.95f, BowRake = 2.6f, BowCurve = 1.2f, SternRake = 1.3f, Transom = 0.68f, BowWidth = 0.42f, Fullness = 0.7f,
            Bilge = 0.62f, Deadrise = 0.12f, Flare = 0.1f, Strakes = 10, Clinker = false, Bulwark = 0.65f, Thwarts = 0, Rig = Rig.Junk, SecondMast = SecondMast.Foremast, Headsails = 0, OarPairs = 0, Steering = Steering.Tiller, Load = Load.Cargo, Palette = "Oiled oak", SailColor = "#b0603a", TrimColor = "#a8392a",
            SailPattern = SailPattern.Plain, TriangleBudget = 18000,
        }),
        new("pirate-ship", "Pirate ship", Big, "Hold, gun deck and main deck, the captain's cabin under the quarterdeck and the crew under the forecastle. Three masts with square sails, and guns behind ports", new ShipRecipe
        {
            Name = "Pirate ship", Layout = Layout.Decks, Length = 34, Beam = 9.2f, Draft = 3.3f, Freeboard = 4, Keel = 0.5f, SheerBow = 1.1f, SheerStern = 1.4f, RockerBow = 0.9f, RockerStern = 0.75f, BowRake = 4, BowCurve = 2.4f, SternRake = 1.4f, Transom = 0.68f,
            Fullness = 1, Bilge = 0.9f, Deadrise = 0.15f, Flare = 0, Strakes = 16, Clinker = false, Headroom = 2.05f, Bulwark = 1.1f, Thwarts = 0, OarPairs = 0, Steering = Steering.Wheel, Capstan = true, Load = Load.Cargo, Palette = "Tarred", SailColor = "#d9ccb0", TrimColor = "#6b4526", AccentColor = "#8e2a22",
            Rig = Rig.Square, Headsails = 3, SailBelly = 0.6f, SailPattern = SailPattern.Plain, Broadside = 7, Figurehead = Figurehead.Mermaid, Flag = Flag.JollyRoger, TriangleBudget = 80000,
        }),
    ];

    public static ShipPreset Get(string id) => All.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"There is no preset '{id}'. Available: {string.Join(", ", All.Select(p => p.Id))}.");
}
