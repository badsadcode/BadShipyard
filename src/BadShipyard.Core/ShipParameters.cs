namespace BadShipyard.Core;

/// <summary>A number in the recipe, described well enough for a slider and for the command line.</summary>
/// <param name="Shuffles">Whether "Surprise me" may change it.</param>
public sealed record NumberParameter(string Key, string Label, string Group, string Help, float Min, float Max, float Step, Func<ShipRecipe, float> Get, Func<ShipRecipe, float, ShipRecipe> With,
    Func<ShipRecipe, bool>? Applies = null, bool Shuffles = true);

/// <summary>A choice between a few names, or on and off.</summary>
public sealed record ChoiceParameter(string Key, string Label, string Group, string Help, (string Id, string Label)[] Options, Func<ShipRecipe, string> Get, Func<ShipRecipe, string, ShipRecipe> With, Func<ShipRecipe, bool>? Applies = null);

/// <summary>All settings in one table. The app builds its panel from it and the command line its --set, so a new setting needs only a new row.</summary>
public static class ShipParameters
{
    private static bool HasRig(ShipRecipe r) => r.Rig != Rig.None;
    private static bool HasJibs(ShipRecipe r) => r.Rig is Rig.Gaff or Rig.Lug or Rig.Sprit || r.Layout == Layout.Decks && HasRig(r);

