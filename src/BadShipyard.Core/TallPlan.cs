using System.Numerics;

namespace BadShipyard.Core;

/// <summary>A straight flight of stairs along the ship. All its steps are equally high.</summary>
/// <param name="Top">Where the upper deck ends and the first step begins.</param>
/// <param name="Way">The way down: 1 towards the bow, -1 towards the stern.</param>
public sealed record Flight(string Id, string Label, float X, float Half, float Top, int Way, float High, float Low)
{
    /// <summary>Deeper than a person is wide, so nobody brushes against the step above the last one.</summary>
    public const float Tread = 0.3f;
    public int Risers => Math.Max(1, (int)MathF.Ceiling((High - Low) / 0.26f));
    public float Riser => (High - Low) / Risers;
    public float Foot => Top + Way * (Risers - 1) * Tread;
    /// <summary>The opening in the deck above, long enough that nobody hits their head.</summary>
    public Rect Opening { get { float end = Foot + Way * 0.35f; return new(X - Half - 0.03f, MathF.Min(Top, end), X + Half + 0.03f, MathF.Max(Top, end)); } }

    public (Vector3 Min, Vector3 Max) Step(int i)
    {
        float top = High - (i + 1) * Riser, a = Top + Way * i * Tread, b = a + Way * (Tread + 0.02f);
        return (new(X - Half, top - 0.05f, MathF.Min(a, b)), new(X + Half, top, MathF.Max(a, b)));
    }
}

/// <summary>An opening in the side for a gun, the same on both sides, seen from the side as a rectangle.</summary>
/// <param name="Floor">Height of the gun deck there.</param>
/// <param name="Pivot">Where the gun turns: distance from the middle of the ship.</param>
public sealed record Port(float Z, float Floor, float Pivot)
{
    public const float Half = 0.39f, Sill = 0.28f, Head = 0.98f;
    public float Low => Floor + Sill;
    public float High => Floor + Head;
}

/// <summary>
/// A ship with a hold, a gun deck and a main deck, and with a raised deck over a room at each end: the captain's cabin aft, the crew's
/// quarters forward. Every height follows from the headroom; the hull has to be large enough for that.
/// </summary>
public sealed record TallPlan
{
    /// <summary>Thickness of a deck with its boards, without the beams.</summary>
    public const float Board = 0.08f;
    /// <summary>How far beams hang below the deck they carry.</summary>
    public const float Beams = 0.1f;
    /// <summary>Height of the side above the raised decks.</summary>
    public const float Breastwork = 0.95f;
    public const float DoorHalf = 0.42f, DoorHigh = 1.95f, Thick = 0.07f;

    /// <summary>From one deck to the next.</summary>
    public required float Rise { get; init; }
    /// <summary>The wall between waist and captain's cabin, and the one at the crew's quarters.</summary>
    public required float Aft { get; init; }
    public required float Fore { get; init; }
    public required (float Z0, float Z1) GunRoom { get; init; }
    public required (float Z0, float Z1) Hold { get; init; }
    public required float HoldY { get; init; }
    /// <summary>One opening above the other, for goods.</summary>
    public required Rect Hatch { get; init; }
    public required Flight ToGunDeck { get; init; }
    public required Flight ToHold { get; init; }
    /// <summary>From the waist up to both raised decks, on both sides.</summary>
    public required IReadOnlyList<Flight> Outdoors { get; init; }

    /// <summary>Gun ports, from aft.</summary>
    public required IReadOnlyList<Port> Ports { get; init; }
    /// <summary>The same as boxes through both sides, for cutting the planking.</summary>
    public IReadOnlyList<(Vector3 Min, Vector3 Max)> Holes => [.. new[] { 1, -1 }.SelectMany(side => Ports.Select(p => (new Vector3(side > 0 ? 0.5f : -99, p.Low, p.Z - Port.Half), new Vector3(side > 0 ? 99 : -0.5f, p.High, p.Z + Port.Half))))];

    /// <summary>The windows of the captain's cabin in the flat stern: heights and places across, from starboard.</summary>
    public IReadOnlyList<Hole> SternWindows(ShipDesign d)
    {
        float deck = d.DeckY(-d.R.Length / 2), low = deck + 0.62f, high = deck + Rise - 0.33f, half = d.Form.HalfBreadth(d.Form.SternZ(low) + 0.003f, low) - 0.42f;
        if (high - low < 0.5f || half < 0.5f) return [];
        int count = Math.Clamp((int)(half * 2 / 0.95f), 1, 7);
        float every = half * 2 / count;
        return [.. Enumerable.Range(0, count).Select(i => -half + (i + 0.5f) * every).Select(x => new Hole(low, high, x - every * 0.36f, x + every * 0.36f))];
    }
    /// <summary>The same as boxes, for cutting the stern.</summary>
    public IReadOnlyList<(Vector3 Min, Vector3 Max)> SternHoles(ShipDesign d) => [.. SternWindows(d).Select(w => (new Vector3(w.B0, w.A0, -99), new Vector3(w.B1, w.A1, Aft)))];

