using System.Numerics;
using System.Runtime.InteropServices;

namespace BadShipyard.Core;

/// <param name="Color">Linear RGBA8, multiplied with the texture.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct Vertex(Vector3 Position, Vector3 Normal, Vector2 Uv, uint Color);

/// <summary>What has to be added to a vertex to reach a second shape.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct MorphDelta(Vector3 Position, Vector3 Normal);

/// <summary>The corners and indices in a mesh that belong to one loose object.</summary>
public readonly record struct PropRange(string Prop, int FirstVertex, int EndVertex, int FirstIndex, int EndIndex);

public sealed class MeshData(Vertex[] vertices, int[] indices, MorphDelta[]? morph = null, PropRange[]? props = null)
{
    public static readonly MeshData Empty = new([], []);
    public Vertex[] Vertices { get; } = vertices;
    public int[] Indices { get; } = indices;
    /// <summary>The second shape, one entry per vertex. Sails use it to fill from the other side.</summary>
    public MorphDelta[]? Morph { get; } = morph;
    /// <summary>Loose objects inside this mesh, in the order of their corners.</summary>
    public PropRange[] Props { get; } = props ?? [];
    public int TriangleCount => Indices.Length / 3;

    /// <summary>This mesh without its loose objects.</summary>
    public MeshData Bare()
    {
        if (Props.Length == 0) return this;
        var vertices = new List<Vertex>();
        var indices = new List<int>();
        int vertex = 0, index = 0;
        foreach (var p in Props) { Keep(p.FirstVertex, p.FirstIndex); (vertex, index) = (p.EndVertex, p.EndIndex); }
        Keep(Vertices.Length, Indices.Length);
        return new MeshData([.. vertices], [.. indices]);

        void Keep(int endVertex, int endIndex)
        {
            int shift = vertices.Count - vertex;
            vertices.AddRange(Vertices[vertex..endVertex]);
            foreach (int i in Indices[index..endIndex]) indices.Add(i + shift);
        }
    }

    /// <summary>One loose object, by name.</summary>
    public MeshData Only(string prop)
    {
        var vertices = new List<Vertex>();
        var indices = new List<int>();
        foreach (var p in Props.Where(p => p.Prop == prop))
        {
            int shift = vertices.Count - p.FirstVertex;
            vertices.AddRange(Vertices[p.FirstVertex..p.EndVertex]);
            foreach (int i in Indices[p.FirstIndex..p.EndIndex]) indices.Add(i + shift);
        }
        return new MeshData([.. vertices], [.. indices]);
    }

    public (Vector3 Min, Vector3 Max) Bounds { get; } = vertices.Length == 0 ? (Vector3.Zero, Vector3.Zero)
        : vertices.Aggregate((Min: new Vector3(float.MaxValue), Max: new Vector3(float.MinValue)), (b, v) => (Vector3.Min(b.Min, v.Position), Vector3.Max(b.Max, v.Position)));

    public IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> Triangles()
    {
        for (int i = 0; i < Indices.Length; i += 3) yield return (Vertices[Indices[i]].Position, Vertices[Indices[i + 1]].Position, Vertices[Indices[i + 2]].Position);
    }
}

/// <summary>A piece of a flat wall or deck between two values of A, reaching from Lo to Hi in B at each end.</summary>
public readonly record struct Cell(float A0, float A1, float Lo0, float Hi0, float Lo1, float Hi1);

/// <summary>An opening in a wall or deck, in its own two coordinates.</summary>
public readonly record struct Hole(float A0, float A1, float B0, float B1);

/// <summary>Collects faces. Faces too small to see are dropped.</summary>
/// <param name="stain">Dirt and peeling paint over everything but the sails.</param>
public sealed class MeshBuilder(bool plain = false, Stain? stain = null)
{
    private readonly List<Vertex> _vertices = [];
    private readonly List<int> _indices = [];
    private List<MorphDelta>? _morph;
    private readonly List<PropRange> _props = [];
    private (string Prop, int Vertex, int Index)? _prop;