    public static readonly NumberParameter[] Numbers =
    [
        new("length", "Length", "Size", "From stem to stern at the rail, in metres. Only a bowl can be shorter than 3", 1.4f, 45, 0.1f, r => r.Length, (r, v) => r with { Length = v }),
        new("beam", "Width", "Size", "At the widest place, in metres", 0.6f, 12, 0.05f, r => r.Beam, (r, v) => r with { Beam = v }),
        new("draft", "Depth in water", "Size", "Of the hull body below the waterline", 0.12f, 4.5f, 0.01f, r => r.Draft, (r, v) => r with { Draft = v }),
        new("freeboard", "Height of side", "Size", "From the water to the rail, amidships", 0.12f, 5, 0.01f, r => r.Freeboard, (r, v) => r with { Freeboard = v }),
        new("keel", "Keel", "Size", "How far the keel reaches below the hull", 0.03f, 1.2f, 0.01f, r => r.Keel, (r, v) => r with { Keel = v }),

        new("sheerBow", "Rise at bow", "Ends", "How much higher the rail is at the bow", 0, 2.5f, 0.01f, r => r.SheerBow, (r, v) => r with { SheerBow = v }),
        new("sheerStern", "Rise at stern", "Ends", "How much higher the rail is at the stern", 0, 2.5f, 0.01f, r => r.SheerStern, (r, v) => r with { SheerStern = v }),
        new("bowRake", "Bow rake", "Ends", "How far the bow reaches ahead of its foot", 0, 5, 0.05f, r => r.BowRake, (r, v) => r with { BowRake = v }),
        new("bowCurve", "Bow curve", "Ends", "1 is a straight stem, 2 and more a round one", 1, 3, 0.05f, r => r.BowCurve, (r, v) => r with { BowCurve = v }),
        new("sternRake", "Stern rake", "Ends", "How far the stern reaches behind its foot", 0, 5, 0.05f, r => r.SternRake, (r, v) => r with { SternRake = v }),
        new("transom", "Flat stern", "Ends", "Width of a flat stern; 0 gives a pointed one", 0, 0.95f, 0.01f, r => r.Transom, (r, v) => r with { Transom = v }, null, false),
        new("bowWidth", "Flat bow", "Ends", "Width of a flat bow; 0 gives a pointed one", 0, 0.95f, 0.01f, r => r.BowWidth, (r, v) => r with { BowWidth = v }, null, false),
        new("rockerBow", "Forefoot rise", "Ends", "How much the bottom rises towards the bow", 0, 1.1f, 0.01f, r => r.RockerBow, (r, v) => r with { RockerBow = v }),
        new("rockerStern", "Stern rise", "Ends", "How much the bottom rises towards the stern", 0, 1.1f, 0.01f, r => r.RockerStern, (r, v) => r with { RockerStern = v }),

        new("fullness", "Fullness", "Section", "Slim like a needle or full like a tub", 0, 1, 0.01f, r => r.Fullness, (r, v) => r with { Fullness = v }),
        new("bilge", "Bilge", "Section", "Soft or boxy turn from bottom to side", 0, 1, 0.01f, r => r.Bilge, (r, v) => r with { Bilge = v }),
        new("deadrise", "V bottom", "Section", "Flat or V-shaped bottom", 0, 1, 0.01f, r => r.Deadrise, (r, v) => r with { Deadrise = v }),
        new("flare", "Flare", "Section", "Sides that lean outwards", 0, 1, 0.01f, r => r.Flare, (r, v) => r with { Flare = v }),
        new("strakes", "Planks per side", "Section", "Rows of planks from keel to rail", 4, 16, 1, r => r.Strakes, (r, v) => r with { Strakes = Geo.Round(v) }),

        new("thwarts", "Benches", "On board", "Across an open boat, as many as fit", 0, 12, 1, r => r.Thwarts, (r, v) => r with { Thwarts = Geo.Round(v) }, r => r.Layout == Layout.Open && r.Hull != HullKind.Raft),
        new("bulwark", "Bulwark", "On board", "Height of the side above the deck", 0.15f, 1.2f, 0.01f, r => r.Bulwark, (r, v) => r with { Bulwark = v }, r => r.Layout is Layout.Cabin or Layout.Flat or Layout.Decks),
        new("headroom", "Headroom", "On board", "Standing height in the cabin and below deck", 1.9f, 2.6f, 0.01f, r => r.Headroom, (r, v) => r with { Headroom = v }, r => r.Layout is Layout.Cabin or Layout.Decks),
        new("cabinLength", "Cabin length", "On board", "Of the raised roof, as a share of the ship", 0.22f, 0.42f, 0.01f, r => r.CabinLength, (r, v) => r with { CabinLength = v }, r => r.Layout == Layout.Cabin),
        new("oarPairs", "Pairs of oars", "On board", "Or people with paddles. Limited by the room on board", 0, 16, 1, r => r.OarPairs, (r, v) => r with { OarPairs = Geo.Round(v) }, r => r.Layout is not (Layout.Cabin or Layout.Decks) && r.Hull != HullKind.Raft),

        new("guns", "Cannons", "On board", "On slides that turn, firing over the rail. As many as find a place with room for the crew", 0, 4, 1, r => r.Guns, (r, v) => r with { Guns = Geo.Round(v) }, r => r.Layout is not (Layout.Covered or Layout.Decks) && r.Hull is not (HullKind.Raft or HullKind.Bowl) && r.Wreck == Wreck.None, false),

        new("broadside", "Guns per side", "On board", "Behind ports along the gun deck, as many as fit", 0, 10, 1, r => r.Broadside, (r, v) => r with { Broadside = Geo.Round(v) }, r => r.Layout == Layout.Decks, false),

        new("headsails", "Jibs", "Rig", "Sails ahead of the foremost mast", 0, 3, 1, r => r.Headsails, (r, v) => r with { Headsails = Geo.Round(v) }, HasJibs, false),
        new("mastHeight", "Mast", "Rig", "Taller or shorter than usual for this length", 0.6f, 1.4f, 0.01f, r => r.MastHeight, (r, v) => r with { MastHeight = v }, HasRig),
        new("sailSize", "Sail", "Rig", "Larger or smaller than usual for this mast", 0.6f, 1.2f, 0.01f, r => r.SailSize, (r, v) => r with { SailSize = v }, HasRig),
        new("sailBelly", "Wind in sail", "Rig", "How far the sail bulges", 0, 1, 0.01f, r => r.SailBelly, (r, v) => r with { SailBelly = v }, HasRig),

        new("weathering", "Weathering", "Finish", "Faded planks and a green waterline", 0, 1, 0.01f, r => r.Weathering, (r, v) => r with { Weathering = v }),
        new("wear", "Wear", "Look", "From well kept to barely afloat: peeling paint, nailed-on boards, rust and torn sails", 0, 1, 0.01f, r => r.Wear, (r, v) => r with { Wear = v }, null, false),
        new("buried", "Buried", "Look", "How deep the wreck lies in the sand", 0, 1, 0.01f, r => r.Buried, (r, v) => r with { Buried = v }, r => r.Wreck != Wreck.None, false),
        new("variation", "Variation", "Finish", "How far each seed moves the proportions", 0, 1, 0.01f, r => r.Variation, (r, v) => r with { Variation = v }, null, false),
        new("triangleBudget", "Triangle budget", "Cost", "The most triangles for the closest level of detail", 1500, 100000, 100, r => r.TriangleBudget, (r, v) => r with { TriangleBudget = Geo.Round(v) }, null, false),
    ];

