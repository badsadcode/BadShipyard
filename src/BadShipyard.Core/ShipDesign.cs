using System.Numerics;

namespace BadShipyard.Core;

/// <summary>A floor to walk on. Its edges reach a little into the planking, so there is no gap along the side.</summary>
/// <param name="Height">Along the ship.</param>
/// <param name="Half">Half its width along the ship.</param>
public sealed record DeckArea(string Id, string Label, float Z0, float Z1, Func<float, float> Height, Func<float, float> Half, IReadOnlyList<Rect> Openings)
{
    /// <summary>The deck as cells between <paramref name="count"/> + 1 stations.</summary>
    public IEnumerable<Cell> Cells(int count)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Geo.Lerp(Z0, Z1, i / (float)count), b = Geo.Lerp(Z0, Z1, (i + 1) / (float)count);
            yield return new Cell(a, b, -Half(a), Half(a), -Half(b), Half(b));
        }
    }

    /// <summary>A floor in a room under the deck.</summary>
    public bool Below => Id is "sole" or "gundeck" or "hold";

    public IReadOnlyList<Hole> Holes => [.. Openings.Select(o => new Hole(o.MinZ, o.MaxZ, o.MinX, o.MaxX))];
}

/// <summary>A cockpit, stairs and a cabin with standing room under a raised roof. Every height follows from the headroom, so it always fits a person.</summary>
public sealed record CabinPlan
{
    public required float Sole { get; init; }
    /// <summary>Underside of the roof at its edges.</summary>
    public required float Roof { get; init; }
    public required float CockpitSole { get; init; }
    public required float CockpitAft { get; init; }
    /// <summary>The wall between cockpit and cabin, with the door in it.</summary>
    public required float Aft { get; init; }
    public required float Front { get; init; }
    /// <summary>The forward end of the cabin, under the foredeck.</summary>
    public required float Fore { get; init; }
    public required float Half { get; init; }
    public required int Risers { get; init; }
    public float CockpitHalf => 0.98f;
    public float WellHalf => 0.56f;
    public float DoorHalf => 0.39f;
    public float AisleHalf => 0.6f;
    public float Thick => 0.07f;
    /// <summary>Deeper than a person is wide, so nobody brushes against the step above the last one.</summary>
    public float Tread => 0.3f;
    public float Riser => (CockpitSole - Sole) / Risers;
    public float StairEnd => Aft + Thick + (Risers - 1) * Tread;
    /// <summary>The roof is open this far, so that nobody hits their head, not even a game character that is lifted a whole step before it moves.</summary>
    public float HatchEnd => StairEnd + 0.62f;
    public float RoofTop => Roof + Thick;
}

/// <summary>All decisions about one ship before any geometry: the seed's choices, the hull formula, floors and rooms.</summary>
public sealed class ShipDesign
{
    /// <summary>Room a person needs. Used for planning and for checking.</summary>
    public const float PersonHeight = 1.8f, PersonRadius = 0.25f, StepUp = 0.35f;

    public ShipRecipe Recipe { get; }
    /// <summary>The recipe after the seed had its say: no more "by seed", proportions moved.</summary>
    public ShipRecipe R { get; }
    public bool IsWreck => Recipe.Wreck != Wreck.None;
    public HullForm Form { get; }
    public Palette Colors { get; }
    public IReadOnlyList<DeckArea> Decks { get; }
    public CabinPlan? Cabin { get; }
    /// <summary>Decks, castles and rooms of a big ship.</summary>
    public TallPlan? Tall { get; }
    /// <summary>Whether a deck runs from stern to bow with rooms under it, and not only a floor.</summary>
    public bool Closed => Cabin is not null || Tall is not null;
    /// <summary>What could not be built as asked, in words for the user.</summary>
    public List<string> Notes { get; } = [];
    /// <summary>What stands on the stern of a big ship.</summary>
    public string ShipName => NameBoard.For(R);
    /// <summary>Where the widest part of the ship is.</summary>
    public float MidZ { get; }