    /// <summary>Low-poly look: flat faces in one colour, no texture.</summary>
    public bool Plain { get; } = plain;
    public Matrix4x4 Transform { get; set; } = Matrix4x4.Identity;
    /// <summary>sRGB colour of the next faces.</summary>
    public Vector3 Color { get; set; } = Vector3.One;
    public Band Band { get; set; } = Atlas.Timber;
    public int TriangleCount => _indices.Count / 3;

    public MeshBuilder With(Vector3 color, Band band) { Color = color; Band = band; return this; }

    /// <summary>The next faces belong to this loose object, until <see cref="End"/>. An export can then take it out of the mesh.</summary>
    public MeshBuilder Begin(string prop)
    {
        End();
        _prop = (prop, _vertices.Count, _indices.Count);
        return this;
    }

    public void End()
    {
        if (_prop is { } p && _indices.Count > p.Index) _props.Add(new(p.Prop, p.Vertex, _vertices.Count, p.Index, _indices.Count));
        _prop = null;
    }

    public MeshData Build() { End(); return new([.. _vertices], [.. _indices], _morph is null ? null : [.. _morph], [.. _props]); }

    public static uint Pack(Vector3 srgb)
    {
        static uint Byte(float v) => (uint)Math.Clamp(MathF.Pow(Math.Clamp(v, 0, 1), 2.2f) * 255 + 0.5f, 0, 255);
        return Byte(srgb.X) | Byte(srgb.Y) << 8 | Byte(srgb.Z) << 16 | 0xFF000000;
    }

    /// <summary>A last change to colours by where a corner ends up, after <see cref="Transform"/>.</summary>
    public Func<Vector3, Vector3, Vector3>? Settle { get; set; }

    private Vector3 Stained(Vector3 at, Vector3 color)
    {
        color = stain?.On(at, color) ?? color;
        return Settle?.Invoke(Vector3.Transform(at, Transform), color) ?? color;
    }

    /// <summary>Forgets faces that lie completely under a height.</summary>
    public void DropBelow(float y)
    {
        var kept = _indices.Chunk(3).Where(t => t.Any(i => _vertices[i].Position.Y > y)).SelectMany(t => t).ToArray();
        var place = new Dictionary<int, int>();
        var vertices = new List<Vertex>();
        foreach (int i in kept) if (place.TryAdd(i, vertices.Count)) vertices.Add(_vertices[i]);
        _vertices.Clear(); _vertices.AddRange(vertices);
        _indices.Clear(); _indices.AddRange(kept.Select(i => place[i]));
    }