    /// <summary>Main mast between hatch and stairs, foremast just inside the forecastle, mizzen behind the helmsman.</summary>
    public (float Mizzen, float Main, float Fore) Masts(ShipDesign d) => (Aft - MathF.Max(3.3f, 0.115f * d.R.Length), (Hatch.MaxZ + ToGunDeck.Top) / 2, Fore + 1.2f);

    public bool Raised(float z) => z < Aft || z > Fore;
    public float FloorAt(ShipDesign d, float z) => d.DeckY(z) + (Raised(z) ? Rise : 0);
    public float TopAt(ShipDesign d, float z) => Raised(z) ? d.DeckY(z) + Rise + Breastwork : d.Form.RailAt(z);
    public float GunDeckY(ShipDesign d, float z) => d.DeckY(z) - Rise;

    /// <summary>A point on the outside of a raised end, port side.</summary>
    /// <param name="s">0 at its aft end, 1 at its forward end; the stern leans, so its place depends on the height.</param>
    /// <param name="up">Height above the main deck.</param>
    public Vector3 At(ShipDesign d, bool aft, float s, float up)
    {
        float z = aft ? Aft : Fore, y = 0;
        for (int i = 0; i < 6; i++)
        {
            y = d.DeckY(z) + up;
            z = aft ? Geo.Lerp(d.Form.SternZ(y), Aft, s) : Geo.Lerp(Fore, d.Form.StemZ(y), s);
        }
        // A hair inside the ends, where the ship still has its width.
        return new(d.Form.HalfBreadth(aft && s < 0.001f ? z + 0.002f : z, y), y, z);
    }

    public static TallPlan? For(ShipDesign d, out string? why)
    {
        var (r, form) = (d.R, d.Form);
        why = null;
        if (r.Length < 26) { why = "that needs 26 metres"; return null; }
        float rise = r.Headroom + Board + Beams + 0.02f, stern = form.SternZ(d.DeckY(-r.Length / 2 + 0.4f)), aft = stern + 0.23f * r.Length, fore = r.Length / 2 - 0.27f * r.Length;
        float Gun(float z) => d.DeckY(z) - rise;
        // As deep as the hull is wide enough, but not deeper than one can look up from.
        float bottom = -r.Draft + form.Wall + 0.1f, holdY = MathF.Max(Geo.Bisect(bottom, Gun(d.MidZ), y => form.Inside(d.MidZ, y) >= 0.27f * r.Beam), Gun(d.MidZ) - 2.7f);
        if (Gun(d.MidZ) - holdY < rise - 0.02f) { why = "the hull is not deep enough for a hold under a gun deck"; return null; }
        float holdAft = d.Reach(d.MidZ, -1, holdY, 0.95f), holdFore = d.Reach(d.MidZ, 1, holdY, 0.95f);
        // Where the gun deck is as wide as two people beside each other. It follows the curve of the main deck.
        float gunAft = d.MidZ, gunFore = d.MidZ;
        while (gunAft > stern + 1 && form.Inside(gunAft - 0.1f, Gun(gunAft - 0.1f)) > 1.2f) gunAft -= 0.1f;
        while (gunFore < r.Length / 2 && form.Inside(gunFore + 0.1f, Gun(gunFore + 0.1f)) > 1.2f) gunFore += 0.1f;

        // Stairs up at the four corners of the waist.
        const float half = 0.42f;
        var outdoors = new List<Flight>();
        foreach (int way in new[] { 1, -1 })
        {
            float top = way > 0 ? aft : fore, side = float.MaxValue;
            for (float z = 0; z <= 3; z += 0.25f) side = MathF.Min(side, MathF.Min(form.Inside(top + way * z, d.DeckY(top + way * z)), form.Inside(top, d.DeckY(top) + rise)));
            float x = side - 0.14f - half;
            if (x - half < DoorHalf + 0.35f) { why = "the ship is too narrow for stairs beside the doors"; return null; }
            foreach (int s in new[] { 1, -1 })
            {
                var flight = new Flight($"stairs_{(way > 0 ? "quarterdeck" : "forecastle")}_{(s > 0 ? "port" : "starboard")}", way > 0 ? "Stairs to the quarterdeck" : "Stairs to the forecastle", s * x, half, top, way, d.DeckY(top) + rise, d.DeckY(top + way * 2.4f));
                outdoors.Add(flight with { Low = d.DeckY(flight.Foot) });
            }
        }
        float waist = outdoors[0].Foot, end = outdoors[2].Foot;
        // From aft: the cargo hatch, room for the main mast, and the way down. All of it moves forward until the stairs to the hold,
        // which go down aft of the cargo hatch and away from the first, end where the hold is still wide.
        float size = MathF.Min(2.4f, 0.075f * r.Length);
        for (float shift = 0; ; shift += 0.1f)
        {
            float start = waist + 0.7f + shift, down = start + size + 0.08f * r.Length, next = start - 0.95f;
            var toGun = new Flight("stairs_gun_deck", "Way to the gun deck", 0, 0.45f, down, 1, d.DeckY(down), Gun(down + 2.2f));
            toGun = toGun with { Low = Gun(toGun.Foot) };
            if (toGun.Opening.MaxZ + 0.5f > end) { why = shift == 0 ? "the deck between the stairs is too short for the openings in it" : "the hold is too short"; return null; }
            var toHold = new Flight("stairs_hold", "Way to the hold", 0, 0.45f, next, -1, Gun(next), holdY);
            if (toHold.Foot - 1.1f < holdAft || gunAft > toHold.Foot - 0.8f) continue;
            if (holdFore - toGun.Top < 1 || gunFore < toGun.Foot + 1) { why = "the rooms below are too short"; return null; }
            return new TallPlan
            {
                Rise = rise, Aft = aft, Fore = fore, GunRoom = (gunAft, gunFore), Hold = (holdAft, holdFore), HoldY = holdY, Hatch = Rect.Wide(MathF.Min(0.72f, 0.13f * r.Beam), start, start + size),
                ToGunDeck = toGun, ToHold = toHold, Outdoors = outdoors, Ports = Broadside(d, rise, gunAft, gunFore),
            };
        }
    }