    public ShipDesign(ShipRecipe recipe)
    {
        Recipe = recipe.Checked();
        R = Buildable(Proportioned(Resolve(Recipe)));
        // No wreck looks well kept; the slider goes from recent to ancient.
        if (IsWreck) R = R with { Wear = 0.5f + 0.5f * R.Wear };
        Colors = PickColors(R);
        Form = new HullForm(R);
        MidZ = Form.Point(0.5f, 0.6f).Z;
        if (R.Layout == Layout.Decks)
        {
            Tall = TallPlan.For(this, out string? why);
            if (Tall is null)
            {
                Notes.Add($"Not several decks: {why}. Built with one deck and a cabin.");
                R = R with { Layout = Layout.Cabin, Figurehead = Figurehead.None };
                Form = new HullForm(R);
            }
            else if (Tall.Ports.Count < R.Broadside) Notes.Add($"There is room for {Tall.Ports.Count} of {R.Broadside} guns on each side.");
        }
        if (R.Layout == Layout.Cabin)
        {
            Cabin = PlanCabin(out string? why);
            if (Cabin is null)
            {
                Notes.Add($"No cabin: {why}. Built as an open boat.");
                R = R with { Layout = Layout.Open, Thwarts = R.Length < 9 ? 3 : 0 };
            }
        }
        Decks = Tall is { } tall ? tall.Decks(this) : Cabin is { } cabin ? CabinDecks(cabin) : R.Hull == HullKind.Raft ? [RaftDeck()] : R.Layout == Layout.Covered ? [Cockpit()] : R.Layout == Layout.Flat ? [LevelDeck()] : OpenDecks();
        if (R.Steering == Steering.SteeringOar && Form.HasTransom || R.Steering is Steering.Tiller or Steering.Wheel && !Form.HasTransom)
        {
            var fits = Form.HasTransom ? Steering.Tiller : Steering.SteeringOar;
            Notes.Add(Form.HasTransom ? "A steering oar needs a pointed stern, so this ship has a rudder and tiller." : "A pointed stern has no place for a rudder yet, so this ship has a steering oar.");
            R = R with { Steering = fits };
        }
        if (R.Steering == Steering.Wheel && !Closed)
        {
            Notes.Add("A wheel needs a cockpit, so this open boat has a tiller.");
            R = R with { Steering = Steering.Tiller };
        }
    }

    /// <summary>The seed moves proportions a little and settles everything that was left to it.</summary>
    private static ShipRecipe Resolve(ShipRecipe r)
    {
        var size = Rng.For(r.Seed, "proportions");
        foreach (string key in new[] { "length", "beam", "freeboard", "sheerBow", "sheerStern", "bowRake", "bowCurve", "fullness", "bilge", "flare", "mastHeight" })
        {
            var p = ShipParameters.Numbers.First(x => x.Key == key);
            float reach = key is "length" or "beam" or "mastHeight" ? 0.07f : key is "freeboard" ? 0.05f : 0.3f;
            r = p.With(r, Math.Clamp(p.Get(r) * (1 + size.Signed() * reach * r.Variation), p.Min, p.Max));
        }
        var look = Rng.For(r.Seed, "decoration");
        int figure = look.Index(5), sail = look.Index(3);
        if (r.Figurehead == Figurehead.BySeed) r = r with { Figurehead = figure < 3 ? Figurehead.Dragon : Figurehead.Curl };
        if (r.SailPattern == SailPattern.BySeed) r = r with { SailPattern = r.Rig == Rig.Square ? (sail == 0 ? SailPattern.Halves : SailPattern.Stripes) : sail == 0 ? SailPattern.Stripes : SailPattern.Plain };
        if (r.Palette == "")
        {
            var fitting = Palette.All.Where(p => p.Decorated == (r.Rig == Rig.Square)).ToArray();
            r = r with { Palette = fitting[Rng.For(r.Seed, "palette").Index(fitting.Length)].Name };
        }
        return r;
    }

    /// <summary>Every setting has its own range, but not every combination is a ship.</summary>
    private ShipRecipe Proportioned(ShipRecipe r)
    {
        bool bowl = r.Hull == HullKind.Bowl;
        r = r with { Length = bowl ? MathF.Min(r.Length, 3) : MathF.Max(r.Length, 3) };
        var fit = r with
        {
            Beam = bowl ? Math.Clamp(r.Beam, r.Length * 0.75f, r.Length) : Math.Clamp(r.Beam, r.Length * 0.13f, MathF.Max(1, r.Length * 0.6f)), BowRake = MathF.Min(r.BowRake, r.Length * 0.28f), SternRake = MathF.Min(r.SternRake, r.Length * 0.22f),
        };
        fit = fit with { Draft = MathF.Min(r.Draft, fit.Beam * (bowl ? 0.25f : 0.6f)) };
        var changed = new[] { (r.Beam != fit.Beam, "width"), (r.Draft != fit.Draft, "depth in water"), (r.BowRake != fit.BowRake, "bow rake"), (r.SternRake != fit.SternRake, "stern rake") }.Where(c => c.Item1).Select(c => c.Item2).ToList();
        if (changed.Count > 0) Notes.Add($"Brought into proportion with the length: {string.Join(", ", changed)}.");
        return fit;
    }

