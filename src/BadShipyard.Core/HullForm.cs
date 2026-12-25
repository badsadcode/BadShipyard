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
    private readonly float _half, _keelBow, _keelStern, _railBow, _railStern;

    public HullForm(ShipRecipe recipe)
    {
        _r = recipe;
        _half = recipe.Beam / 2;
        _keelBow = KeelY(1); _keelStern = KeelY(0); _railBow = RailY(1); _railStern = RailY(0);
        Wall = Math.Clamp(0.022f + recipe.Length * 0.0055f, 0.035f, 0.13f);
    }

    /// <summary>Thickness of the planking with its frames.</summary>
    public float Wall { get; }
    public float Length => _r.Length;
    public bool HasTransom => _r.Transom > 0.05f;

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
        return -_r.Draft * (1 - (s > 0 ? _r.RockerBow : _r.RockerStern) * MathF.Pow(MathF.Abs(s), 2.8f));
    }

    public float StemZ(float y) => _r.Length / 2 - _r.BowRake * MathF.Pow(1 - Geo.Clamp01((y - _keelBow) / (_railBow - _keelBow)), _r.BowCurve);

    public float SternZ(float y)
    {
        float h = (y - _keelStern) / (_railStern - _keelStern);
        // A transom is flat, and the rudder's straight axis goes on below it.
        return HasTransom ? -_r.Length / 2 + _r.SternRake * (1 - h) : -_r.Length / 2 + _r.SternRake * MathF.Pow(1 - Geo.Clamp01(h), _r.BowCurve);
    }

    private float Plan(float t)
    {
        float s = 2 * t - 1, n = 1.7f + 1.9f * _r.Fullness;
        return 1 - (s < 0 ? 1 - _r.Transom : 1) * MathF.Pow(MathF.Abs(s), n);
    }

    private (Vector2 P1, Vector2 P2) Section(float t)
    {
        float s = 2 * t - 1, w = MathF.Pow(MathF.Abs(s), 2.2f) * (s < 0 ? 1 - 0.55f * _r.Transom : 1);
        float reach = 0.5f + 0.45f * _r.Bilge;
        var p1 = Vector2.Lerp(new(reach, _r.Deadrise * 0.55f * reach), new(0.2f, 0.32f), w);
        var p2 = Vector2.Lerp(new(1.02f - _r.Flare * 0.4f, 0.5f - 0.28f * _r.Bilge), new(0.58f - _r.Flare * 0.1f, 0.74f), w);
        return (p1, p2 with { Y = MathF.Max(p2.Y, p1.Y + 0.05f) });
    }

    private static float Bezier(float a, float b, float u) => u * (3 * (1 - u) * ((1 - u) * a + u * b) + u * u);

    public Vector3 Point(float t, float u)
    {
        var (p1, p2) = Section(t);
        float keel = KeelY(t), y = keel + (RailY(t) - keel) * Bezier(p1.Y, p2.Y, u);
        return new Vector3(MathF.Max(0, _half * Plan(t) * Bezier(p1.X, p2.X, u)), y, Along(t, y));
    }

    private float Along(float t, float y) => Geo.Lerp(SternZ(y), StemZ(y), t);

    /// <summary>The girth at which a station reaches a height.</summary>
    public float GirthAt(float t, float y)
    {
        float keel = KeelY(t), h = (y - keel) / (RailY(t) - keel);
        if (h <= 0) return 0;
        if (h >= 1) return 1;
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
        return Point(t, GirthAt(t, y)).X;
    }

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