    /// <summary>
    /// Ports where a gun can stand behind them: its front wheels as near to the planking as they can turn, its muzzle well outside, and with room
    /// to run back for loading. The measurements of the gun are those of <see cref="BroadsideFeature"/>.
    /// </summary>
    private static IReadOnlyList<Port> Broadside(ShipDesign d, float rise, float aft, float fore)
    {
        const float apart = 2.35f;
        if (d.R.Broadside == 0) return [];
        Port? At(float z)
        {
            float floor = d.DeckY(z) - rise, pivot = float.MaxValue;
            foreach (float at in new[] { -0.42f, 0, 0.42f }) foreach (float up in new[] { 0.03f, 0.3f, 0.6f }) pivot = MathF.Min(pivot, d.Form.Inside(z + at, floor + up) - BroadsideFeature.Side);
            float skin = d.Form.HalfBreadth(z, floor + BroadsideFeature.Axis);
            return pivot < 2.3f || pivot + BroadsideFeature.Muzzle - skin < 0.25f || floor + Port.Sill < 0.6f || z - 1.1f < aft || z + 1.1f > fore ? null : new(z, floor, pivot);
        }
        float from = d.MidZ, to = d.MidZ;
        if (At(d.MidZ) is null) return [];
        while (At(from - 0.1f) is not null) from -= 0.1f;
        while (At(to + 0.1f) is not null) to += 0.1f;
        int count = Math.Min(d.R.Broadside, 1 + (int)((to - from) / apart));
        float every = count == 1 ? 0 : MathF.Min(3, (to - from) / (count - 1)), first = (from + to - every * (count - 1)) / 2;
        return [.. Enumerable.Range(0, count).Select(i => At(first + i * every)).OfType<Port>()];
    }

    public IReadOnlyList<DeckArea> Decks(ShipDesign d)
    {
        var form = d.Form;
        float Start(float up) => Enumerable.Range(0, 6).Aggregate(-d.R.Length / 2, (z, _) => form.SternZ(d.DeckY(z) + up)) + form.Wall * 0.6f;
        float End(float up)
        {
            float z = Fore;
            while (d.InWall(z + 0.05f, d.DeckY(z + 0.05f) + up) > 0.04f && z < d.R.Length) z += 0.05f;
            return z;
        }
        DeckArea Floor(string id, string label, float z0, float z1, Func<float, float> y, params Rect[] openings) => new(id, label, z0, z1, y, z => d.InWall(z, y(z)), openings);
        return
        [
            Floor("deck", "Main deck", Start(0), End(0), d.DeckY, Hatch, ToGunDeck.Opening),
            Floor("quarterdeck", "Quarterdeck", Start(Rise), Aft, z => d.DeckY(z) + Rise),
            Floor("forecastle", "Forecastle", Fore, End(Rise), z => d.DeckY(z) + Rise),
            Floor("gundeck", "Gun deck", GunRoom.Z0, GunRoom.Z1, z => GunDeckY(d, z), Hatch, ToHold.Opening),
            Floor("hold", "Hold", Hold.Z0, Hold.Z1, _ => HoldY),
        ];
    }
}