    /// <summary>What a kind of hull cannot carry is left out, and the user is told.</summary>
    private ShipRecipe Buildable(ShipRecipe r)
    {
        if (r.Hull == HullKind.Raft)
        {
            if (r.Layout != Layout.Open || r.OarPairs > 0 || r.Shields || r.Anchor) Notes.Add("A raft is logs with a floor on them: no cabin, sides, oars, shields or anchor.");
            // The logs are as thick as the raft is deep, and trees have a limit.
            r = r with
            {
                Layout = Layout.Open, Thwarts = 0, OarPairs = 0, Shields = false, Anchor = false, Ramps = false, Clinker = false, Figurehead = Figurehead.None, Transom = 0.95f, BowWidth = 0.95f, SheerBow = 0, SheerStern = 0,
                RockerBow = 0, RockerStern = 0, BowRake = 0, SternRake = 0, Keel = 0.03f, Freeboard = MathF.Min(r.Freeboard, 0.2f), Draft = Math.Clamp(r.Draft, 0.15f, 0.4f), Beam = MathF.Max(r.Beam, 1.6f),
                Steering = r.Steering is Steering.None or Steering.Pole ? r.Steering : Steering.Sweep, Cable = false, Lifelines = false,
            };
        }
        if (r.Hull == HullKind.Bowl)
        {
            if (r.Layout != Layout.Open || r.Rig != Rig.None || r.Steering != Steering.None || r.Shields || r.Anchor || r.Load != Load.None || r.Awning) Notes.Add("A bowl carries one person with a paddle and nothing else.");
            r = r with
            {
                Cover = Cover.Hide, Layout = Layout.Open, Rig = Rig.None, Steering = Steering.None, Shields = false, Anchor = false, Load = Load.None, Awning = false, Ramps = false, Lifelines = false, Clinker = false, Figurehead = Figurehead.None,
                Transom = 0, BowWidth = 0, SheerBow = MathF.Min(r.SheerBow, 0.1f), SheerStern = MathF.Min(r.SheerStern, 0.1f), Freeboard = MathF.Min(r.Freeboard, 0.5f), Thwarts = Math.Min(r.Thwarts, 1), OarPairs = Math.Min(r.OarPairs, 1), Paddles = true,
            };
        }
        // Each material suits some shapes only.
        var cover = r.Hull switch { HullKind.Raft => r.Cover == Cover.Bamboo ? Cover.Bamboo : Cover.Planks, HullKind.Dugout => Cover.Planks, HullKind.FlatBottom when r.Cover == Cover.Reeds => Cover.Planks, _ => r.Cover == Cover.Bamboo ? Cover.Planks : r.Cover };
        if (cover != r.Cover && r.Hull != HullKind.Dugout) Notes.Add($"This hull cannot be made of {r.Cover.ToString().ToLowerInvariant()}, so it is made of {(r.Hull == HullKind.Raft ? "logs" : "planks")}.");
        if (cover != Cover.Planks && r.Layout == Layout.Cabin)
        {
            Notes.Add("A cabin needs a hull of planks, so this is an open boat.");
            r = r with { Layout = Layout.Open };
        }
        r = r with { Cover = cover, Clinker = r.Clinker && cover == Cover.Planks };
        if (r.Layout == Layout.Covered)
        {
            if (r.Length > 9 || r.Hull is HullKind.Dugout)
            {
                Notes.Add("Only a small boat can be closed over, so this one is open.");
                r = r with { Layout = Layout.Open };
            }
            else r = r with { Thwarts = 0, OarPairs = Math.Min(r.OarPairs, 1), Paddles = false, Rig = Rig.None, Steering = Steering.None, Shields = false, Awning = false, Load = Load.None, Anchor = false, Lifelines = false, Transom = 0, BowWidth = 0, Freeboard = MathF.Min(r.Freeboard, 0.3f), Draft = MathF.Min(r.Draft, 0.3f) };
        }
        if (r.Layout == Layout.Decks)
        {
            if (IsWreck || r.Hull != HullKind.Round || r.Cover != Cover.Planks)
            {
                Notes.Add(IsWreck ? "Wrecks have one deck so far." : "Several decks need a round hull of planks, so there is only one.");
                r = r with { Layout = IsWreck ? Layout.Flat : Layout.Cabin };
            }
            else
            {
                bool mermaid = r.Figurehead == Figurehead.Mermaid;
                if (r.Rig is not (Rig.None or Rig.Square)) Notes.Add("A ship with several decks carries square sails on three masts.");
                if (r.Guns > 0) Notes.Add("The guns of a ship with several decks stand behind ports: set the guns per side.");
                r = r with { Transom = MathF.Max(r.Transom, 0.5f), BowWidth = 0, Steering = Steering.Wheel, Thwarts = 0, OarPairs = 0, Paddles = false, Shields = false, Awning = false, Rig = r.Rig == Rig.None ? Rig.None : Rig.Square, SecondMast = SecondMast.None, Topsails = false, Guns = 0, Figurehead = mermaid ? Figurehead.Mermaid : Figurehead.None, Clinker = false, Bulwark = MathF.Max(r.Bulwark, 0.8f) };
            }
        }
        if (r.Figurehead == Figurehead.Mermaid && r.Layout != Layout.Decks)
        {
            Notes.Add("The mermaid needs the bow of a ship with several decks.");
            r = r with { Figurehead = Figurehead.None };
        }
        if (r.BowWidth > 0.05f && r.Figurehead != Figurehead.None) r = r with { Figurehead = Figurehead.None };
        if (r.Hull == HullKind.Dugout) r = r with { Clinker = false };
        if (r.Ramps && (r.Layout != Layout.Flat || r.BowWidth < 0.3f))
        {
            Notes.Add("Ramps need a level deck and a flat bow, so there are none.");
            r = r with { Ramps = false };
        }
        if (r.Cable && r.Layout != Layout.Flat)
        {
            Notes.Add("A cable needs a level deck, so there is none.");
            r = r with { Cable = false };
        }
        if (r.SecondMast != SecondMast.None && r.Rig != Rig.None && (r.Rig == Rig.Square || r.Length < 7))
        {
            Notes.Add(r.Rig == Rig.Square ? "Square sails come on one mast only so far." : "There is no room for a second mast on less than 7 metres.");
            r = r with { SecondMast = SecondMast.None };
        }
        if (r.Paddles && (r.Layout != Layout.Open || r.Thwarts == 0)) r = r with { Paddles = false };
        return r;
    }