    /// <summary>
    /// Cuts openings through the faces built since there were <paramref name="from"/> triangles. An opening is a box; what lies inside goes.
    /// </summary>
    public void CutOut(int from, IReadOnlyList<(Vector3 Min, Vector3 Max)> holes)
    {
        if (holes.Count == 0) return;
        int[] faces = [.. _indices.Skip(from * 3)];
        _indices.RemoveRange(from * 3, faces.Length);
        foreach (var t in faces.Chunk(3))
        {
            Vector3 a = _vertices[t[0]].Position, b = _vertices[t[1]].Position, c = _vertices[t[2]].Position, min = Vector3.Min(a, Vector3.Min(b, c)), max = Vector3.Max(a, Vector3.Max(b, c));
            var near = holes.Where(h => h.Min.X < max.X && h.Max.X > min.X && h.Min.Y < max.Y && h.Max.Y > min.Y && h.Min.Z < max.Z && h.Max.Z > min.Z).ToList();
            if (near.Count == 0) { _indices.AddRange(t); continue; }
            List<List<Vertex>> pieces = [[_vertices[t[0]], _vertices[t[1]], _vertices[t[2]]]];
            foreach (var h in near)
            {
                var next = new List<List<Vertex>>();
                foreach (var piece in pieces)
                {
                    var rest = piece;
                    foreach (var side in new Func<Vector3, float>[] { p => h.Min.Z - p.Z, p => p.Z - h.Max.Z, p => h.Min.Y - p.Y, p => p.Y - h.Max.Y, p => h.Min.X - p.X, p => p.X - h.Max.X })
                    {
                        var outside = Part(rest, side);
                        if (outside.Count > 2) next.Add(outside);
                        rest = Part(rest, p => -side(p));
                        if (rest.Count < 3) break;
                    }
                }
                pieces = next;
            }
            foreach (var piece in pieces)
            {
                int first = _vertices.Count;
                _vertices.AddRange(piece);
                for (int i = 1; i + 1 < piece.Count; i++)
                    if (Vector3.Cross(piece[i].Position - piece[0].Position, piece[i + 1].Position - piece[0].Position).Length() > 1e-6f) _indices.AddRange([first, first + i, first + i + 1]);
            }
        }

        // What of a convex face lies on the side where the distance is positive.
        static List<Vertex> Part(List<Vertex> face, Func<Vector3, float> side)
        {
            var kept = new List<Vertex>();
            for (int i = 0; i < face.Count; i++)
            {
                Vertex p = face[i], q = face[(i + 1) % face.Count];
                float at = side(p.Position), then = side(q.Position);
                if (at >= 0) kept.Add(p);
                if (at > 0 && then < 0 || at < 0 && then > 0) kept.Add(Mix(p, q, at / (at - then)));
            }
            return kept;
        }

        static Vertex Mix(Vertex p, Vertex q, float t)
        {
            uint color = 0;
            for (int s = 0; s < 32; s += 8) color |= (uint)Geo.Round(Geo.Lerp(p.Color >> s & 255, q.Color >> s & 255, t)) << s;
            return new(Vector3.Lerp(p.Position, q.Position, t), Geo.Safe(Vector3.Lerp(p.Normal, q.Normal, t), p.Normal), Vector2.Lerp(p.Uv, q.Uv, t), color);
        }
    }

    private int Add(Vector3 p, Vector3 n, Vector2 uv, uint color)
    {
        _vertices.Add(new Vertex(Vector3.Transform(p, Transform), Geo.Safe(Vector3.TransformNormal(n, Transform), Vector3.UnitY), Plain ? Atlas.Plain.Uv(0.5f, 0.5f) : uv, color));
        return _vertices.Count - 1;
    }

    /// <summary>A flat convex face. It is turned to look towards <paramref name="facing"/>.</summary>
    public void Face(ReadOnlySpan<Vector3> points, ReadOnlySpan<Vector2> uvs, Vector3 facing, ReadOnlySpan<Vector3> colors = default)
    {
        var normal = Vector3.Zero;
        for (int i = 1; i + 1 < points.Length; i++) normal += Vector3.Cross(points[i] - points[0], points[i + 1] - points[0]);
        if (normal.Length() < 2e-6f) return;
        bool flip = Vector3.Dot(normal, facing) < 0;
        normal = Vector3.Normalize(flip ? -normal : normal);
        int first = _vertices.Count;
        // One colour per face in the low-poly look.
        var middle = Vector3.Zero;
        foreach (var p in points) middle += p / points.Length;
        for (int i = 0; i < points.Length; i++) Add(points[i], normal, uvs[i], Pack(Stained(Plain ? middle : points[i], colors.IsEmpty ? Color : colors[i])));
        for (int i = 1; i + 1 < points.Length; i++)
        {
            if (Vector3.Cross(points[i] - points[0], points[i + 1] - points[0]).Length() < 1e-7f) continue;
            _indices.AddRange(flip ? [first, first + i + 1, first + i] : [first, first + i, first + i + 1]);
        }
    }

    /// <summary>A flat four-cornered face; the texture runs from a to b.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, float v0 = 0, float v1 = 1)
    {
        float along = Vector3.Distance(a, b), start = (a.X + a.Y + a.Z) * 0.37f;
        Face([a, b, c, d], [Band.Uv(start, v0), Band.Uv(start + along, v0), Band.Uv(start + along, v1), Band.Uv(start, v1)], facing);
    }

