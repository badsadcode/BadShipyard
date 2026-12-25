using System.Numerics;

namespace BadShipyard.Core;

/// <summary>
/// The shape of a hull as a formula: any point of the skin from a station t (0 stern, 1 bow) and a girth u (0 keel, 1 rail).
/// Fore-and-aft position depends only on t and the height, so "how wide is the ship at this place and height" has a direct answer.
/// Decks, bulkheads, buoyancy and the water cut-out all use that answer, which is why they fit the planking.
/// Port side only; starboard is its mirror image.
/// </summary>
public sealed class HullForm
{
    private readonly ShipRecipe _r;
    /// <summary>The girth where bottom and side of a flat-bottomed hull meet.</summary>
    private const float Bend = 0.5f;
    /// <summary>How far the raised sides of a big ship lean in with every metre above the rail, as a share of the width.</summary>
    private float Lean => _r.Layout == Layout.Decks ? 0.05f : 0;
    private readonly float _half, _keelBow, _keelStern, _railBow, _railStern;

    public HullForm(ShipRecipe recipe)
    {
        _r = recipe;
        _half = recipe.Beam / 2;
        _keelBow = KeelY(1); _keelStern = KeelY(0); _railBow = RailY(1); _railStern = RailY(0);
        // Bundles of reeds are as thick as an arm is long; skin and bark need no more than their ribs.
        Wall = recipe.Cover switch { Cover.Reeds => Math.Clamp(recipe.Beam * 0.11f, 0.08f, 0.3f), Cover.Bark or Cover.Hide => Math.Clamp(0.016f + recipe.Length * 0.003f, 0.02f, 0.06f), _ => Math.Clamp(0.022f + recipe.Length * 0.0055f, 0.035f, 0.13f) };
    }

    /// <summary>Thickness of the planking with its frames.</summary>
    public float Wall { get; }
    public float Length => _r.Length;
    public bool HasTransom => _r.Transom > 0.05f;
    public bool HasFlatBow => _r.BowWidth > 0.05f;
    /// <summary>The girth of the hard corner between bottom and side, or 0 if the hull is round.</summary>
    public float Corner => _r.Hull == HullKind.FlatBottom ? Bend : 0;
    private bool Box => _r.Hull == HullKind.Raft;
    /// <summary>Round seen from above.</summary>
    public bool Bowl => _r.Hull == HullKind.Bowl;

    /// <summary>Height of the rail, the upper edge of the hull.</summary>
    public float RailY(float t)
    {
        float s = 2 * t - 1;
        return _r.Freeboard + (s > 0 ? _r.SheerBow : _r.SheerStern) * MathF.Pow(MathF.Abs(s), 2.5f);
    }

    /// <summary>Height of the bottom of the hull along the middle, without the keel that hangs under it.</summary>
    public float KeelY(float t)
    {
        float s = 2 * t - 1;
        if (Bowl) return -_r.Draft;
        return -_r.Draft * (1 - (s > 0 ? _r.RockerBow : _r.RockerStern) * MathF.Pow(MathF.Abs(s), 2.8f));
    }

    /// <summary>A bowl has the same outline at every height, only smaller, so it is as round along the ship as it is across.</summary>
    private float Round(float y)
    {
        float h = Geo.Clamp01((y + _r.Draft) / (_r.Freeboard + _r.Draft));
        var (p1, p2) = Section(0.5f);
        float u = h >= 1 ? 1 : Geo.Bisect(0, 1, v => Bezier(p1.Y, p2.Y, v) >= h);
        return _r.Length / 2 * MathF.Max(0.02f, Bezier(p1.X, p2.X, u));
    }

    public float StemZ(float y) => Bowl ? Round(y) : _r.Length / 2 - _r.BowRake * MathF.Pow(1 - Geo.Clamp01((y - _keelBow) / (_railBow - _keelBow)), HasFlatBow ? 1 : _r.BowCurve);

    public float SternZ(float y)
    {
        if (Bowl) return -Round(y);
        float h = (y - _keelStern) / (_railStern - _keelStern);
        // A transom is flat, and the rudder's straight axis goes on below it.
        return HasTransom ? -_r.Length / 2 + _r.SternRake * (1 - h) : -_r.Length / 2 + _r.SternRake * MathF.Pow(1 - Geo.Clamp01(h), _r.BowCurve);
    }

    private float Plan(float t)
    {
        float s = 2 * t - 1, n = 1.7f + 1.9f * _r.Fullness;
        if (Box) return 1;
        if (Bowl) return MathF.Sqrt(MathF.Max(0, 1 - s * s));
        return 1 - (s < 0 ? 1 - _r.Transom : 1 - _r.BowWidth) * MathF.Pow(MathF.Abs(s), n);
    }

    private (Vector2 P1, Vector2 P2) Section(float t)
    {
        float s = 2 * t - 1, w = MathF.Pow(MathF.Abs(s), 2.2f) * (1 - 0.55f * (s < 0 ? _r.Transom : _r.BowWidth));
        if (Bowl) w = 0;
        float reach = 0.5f + 0.45f * _r.Bilge;
        var p1 = Vector2.Lerp(new(reach, _r.Deadrise * 0.55f * reach), new(0.2f, 0.32f), w);
        var p2 = Vector2.Lerp(new(1.02f - _r.Flare * 0.4f, 0.5f - 0.28f * _r.Bilge), new(0.58f - _r.Flare * 0.1f, 0.74f), w);
        return (p1, p2 with { Y = MathF.Max(p2.Y, p1.Y + 0.05f) });
    }