    private static Palette PickColors(ShipRecipe r)
    {
        var p = Palette.Find(r.Palette)!;
        // Trunks are not painted unless someone asks for it, apart from the edge.
        if (r.Hull is HullKind.Dugout or HullKind.Raft) p = p with { Hull = p.Spar * 0.82f, Below = p.Spar * 0.5f, Inside = p.Spar * 0.92f, Trim = p.Spar * 0.68f };
        // Bare materials keep their own colours below the water too.
        p = r.Cover switch
        {
            Cover.Bark => p with { Hull = Geo.Color("#d2b186"), Below = Geo.Color("#a87f55"), Trim = Geo.Color("#9a6b3e"), Inside = Geo.Color("#c8955c"), Deck = Geo.Color("#c79a63") },
            Cover.Hide => p with { Hull = Geo.Color("#c4a274"), Below = Geo.Color("#a98658"), Trim = Geo.Color("#94703f"), Inside = Geo.Color("#b08c5e"), Deck = Geo.Color("#c09a68") },
            Cover.Reeds => p with { Hull = Geo.Color("#cdb064"), Below = Geo.Color("#98864a"), Trim = Geo.Color("#c2a358"), Inside = Geo.Color("#bfa258"), Deck = Geo.Color("#c9ae68") },
            Cover.Bamboo => p with { Hull = Geo.Color("#bda766"), Below = Geo.Color("#857a48"), Trim = Geo.Color("#a08a50"), Deck = Geo.Color("#c9b57a"), Spar = Geo.Color("#b19a5c") },
            _ => p,
        };
        if (r.Cover == Cover.Hide && r.HullColor != "") p = p with { Below = Geo.Color(r.HullColor) * 0.8f };
        Vector3 Own(string hex, Vector3 usual) => hex == "" ? usual : Geo.Color(hex);
        return Stain.Faded(p with { Hull = Own(r.HullColor, p.Hull), Trim = Own(r.TrimColor, p.Trim), Sail = Own(r.SailColor, p.Sail), Accent = Own(r.AccentColor, p.Accent) }, r.Wear);
    }