    /// <summary>A curved sheet with smooth shading, facing d/di x d/dj, or the other way when <paramref name="flip"/> is set.</summary>
    public void Grid(Vector3[,] p, Func<int, int, Vector2> uv, bool flip, Func<int, int, Vector3>? color = null)
    {
        int ni = p.GetLength(0), nj = p.GetLength(1);
        var normals = new Vector3[ni, nj];
        for (int i = 0; i + 1 < ni; i++)
            for (int j = 0; j + 1 < nj; j++)
            {
                var n = Vector3.Cross(p[i + 1, j + 1] - p[i, j], p[i, j + 1] - p[i + 1, j]);
                if (flip) n = -n;
                if (Plain)
                {
                    Vector3 Tone(int a, int b) => color?.Invoke(a, b) ?? Color;
                    // One colour per face, or the low-poly look gets gradients.
                    var tone = (Tone(i, j) + Tone(i + 1, j + 1)) / 2;
                    Face([p[i, j], p[i + 1, j], p[i + 1, j + 1], p[i, j + 1]], [default, default, default, default], n, [tone, tone, tone, tone]);
                }
                normals[i, j] += n; normals[i + 1, j] += n; normals[i, j + 1] += n; normals[i + 1, j + 1] += n;
            }
        if (Plain) return;
        int first = _vertices.Count;
        for (int i = 0; i < ni; i++)
            for (int j = 0; j < nj; j++) Add(p[i, j], normals[i, j], uv(i, j), Pack(Stained(p[i, j], color?.Invoke(i, j) ?? Color)));
        for (int i = 0; i + 1 < ni; i++)
            for (int j = 0; j + 1 < nj; j++)
            {
                int a = first + i * nj + j, b = a + nj, c = b + 1, d = a + 1;
                Triangle(a, b, c); Triangle(a, c, d);
            }

        void Triangle(int a, int b, int c)
        {
            Vector3 pa = _vertices[a].Position, pb = _vertices[b].Position, pc = _vertices[c].Position;
            if (Vector3.Cross(pb - pa, pc - pa).Length() < 1e-7f) return;
            _indices.AddRange(flip ? [a, c, b] : [a, b, c]);
        }
    }

    /// <summary>Skin over a row of rings with equally many corners each, such as beams and rails. Rings are convex; the sides look away from their middle.</summary>
    /// <param name="sides">Which edges of the ring get a side; all of them if null.</param>
    public void Loft(IReadOnlyList<Vector3[]> rings, bool[]? sides = null, bool startCap = true, bool endCap = true, Func<int, Vector3>? color = null)
    {
        int corners = rings[0].Length;
        var middles = rings.Select(r => r.Aggregate(Vector3.Zero, (a, b) => a + b) / corners).ToArray();
        for (int c = 0; c < corners; c++)
        {
            if (sides is not null && !sides[c]) continue;
            var strip = new Vector3[rings.Count, 2];
            var along = new float[rings.Count];
            float outward = 0, wide = 0;
            for (int r = 0; r < rings.Count; r++)
            {
                (strip[r, 0], strip[r, 1]) = (rings[r][c], rings[r][(c + 1) % corners]);
                wide = MathF.Max(wide, Vector3.Distance(strip[r, 0], strip[r, 1]));
                if (r == 0) continue;
                along[r] = along[r - 1] + Vector3.Distance(middles[r], middles[r - 1]);
                var n = Vector3.Cross(strip[r, 1] - strip[r - 1, 0], strip[r - 1, 1] - strip[r, 0]);
                outward += Vector3.Dot(n, (strip[r, 0] + strip[r, 1] + strip[r - 1, 0] + strip[r - 1, 1]) / 4 - (middles[r] + middles[r - 1]) / 2);
            }
            float v0 = c * 0.23f % 0.4f, v1 = MathF.Min(1, v0 + MathF.Max(0.08f, wide / 0.45f));
            var band = Band;
            float shift = rings[0][0].Z * 0.31f + c;
            Grid(strip, (i, j) => band.Uv(along[i] + shift, j == 0 ? v0 : v1), outward < 0, color is null ? null : (i, _) => color(i));
        }
        if (startCap) Cap(rings[0], middles[0] - middles[1]);
        if (endCap) Cap(rings[^1], middles[^1] - middles[^2]);

        void Cap(Vector3[] ring, Vector3 facing)
        {
            var uvs = new Vector2[ring.Length];
            for (int i = 0; i < uvs.Length; i++) uvs[i] = Band.Uv(i * 0.05f, 0.3f + 0.2f * (i % 2));
            Face(ring, uvs, facing);
        }
    }