    /// <summary>The hard corner as shares of the half width and of the height. It climbs towards a pointed end.</summary>
    private Vector2 Chine(float t)
    {
        if (Box) return new(1, 0.001f);
        float s = 2 * t - 1, w = MathF.Pow(MathF.Abs(s), 2.2f) * (1 - (s < 0 ? _r.Transom : _r.BowWidth));
        return Vector2.Lerp(new(1 - _r.Flare * 0.3f, 0.012f + _r.Deadrise * 0.35f), new(0.72f, 0.36f), w);
    }

    private static float Bent(float corner, float u) => u < Bend ? corner * u / Bend : corner + (1 - corner) * (u - Bend) / (1 - Bend);

    /// <summary>Shares of the half width and of the height at a girth.</summary>
    private Vector2 Across(float t, float u)
    {
        if (Corner > 0 || Box) { var c = Chine(t); return new(Bent(c.X, u), Bent(c.Y, u)); }
        var (p1, p2) = Section(t);
        return new(Bezier(p1.X, p2.X, u), Bezier(p1.Y, p2.Y, u));
    }

    private static float Bezier(float a, float b, float u) => u * (3 * (1 - u) * ((1 - u) * a + u * b) + u * u);

    public Vector3 Point(float t, float u)
    {
        var at = Across(t, u);
        float keel = KeelY(t), y = keel + (RailY(t) - keel) * at.Y;
        return new Vector3(MathF.Max(0, _half * Plan(t) * at.X), y, Along(t, y));
    }

    private float Along(float t, float y) => Geo.Lerp(SternZ(y), StemZ(y), t);

    /// <summary>The girth at which a station reaches a height.</summary>
    public float GirthAt(float t, float y)
    {
        float keel = KeelY(t), h = (y - keel) / (RailY(t) - keel);
        if (h <= 0) return 0;
        if (h >= 1) return 1;
        if (Corner > 0 || Box) { float c = Chine(t).Y; return h < c ? Bend * h / c : Bend + (1 - Bend) * (h - c) / (1 - c); }
        var (p1, p2) = Section(t);
        return Geo.Bisect(0, 1, u => Bezier(p1.Y, p2.Y, u) >= h);
    }

    public Vector3 PointAtHeight(float t, float y) => Point(t, GirthAt(t, y));

    public float StationAt(float z, float y) { float aft = SternZ(y); return (z - aft) / (StemZ(y) - aft); }

    /// <summary>Half the ship's width at a place and height, outside. Zero where there is no ship.</summary>
    public float HalfBreadth(float z, float y)
    {
        float t = StationAt(z, y);
        if (t is < 0 or > 1 || y < KeelY(t)) return 0;
        float over = y - RailY(t);
        return Point(t, GirthAt(t, y)).X * (over > 0 ? 1 - Lean * over : 1);
    }

    /// <summary>A point moved into the ship, straight across; in a bowl towards the middle.</summary>
    public Vector3 Inward(Vector3 p, float by) => Bowl ? new(p.X * MathF.Max(0, 1 - by / _half), p.Y, p.Z * MathF.Max(0, 1 - by * 2 / _r.Length)) : p with { X = MathF.Max(0, p.X - by) };

    /// <summary>Half the room between the planks.</summary>
    public float Inside(float z, float y) => MathF.Max(0, HalfBreadth(z, y) - Wall);

    /// <summary>Height of the rail at a place along the ship.</summary>
    public float RailAt(float z)
    {
        float y = _r.Freeboard;
        for (int i = 0; i < 12; i++) y = RailY(Geo.Clamp01(StationAt(z, y)));
        return y;
    }

    /// <summary>Outward from the port side.</summary>
    public Vector3 Normal(float t, float u)
    {
        t = Math.Clamp(t, 0.004f, 0.996f); u = Math.Clamp(u, 0.01f, 0.99f);
        return Geo.Safe(Vector3.Cross(Point(t, u + 0.01f) - Point(t, u - 0.01f), Point(t + 0.004f, u) - Point(t - 0.004f, u)), Vector3.UnitX);
    }

    /// <summary>Girths that cut the middle of the ship into equally wide strakes.</summary>
    public float[] StrakeEdges(int count)
    {
        if (Corner > 0)
        {
            // One edge has to run exactly along the corner.
            float under = Vector3.Distance(Point(0.5f, 0), Point(0.5f, Bend)), side = Vector3.Distance(Point(0.5f, Bend), Point(0.5f, 1));
            int bottom = Math.Clamp(Geo.Round(count * under / (under + side)), 1, count - 2);
            return [.. Enumerable.Range(0, count + 1).Select(k => k <= bottom ? Bend * k / bottom : Bend + (1 - Bend) * (k - bottom) / (count - bottom))];
        }
        const int steps = 128;
        var length = new float[steps + 1];
        for (int i = 1; i <= steps; i++) length[i] = length[i - 1] + Vector3.Distance(Point(0.5f, i / (float)steps), Point(0.5f, (i - 1) / (float)steps));
        var edges = new float[count + 1];
        for (int k = 1, i = 0; k < count; k++)
        {
            float want = length[steps] * k / count;
            while (length[i + 1] < want) i++;
            edges[k] = (i + (want - length[i]) / (length[i + 1] - length[i])) / steps;
        }
        edges[count] = 1;
        return edges;
    }

    /// <summary>Length of a frame from keel to rail in the middle of the ship.</summary>
    public float GirthLength => Enumerable.Range(1, 32).Sum(i => Vector3.Distance(Point(0.5f, i / 32f), Point(0.5f, (i - 1) / 32f)));
}
