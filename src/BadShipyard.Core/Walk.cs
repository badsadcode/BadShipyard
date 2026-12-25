using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Moves a person of a given size over a collision mesh, one short step at a time. Used by the tests and for walking around in the app.</summary>
public sealed class Walker
{
    private const float Slab = 0.25f;
    private readonly Dictionary<int, List<int>> _slabs = [];
    private readonly (Vector3 A, Vector3 B, Vector3 C)[] _triangles;

    public float Height { get; init; } = ShipDesign.PersonHeight;
    public float Radius { get; init; } = ShipDesign.PersonRadius;
    public float StepUp { get; init; } = ShipDesign.StepUp;
    public float StepDown { get; init; } = 0.8f;

    // The cosine of 45 degrees, the limit most game engines start with.
    private const float Flattest = 0.7f;

    public Walker(MeshData solids)
    {
        _triangles = [.. solids.Triangles()];
        for (int i = 0; i < _triangles.Length; i++)
        {
            var (a, b, c) = _triangles[i];
            for (int s = Index(MathF.Min(a.Z, MathF.Min(b.Z, c.Z))); s <= Index(MathF.Max(a.Z, MathF.Max(b.Z, c.Z))); s++)
                (_slabs.TryGetValue(s, out var list) ? list : _slabs[s] = []).Add(i);
        }
        static int Index(float z) => (int)MathF.Floor(z / Slab);
    }

    private IEnumerable<int> Near(float z0, float z1)
    {
        int from = (int)MathF.Floor(MathF.Min(z0, z1) / Slab), to = (int)MathF.Floor(MathF.Max(z0, z1) / Slab);
        for (int s = from; s <= to; s++) if (_slabs.TryGetValue(s, out var list)) foreach (int i in list) yield return i;
    }

    /// <summary>Every surface straight above and below a place, with whether one can stand on it: walls that lean out face up a little too.</summary>
    public IEnumerable<(float Y, bool Up)> Column(float x, float z)
    {
        foreach (int i in Near(z, z))
        {
            var (a, b, c) = _triangles[i];
            float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
            if (MathF.Abs(d) < 1e-9f) continue;
            float u = ((b.Z - c.Z) * (x - c.X) + (c.X - b.X) * (z - c.Z)) / d, v = ((c.Z - a.Z) * (x - c.X) + (a.X - c.X) * (z - c.Z)) / d;
            if (u < -1e-4f || v < -1e-4f || u + v > 1.0001f) continue;
            yield return (u * a.Y + v * b.Y + (1 - u - v) * c.Y, Vector3.Normalize(Vector3.Cross(b - a, c - a)).Y > Flattest);
        }
    }

    /// <summary>The floor under someone whose feet are at a height, or null over a hole or in front of a step too high.</summary>
    public float? Ground(float x, float z, float feet)
    {
        float best = float.NegativeInfinity;
        foreach (var (y, up) in Column(x, z)) if (up && y <= feet + StepUp && y > best) best = y;
        return best >= feet - StepDown ? best : null;
    }

    /// <summary>Free height above a place.</summary>
    public float Headroom(Vector3 feet) => Column(feet.X, feet.Z).Where(s => s.Y > feet.Y + 0.05f).Select(s => s.Y - feet.Y).DefaultIfEmpty(float.PositiveInfinity).Min();

    public bool Blocked(Vector3 from, Vector3 to)
    {
        var ray = to - from;
        foreach (int i in Near(from.Z, to.Z))
        {
            var (a, b, c) = _triangles[i];
            Vector3 e = b - a, f = c - a, p = Vector3.Cross(ray, f);
            float d = Vector3.Dot(e, p);
            if (MathF.Abs(d) < 1e-9f) continue;
            var s = from - a;
            float u = Vector3.Dot(s, p) / d;
            if (u is < 0 or > 1) continue;
            var q = Vector3.Cross(s, e);
            float v = Vector3.Dot(ray, q) / d, t = Vector3.Dot(f, q) / d;
            if (v >= 0 && u + v <= 1 && t is >= 0 and <= 1) return true;
        }
        return false;
    }

    private static readonly float[] Levels = [0.42f, 1.0f, 1.65f];

    /// <summary>Whether a whole person fits here: head, shoulders and knees.</summary>
    public bool Fits(Vector3 feet)
    {
        if (Headroom(feet) < Height) return false;
        for (int k = 0; k < 8; k++)
        {
            float a = MathF.Tau * k / 8;
            var out_ = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * Radius;
            foreach (float level in Levels) { var at = feet with { Y = feet.Y + level }; if (Blocked(at, at + out_)) return false; }
        }
        return true;
    }

    /// <summary>One short step. Returns null if something is in the way.</summary>
    public Vector3? Step(Vector3 feet, Vector2 by)
    {
        float x = feet.X + by.X, z = feet.Z + by.Y;
        if (Ground(x, z, feet.Y) is not { } y) return null;
        var next = new Vector3(x, y, z);
        float higher = MathF.Max(y, feet.Y);
        foreach (float level in Levels) if (Blocked(new(feet.X, higher + level, feet.Z), new(x, higher + level, z))) return null;
        if (Fits(next)) return next;
        // Going down a ledge: until the whole person is past it, the edge still carries them.
        return y < feet.Y - 0.05f && next with { Y = feet.Y } is var over && Fits(over) ? over : null;
    }

    /// <summary>Moves as far as possible, sliding along walls.</summary>
    public Vector3 Move(Vector3 feet, Vector2 by)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(by.Length() / 0.06f));
        var part = by / steps;
        for (int i = 0; i < steps; i++) feet = Step(feet, part) ?? Step(feet, part with { X = 0 }) ?? Step(feet, part with { Y = 0 }) ?? feet;
        return feet;
    }

    /// <summary>All places that can be reached on foot, on a grid.</summary>
    public IReadOnlyCollection<Vector3> Explore(Vector3 start, float cell = 0.1f)
    {
        var found = new Dictionary<(int, int, int), Vector3>();
        var next = new Queue<(int X, int Z, Vector3 At)>();
        if (Ground(start.X, start.Z, start.Y + 0.05f) is not { } y) return [];
        Visit(Geo.Round(start.X / cell), Geo.Round(start.Z / cell), start with { Y = y });
        while (next.TryDequeue(out var here))
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int x = here.X + dx, z = here.Z + dz;
                if (Step(here.At, new Vector2(x * cell - here.At.X, z * cell - here.At.Z)) is { } to) Visit(x, z, to);
            }
        return found.Values;

        void Visit(int x, int z, Vector3 at)
        {
            if (found.TryAdd((x, z, Geo.Round(at.Y / 0.15f)), at)) next.Enqueue((x, z, at));
        }
    }
}
