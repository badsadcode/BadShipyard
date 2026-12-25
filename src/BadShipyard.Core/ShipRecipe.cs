using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BadShipyard.Core;

/// <summary>How the body is made: planks on round frames, a flat bottom with hard corners, one hollowed trunk, logs tied together, or a round bowl.</summary>
public enum HullKind { Round, FlatBottom, Dugout, Raft, Bowl }
/// <summary>What the body is made of. Bark and hide are stretched over thin ribs, reeds are tied into bundles; bamboo is for rafts.</summary>
public enum Cover { Planks, Bark, Hide, Reeds, Bamboo }
/// <summary>What is above the bottom boards: nothing, a deck with a cabin under it, one level deck from end to end, a closed skin with a hole for one person,
/// or several decks: a hold, a gun deck, the main deck, and raised decks with rooms under them at both ends.</summary>
public enum Layout { Open, Cabin, Flat, Covered, Decks }
/// <summary>The shape of the sails on every mast.</summary>
public enum Rig { None, Square, Gaff, Lateen, Settee, Lug, Junk, Sprit }
/// <summary>A smaller mast behind the main one, a very small one at the stern, or one ahead of the main mast.</summary>
public enum SecondMast { None, Mizzen, Jigger, Foremast }
/// <summary>What moves or steers the ship from the stern. A pole does both, where the water is shallow.</summary>
public enum Steering { None, Tiller, Wheel, SteeringOar, Sweep, Pole }
public enum Figurehead { BySeed, None, Curl, Dragon, Ferro, Mermaid }
/// <summary>Things that stand on the floor.</summary>
public enum Load { None, Cargo, Fishing }
/// <summary>What flies from the main mast.</summary>
public enum Flag { Pennant, JollyRoger }
public enum SailPattern { BySeed, Plain, Stripes, Halves }
/// <summary>Not a ship to sail but one still object: whole and on its side, in two parts, or little more than ribs.</summary>
public enum Wreck { None, Stranded, Broken, Skeleton }
public enum Look { Stylized, LowPoly }

/// <summary>Everything that decides what a ship looks like. The same recipe always gives the same ship. Lengths are in metres.</summary>
public sealed record ShipRecipe
{
    public int Version { get; init; } = 1;
    public string Name { get; init; } = "Rowboat";
    public ulong Seed { get; init; } = 1;
    /// <summary>How far the seed may move the proportions, 0 to 1.</summary>
    public float Variation { get; init; } = 0.5f;

    // Hull
    public HullKind Hull { get; init; }
    public Cover Cover { get; init; }
    public float Length { get; init; } = 4.4f;
    public float Beam { get; init; } = 1.55f;
    /// <summary>Depth of the hull body under water, without the keel.</summary>
    public float Draft { get; init; } = 0.2f;
    /// <summary>Height of the rail above water in the middle of the ship.</summary>
    public float Freeboard { get; init; } = 0.42f;
    public float Keel { get; init; } = 0.07f;
    public float SheerBow { get; init; } = 0.28f;
    public float SheerStern { get; init; } = 0.12f;
    public float RockerBow { get; init; } = 0.8f;
    public float RockerStern { get; init; } = 0.7f;
    public float BowRake { get; init; } = 0.55f;
    public float BowCurve { get; init; } = 1.6f;
    public float SternRake { get; init; } = 0.18f;
    /// <summary>Width of a flat stern as a share of the beam; 0 gives a stern as sharp as the bow.</summary>
    public float Transom { get; init; } = 0.68f;
    /// <summary>Width of a flat bow, like <see cref="Transom"/>.</summary>
    public float BowWidth { get; init; }
    public float Fullness { get; init; } = 0.45f;
    public float Bilge { get; init; } = 0.45f;
    public float Deadrise { get; init; } = 0.25f;
    public float Flare { get; init; } = 0.35f;
    public int Strakes { get; init; } = 6;
    /// <summary>Planks overlap like on a Viking ship instead of lying flush.</summary>
    public bool Clinker { get; init; } = true;

    // Arrangement
    public Layout Layout { get; init; } = Layout.Open;
    public int Thwarts { get; init; } = 3;
    public float Bulwark { get; init; } = 0.4f;
    public float Headroom { get; init; } = 2;
    /// <summary>Length of the raised cabin roof as a share of the ship.</summary>
    public float CabinLength { get; init; } = 0.3f;

    /// <summary>Flat ends that fold down, on a level deck.</summary>
    public bool Ramps { get; init; }
    public bool Awning { get; init; }
    public Load Load { get; init; }
    /// <summary>A rope from shore to shore over pulleys along the side, on a level deck.</summary>
    public bool Cable { get; init; }
    /// <summary>Loops of rope along the sides for people in the water.</summary>
    public bool Lifelines { get; init; }

    // Rig and gear
    public Rig Rig { get; init; } = Rig.None;
    public SecondMast SecondMast { get; init; }
    /// <summary>Jibs ahead of the foremost mast.</summary>
    public int Headsails { get; init; } = 1;
    /// <summary>A small sail over each gaff.</summary>
    public bool Topsails { get; init; }
    public float MastHeight { get; init; } = 1;
    public float SailSize { get; init; } = 1;
    public float SailBelly { get; init; } = 0.5f;
    public int OarPairs { get; init; } = 1;
    /// <summary>Paddles held in the hands, one for each bench. <see cref="OarPairs"/> then counts the people.</summary>
    public bool Paddles { get; init; }
    public Steering Steering { get; init; } = Steering.None;
    public bool Anchor { get; init; } = true;
    /// <summary>A crew walks around it to weigh the anchor. Needs a wide deck.</summary>
    public bool Capstan { get; init; }
    /// <summary>Guns that turn on a pivot and fire over the rail, as many as find a place.</summary>
    public int Guns { get; init; }
    /// <summary>Guns behind ports along each side of a gun deck.</summary>
    public int Broadside { get; init; }
    public Flag Flag { get; init; }
    public bool Shields { get; init; }
    public Figurehead Figurehead { get; init; } = Figurehead.None;