    public static readonly ChoiceParameter[] Choices =
    [
        Choice("hull", "Hull", "Build", "Planks on round frames, a flat bottom with hard corners, one hollowed trunk, logs tied together, or a round bowl", r => r.Hull, (r, v) => r with { Hull = v }),
        Choice("cover", "Made of", "Build", "Planks, bark or hide over thin ribs, bundles of reeds, or bamboo for a raft", r => r.Cover, (r, v) => r with { Cover = v }, r => r.Hull != HullKind.Dugout),
        Choice("layout", "Layout", "Build", "An open boat, a deck with a cabin below, one level deck, closed with a hole for one person, or several decks with a cargo hold and a captain's cabin. A cabin needs about 10 metres, several decks about 28", r => r.Layout, (r, v) => r with { Layout = v }),
        Choice("rig", "Rig", "Build", "Mast and sails. Lateen and settee hang from a long slanting yard, a junk sail has battens, a sprit sail is held up by a spar across it", r => r.Rig, (r, v) => r with { Rig = v }),
        Choice("secondMast", "Second mast", "Build", "Mizzen: behind the main mast. Jigger: a very small one at the stern. Foremast: ahead of the main mast. Needs 7 metres", r => r.SecondMast, (r, v) => r with { SecondMast = v }, r => r.Rig is not (Rig.None or Rig.Square) && r.Layout != Layout.Decks),
        Switch("topsails", "Topsails", "Build", "A small sail over each gaff", r => r.Topsails, (r, v) => r with { Topsails = v }, r => r.Rig == Rig.Gaff),
        Choice("steering", "Steering", "Build", "What the helmsman holds", r => r.Steering, (r, v) => r with { Steering = v }),
        Switch("paddles", "Paddles", "Build", "In the hands instead of oars on the rail. Needs benches", r => r.Paddles, (r, v) => r with { Paddles = v }, r => r.Layout == Layout.Open && r.Hull != HullKind.Raft),
        Switch("ramps", "Ramps", "Build", "Flat ends that fold down to drive or walk on", r => r.Ramps, (r, v) => r with { Ramps = v }, r => r.Layout == Layout.Flat),
        Switch("awning", "Awning", "Build", "A cloth roof on posts", r => r.Awning, (r, v) => r with { Awning = v }, r => r.Layout is not (Layout.Cabin or Layout.Decks)),
        Switch("cable", "Cable", "Build", "A rope from shore to shore over pulleys along the side, to pull the ferry across", r => r.Cable, (r, v) => r with { Cable = v }, r => r.Layout == Layout.Flat),
        Switch("lifelines", "Lifelines", "Build", "Loops of rope along the sides to hold on to", r => r.Lifelines, (r, v) => r with { Lifelines = v }, r => r.Hull != HullKind.Raft),
        Choice("load", "Load", "Build", "What stands on the floor, with a way left to walk", r => r.Load, (r, v) => r with { Load = v }, r => r.Layout != Layout.Cabin),
        Switch("clinker", "Lapped planks", "Build", "Clinker-built like Norse ships. Costs more triangles than flush planks", r => r.Clinker, (r, v) => r with { Clinker = v }),
        Switch("anchor", "Anchor", "Build", "Hangs at the bow", r => r.Anchor, (r, v) => r with { Anchor = v }),
        Switch("capstan", "Capstan", "Build", "Stands on deck instead of a windlass, and a crew walks around it to weigh the anchor. Needs a deck about 3 metres wide", r => r.Capstan, (r, v) => r with { Capstan = v }, r => r.Layout is Layout.Cabin or Layout.Flat or Layout.Decks),
        Switch("shields", "Shields", "Build", "Along the rail", r => r.Shields, (r, v) => r with { Shields = v }, r => r.Layout == Layout.Open),
        Choice("figurehead", "Figurehead", "Build", "On a pointed stem. Ferro is the iron comb of a gondola. The mermaid needs a ship with several decks", r => r.Figurehead, (r, v) => r with { Figurehead = v }),
        Choice("wreck", "Wreck", "Build", "Decoration for beaches and the sea floor: one still object that cannot float", r => r.Wreck, (r, v) => r with { Wreck = v }),
        Choice("look", "Style", "Look", "Stylized has painted planks and a normal map. Low poly has flat faces in plain colours", r => r.Look, (r, v) => r with { Look = v }),
        new("palette", "Colours", "Look", "A set of colours, or a different one with every seed", [("", "By seed"), .. Palette.All.Select(p => (p.Name, p.Name))], r => r.Palette, (r, v) => r with { Palette = v }),
        Choice("flag", "Flag", "Look", "What flies from the main mast", r => r.Flag, (r, v) => r with { Flag = v }, HasRig),
        Choice("sailPattern", "Sail pattern", "Look", "How the cloths are coloured", r => r.SailPattern, (r, v) => r with { SailPattern = v }, HasRig),
    ];