    /// <summary>How far one can go from <paramref name="z"/> before the room inside is narrower than <paramref name="half"/>.</summary>
    internal float Reach(float z, float direction, float y, float half)
    {
        float step = direction * R.Length / 400;
        // A flat bottom that rises towards the end would come through the floor.
        float under = Form.Corner > 0 ? MathF.Max(y - (R.Length < 9 ? 0.03f : 0.1f), -R.Draft + 0.02f) : y;
        while (MathF.Abs(z) < R.Length && Form.Inside(z + step, y) >= half && Form.Inside(z + step, under) >= half) z += step;
        return z;
    }

    internal float InWall(float z, float y) => MathF.Max(0, Form.HalfBreadth(z, y) - Form.Wall * 0.45f);

    // ---------------------------------------------------------------- open boats

    private List<DeckArea> OpenDecks()
    {
        float lowest = -R.Draft + Form.Wall + 0.05f, highest = MathF.Max(lowest, R.Freeboard - 0.38f);
        // Low enough for a good side, high enough for a wide floor.
        float floor = Geo.Bisect(lowest, highest, y => Form.Inside(MidZ, y) >= 0.36f * R.Beam);
        float half = R.Length < 9 ? 0.09f * R.Beam : R.Hull == HullKind.Dugout ? 0.3f : 0.42f;
        float aft = Reach(MidZ, -1, floor, half), fore = Reach(MidZ, 1, floor, half);
        var decks = new List<DeckArea> { new("floor", R.Length < 9 ? "Floorboards" : "Deck", aft, fore, _ => floor, z => InWall(z, floor), []) };
        if (R.Length < 9) return decks;
        // Raised platforms where the hull narrows, one step up.
        float raised = floor + 0.3f;
        float bow = Reach(fore, 1, raised, 0.3f), stern = Reach(aft, -1, raised, 0.3f);
        if (bow - fore > 0.5f) decks.Add(new("foredeck", "Foredeck", fore, bow, _ => raised, z => InWall(z, raised), []));
        if (aft - stern > 0.5f) decks.Add(new("afterdeck", "Afterdeck", stern, aft, _ => raised, z => InWall(z, raised), []));
        return decks;
    }

    /// <summary>The floor of a closed boat, under the hole in its deck.</summary>
    private DeckArea Cockpit()
    {
        float y = MathF.Max(-R.Draft + Form.Wall + 0.03f, Form.RailAt(MidZ) - ShipDesign.StepUp + 0.02f);
        return new("floor", "Cockpit", MidZ - 0.5f, MidZ + 0.5f, _ => y, z => MathF.Min(0.3f, InWall(z, y)), []);
    }

    /// <summary>Height of a level deck: under the rail, but above the bottom also where that rises to a flat end.</summary>
    private float LevelY
    {
        get
        {
            float low = -R.Draft + Form.Wall + 0.05f;
            if (Form.HasTransom) low = MathF.Max(low, Form.KeelY(0) + 0.1f);
            if (Form.HasFlatBow) low = MathF.Max(low, Form.KeelY(1) + 0.1f);
            return MathF.Max(low, R.Freeboard - R.Bulwark);
        }
    }

    private DeckArea LevelDeck()
    {
        float y = LevelY;
        // Up to a flat end, or as far as a pointed one leaves room to stand.
        float aft = Form.HasTransom ? Form.SternZ(y) + (Ramped(0) ? 0 : Form.Wall * 0.6f) : Reach(MidZ, -1, y, 0.25f), fore = Form.HasFlatBow ? Form.StemZ(y) - (Ramped(1) ? 0 : Form.Wall * 0.6f) : Reach(MidZ, 1, y, 0.25f);
        // In a hull as narrow as a kayak nobody can stand, but it still has a floor.
        if (fore - aft < 0.6f) (aft, fore) = (MidZ - 0.3f, MidZ + 0.3f);
        return new("floor", "Deck", aft, fore, _ => y, z => InWall(Math.Clamp(z, aft + 0.001f, fore - 0.001f), y), []);
    }

