using System.Numerics;

namespace BadShipyard.Core;

/// <summary>The simple shape a game collides with: floors, walls and furniture as plain faces, without the moving parts.</summary>
public sealed class Solids
{
    private readonly List<Vector3> _corners = [];
    private readonly List<(Vector3 Min, Vector3 Max)> _boxes = [];
    private readonly List<(int First, int End)> _loose = [];
    private readonly Dictionary<string, (Vector3 Min, Vector3 Max)> _props = [];

    /// <summary>The boxes of loose objects, in ship coordinates.</summary>
    public IReadOnlyDictionary<string, (Vector3 Min, Vector3 Max)> Props => _props;

    public IReadOnlyList<Vector3> Corners => _corners;
    public int TriangleCount => _corners.Count / 3;

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
    {
        bool flip = Vector3.Dot(Vector3.Cross(c - a, d - b), facing) < 0;
        if (flip) (b, d) = (d, b);
        Triangle(a, b, c); Triangle(a, c, d);
    }

    public void Triangle(Vector3 a, Vector3 b, Vector3 c)
    {
        if (Vector3.Cross(b - a, c - a).Length() > 1e-6f) _corners.AddRange([a, b, c]);
    }

    /// <summary>Whether a box added before stands here.</summary>
    public bool Occupied(Vector3 min, Vector3 max) => _boxes.Any(b => b.Min.X < max.X && b.Max.X > min.X && b.Min.Y < max.Y && b.Max.Y > min.Y && b.Min.Z < max.Z && b.Max.Z > min.Z);

    /// <summary>Keeps a place free: nothing is solid here, but whoever asks is told that it is taken.</summary>
    public void Reserve(Vector3 min, Vector3 max) => _boxes.Add((min, max));

    public void Box(Vector3 min, Vector3 max)
    {
        _boxes.Add((min, max));
        Vector3 P(int x, int y, int z) => new(x == 0 ? min.X : max.X, y == 0 ? min.Y : max.Y, z == 0 ? min.Z : max.Z);
        Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), -Vector3.UnitY);
        Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), Vector3.UnitY);
        Quad(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), -Vector3.UnitX);
        Quad(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), Vector3.UnitX);
        Quad(P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), -Vector3.UnitZ);
        Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), Vector3.UnitZ);
    }

    /// <summary>One box for a loose object, or for a stack of them, each with a box of its own for when it is taken away.</summary>
    public void Loose(Vector3 min, Vector3 max, params (string Prop, Vector3 Min, Vector3 Max)[] each)
    {
        int first = _corners.Count;
        Box(min, max);
        _loose.Add((first, _corners.Count));
        foreach (var (prop, low, high) in each) _props[prop] = (low, high);
    }

    /// <summary>Everything but the loose objects.</summary>
    public Solids Bare()
    {
        var solids = new Solids();
        for (int i = 0; i < _corners.Count; i++) if (!_loose.Any(l => i >= l.First && i < l.End)) solids._corners.Add(_corners[i]);
        return solids;
    }

    public void Cells(IEnumerable<Cell> cells, IReadOnlyList<Hole> holes, Func<float, float, Vector3> map, Vector3 facing)
    {
        foreach (var c in MeshBuilder.Split(cells, holes)) Quad(map(c.A0, c.Lo0), map(c.A1, c.Lo1), map(c.A1, c.Hi1), map(c.A0, c.Hi0), facing);
    }

    public static Solids From(MeshData mesh)
    {
        var solids = new Solids();
        foreach (var (a, b, c) in mesh.Triangles()) solids.Triangle(a, b, c);
        return solids;
    }

    public MeshData ToMesh()
    {
        var index = new Dictionary<Vector3, int>();
        var indices = _corners.Select(p => index.TryGetValue(p, out int i) ? i : index[p] = index.Count).ToArray();
        return new MeshData([.. index.OrderBy(p => p.Value).Select(p => new Vertex(p.Key, Vector3.UnitY, default, 0xFFFFFFFF))], indices);
    }

    /// <summary>The hull as a few solid blocks from stern to bow, for engines whose moving bodies need convex shapes.</summary>
    public static IReadOnlyList<MeshData> ConvexHull(ShipDesign design, int blocks = 5)
    {
        var form = design.Form;
        var result = new List<MeshData>();
        for (int k = 0; k < blocks; k++)
        {
            var points = new List<Vector3>();
            foreach (float t in new[] { k / (float)blocks, (k + 1f) / blocks })
                foreach (float u in form.Corner > 0 ? new[] { 0, form.Corner, 1 } : [0, 0.3f, 0.6f, 1]) { var p = form.Point(t, u); points.Add(p); if (p.X > 0.001f) points.Add(Geo.Mirror(p)); }
            result.Add(Hull(points));
        }
        // The raised ends of a big ship.
        if (design.Tall is { } tall) foreach (bool aft in new[] { true, false })
        {
            var points = new List<Vector3>();
            foreach (float s in new[] { 0, 0.5f, 1 })
                foreach (float up in new[] { design.R.Bulwark, tall.Rise + TallPlan.Breastwork }) { var p = tall.At(design, aft, s, up); points.Add(p); if (p.X > 0.001f) points.Add(Geo.Mirror(p)); }
            result.Add(Hull(points));
        }
        return result;
    }

    /// <summary>Smallest convex shape around a few points: every face that has all points behind it. Fine for a dozen points.</summary>
    private static MeshData Hull(List<Vector3> points)
    {
        var solids = new Solids();
        var seen = new HashSet<string>();
        for (int i = 0; i < points.Count; i++)
            for (int j = i + 1; j < points.Count; j++)
                for (int k = j + 1; k < points.Count; k++)
                {
                    var n = Vector3.Cross(points[j] - points[i], points[k] - points[i]);
                    if (n.Length() < 1e-5f) continue;
                    n = Vector3.Normalize(n);
                    float d = Vector3.Dot(n, points[i]);
                    if (points.All(p => Vector3.Dot(n, p) - d < 1e-3f)) { } else if (points.All(p => Vector3.Dot(n, p) - d > -1e-3f)) (n, d) = (-n, -d); else continue;
                    // All corners of this face, sorted around its middle, once.
                    var face = Enumerable.Range(0, points.Count).Where(p => MathF.Abs(Vector3.Dot(n, points[p]) - d) < 1e-3f).ToList();
                    if (!seen.Add(string.Join(",", face))) continue;
                    var middle = face.Aggregate(Vector3.Zero, (a, p) => a + points[p]) / face.Count;
                    var x = Vector3.Normalize(points[face[0]] - middle);
                    var y = Vector3.Cross(n, x);
                    var ring = face.OrderBy(p => MathF.Atan2(Vector3.Dot(points[p] - middle, y), Vector3.Dot(points[p] - middle, x))).Select(p => points[p]).ToList();
                    for (int c = 1; c + 1 < ring.Count; c++) solids.Triangle(ring[0], ring[c], ring[c + 1]);
                }
        return solids.ToMesh();
    }
}
