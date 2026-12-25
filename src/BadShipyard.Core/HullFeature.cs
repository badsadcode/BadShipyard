using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Planking inside and out, keel and stems, rail and frames.</summary>
public sealed class HullFeature(ShipDesign design) : Feature(design)
{
    /// <summary>Bottom paint ends a little above the water.</summary>
    private const float BootTop = 0.07f;
    /// <summary>How far a stem may stray from its curve, in widths of the keel.</summary>
    private const float MaxBulge = 0.4f;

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
                    float mid = Form.Corner > 0 ? Form.Corner : 0.45f, u0 = j == 0 ? 0 : mid, u1 = j == 0 ? mid : 1;
                    Vector3 p0 = Form.Point(a, u0), p1 = Form.Point(b, u0), p2 = Form.Point(b, u1), p3 = Form.Point(a, u1);
                    solids.Quad(S(p0), S(p1), S(p2), S(p3), S((p0 + p1 + p2 + p3) / 4 - new Vector3(0, 0.5f, p0.Z)));
                }
                Vector3 ia = Inner(a, oa.Y), ib = Inner(b, ob.Y);
                solids.Quad(S(oa), S(ob), S(ib), S(ia), Vector3.UnitY);
                Vector3 la = Inner(a, WalkLow(a)), lb = Inner(b, WalkLow(b));
                solids.Quad(S(la), S(lb), S(ib), S(ia), new Vector3(-side, 0, 0));
            }
        }
        foreach (int end in FlatEnds)
        {
            Vector3 low = Form.Point(end, Form.Corner > 0 ? Form.Corner : 0.3f), high = Form.PointAtHeight(end, D.EndTop(end)), outward = new(0, 0, end == 0 ? -1 : 1), inward = -outward * Form.Wall;
            solids.Quad(low, Geo.Mirror(low), Geo.Mirror(high), high, outward);
            if (D.Ramped(end) || D.Tall is not null) continue;
            solids.Quad(high, Geo.Mirror(high), Geo.Mirror(high) + inward, high + inward, Vector3.UnitY);
            low = Form.PointAtHeight(end, WalkLow(end));
            solids.Quad(low + inward, Geo.Mirror(low) + inward, Geo.Mirror(high) + inward, high + inward, -outward);
        }
    }

    /// <summary>Stations of the ends that are flat: 0 for the stern, 1 for the bow.</summary>
    private IEnumerable<int> FlatEnds { get { if (Form.HasTransom) yield return 0; if (Form.HasFlatBow) yield return 1; } }
    private bool Dugout => R.Hull == HullKind.Dugout;
    private bool Planked => R.Cover == Cover.Planks;
    /// <summary>Bundles of reeds bulge out between the ropes that hold them, by this share of their width.</summary>
    private const float Bulge = 0.3f;

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        int first = b.TriangleCount;
        BuildShell(b, detail);
        if (detail.Rooms && D.Tall is { } tall) b.CutOut(first, tall.Holes);
        Inside(b, detail);
        if (detail.Rooms && D.Tall is { } plan) b.CutOut(first, plan.SternHoles(D));
        Backbone(b, detail);
        // A closed deck has no rail, and reeds have a bundle there.
        if (R.Layout != Layout.Covered && R.Cover != Cover.Reeds) Rail(b, detail);
        if (detail.Close && !Dugout && R.Layout != Layout.Covered && R.Cover != Cover.Reeds) Frames(b, detail);
    }

    // ---------------------------------------------------------------- outer planking

    // Closer together at the ends; around a bowl at equal angles.
    private float[] Stations(int count) => Stations(Form, count);
    internal static float[] Stations(HullForm form, int count) => [.. Enumerable.Range(0, count + 1).Select(i => { float t = i / (float)count; return Geo.Lerp(t, 0.5f - 0.5f * MathF.Cos(t * MathF.PI), form.Bowl ? 1 : 0.45f); })];

    /// <summary>Girths of the lengthwise edges of the skin at a level of detail.</summary>
    internal float[] Edges(Detail detail) => Lines(detail).Edges;
    /// <summary>Where the skin at a level of detail, which is flat between its edges, has a height.</summary>
    internal Vector3 SkinAt(float t, float y, Detail detail)
    {
        var points = Edges(detail).Select(u => Form.Point(t, u)).ToArray();
        int k = Array.FindIndex(points, p => p.Y >= y);
        return k <= 0 ? Form.PointAtHeight(t, y) : Vector3.Lerp(points[k - 1], points[k], (y - points[k - 1].Y) / MathF.Max(1e-4f, points[k].Y - points[k - 1].Y));
    }
    /// <summary>How many rows of faces make one bundle of reeds.</summary>
    internal static int PerBundle(Detail detail) => detail.Level switch { 0 => detail.Quality > 0.5f ? 4 : 2, 1 => 2, _ => 1 };

    /// <summary>Girths of the edges between the planks amidships, and how many planks lie under the paint line.</summary>
    private (float[] Edges, int Painted) Lines(Detail detail)
    {
        // A shallow round bottom needs its curve even from afar, or the floor comes through it.
        int least = D.Tall is not null ? 6 : R.Draft < 0.3f && Form.Corner == 0 && !R.Clinker ? 5 : 3;
        int rows = detail.Level switch { 0 => R.Clinker ? R.Strakes : Math.Max(4, Geo.Round(R.Strakes * Geo.Lerp(0.5f, 1, detail.Quality))), 1 => Math.Max(least, (R.Strakes + 1) / 2), _ => least };
        if (R.Cover == Cover.Reeds) rows = R.Strakes * PerBundle(detail);
        var edges = Form.StrakeEdges(rows);
        if (!Planked) return (edges, 0);
        int painted = Enumerable.Range(1, rows).Count(j => Form.Point(0.5f, edges[j]).Y < BootTop + 0.02f);
        if (Form.Corner > 0) painted = Math.Clamp(painted, Array.IndexOf(edges, Form.Corner) + 1, rows - 1);
        if (detail.Level > 0 && !Colors.Decorated && !D.Closed) KeepTop(ref edges, ref painted);
        return (edges, painted);
    }

    /// <summary>The top plank has its own colour. It stays as narrow as it is close up, or the whole side would change colour with the distance.</summary>
    private void KeepTop(ref float[] edges, ref int painted)
    {
        var near = Lines(new Detail(0, 1, false));
        float top = Girth(near, 0.5f, near.Edges.Length - 2);
        if (Form.Corner > 0)
        {
            // Bottom, painted side, side, top plank.
            float line = MathF.Max(Form.GirthAt(0.5f, BootTop), Form.Corner + 0.03f);
            if (top < line + 0.03f) return;
            edges = [.. edges.TakeWhile(u => u <= Form.Corner), line, top, 1];
            painted = edges.Length - 3;
        }
        else
        {
            if (top > edges[^3] + 0.02f) edges[^2] = top;
            // In a deep hull all but the top plank may lie under water; then the paint line gets the edge below.
            if (painted == edges.Length - 2 && painted > 1 && top > (near.Painted > 0 ? near.Edges[near.Painted] : 0) + 0.03f) painted--;
            // The painted bottom ends where it does close up.
            int k = Math.Max(1, painted);
            float line = near.Painted > 0 ? near.Edges[near.Painted] : 0;
            if (k < edges.Length - 2 && line > edges[k - 1] + 0.02f && line < edges[k + 1] - 0.02f) (edges[k], painted) = (line, k);
        }
    }

    /// <summary>Flush planks end exactly at the painted waterline. Overlapping ones keep their run, and the lowest are tarred.</summary>
    private float Girth((float[] Edges, int Painted) lines, float t, int j)
    {
        var (edges, painted) = lines;
        int rows = edges.Length - 1;
        if (R.Clinker || painted == 0 || painted == rows) return edges[j];
        float line = Form.GirthAt(t, BootTop);
        if (Form.Corner is > 0 and var corner)
        {
            int bottom = Array.IndexOf(edges, corner);
            if (j <= bottom) return edges[j];
            line = MathF.Max(line, corner + 0.03f);
            return j <= painted ? Geo.Lerp(corner, line, (j - bottom) / (float)(painted - bottom)) : Geo.Lerp(line, 1, Even(edges) ? (j - painted) / (float)(rows - painted) : (edges[j] - edges[painted]) / (1 - edges[painted]));
        }
        return j <= painted ? line * edges[j] / edges[painted] : Geo.Lerp(line, 1, (edges[j] - edges[painted]) / (1 - edges[painted]));
    }

    /// <summary>Whether the planks of the side are equally wide, as they are close up.</summary>
    private static bool Even(float[] edges) => MathF.Abs(edges[^1] - 2 * edges[^2] + edges[^3]) < 1e-3f;

    /// <summary>The outer skin with the flat stern: closed everywhere below the rail.</summary>
    public void BuildShell(MeshBuilder b, Detail detail)
    {
        var lines = Lines(detail);
        var (edges, painted) = lines;
        int rows = edges.Length - 1;
        float lap = R.Clinker && detail.Close ? Math.Clamp(0.012f + R.Length * 0.0011f, 0.014f, 0.034f) : 0;
        var ts = Stations(detail.Stations(R.Length));
        int n = ts.Length;
        var top = new Vector3[rows + 1, n];
        var low = new Vector3[rows + 1, n];
        for (int j = 0; j <= rows; j++)
            for (int i = 0; i < n; i++)
            {
                float t = ts[i], u = Girth(lines, t, j), fade = (Form.HasFlatBow ? 1 : Geo.Smooth((1 - t) / 0.07f)) * (Form.HasTransom ? 1 : Geo.Smooth(t / 0.07f));
                top[j, i] = Form.Point(t, u);
                if (R.Cover == Cover.Reeds) top[j, i] += Form.Normal(t, u) * fade * Bulge * MathF.Sin(MathF.PI * (j % PerBundle(detail)) / PerBundle(detail)) * Form.GirthLength / R.Strakes;
                var push = j == 0 ? Vector3.Zero : Form.Normal(t, u) * lap * fade;
                if (i == 0 || i == n - 1 && Form.HasFlatBow) push.Z = 0;
                low[j, i] = top[j, i] + push;
            }

        var rng = Rng.For(R.Seed, "planks");
        for (int j = 0; j < rows; j++)
        {
            bool last = j == rows - 1, under = j < painted;
            var color = (under ? Colors.Below : last && !Colors.Decorated && !D.Closed ? Vector3.Lerp(Colors.Hull, Dugout ? Colors.Accent : Colors.Trim, Dugout ? 0.7f : 0.85f) : Colors.Hull) * (1 + rng.Signed() * (Dugout ? 0 : (R.Clinker ? 0.07f : 0.025f) + 0.16f * R.Wear));
            var (band, v0, v1) = Planks(j, Vector3.Distance(Form.Point(0.5f, edges[j]), Form.Point(0.5f, edges[j + 1])), R.Clinker);
            // One trunk has one grain, without seams.
            if (Dugout) (band, v0, v1) = (Atlas.Timber, (rows - 1 - j) / (float)rows, (rows - j) / (float)rows);
            if (!Planked)
            {
                (band, v0, v1) = (R.Cover == Cover.Hide ? Atlas.Paint : Atlas.Timber, (rows - 1 - j) / (float)rows, (rows - j) / (float)rows);
                color = under ? Colors.Below : Colors.Hull;
            }
            // It is dark between two bundles.
            float Shade(int row) => R.Cover == Cover.Reeds && PerBundle(detail) > 1 && (j + row) % PerBundle(detail) == 0 ? 0.62f : 1;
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
                b.Grid(strip, (i, k) => band.Uv(strip[i, 0].Z + shift, k == 0 ? v1 : v0), side > 0, (i, k) => D.Aged(Planked ? color : Vector3.Lerp(Colors.Below, color, Geo.Smooth(strip[i, k].Y / 0.12f)) * Shade(k), strip[i, k].Y));
                if (lap > 0 && j > 0) b.Grid(ledge, (i, k) => band.Uv(ledge[i, 0].Z, v1), side > 0, (_, _) => color * 0.5f);
            }
        }

        foreach (int end in FlatEnds)
        {
            int i = end == 0 ? 0 : n - 1;
            float cut = D.EndTop(end);
            var outline = new List<Vector3> { top[0, i] };
            for (int j = 1; j <= rows; j++) { outline.Add(top[j, i]); if (lap > 0 && j < rows) outline.Add(low[j, i]); }
            for (int k = 0; k + 1 < outline.Count; k++)
            {
                Vector3 p = outline[k], q = outline[k + 1];
                if (p.Y >= cut) break;
                if (q.Y > cut + 1e-4f) q = Vector3.Lerp(p, q, (cut - p.Y) / (q.Y - p.Y));
                bool under = (p.Y + q.Y) / 2 < BootTop;
                var (band, v0, v1) = Planks(k, q.Y - p.Y, false);
                b.With(D.Aged(under ? Colors.Below : Colors.Hull, (p.Y + q.Y) / 2), band);
                b.Face([Geo.Mirror(p), p, q, Geo.Mirror(q)], [band.Uv(-p.X, v1), band.Uv(p.X, v1), band.Uv(q.X, v0), band.Uv(-q.X, v0)], end == 0 ? -Vector3.UnitZ : Vector3.UnitZ);
            }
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
        return Form.Inward(p, Form.Wall);
    }

    /// <summary>The same for collision. Where a flat bottom rises to the end, the side starts at its corner and not at the keel.</summary>
    private float WalkLow(float t) => Form.Corner > 0 ? MathF.Max(InnerLow(t), Form.Point(t, Form.Corner).Y + 0.01f) : InnerLow(t);

    /// <summary>The inner planking starts just under the floor, or at the bottom where there is no floor.</summary>
    private float InnerLow(float t)
    {
        float rail = Form.RailY(t);
        if (D.Closed) return D.DeckY(Form.Point(t, 1).Z) - 0.06f;
        // A bowl keeps its height all around.
        if (Form.Bowl) return D.Decks[0].Height(0) - 0.05f;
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
        int rows = D.Closed ? 1 : detail.Level switch { 0 => detail.Between(2, 5), 1 => 2, _ => 1 };
        var ts = Stations(detail.Stations(R.Length));
        // Along a level deck the planks keep their height to the ends; what goes on below the floor there is a row of its own.
        int below = R.Layout == Layout.Flat && Form.Corner == 0 && Planked && detail.Level < 2 ? 1 : 0;
        rows += below;
        var p = new Vector3[ts.Length, rows + 1];
        for (int i = 0; i < ts.Length; i++)
        {
            float low = InnerLow(ts[i]), rail = Form.RailY(ts[i]), foot = below == 0 ? low : MathF.Min(MathF.Max(low, D.Decks[0].Height(0) - 0.05f), rail);
            p[i, 0] = Inner(ts[i], low);
            for (int j = below; j <= rows; j++) p[i, j] = Inner(ts[i], Geo.Lerp(foot, rail, (j - below) / (float)(rows - below)));
        }
        if (!Planked || Form.Corner > 0 && R.Layout == Layout.Open || detail.Level > 1 && !D.Closed)
        {
            // Where the bottom is narrow a keel closes it. Under a skin there is none, a flat bottom is wider than its keel, and from afar the planking is too coarse to meet it.
            var bottom = new Vector3[ts.Length, 2];
            for (int i = 0; i < ts.Length; i++) (bottom[i, 0], bottom[i, 1]) = (Geo.Mirror(p[i, 0]), p[i, 0]);
            b.With(Colors.Inside * 0.7f, Atlas.Timber).Grid(bottom, (i, k) => Atlas.Timber.Uv(bottom[i, 0].Z, k), false);
        }
        float width = (R.Freeboard - InnerLow(0.5f)) / (rows - below);
        b.Band = Atlas.Boards;
        for (int side = 1; side >= -1; side -= 2)
        {
            var grid = new Vector3[ts.Length, 2];
            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i < ts.Length; i++) (grid[i, 0], grid[i, 1]) = (Side(p[i, j], side), Side(p[i, j + 1], side));
                var (band, v0, v1) = Planks(j + 2, width, false);
                if (Dugout || !Planked) (band, v0, v1) = (Atlas.Timber, (rows - 1 - j) / (float)rows, (rows - j) / (float)rows);
                // Darker towards the floor, where less sky gets in.
                float Light(int row) => Geo.Lerp(0.74f, 1, (j + row) / (float)rows);
                b.Grid(grid, (i, k) => band.Uv(grid[i, 0].Z, k == 0 ? v1 : v0), side < 0, (_, k) => Colors.Inside * Light(k));
            }
        }
        foreach (int end in FlatEnds)
        {
            if (D.Ramped(end) || D.Tall is not null) continue;
            float bottom = InnerLow(end), top = Form.RailY(end);
            for (int j = 0; j < rows; j++)
            {
                float y0 = Geo.Lerp(bottom, top, j / (float)rows), y1 = Geo.Lerp(bottom, top, (j + 1) / (float)rows);
                Vector3 q = Form.PointAtHeight(end, y0), r = Form.PointAtHeight(end, y1), ahead = new(0, 0, end == 0 ? Form.Wall : -Form.Wall);
                var (band, v0, v1) = Planks(j, y1 - y0, false);
                b.With(Colors.Inside * Geo.Lerp(0.8f, 1, (j + 0.5f) / rows), band);
                b.Face([Geo.Mirror(q) + ahead, q + ahead, r + ahead, Geo.Mirror(r) + ahead], [band.Uv(-q.X, v1), band.Uv(q.X, v1), band.Uv(r.X, v0), band.Uv(-r.X, v0)], ahead);
            }
        }
    }

    // ---------------------------------------------------------------- keel, stems, rail, frames

    /// <summary>Width of the keel and stems.</summary>
    public static float KeelWidth(ShipRecipe r) => r.Cover is Cover.Bark or Cover.Hide ? 0.018f + 0.003f * r.Length : Math.Clamp(0.05f + 0.0075f * r.Length, 0.07f, 0.26f);
    /// <summary>How far the stems stand out from the planking.</summary>
    public static float StemDepth(ShipRecipe r) => r.Cover is Cover.Bark or Cover.Hide ? 0.012f + 0.002f * r.Length : Math.Clamp(0.05f + 0.008f * r.Length, 0.07f, 0.26f);

    /// <summary>Lowest point of the keel at a station.</summary>
    public float KeelBottom(float t)
    {
        float s = 2 * t - 1, stem = StemDepth(R);
        // Under a flat stern the keel runs on straight, which gives the rudder something to hang on.
        if (Form.HasTransom && s < 0 && (!Form.HasFlatBow || R.Steering is Steering.Tiller or Steering.Wheel)) return -R.Draft - R.Keel;
        if (s < 0 ? Form.HasTransom : Form.HasFlatBow) return Form.KeelY(t) - R.Keel;
        return Form.KeelY(t) - Geo.Lerp(R.Keel, stem, Geo.Smooth((MathF.Abs(s) - 0.4f) / 0.6f));
    }

    /// <summary>Keel and stems, or the length of them between two stations.</summary>
    internal void Backbone(MeshBuilder b, Detail detail, float from = 0, float to = 1)
    {
        // Neither a bowl nor a boat of reeds has a keel.
        if (Form.Bowl || R.Cover == Cover.Reeds) return;
        float width = KeelWidth(R), depth = StemDepth(R);
        // Bark and hide are drawn over the wood at the ends.
        var wood = Planked ? Colors.Trim : Colors.Hull * 0.8f;
        int along = Math.Max(4, detail.Stations(R.Length) / 2), up = detail.Level switch { 0 => detail.Between(4, 9), 1 => 4, _ => 2 };
        var rings = new List<Vector3[]>();
        // Stems that curve a lot follow the edges of the planking, or a gap opens between the two from afar.
        var lines = Lines(detail);
        float[] Heights(int t)
        {
            float bulge = Enumerable.Range(0, up).Max(k => Vector3.Distance(Form.Point(t, (k + 0.5f) / up), (Form.Point(t, k / (float)up) + Form.Point(t, (k + 1f) / up)) / 2));
            return detail.Level == 0 || bulge < MaxBulge * width ? [.. Enumerable.Range(1, up).Select(k => k / (float)up)] : [.. Enumerable.Range(1, lines.Edges.Length - 1).Select(j => Girth(lines, t, j))];
        }
        if (!Form.HasTransom && from == 0) foreach (float u in Heights(0).Reverse()) Post(0, u);
        for (int i = 0; i <= along; i++)
        {
            float t = Geo.Lerp(from, to, i / (float)along);
            var p = Form.Point(t, 0);
            float bottom = KeelBottom(t);
            bool aft = t == 0 && Form.HasTransom;
            Ring(p with { Y = MathF.Min(p.Y + width, Form.Point(t, Geo.Bisect(0, 1, u => Form.Point(t, u).X >= width * 0.55f)).Y) + 0.004f }, new Vector3(0, bottom, aft ? Form.SternZ(bottom) : t == 1 ? p.Z + (Form.HasFlatBow ? 0 : depth * 0.5f) : t == 0 ? p.Z - depth * 0.5f : p.Z));
        }
        if (to == 1 && !Form.HasFlatBow) foreach (float u in Heights(1)) Post(1, u);
        b.With(wood, Atlas.Timber);
        b.Loft(rings, null, true, true, i => D.Aged(rings[i][2].Y < 0.02f ? Colors.Below : wood, rings[i][2].Y));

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
            if (u >= 1 && R.Figurehead is Figurehead.None or Figurehead.Mermaid) p += tangent * MathF.Max(0.05f, depth * 0.7f);
            Ring(p - outward * width * 0.6f, p + outward * depth);
        }
    }

    private void Rail(MeshBuilder b, Detail detail)
    {
        float lip = Math.Clamp(0.012f + R.Length * 0.002f, 0.018f, 0.045f), high = Math.Clamp(0.016f + R.Length * 0.0022f, 0.022f, 0.05f);
        var ts = Stations(detail.Stations(R.Length));
        b.With(Dugout ? Colors.Hull * 0.85f : Colors.Trim, Atlas.Timber);
        for (int side = 1; side >= -1; side -= 2)
        {
            var rings = ts.Select(t =>
            {
                var p = Form.Point(t, 1);
                if (Form.Bowl)
                {
                    Vector3 o = Form.Inward(p, -lip), n = Form.Inward(p, Form.Wall + lip * 0.6f);
                    return new[] { Side(o with { Y = p.Y - high * 1.6f }, side), Side(o with { Y = p.Y + high }, side), Side(n with { Y = p.Y + high }, side), Side(n with { Y = p.Y - high * 1.6f }, side) };
                }
                float outer = p.X + lip, inner = MathF.Max(-0.005f, p.X - Form.Wall - lip * 0.6f), y0 = p.Y - high * 1.6f, y1 = p.Y + high;
                return new[] { Side(new(outer, y0, p.Z), side), Side(new(outer, y1, p.Z), side), Side(new(inner, y1, p.Z), side), Side(new(inner, y0, p.Z), side) };
            }).ToList();
            b.Loft(rings, [true, true, true, detail.Close], false, false);

            if (!D.Closed || detail.Level > 1) continue;
            // A rubbing strake at deck height.
            var wale = ts.Where(t => t is > 0 and < 0.99f || t == 0).Select(t =>
            {
                float y = D.DeckY(Form.Point(t, 1).Z) - 0.02f;
                Vector3 p = Form.PointAtHeight(t, y + 0.07f), q = Form.PointAtHeight(t, y - 0.07f);
                return new[] { Side(q, side), Side(q + new Vector3(0.05f, 0, 0), side), Side(p + new Vector3(0.05f, 0, 0), side), Side(p, side) };
            }).ToList();
            b.Loft(wale, [true, true, true, false], true, true);
        }
        foreach (int at in D.Tall is null ? FlatEnds : [])
        {
            Vector3 end = Form.Point(at, 1) + new Vector3(lip, 0, Form.Wall * (at == 0 ? 0.5f : -0.5f));
            float thick = Form.Wall + lip * 2;
            if (D.Ramped(at))
            {
                // Posts close the open ends of the sides, and a sill carries the ramp.
                Vector3 foot = Form.PointAtHeight(at, D.EndTop(at));
                b.With(Colors.Trim, Atlas.Timber);
                foreach (int side in new[] { 1, -1 }) b.Beam(Side(foot with { X = foot.X - Form.Wall * 0.4f, Y = foot.Y - 0.1f }, side), Side(end with { X = end.X - lip - Form.Wall * 0.4f, Y = end.Y + high * 1.5f }, side), Form.Wall * 1.7f, Form.Wall * 1.5f, Vector3.UnitZ);
                b.Beam(Geo.Mirror(foot) with { Y = foot.Y - 0.05f }, foot with { Y = foot.Y - 0.05f }, Form.Wall * 1.2f, 0.09f, Vector3.UnitY);
                continue;
            }
            b.Beam(Geo.Mirror(end) with { Y = end.Y - high * 0.3f }, end with { Y = end.Y - high * 0.3f }, thick, high * 2.7f, Vector3.UnitY);
        }
    }

    private void Frames(MeshBuilder b, Detail detail)
    {
        if (detail.Quality < 0.12f) return;
        bool deck = D.Closed;
        float every = (deck ? 1.15f : R.Length < 9 ? 0.45f : 0.95f) / Geo.Lerp(0.55f, 1, detail.Quality), thick = Math.Clamp(0.025f + R.Length * 0.0025f, 0.03f, 0.075f);
        // Thin ribs close together carry a skin; bark has so many that they nearly touch.
        if (!Planked) (every, thick) = ((R.Cover == Cover.Bark ? 0.17f : 0.3f) / Geo.Lerp(0.45f, 1, detail.Quality), R.Cover == Cover.Bark ? 0.016f : 0.02f);
        float wide = R.Cover == Cover.Bark ? 0.05f : thick;
        int segments = deck ? 1 : detail.Between(1, 4), count = Math.Max(3, Geo.Round(R.Length * 0.84f / every));
        b.With((deck ? Colors.Trim : Colors.Inside) * 0.86f, Atlas.Timber);
        for (int k = 0; k <= count; k++)
        {
            float t = Form.Bowl ? 0.5f - 0.5f * MathF.Cos(MathF.PI * Geo.Lerp(0.12f, 0.88f, k / (float)count)) : Geo.Lerp(0.07f, 0.92f, k / (float)count), low = InnerLow(t), high = Form.RailY(t) - 0.01f;
            if (Inner(t, Geo.Lerp(low, high, 0.7f)).X < thick * 2 || high - low < 0.1f) continue;
            for (int side = 1; side >= -1; side -= 2)
            {
                var rings = Enumerable.Range(0, segments + 1).Select(i =>
                {
                    var p = Inner(t, Geo.Lerp(low, high, i / (float)segments));
                    float inside = MathF.Max(0, p.X - thick);
                    if (Form.Bowl)
                    {
                        Vector3 q = Form.Inward(p, thick), across = Geo.Safe(Vector3.Cross(p - q, Vector3.UnitY), Vector3.UnitZ) * wide / 2;
                        return new[] { Side(p + across, side), Side(q + across, side), Side(q - across, side), Side(p - across, side) };
                    }
                    return new[] { Side(p with { X = p.X + 0.01f, Z = p.Z - wide / 2 }, side), Side(p with { X = inside, Z = p.Z - wide / 2 }, side), Side(p with { X = inside, Z = p.Z + wide / 2 }, side), Side(p with { X = p.X + 0.01f, Z = p.Z + wide / 2 }, side) };
                }).ToList();
                b.Loft(rings, [true, true, true, false], false, false);
            }
        }
    }
}