    /// <summary>How many logs a raft has, and how far their middles lie apart. Bamboo lies in two layers of thinner poles.</summary>
    public (int Count, float Apart) Logs { get { int n = Math.Max(4, Geo.Round(R.Beam / ((R.Draft + R.Freeboard) * (R.Cover == Cover.Bamboo ? 0.52f : 1.02f)))); return (n, R.Beam / n); } }

    private DeckArea RaftDeck()
    {
        // On bamboo one stands on the poles themselves.
        float y = R.Freeboard + (R.Cover == Cover.Bamboo ? 0 : RaftFeature.FloorHigh), half = R.Beam / 2 - 0.1f, z = R.Length * 0.41f;
        // A long one is timber on its way to the mill, with a floor only for the people at the oar.
        return new("floor", "Floor", -z, R.Length > 10 ? -0.06f * R.Length : z, _ => y, _ => half, []);
    }

    /// <summary>Whether a flat end, 0 for the stern and 1 for the bow, folds down.</summary>
    public bool Ramped(int end) => R.Ramps && (end == 1 ? Form.HasFlatBow : Form.HasTransom && R.Steering == Steering.None);

    /// <summary>How high the planking of a flat end goes.</summary>
    public float EndTop(int end) => Ramped(end) ? LevelY : Form.RailY(end);

    // ---------------------------------------------------------------- deck and cabin

    public float DeckY(float z) => Form.RailAt(z) - R.Bulwark;

    private CabinPlan? PlanCabin(out string? why)
    {
        why = null;
        float railAft = Form.SternZ(DeckY(-R.Length / 2 + 0.3f));
        float cockpitAft = railAft + Form.Wall + 0.35f + 0.045f * R.Length, aft = cockpitAft + MathF.Max(2.1f, 0.2f * R.Length);
        float front = aft + MathF.Max(3, R.CabinLength * R.Length), fore = front + 1;
        if (fore > R.Length / 2 - R.BowRake * 0.3f - 1.2f) { why = "the ship is too short for cockpit, cabin and foredeck"; return null; }

        float half = 1.3f;
        for (float z = aft; z <= front; z += 0.2f) half = MathF.Min(half, Form.Inside(z, DeckY(z)) - 0.58f);
        if (half < 0.85f) { why = "the ship is too narrow to walk past it"; return null; }

        // The sole lies as low as it can while there is still room for the aisle on it.
        float deckMin = MathF.Min(DeckY((aft + front) / 2), DeckY(aft)), sole = float.NegativeInfinity;
        for (float z = aft; z <= fore; z += 0.25f) sole = MathF.Max(sole, Geo.Bisect(-R.Draft + Form.Wall + 0.08f, deckMin, y => Form.Inside(z, y) >= 0.72f));
        float roof = sole + R.Headroom, trunk = roof - deckMin;
        if (trunk > 1.15f) { why = "the hull is too shallow to stand up in"; return null; }
        roof = MathF.Max(roof, MathF.Max(DeckY(front), deckMin) + 0.42f);

        float cockpit = MathF.Max(0.15f, MathF.Min(DeckY(cockpitAft), DeckY((cockpitAft + aft) / 2)) - 0.58f);
        var plan = new CabinPlan { Sole = sole, Roof = roof, CockpitSole = cockpit, CockpitAft = cockpitAft, Aft = aft, Front = front, Fore = fore, Half = half, Risers = Math.Max(1, (int)MathF.Ceiling((cockpit - sole) / 0.26f)) };
        if (plan.HatchEnd > front - 0.9f) { why = "there is no room for the stairs"; return null; }
        return plan;
    }

    private List<DeckArea> CabinDecks(CabinPlan c)
    {
        float middle = DeckY(MidZ), stern = Form.SternZ(DeckY(-R.Length / 2 + 0.2f)) + Form.Wall * 0.6f;
        float bow = MidZ;
        while (InWall(bow + 0.05f, DeckY(bow + 0.05f)) > 0.04f && bow < R.Length) bow += 0.05f;
        float cockpitHalf = CockpitHalf(c);
        return
        [
            new("deck", "Deck", stern, bow, DeckY, z => InWall(z, DeckY(z)), [Rect.Wide(cockpitHalf, c.CockpitAft, c.Aft), Rect.Wide(c.Half, c.Aft, c.Front)]),
            new("cockpit", "Cockpit", c.CockpitAft, c.Aft, _ => c.CockpitSole, _ => cockpitHalf, []),
            new("sole", "Cabin", c.Aft - 0.02f, c.Fore, _ => c.Sole, z => InWall(z, c.Sole), []),
        ];
    }