    // Look
    public Look Look { get; init; } = Look.Stylized;
    /// <summary>Name of a <see cref="Palette"/>, or empty to let the seed choose.</summary>
    public string Palette { get; init; } = "";
    public SailPattern SailPattern { get; init; } = SailPattern.BySeed;
    /// <summary>Own colours like "#7a3b2e"; empty means the palette's.</summary>
    public string HullColor { get; init; } = "";
    public string TrimColor { get; init; } = "";
    public string SailColor { get; init; } = "";
    public string AccentColor { get; init; } = "";
    public float Weathering { get; init; } = 0.35f;
    /// <summary>0 is well kept, 1 barely afloat.</summary>
    public float Wear { get; init; }
    public Wreck Wreck { get; init; }
    /// <summary>How deep a wreck lies in the sand, 0 to 1.</summary>
    public float Buried { get; init; } = 0.3f;

    // Cost
    /// <summary>The most triangles the closest level of detail may have, all parts together.</summary>
    public int TriangleBudget { get; init; } = 12000;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static ShipRecipe FromJson(string json)
    {
        ShipRecipe recipe;
        try { recipe = JsonSerializer.Deserialize<ShipRecipe>(json, Json) ?? throw new FormatException("The recipe is empty."); }
        catch (JsonException e) { throw new FormatException($"This is not a BadShipyard recipe: {e.Message}", e); }
        if (recipe.Version > 1) throw new FormatException($"This recipe was made by a newer BadShipyard (version {recipe.Version}).");
        return recipe.Checked();
    }

    /// <summary>Numbers brought into their ranges, colours and names checked.</summary>
    public ShipRecipe Checked()
    {
        var r = this;
        foreach (var p in ShipParameters.Numbers)
        {
            float v = p.Get(r);
            if (!float.IsFinite(v)) throw new FormatException($"{p.Key} is not a number.");
            if (v < p.Min || v > p.Max) r = p.With(r, Math.Clamp(v, p.Min, p.Max));
        }
        foreach (string hex in new[] { r.HullColor, r.TrimColor, r.SailColor, r.AccentColor }) if (hex != "") Geo.Color(hex);
        if (r.Palette != "" && Core.Palette.Find(r.Palette) is null) throw new FormatException($"There is no palette '{r.Palette}'. Available: {string.Join(", ", Core.Palette.All.Select(p => p.Name))}.");
        return r;
    }
}

/// <summary>Colours of one ship, sRGB 0 to 1.</summary>
/// <param name="Decorated">Shown on ships with a square sail and shields when the seed chooses.</param>
public sealed record Palette(string Name, bool Decorated, Vector3 Hull, Vector3 Below, Vector3 Trim, Vector3 Deck, Vector3 Inside, Vector3 Spar, Vector3 Sail, Vector3 Accent, Vector3 Second)
{
    public static readonly Vector3 Iron = Geo.Color("#4a4d50"), Hemp = Geo.Color("#b89b6a"), Brass = Geo.Color("#c79a45");

    private static Palette Of(string name, bool decorated, string hull, string below, string trim, string deck, string inside, string spar, string sail, string accent, string second) =>
        new(name, decorated, Geo.Color(hull), Geo.Color(below), Geo.Color(trim), Geo.Color(deck), Geo.Color(inside), Geo.Color(spar), Geo.Color(sail), Geo.Color(accent), Geo.Color(second));

    public static readonly Palette[] All =
    [
        Of("Oiled oak", false, "#a8713f", "#6b3f2a", "#6a4328", "#c39a68", "#b98a58", "#c08d50", "#efe5cd", "#a83a2a", "#e7d9b0"),
        Of("Harbour blue", false, "#3f6f8c", "#7a2f27", "#e6dcc4", "#c7a676", "#d8c7a0", "#c79757", "#f2ead6", "#e0b040", "#f0e6cc"),
        Of("Sea green", false, "#3f7a68", "#3a3230", "#d9b45c", "#c4a070", "#cbb68c", "#b9854a", "#ecdcb8", "#c8472f", "#f0e4c4"),
        Of("Tarred", false, "#4a3a30", "#2f2723", "#c2803e", "#b88f60", "#a77c50", "#b5814a", "#b5573a", "#d9a441", "#e8d8b4"),
        Of("Lime white", false, "#e6dfcd", "#7d3428", "#3f5f78", "#c9a878", "#d6c3a0", "#bd8a4e", "#f4eedf", "#3f6f8c", "#e8e0cc"),
        Of("Raven", true, "#6a4a34", "#3f2d24", "#4a3024", "#b58c5e", "#94704a", "#b07f4a", "#e6d8b8", "#8f2a22", "#e2b84c"),
        Of("Amber", true, "#9a6a3c", "#553826", "#6c4428", "#c49c68", "#a87e52", "#bb8a52", "#f0e2c0", "#c07a24", "#2f5a6c"),
        Of("Fjord", true, "#7d5c42", "#46362c", "#523a2a", "#bd9868", "#9d7850", "#b48650", "#e4dcc6", "#2f5f78", "#e6c060"),
        Of("Iron", true, "#57473c", "#352c28", "#3a2c26", "#ad8a60", "#8a6a4a", "#a67a4a", "#cfc3a8", "#4b5a4c", "#b8442e"),
    ];

    public static Palette? Find(string name) => All.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