    public static readonly (string Key, string Label, Func<ShipRecipe, string> Get, Func<ShipRecipe, string, ShipRecipe> With)[] Colors =
    [
        ("hullColor", "Hull", r => r.HullColor, (r, v) => r with { HullColor = v }),
        ("trimColor", "Trim", r => r.TrimColor, (r, v) => r with { TrimColor = v }),
        ("sailColor", "Sail", r => r.SailColor, (r, v) => r with { SailColor = v }),
        ("accentColor", "Accent", r => r.AccentColor, (r, v) => r with { AccentColor = v }),
    ];

    public static IEnumerable<string> Keys => Numbers.Select(p => p.Key).Concat(Choices.Select(p => p.Key)).Concat(Colors.Select(p => p.Key)).Append("name");

    /// <summary>Sets one value from text, as the command line does.</summary>
    public static ShipRecipe Set(ShipRecipe recipe, string key, string value)
    {
        bool Is(string name) => name.Equals(key, StringComparison.OrdinalIgnoreCase);
        if (Is("name")) return recipe with { Name = value };
        if (Numbers.FirstOrDefault(p => Is(p.Key)) is { } number)
        {
            if (!float.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out float v)) throw new FormatException($"{number.Key} needs a number, not '{value}'.");
            if (v < number.Min || v > number.Max) throw new FormatException(FormattableString.Invariant($"{number.Key} goes from {number.Min} to {number.Max}."));
            return number.With(recipe, v);
        }
        if (Choices.FirstOrDefault(p => Is(p.Key)) is { } choice)
        {
            var option = choice.Options.FirstOrDefault(o => o.Id.Equals(value, StringComparison.OrdinalIgnoreCase));
            return option.Label is null ? throw new FormatException($"{choice.Key} is one of: {string.Join(", ", choice.Options.Select(o => o.Id == "" ? "\"\"" : o.Id))}.") : choice.With(recipe, option.Id);
        }
        var color = Colors.FirstOrDefault(p => Is(p.Key));
        if (color.Key is null) throw new FormatException($"There is no setting '{key}'. Available: {string.Join(", ", Keys)}.");
        if (value != "") Geo.Color(value);
        return color.With(recipe, value);
    }

    private static ChoiceParameter Choice<T>(string key, string label, string group, string help, Func<ShipRecipe, T> get, Func<ShipRecipe, T, ShipRecipe> with, Func<ShipRecipe, bool>? applies = null) where T : struct, Enum =>
        new(key, label, group, help, [.. Enum.GetValues<T>().Select(v => (v.ToString(), Words(v.ToString())))], r => get(r).ToString(), (r, id) => with(r, Enum.Parse<T>(id)), applies);

    private static ChoiceParameter Switch(string key, string label, string group, string help, Func<ShipRecipe, bool> get, Func<ShipRecipe, bool, ShipRecipe> with, Func<ShipRecipe, bool>? applies = null) =>
        new(key, label, group, help, [("false", "Off"), ("true", "On")], r => get(r) ? "true" : "false", (r, id) => with(r, id == "true"), applies);

    private static string Words(string name) => string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : c.ToString()));
}