    /// <summary>The cockpit narrows where the stern does.</summary>
    public float CockpitHalf(CabinPlan c) => MathF.Min(c.CockpitHalf, Form.Inside(c.CockpitAft, DeckY(c.CockpitAft)) - 0.35f);

    // ---------------------------------------------------------------- shared by the features

    /// <summary>The highest floor a person could stand on at a place outdoors.</summary>
    public float FloorAt(float z)
    {
        if (Tall is { } t) return t.FloorAt(this, z);
        if (Cabin is not null) return DeckY(z);
        var deck = Decks.FirstOrDefault(d => z >= d.Z0 && z <= d.Z1);
        return deck?.Height(z) ?? Decks[0].Height(z);
    }

    /// <summary>Where a wheel stands: the floor, the place of the helmsman and the hub along the ship.</summary>
    public (float Floor, float Stand, float Hub) Helm => Tall is { } t ? (t.FloorAt(this, t.Aft - 2.2f), t.Aft - 2.4f, t.Aft - 1.88f) : (Cabin!.CockpitSole, Cabin.CockpitAft + 0.33f, Cabin.CockpitAft + 0.85f);

    /// <summary>The upper edge of the side, also where it is raised at the ends of a big ship.</summary>
    public float TopAt(float z) => Tall?.TopAt(this, z) ?? Form.RailAt(z);

    /// <summary>Rooms as boxes, for whoever lights them.</summary>
    public IEnumerable<(string Id, Vector3 Min, Vector3 Max)> Rooms
    {
        get
        {
            if (Cabin is { } c) yield return ("cabin", new(-9, c.Sole - 0.1f, c.Aft + 0.06f), new(9, c.Roof + 0.08f, c.Fore + 0.1f));
            if (Tall is not { } t) yield break;
            float High(Func<float, float> y, float a, float b) => MathF.Max(y(a), y(b));
            float Low(Func<float, float> y, float a, float b) => Enumerable.Range(0, 9).Min(i => y(Geo.Lerp(a, b, i / 8f)));
            float stern = -R.Length / 2, bow = R.Length / 2;
            yield return ("cabin", new(-9, Low(DeckY, stern, t.Aft) - 0.1f, stern - 1), new(9, High(DeckY, stern, t.Aft) + t.Rise - 0.03f, t.Aft - 0.05f));
            yield return ("forecastle", new(-9, Low(DeckY, t.Fore, bow) - 0.1f, t.Fore + 0.05f), new(9, High(DeckY, t.Fore, bow) + t.Rise - 0.03f, bow));
            yield return ("gundeck", new(-9, Low(z => t.GunDeckY(this, z), t.GunRoom.Z0, t.GunRoom.Z1) - 0.02f, t.GunRoom.Z0 - 0.1f), new(9, High(DeckY, t.GunRoom.Z0, t.GunRoom.Z1) - 0.03f, t.GunRoom.Z1 + 0.1f));
            yield return ("hold", new(-9, t.HoldY - 0.1f, t.Hold.Z0 - 0.1f), new(9, High(z => t.GunDeckY(this, z), t.Hold.Z0, t.Hold.Z1) - 0.03f, t.Hold.Z1 + 0.1f));
        }
    }

    /// <summary>Faded, and stained where the water comes and goes.</summary>
    public Vector3 Aged(Vector3 color, float y)
    {
        float w = R.Weathering, grey = color.X * 0.35f + color.Y * 0.5f + color.Z * 0.15f;
        color = Vector3.Lerp(color, new Vector3(grey, grey * 0.99f, grey * 0.95f) * 1.03f, 0.3f * w);
        float wet = Geo.Smooth(1 - MathF.Max(y - 0.02f, 0) / 0.3f);
        return Vector3.Lerp(color, color * new Vector3(0.62f, 0.74f, 0.60f), wet * w);
    }
}
