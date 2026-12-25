using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Planking inside and out, keel and stems, rail and frames.</summary>
public sealed class HullFeature(ShipDesign design) : Feature(design)
{
    /// <summary>Bottom paint ends a little above the water.</summary>
    private const float BootTop = 0.07f;

    public override void Describe(ShipStructure ship, Solids solids)
    {
        ship.Add("hull", "hull", "Hull", Vector3.Zero);
        const int stations = 12, rows = 2;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 S(Vector3 v) => v with { X = v.X * side };
            for (int i = 0; i < stations; i++)
            {
                float a = i / (float)stations, b = (i + 1) / (float)stations;
                Vector3 oa = Form.Point(a, 1), ob = Form.Point(b, 1);
                for (int j = 0; j < rows; j++)
                {
                    float u0 = j == 0 ? 0 : 0.45f, u1 = j == 0 ? 0.45f : 1;
                    Vector3 p0 = Form.Point(a, u0), p1 = Form.Point(b, u0), p2 = Form.Point(b, u1), p3 = Form.Point(a, u1);
                    solids.Quad(S(p0), S(p1), S(p2), S(p3), S((p0 + p1 + p2 + p3) / 4 - new Vector3(0, 0.5f, p0.Z)));
                }
                Vector3 ia = Inner(a, oa.Y), ib = Inner(b, ob.Y);
                solids.Quad(S(oa), S(ob), S(ib), S(ia), Vector3.UnitY);
                Vector3 la = Inner(a, InnerLow(a)), lb = Inner(b, InnerLow(b));
                solids.Quad(S(la), S(lb), S(ib), S(ia), new Vector3(-side, 0, 0));
            }
        }
        if (!Form.HasTransom) return;
        Vector3 low = Form.Point(0, 0.3f), high = Form.Point(0, 1), inward = new(0, 0, Form.Wall);
        solids.Quad(low, Geo.Mirror(low), Geo.Mirror(high), high, -Vector3.UnitZ);
        solids.Quad(high, Geo.Mirror(high), Geo.Mirror(high) + inward, high + inward, Vector3.UnitY);
        low = Form.PointAtHeight(0, InnerLow(0));
        solids.Quad(low + inward, Geo.Mirror(low) + inward, Geo.Mirror(high) + inward, high + inward, Vector3.UnitZ);
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        BuildShell(b, detail);
        Inside(b, detail);
        Backbone(b, detail);
        Rail(b, detail);
        if (detail.Close) Frames(b, detail);
    }

    // ---------------------------------------------------------------- outer planking

    private static float[] Stations(int count) => [.. Enumerable.Range(0, count + 1).Select(i => { float t = i / (float)count; return Geo.Lerp(t, 0.5f - 0.5f * MathF.Cos(t * MathF.PI), 0.45f); })];

    /// <summary>The outer skin with the flat stern: closed everywhere below the rail.</summary>
    public void BuildShell(MeshBuilder b, Detail detail)
    {
        int rows = detail.Level switch { 0 => R.Clinker ? R.Strakes : Math.Max(4, Geo.Round(R.Strakes * Geo.Lerp(0.5f, 1, detail.Quality))), 1 => Math.Max(3, (R.Strakes + 1) / 2), _ => 3 };
        float lap = R.Clinker && detail.Close ? Math.Clamp(0.012f + R.Length * 0.0011f, 0.014f, 0.034f) : 0;
        var edges = Form.StrakeEdges(rows);
        int painted = Enumerable.Range(1, rows).Count(j => Form.Point(0.5f, edges[j]).Y < BootTop + 0.02f);
        // Flush planks end exactly at the painted waterline. Overlapping ones keep their run, and the lowest are tarred.
        float Girth(float t, int j)
        {
            if (R.Clinker || painted == 0 || painted == rows) return edges[j];
            float line = Form.GirthAt(t, BootTop);
            return j <= painted ? line * edges[j] / edges[painted] : Geo.Lerp(line, 1, (edges[j] - edges[painted]) / (1 - edges[painted]));
        }

        var ts = Stations(detail.Stations(R.Length));
        int n = ts.Length;
        var top = new Vector3[rows + 1, n];
        var low = new Vector3[rows + 1, n];
        for (int j = 0; j <= rows; j++)
            for (int i = 0; i < n; i++)
            {
                float t = ts[i], u = Girth(t, j), fade = Geo.Smooth((1 - t) / 0.07f) * (Form.HasTransom ? 1 : Geo.Smooth(t / 0.07f));
                top[j, i] = Form.Point(t, u);
                var push = j == 0 ? Vector3.Zero : Form.Normal(t, u) * lap * fade;
                if (i == 0) push.Z = 0;
                low[j, i] = top[j, i] + push;
            }

        var rng = Rng.For(R.Seed, "planks");
        for (int j = 0; j < rows; j++)
        {
            bool last = j == rows - 1, under = j < painted;
            var color = (under ? Colors.Below : last && !Colors.Decorated && D.Cabin is null ? Vector3.Lerp(Colors.Hull, Colors.Trim, 0.85f) : Colors.Hull) * (1 + rng.Signed() * ((R.Clinker ? 0.07f : 0.025f) + 0.16f * R.Wear));
            var (band, v0, v1) = Planks(j, Vector3.Distance(Form.Point(0.5f, edges[j]), Form.Point(0.5f, edges[j + 1])), R.Clinker);
            b.With(color, band);
            for (int side = 1; side >= -1; side -= 2)
            {
                var strip = new Vector3[n, 2];
                var ledge = new Vector3[n, 2];
                for (int i = 0; i < n; i++)
                {
                    (strip[i, 0], strip[i, 1]) = (Side(low[j, i], side), Side(top[j + 1, i], side));
                    (ledge[i, 0], ledge[i, 1]) = (Side(top[j, i], side), Side(low[j, i], side));
                }
                float shift = j * 1.7f + side;
                b.Grid(strip, (i, k) => band.Uv(strip[i, 0].Z + shift, k == 0 ? v1 : v0), side > 0, (i, k) => D.Aged(color, strip[i, k].Y));
                if (lap > 0 && j > 0) b.Grid(ledge, (i, k) => band.Uv(ledge[i, 0].Z, v1), side > 0, (_, _) => color * 0.5f);
            }
        }

        if (!Form.HasTransom) return;
        var outline = new List<Vector3> { top[0, 0] };
        for (int j = 1; j <= rows; j++) { outline.Add(top[j, 0]); if (lap > 0 && j < rows) outline.Add(low[j, 0]); }
        for (int k = 0; k + 1 < outline.Count; k++)
        {
            Vector3 p = outline[k], q = outline[k + 1];
            bool under = (p.Y + q.Y) / 2 < BootTop;
            var (band, v0, v1) = Planks(k, q.Y - p.Y, false);
            b.With(D.Aged(under ? Colors.Below : Colors.Hull, (p.Y + q.Y) / 2), band);
            b.Face([Geo.Mirror(p), p, q, Geo.Mirror(q)], [band.Uv(-p.X, v1), band.Uv(p.X, v1), band.Uv(q.X, v0), band.Uv(-q.X, v0)], -Vector3.UnitZ);
        }
    }

    private static Vector3 Side(Vector3 v, int side) => v with { X = v.X * side };

    private static (Band Band, float V0, float V1) Planks(int row, float width, bool wide)
    {
        var band = wide ? Atlas.Strakes : Atlas.Boards;
        int count = wide ? 1 : Math.Clamp(Geo.Round(width / 0.17f), 1, band.Boards), start = row * 3 % (band.Boards - count + 1);
        return (band, start / (float)band.Boards, (start + count) / (float)band.Boards);
    }

    // ---------------------------------------------------------------- inside

    private Vector3 Inner(float t, float y)
    {
        var p = Form.PointAtHeight(t, y);
        return p with { X = MathF.Max(0, p.X - Form.Wall) };
    }

    /// <summary>The inner planking starts just under the floor, or at the bottom where there is no floor.</summary>
    private float InnerLow(float t)
    {
        float rail = Form.RailY(t);
        if (D.Cabin is not null) return D.DeckY(Form.Point(t, 1).Z) - 0.06f;
        float bottom = Form.Point(t, Geo.Bisect(0, 1, u => Form.Point(t, u).X >= Form.Wall)).Y + 0.01f;
        // Near the ends of a floor the planking goes on below it, so that nothing opens up at the steps.
        float spare = R.Length / 14;
        foreach (var deck in D.Decks)
        {
            float y = deck.Height(0), z = Form.PointAtHeight(t, y).Z;
            if (z >= deck.Z0 + spare && z <= deck.Z1 - spare) bottom = MathF.Max(bottom, y - 0.05f);
        }
        return MathF.Min(bottom, rail);
    }

    private void Inside(MeshBuilder b, Detail detail)
    {
        int rows = D.Cabin is not null ? 1 : detail.Level switch { 0 => detail.Between(2, 5), 1 => 2, _ => 1 };
        var ts = Stations(detail.Stations(R.Length));
        var p = new Vector3[ts.Length, rows + 1];
        for (int i = 0; i < ts.Length; i++)
        {
            float low = InnerLow(ts[i]), rail = Form.RailY(ts[i]);
            for (int j = 0; j <= rows; j++) p[i, j] = Inner(ts[i], Geo.Lerp(low, rail, j / (float)rows));
        }
        float width = (R.Freeboard - InnerLow(0.5f)) / rows;
        b.Band = Atlas.Boards;
        for (int side = 1; side >= -1; side -= 2)
        {
            var grid = new Vector3[ts.Length, 2];
            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i < ts.Length; i++) (grid[i, 0], grid[i, 1]) = (Side(p[i, j], side), Side(p[i, j + 1], side));
                var (band, v0, v1) = Planks(j + 2, width, false);
                // Darker towards the floor, where less sky gets in.
                float Light(int row) => Geo.Lerp(0.74f, 1, (j + row) / (float)rows);
                b.Grid(grid, (i, k) => band.Uv(grid[i, 0].Z, k == 0 ? v1 : v0), side < 0, (_, k) => Colors.Inside * Light(k));
            }
        }
        if (!Form.HasTransom) return;
        float bottom = InnerLow(0), top = Form.RailY(0);
        for (int j = 0; j < rows; j++)
        {
            float y0 = Geo.Lerp(bottom, top, j / (float)rows), y1 = Geo.Lerp(bottom, top, (j + 1) / (float)rows);
            Vector3 q = Form.PointAtHeight(0, y0), r = Form.PointAtHeight(0, y1), ahead = new(0, 0, Form.Wall);
            var (band, v0, v1) = Planks(j, y1 - y0, false);
            b.With(Colors.Inside * Geo.Lerp(0.8f, 1, (j + 0.5f) / rows), band);
            b.Face([Geo.Mirror(q) + ahead, q + ahead, r + ahead, Geo.Mirror(r) + ahead], [band.Uv(-q.X, v1), band.Uv(q.X, v1), band.Uv(r.X, v0), band.Uv(-r.X, v0)], Vector3.UnitZ);
        }
    }

    // ---------------------------------------------------------------- keel, stems, rail, frames

    /// <summary>Width of the keel and stems.</summary>
    public static float KeelWidth(ShipRecipe r) => Math.Clamp(0.05f + 0.0075f * r.Length, 0.07f, 0.26f);
    /// <summary>How far the stems stand out from the planking.</summary>
    public static float StemDepth(ShipRecipe r) => Math.Clamp(0.05f + 0.008f * r.Length, 0.07f, 0.26f);

    /// <summary>Lowest point of the keel at a station.</summary>
    public float KeelBottom(float t)
    {
        float s = 2 * t - 1, stem = StemDepth(R);
        // Under a flat stern the keel runs on straight, which gives the rudder something to hang on.
        if (Form.HasTransom && s < 0) return -R.Draft - R.Keel;
        return Form.KeelY(t) - Geo.Lerp(R.Keel, stem, Geo.Smooth((MathF.Abs(s) - 0.4f) / 0.6f));
    }

    /// <summary>Keel and stems, or the length of them between two stations.</summary>
    internal void Backbone(MeshBuilder b, Detail detail, float from = 0, float to = 1)
    {
        float width = KeelWidth(R), depth = StemDepth(R);
        int along = Math.Max(4, detail.Stations(R.Length) / 2), up = detail.Level switch { 0 => detail.Between(4, 9), 1 => 4, _ => 2 };
        var rings = new List<Vector3[]>();
        if (!Form.HasTransom && from == 0) for (int k = up; k > 0; k--) Post(0, k / (float)up);
        for (int i = 0; i <= along; i++)
        {
            float t = Geo.Lerp(from, to, i / (float)along);
            var p = Form.Point(t, 0);
            float bottom = KeelBottom(t);
            bool aft = t == 0 && Form.HasTransom;
            Ring(p with { Y = MathF.Min(p.Y + width, Form.Point(t, Geo.Bisect(0, 1, u => Form.Point(t, u).X >= width * 0.55f)).Y) + 0.004f }, new Vector3(0, bottom, aft ? Form.SternZ(bottom) : t == 1 ? p.Z + depth * 0.5f : t == 0 ? p.Z - depth * 0.5f : p.Z));
        }
        if (to == 1) for (int k = 1; k <= up; k++) Post(1, k / (float)up);
        b.With(Colors.Trim, Atlas.Timber);
        b.Loft(rings, null, true, true, i => D.Aged(rings[i][2].Y < 0.02f ? Colors.Below : Colors.Trim, rings[i][2].Y));

        void Ring(Vector3 inner, Vector3 outer)
        {
            var side = Vector3.UnitX * width / 2;
            rings.Add([inner - side, inner + side, outer + side * 0.75f, outer - side * 0.75f]);
        }
        void Post(float t, float u)
        {
            Vector3 p = Form.Point(t, u), tangent = Geo.Safe(Form.Point(t, MathF.Min(1, u + 0.02f)) - Form.Point(t, u - 0.02f), Vector3.UnitY);
            var outward = new Vector3(0, -tangent.Z, tangent.Y) * (t == 1 ? 1 : -1);
            if (outward.Z * (t == 1 ? 1 : -1) < 0) outward = -outward;
            if (u >= 1 && R.Figurehead == Figurehead.None) p += tangent * MathF.Max(0.05f, depth * 0.7f);
            Ring(p - outward * width * 0.6f, p + outward * depth);
        }
    }

    private void Rail(MeshBuilder b, Detail detail)
    {
        float lip = Math.Clamp(0.012f + R.Length * 0.002f, 0.018f, 0.045f), high = Math.Clamp(0.016f + R.Length * 0.0022f, 0.022f, 0.05f);
        var ts = Stations(detail.Stations(R.Length));
        b.With(Colors.Trim, Atlas.Timber);
        for (int side = 1; side >= -1; side -= 2)
        {
            var rings = ts.Select(t =>
            {
                var p = Form.Point(t, 1);
                float outer = p.X + lip, inner = MathF.Max(-0.005f, p.X - Form.Wall - lip * 0.6f), y0 = p.Y - high * 1.6f, y1 = p.Y + high;
                return new[] { Side(new(outer, y0, p.Z), side), Side(new(outer, y1, p.Z), side), Side(new(inner, y1, p.Z), side), Side(new(inner, y0, p.Z), side) };
            }).ToList();
            b.Loft(rings, [true, true, true, detail.Close], false, false);

            if (D.Cabin is null || detail.Level > 1) continue;
            // A rubbing strake at deck height.
            var wale = ts.Where(t => t is > 0 and < 0.99f || t == 0).Select(t =>
            {
                float y = D.DeckY(Form.Point(t, 1).Z) - 0.02f;
                Vector3 p = Form.PointAtHeight(t, y + 0.07f), q = Form.PointAtHeight(t, y - 0.07f);
                return new[] { Side(q, side), Side(q + new Vector3(0.05f, 0, 0), side), Side(p + new Vector3(0.05f, 0, 0), side), Side(p, side) };
            }).ToList();
            b.Loft(wale, [true, true, true, false], true, true);
        }
        if (!Form.HasTransom) return;
        Vector3 end = Form.Point(0, 1) + new Vector3(lip, 0, Form.Wall * 0.5f);
        float thick = Form.Wall + lip * 2;
        b.Beam(Geo.Mirror(end) with { Y = end.Y - high * 0.3f }, end with { Y = end.Y - high * 0.3f }, thick, high * 2.7f, Vector3.UnitY);
    }

    private void Frames(MeshBuilder b, Detail detail)
    {
        if (detail.Quality < 0.12f) return;
        bool deck = D.Cabin is not null;
        float every = (deck ? 1.15f : R.Length < 9 ? 0.45f : 0.95f) / Geo.Lerp(0.55f, 1, detail.Quality), thick = Math.Clamp(0.025f + R.Length * 0.0025f, 0.03f, 0.075f);
        int segments = deck ? 1 : detail.Between(1, 4), count = Math.Max(3, Geo.Round(R.Length * 0.84f / every));
        b.With((deck ? Colors.Trim : Colors.Inside) * 0.86f, Atlas.Timber);
        for (int k = 0; k <= count; k++)
        {
            float t = Geo.Lerp(0.07f, 0.92f, k / (float)count), low = InnerLow(t), high = Form.RailY(t) - 0.01f;
            if (Inner(t, Geo.Lerp(low, high, 0.7f)).X < thick * 2 || high - low < 0.1f) continue;
            for (int side = 1; side >= -1; side -= 2)
            {
                var rings = Enumerable.Range(0, segments + 1).Select(i =>
                {
                    var p = Inner(t, Geo.Lerp(low, high, i / (float)segments));
                    float inside = MathF.Max(0, p.X - thick);
                    return new[] { Side(p with { X = p.X + 0.01f, Z = p.Z - thick / 2 }, side), Side(p with { X = inside, Z = p.Z - thick / 2 }, side), Side(p with { X = inside, Z = p.Z + thick / 2 }, side), Side(p with { X = p.X + 0.01f, Z = p.Z + thick / 2 }, side) };
                }).ToList();
                b.Loft(rings, [true, true, true, false], false, false);
            }
        }
    }
}