    public void Box(Vector3 min, Vector3 max, bool bottom = true, bool top = true)
    {
        Vector3 P(float x, float y, float z) => new(x < 0.5f ? min.X : max.X, y < 0.5f ? min.Y : max.Y, z < 0.5f ? min.Z : max.Z);
        float V(float size) => MathF.Min(1, size / 0.45f);
        var s = max - min;
        bool lengthwise = s.Z >= s.X;
        if (top) { if (lengthwise) Quad(P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), P(1, 1, 0), Vector3.UnitY, 0, V(s.X)); else Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), Vector3.UnitY, 0, V(s.Z)); }
        if (bottom) Quad(P(0, 0, 0), P(0, 0, 1), P(1, 0, 1), P(1, 0, 0), -Vector3.UnitY, 0, V(s.X));
        Side(P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), P(0, 1, 0), -Vector3.UnitX, s.Z);
        Side(P(1, 0, 0), P(1, 0, 1), P(1, 1, 1), P(1, 1, 0), Vector3.UnitX, s.Z);
        Side(P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), -Vector3.UnitZ, s.X);
        Side(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), Vector3.UnitZ, s.X);

        // Grain runs along the longer edge: a post has it upright.
        void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, float wide)
        {
            if (wide >= s.Y) Quad(a, b, c, d, facing, 0, V(s.Y)); else Quad(b, c, d, a, facing, 0, V(wide));
        }
    }

    /// <summary>A straight timber of rectangular section.</summary>
    public void Beam(Vector3 from, Vector3 to, float width, float height, Vector3 up, bool caps = true)
    {
        var ahead = Vector3.Normalize(to - from);
        var side = Vector3.Normalize(Vector3.Cross(up, ahead)) * width / 2;
        var rise = Vector3.Normalize(Vector3.Cross(ahead, side)) * height / 2;
        Vector3[] Ring(Vector3 p) => [p - side - rise, p + side - rise, p + side + rise, p - side + rise];
        Loft([Ring(from), Ring(to)], null, caps, caps);
    }

    /// <summary>A flat board of any outline in the YZ plane, such as a rudder blade. The outline must be visible from its first corner.</summary>
    public void Plate(IReadOnlyList<Vector2> zy, float thickness, float x = 0)
    {
        float half = thickness / 2;
        for (int side = -1; side <= 1; side += 2)
        {
            var at = zy.Select(p => new Vector3(x + side * half, p.Y, p.X)).ToArray();
            Face(at, [.. zy.Select(p => Band.Uv(p.Y, Geo.Clamp01(0.5f + p.X * 1.4f)))], Vector3.UnitX * side);
        }
        var middle = zy.Aggregate(Vector2.Zero, (a, b) => a + b) / zy.Count;
        for (int i = 0; i < zy.Count; i++)
        {
            Vector2 p = zy[i], q = zy[(i + 1) % zy.Count], out2 = (p + q) / 2 - middle;
            Quad(new(x - half, p.Y, p.X), new(x - half, q.Y, q.X), new(x + half, q.Y, q.X), new(x + half, p.Y, p.X), new Vector3(0, out2.Y, out2.X), 0.2f, 0.5f);
        }
    }

    /// <summary>A board between two surfaces of openings: front, back and the edges of the holes.</summary>
    /// <param name="normal">Where the front looks. The back lies <paramref name="thick"/> behind it.</param>
    public void Wall(IReadOnlyList<Cell> cells, IReadOnlyList<Hole> holes, Func<float, float, Vector3> map, Vector3 normal, float thick, Vector3 front, Vector3 back, bool both = true, IReadOnlyList<float>? bends = null)
    {
        Color = front;
        Boarded(cells, holes, map, normal, 0.15f, bends);
        if (!both) return;
        var behind = -normal * thick;
        Color = back;
        Boarded(cells, holes, (a, b) => map(a, b) + behind, -normal, 0.15f, bends);
        Color = front * 0.8f;
        Band = Atlas.Timber;
        float low = cells.Min(c => c.A0), high = cells.Max(c => c.A1);
        foreach (var h in holes)
        {
            float a0 = MathF.Max(h.A0, low), a1 = MathF.Min(h.A1, high);
            Vector3 middle = map((a0 + a1) / 2, (h.B0 + h.B1) / 2);
            Edge(a0, h.B0, a1, h.B0); Edge(a0, h.B1, a1, h.B1);
            if (h.A0 > low) Edge(h.A0, h.B0, h.A0, h.B1);
            if (h.A1 < high) Edge(h.A1, h.B0, h.A1, h.B1);
            void Edge(float aa, float ab, float ba, float bb) { Vector3 p = map(aa, ab), q = map(ba, bb); Quad(p, q, q + behind, p + behind, middle - (p + q) / 2, 0.2f, 0.4f); }
        }
    }

    /// <summary>A round bar along a path. Ropes, spars, posts.</summary>
    public void Tube(IReadOnlyList<Vector3> path, Func<int, float> radius, int sides, bool startCap = true, bool endCap = true)
    {
        var rings = new Vector3[path.Count, sides + 1];
        var along = new float[path.Count];
        var side = Vector3.Zero;
        for (int k = 0; k < path.Count; k++)
        {
            var ahead = Geo.Safe(path[Math.Min(k + 1, path.Count - 1)] - path[Math.Max(k - 1, 0)], Vector3.UnitY);
            side = k == 0 ? Geo.Safe(Vector3.Cross(ahead, MathF.Abs(ahead.X) > 0.8f ? Vector3.UnitZ : Vector3.UnitX), Vector3.UnitZ) : Geo.Safe(side - ahead * Vector3.Dot(side, ahead), side);
            var other = Vector3.Cross(ahead, side);
            if (k > 0) along[k] = along[k - 1] + Vector3.Distance(path[k], path[k - 1]);
            for (int s = 0; s <= sides; s++)
            {
                float a = MathF.Tau * (s % sides) / sides;
                rings[k, s] = path[k] + (side * MathF.Cos(a) + other * MathF.Sin(a)) * radius(k);
            }
        }
        var band = Band;
        float across = MathF.Min(1, MathF.Tau * radius(0) / 0.45f);
        if (band == Atlas.Rope) across = 1;
        int start = _vertices.Count;
        Grid(rings, (i, j) => band.Uv(along[i], across * j / sides), true);
        if (!Plain) CloseSeam(start, path.Count, sides + 1);
        if (startCap) Cap(0, path[0] - path[1]);
        if (endCap) Cap(path.Count - 1, path[^1] - path[^2]);

        void Cap(int k, Vector3 facing)
        {
            if (radius(k) < 0.004f) return;
            var ring = new Vector3[sides];
            var uvs = new Vector2[sides];
            for (int s = 0; s < sides; s++) (ring[s], uvs[s]) = (rings[k, s], band.Uv(0.02f * s, 0.4f + 0.2f * (s % 2)));
            Face(ring, uvs, facing);
        }
    }

    // First and last column of a tube are the same edge, so they share the light.
    private void CloseSeam(int start, int rows, int columns)
    {
        for (int r = 0; r < rows; r++)
        {
            int a = start + r * columns, b = a + columns - 1;
            var n = Geo.Safe(_vertices[a].Normal + _vertices[b].Normal, Vector3.UnitY);
            _vertices[a] = _vertices[a] with { Normal = n };
            _vertices[b] = _vertices[b] with { Normal = n };
        }
    }

    /// <summary>A boarded surface with openings. Boards run along A and are cut where the texture strip ends.</summary>
    /// <param name="map">From the surface's own two coordinates to the ship.</param>
    /// <param name="board">Width of one board in metres.</param>
    public void Boarded(IEnumerable<Cell> cells, IReadOnlyList<Hole> holes, Func<float, float, Vector3> map, Vector3 facing, float board = 0.15f, IReadOnlyList<float>? bends = null)
    {
        float lane = board * Atlas.Boards.Boards;
        var strip = Atlas.Boards;
        foreach (var piece in Split(cells, holes))
        {
            float low = MathF.Min(piece.Lo0, piece.Lo1), high = MathF.Max(piece.Hi0, piece.Hi1);
            var cuts = new List<float> { low, high };
            if (!Plain) for (float k = MathF.Floor(low / lane) + 1; k * lane < high; k++) cuts.Add(k * lane);
            // Neighbours have corners at the edges of an opening, so this piece needs them too, or hairline gaps appear.
            foreach (var h in holes) if (h.A0 <= piece.A1 + 1e-4f && h.A1 >= piece.A0 - 1e-4f) { cuts.Add(h.B0); cuts.Add(h.B1); }
            if (bends is not null) cuts.AddRange(bends);
            cuts = [.. cuts.Where(c => c >= low - 1e-5f && c <= high + 1e-5f).Order()];
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                if (cuts[k + 1] - cuts[k] < 1e-4f) continue;
                var part = Slice(piece, cuts[k], cuts[k + 1]);
                if (part.Count < 3) continue;
                float baseLane = MathF.Floor((cuts[k] + cuts[k + 1]) / 2 / lane) * lane;
                Face([.. part.Select(p => map(p.X, p.Y))], [.. part.Select(p => strip.Uv(p.X, (p.Y - baseLane) / lane))], facing);
            }
        }
    }

    /// <summary>The pieces left of the cells once the openings are cut out.</summary>
    public static IEnumerable<Cell> Split(IEnumerable<Cell> cells, IReadOnlyList<Hole> holes)
    {
        foreach (var cell in cells)
        {
            var at = new List<float> { cell.A0, cell.A1 };
            foreach (var h in holes) { at.Add(h.A0); at.Add(h.A1); }
            at = [.. at.Where(a => a >= cell.A0 && a <= cell.A1).Order()];
            for (int i = 0; i + 1 < at.Count; i++)
            {
                if (at[i + 1] - at[i] < 1e-4f) continue;
                float middle = (at[i] + at[i + 1]) / 2, t0 = (at[i] - cell.A0) / (cell.A1 - cell.A0), t1 = (at[i + 1] - cell.A0) / (cell.A1 - cell.A0);
                float lo0 = Geo.Lerp(cell.Lo0, cell.Lo1, t0), lo1 = Geo.Lerp(cell.Lo0, cell.Lo1, t1), hi0 = Geo.Lerp(cell.Hi0, cell.Hi1, t0), hi1 = Geo.Lerp(cell.Hi0, cell.Hi1, t1);
                foreach (var h in holes.Where(h => h.A0 <= middle && h.A1 >= middle).OrderBy(h => h.B0))
                {
                    if (h.B1 <= MathF.Min(lo0, lo1)) continue;
                    if (h.B0 > MathF.Min(lo0, lo1)) yield return new Cell(at[i], at[i + 1], lo0, MathF.Max(lo0, h.B0), lo1, MathF.Max(lo1, h.B0));
                    lo0 = MathF.Max(lo0, h.B1); lo1 = MathF.Max(lo1, h.B1);
                }
                if (hi0 > lo0 || hi1 > lo1) yield return new Cell(at[i], at[i + 1], lo0, MathF.Max(lo0, hi0), lo1, MathF.Max(lo1, hi1));
            }
        }
    }

    // The part of a cell with B between two values: a convex polygon, clipped twice.
    private static List<Vector2> Slice(Cell c, float b0, float b1)
    {
        List<Vector2> shape = [new(c.A0, c.Lo0), new(c.A1, c.Lo1), new(c.A1, c.Hi1), new(c.A0, c.Hi0)];
        shape = Clip(shape, p => p.Y - b0);
        return Clip(shape, p => b1 - p.Y);

        static List<Vector2> Clip(List<Vector2> points, Func<Vector2, float> inside)
        {
            var kept = new List<Vector2>();
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 p = points[i], q = points[(i + 1) % points.Count];
                float dp = inside(p), dq = inside(q);
                if (dp >= 0) Put(p);
                if (dp > 0 && dq < 0 || dp < 0 && dq > 0) Put(Vector2.Lerp(p, q, dp / (dp - dq)));
            }
            if (kept.Count > 1 && Vector2.Distance(kept[0], kept[^1]) < 1e-5f) kept.RemoveAt(kept.Count - 1);
            return kept;
            void Put(Vector2 p) { if (kept.Count == 0 || Vector2.Distance(kept[^1], p) > 1e-5f) kept.Add(p); }
        }
    }

    /// <summary>One sheet of cloth with two shapes: as built, and filled from the other side.</summary>
    /// <param name="shape">For p and q from 0 to 1, a point on the flat sheet and how far the wind pushes it.</param>
    /// <param name="panels">Cloths sewn together side by side along p.</param>
    /// <param name="tatters">Rips leave cells out; repairs give them their own colour.</param>
    public void Sail(Func<float, float, (Vector3 At, Vector3 Push)> shape, int panels, int perPanel, int rows, Func<int, Vector3> color, Tatters? tatters = null)
    {
        _morph ??= [.. new MorphDelta[_vertices.Count]];
        int columns = panels * perPanel;
        Vector3 At(int i, int j, float push) { var (at, by) = shape(i / (float)columns, j / (float)rows); return at + by * push; }
        Vector3 Normal(int i, int j, float push) => Geo.Safe(Vector3.Cross(At(Math.Min(i + 1, columns), j, push) - At(Math.Max(i - 1, 0), j, push), At(i, Math.Min(j + 1, rows), push) - At(i, Math.Max(j - 1, 0), push)), Vector3.UnitX);
        for (int panel = 0; panel < panels; panel++)
        {
            uint tone = Pack(color(panel));
            int first = _vertices.Count;
            for (int i = 0; i <= perPanel; i++)
                for (int j = 0; j <= rows; j++)
                {
                    int column = panel * perPanel + i;
                    Vector3 p = At(column, j, 1), n = Normal(column, j, 1);
                    float length = Vector3.Distance(At(column, 0, 0), At(column, rows, 0));
                    int added = Add(p, n, Atlas.Cloth.Uv(length * j / rows, i / (float)perPanel), tone);
                    _morph.Add(new MorphDelta(Vector3.Transform(At(column, j, -1), Transform) - _vertices[added].Position, Vector3.TransformNormal(Normal(column, j, -1), Transform) - _vertices[added].Normal));
                }
            for (int i = 0; i < perPanel; i++)
                for (int j = 0; j < rows; j++)
                {
                    int a = first + i * (rows + 1) + j, b = a + rows + 1, c = b + 1, d = a + 1;
                    float p = (panel * perPanel + i + 0.5f) / columns, q = (j + 0.5f) / rows, across = 1f / 6 / columns, down = 1f / 6 / rows;
                    if (tatters?.Mended(p, q) is { } patch) { a = Copy(a, patch); b = Copy(b, patch); c = Copy(c, patch); d = Copy(d, patch); }
                    // The two halves of a cell go one by one, which leaves ragged edges.
                    if (Area(a, b, c) > 1e-6f && tatters?.Torn(p + across, q - down) != true) _indices.AddRange([a, b, c]);
                    if (Area(a, c, d) > 1e-6f && tatters?.Torn(p - across, q + down) != true) _indices.AddRange([a, c, d]);
                }
        }
        int Copy(int from, Vector3 patch) { _vertices.Add(_vertices[from] with { Color = Pack(patch) }); _morph.Add(_morph[from]); return _vertices.Count - 1; }
        float Area(int a, int b, int c) => Vector3.Cross(_vertices[b].Position - _vertices[a].Position, _vertices[c].Position - _vertices[a].Position).Length();
    }
}
