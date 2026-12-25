using System.Numerics;

namespace BadShipyard.Core;

/// <summary>What shows that a hull is not made of planks: sewn seams and lashings on bark and hide, ropes and bundles on a boat of reeds.</summary>
public sealed class CoverFeature(ShipDesign design) : Feature(design)
{
    private bool Reeds => R.Cover == Cover.Reeds;

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        if (Reeds)
        {
            Bundles(b, detail);
            foreach (bool bow in new[] { true, false }) Tip(b, detail, bow);
        }
        if (detail.Level > 1) return;
        var edges = new HullFeature(D).Edges(detail);
        if (Reeds)
        {
            int ropes = Math.Max(4, Geo.Round(R.Length / (detail.Close ? 0.62f : 0.9f)));
            for (int k = 0; k <= ropes; k++) Rope(b, detail, Geo.Lerp(0.08f, 0.92f, k / (float)ropes), edges);
            return;
        }
        if (!detail.Close) return;
        int seams = R.Cover == Cover.Bark ? Geo.Round(R.Length / 1.1f) : Geo.Round(R.Length / 1.6f);
        if (!Form.Bowl) for (int k = 1; k < seams; k++) Seam(b, k / (float)seams, edges);
        if (R.Layout == Layout.Covered) return;
        if (R.Cover == Cover.Hide) Stringers(b, detail);
        Lashings(b, detail);
    }

    private static Vector3 Side(Vector3 v, int side) => v with { X = v.X * side };

    /// <summary>A sewn and pitched seam from the bottom to the rail.</summary>
    private void Seam(MeshBuilder b, float t, float[] edges)
    {
        float half = (R.Cover == Cover.Bark ? 0.026f : 0.014f) / R.Length;
        var color = R.Cover == Cover.Bark ? Geo.Color("#4a3524") : Colors.Hull * 0.68f;
        foreach (int side in new[] { 1, -1 })
        {
            var strip = new Vector3[edges.Length, 2];
            for (int j = 0; j < edges.Length; j++)
                for (int k = 0; k < 2; k++)
                {
                    float at = t + (k * 2 - 1) * half;
                    strip[j, k] = Side(Form.Point(at, edges[j]) + Form.Normal(at, edges[j]) * 0.009f, side);
                }
            b.With(color, Atlas.Rope).Grid(strip, (j, k) => Atlas.Rope.Uv(edges[j] * Form.GirthLength, k), side < 0);
        }
    }

    /// <summary>Thin laths along the inside, under the ribs. In a bowl they make it look like the basket it is.</summary>
    private void Stringers(MeshBuilder b, Detail detail)
    {
        int rows = detail.Between(1, 3), steps = detail.Stations(R.Length);
        float low = D.Decks[0].Height(0) + 0.05f;
        b.With(Colors.Trim, Atlas.Timber);
        for (int j = 0; j < rows; j++)
            foreach (int side in new[] { 1, -1 })
                b.Loft([.. Enumerable.Range(0, steps + 1).Select(i =>
                {
                    float t = i / (float)steps;
                    if (Form.Bowl) t = 0.5f - 0.5f * MathF.Cos(t * MathF.PI); else t = Geo.Lerp(0.04f, 0.96f, t);
                    float y = Geo.Lerp(low, Form.RailY(t), (j + 0.6f) / rows);
                    Vector3 p = Form.PointAtHeight(t, y), outer = Form.Inward(p, Form.Wall - 0.004f), inner = Form.Inward(p, Form.Wall + 0.012f);
                    return new[] { Side(outer with { Y = y - 0.014f }, side), Side(outer with { Y = y + 0.014f }, side), Side(inner with { Y = y + 0.014f }, side), Side(inner with { Y = y - 0.014f }, side) };
                })], [false, true, true, detail.Quality > 0.5f], false, false);
    }

    /// <summary>The rail is bound to the skin with roots or thongs.</summary>
    private void Lashings(MeshBuilder b, Detail detail)
    {
        float lip = Math.Clamp(0.012f + R.Length * 0.002f, 0.018f, 0.045f), high = Math.Clamp(0.016f + R.Length * 0.0022f, 0.022f, 0.05f);
        int count = Math.Max(4, Geo.Round((Form.Bowl ? R.Length * 1.5f : R.Length) / 0.32f * Geo.Lerp(0.4f, 1, detail.Quality)));
        b.With(R.Cover == Cover.Bark ? Geo.Color("#d8bd84") : Palette.Hemp, Atlas.Rope);
        for (int i = 1; i < count; i++)
        {
            float t = i / (float)count;
            if (Form.Bowl) t = 0.5f - 0.5f * MathF.Cos(t * MathF.PI);
            Vector3 p = Form.Point(t, 1), o = Form.Inward(p, -lip - 0.004f), n = Form.Inward(p, Form.Wall + lip * 0.6f + 0.004f), along = Geo.Safe(Vector3.Cross(o - n, Vector3.UnitY), Vector3.UnitZ) * 0.022f;
            if (p.X < 0.05f) continue;
            foreach (int side in new[] { 1, -1 })
            {
                Vector3[] Ring(Vector3 shift) => [Side(o with { Y = p.Y - high * 1.7f } + shift, side), Side(o with { Y = p.Y + high + 0.005f } + shift, side), Side(n with { Y = p.Y + high + 0.005f } + shift, side), Side(n with { Y = p.Y - high * 1.7f } + shift, side)];
                b.Loft([Ring(-along), Ring(along)], [true, true, true, false], false, false);
            }
        }
    }

    // ---------------------------------------------------------------- reeds

    /// <summary>Half the thickness of the bundle at the rail. It always covers the edge of the inner side.</summary>
    private float Thick(float t) => Form.Wall * (0.56f + 0.08f * MathF.Sin(MathF.PI * t));

    /// <summary>The bundle that lies along each side instead of a rail.</summary>
    private void Bundles(MeshBuilder b, Detail detail)
    {
        int steps = Math.Max(5, detail.Stations(R.Length)), sides = detail.Level switch { 0 => detail.Between(6, 10), 1 => 5, _ => 4 };
        foreach (int side in new[] { 1, -1 })
            b.With(Colors.Trim, Atlas.Timber).Tube([.. Enumerable.Range(0, steps + 1).Select(i => { var p = Form.Point(i / (float)steps, 1); return Side(Form.Inward(p, Form.Wall * 0.5f), side); })],
                k => Thick(k / (float)steps), sides, false, false);
    }

    /// <summary>All bundles come together at the ends, bend up and taper to a tuft.</summary>
    internal void Tip(MeshBuilder b, Detail detail, bool bow)
    {
        float t = bow ? 1 : 0, ahead = bow ? 1 : -1, length = R.Length * 0.15f, thick = Form.Wall * 0.8f;
        int below = 4, above = detail.Level switch { 0 => 7, 1 => 4, _ => 2 };
        var path = Enumerable.Range(0, below + 1).Select(i => Form.Point(t, Geo.Lerp(0.12f, 1, i / (float)below))).ToList();
        Vector3 at = path[^1], way = Geo.Safe(at - Form.Point(t, 0.9f), Vector3.UnitY);
        float heading = MathF.Atan2(way.Y, way.Z * ahead), step = length / above;
        for (int i = 0; i < above; i++)
        {
            // Back over the boat a little at the very end.
            heading += Geo.Radians(75f / above);
            at += new Vector3(0, MathF.Sin(heading), MathF.Cos(heading) * ahead) * step;
            path.Add(at);
        }
        int all = path.Count - 1, sides = detail.Level switch { 0 => detail.Between(6, 10), 1 => 5, _ => 4 };
        float Wide(int k) => k <= below ? thick * Geo.Lerp(detail.Level > 1 ? 0.2f : 0.45f, 1, k / (float)below) : thick * Geo.Lerp(1, 0.38f, (k - below) / (float)above);
        b.With(Colors.Trim * 0.97f, Atlas.Timber).Tube(path, Wide, sides);
        if (!detail.Close) return;
        b.With(Palette.Hemp * 0.8f, Atlas.Rope);
        for (int k = below; k < all; k += 2)
        {
            Vector3 dir = Vector3.Normalize(path[k + 1] - path[k]), middle = Vector3.Lerp(path[k], path[k + 1], 0.35f);
            float r = Geo.Lerp(Wide(k), Wide(k + 1), 0.35f) * 1.08f;
            b.Tube([middle - dir * 0.022f, middle + dir * 0.022f], _ => r, sides, false, false);
        }
    }

    /// <summary>A rope around the whole boat, from bundle to bundle.</summary>
    private void Rope(MeshBuilder b, Detail detail, float t, float[] edges)
    {
        int per = HullFeature.PerBundle(detail);
        var crests = edges.Where((_, j) => per == 1 || j % per == per / 2).ToList();
        float lift = 0.3f * Form.GirthLength / R.Strakes + 0.004f;
        var path = new List<Vector3>();
        foreach (float u in crests) path.Add(Form.Point(t, u) + Form.Normal(t, u) * lift);
        // Over the bundle at the rail and down again inside.
        var rail = Form.Point(t, 1);
        float r = Thick(t) + 0.014f;
        var middle = Form.Inward(rail, Form.Wall * 0.5f);
        foreach (float a in new[] { 0f, 45, 90, 135, 185 }) path.Add(middle + new Vector3(MathF.Cos(Geo.Radians(a)), MathF.Sin(Geo.Radians(a)), 0) * r);
        foreach (int side in new[] { 1, -1 }) b.With(Palette.Hemp * 0.8f, Atlas.Rope).Tube([.. path.Select(p => Side(p with { X = MathF.Max(0.01f, p.X) }, side))], _ => 0.013f, 3, false, false);
    }
}

/// <summary>The closed deck of a kayak: skin from rail to rail, a hole to sit in, and a paddle with a blade at both ends.</summary>
public sealed class SkinDeckFeature(ShipDesign design) : Feature(design)
{
    private const float PaddleHalf = 1.12f;
    private float Middle => D.MidZ;
    /// <summary>Half the hole along the boat and across.</summary>
    private (float Long, float Wide) Hole => (0.42f, MathF.Min(0.27f, Form.Inside(Middle, Form.RailAt(Middle)) * 0.82f));
    private float Camber(float z) => 0.16f * Form.HalfBreadth(z, Form.RailAt(z));
    private float Height(float z, float x) { float half = MathF.Max(0.001f, Form.HalfBreadth(z, Form.RailAt(z))), s = Geo.Clamp01(MathF.Abs(x) / half); return Form.RailAt(z) + Camber(z) * (1 - s * s); }
    private float HoleAt(float z) { var (l, w) = Hole; float s = (z - Middle) / l; return MathF.Abs(s) >= 1 ? 0 : w * MathF.Sqrt(1 - s * s); }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        var (length, wide) = Hole;
        float aft = -R.Length * 0.46f, fore = R.Length * 0.46f, floor = D.FloorAt(Middle);
        Cell Between(float a, float b) { float ha = Form.HalfBreadth(a, Form.RailAt(a)), hb = Form.HalfBreadth(b, Form.RailAt(b)); return new(a, b, -ha, ha, -hb, hb); }
        const int count = 8;
        solids.Cells(Enumerable.Range(0, count).Select(i => Between(Geo.Lerp(aft, fore, i / (float)count), Geo.Lerp(aft, fore, (i + 1) / (float)count))), [new Hole(Middle - length, Middle + length, -wide, wide)], (z, x) => new(x, Form.RailAt(z), z), Vector3.UnitY);
        ship.Add("seat_1", "seat", "Cockpit", new(0, floor + 0.05f, Middle - 0.12f), use: new Interaction(new(0, floor, Middle), new(0, floor + 0.05f, Middle - 0.12f), "Sit"));
        if (R.OarPairs == 0) return;
        var rest = new Vector3(0, Height(Middle + length, 0) + 0.075f, Middle + length + 0.05f);
        ship.Add("paddle", "oar", "Paddle", rest, use: new Interaction(new(0, floor, Middle), rest, "Paddle"));
        ship.Controls.Add(new Control("paddle", "paddle", "Paddle", "cycle", Vector3.UnitY, 0, 1, 0, "strokes", 2.2f, true,
        [
            ShipStructure.Sampled("paddle", TrackPath.Position, 16, t => new Vector4(rest + new Vector3(0, 0.24f, -0.05f) * MathF.Abs(MathF.Sin(MathF.Tau * t)), 0)),
            // One blade after the other goes in ahead and is pulled aft.
            ShipStructure.Sampled("paddle", TrackPath.Rotation, 32, t =>
            {
                float roll = -44 * MathF.Sin(MathF.Tau * t), yaw = -30 * MathF.Sin(2 * MathF.Tau * t) * (t < 0.5f ? 1 : -1);
                var q = Geo.Turn(Vector3.UnitY, yaw) * Geo.Turn(Vector3.UnitZ, roll);
                return new Vector4(q.X, q.Y, q.Z, q.W);
            }),
        ]));
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        var (length, wide) = Hole;
        int ends = detail.Level switch { 0 => detail.Between(4, 9), 1 => 4, _ => 2 }, around = detail.Level switch { 0 => detail.Between(4, 8) * 2, 1 => 6, _ => 4 }, across = detail.Close ? 3 : 1;
        // Places along the boat, closer together around the hole.
        var zs = new List<float>();
        float sternZ = Form.Point(0, 1).Z, bowZ = Form.Point(1, 1).Z;
        for (int i = 0; i < ends; i++) zs.Add(Geo.Lerp(sternZ, Middle - length, i / (float)ends));
        for (int i = 0; i <= around; i++) zs.Add(Middle - length * MathF.Cos(MathF.PI * i / around));
        for (int i = 1; i <= ends; i++) zs.Add(Geo.Lerp(Middle + length, bowZ, i / (float)ends));
        foreach (int side in new[] { 1, -1 })
        {
            var grid = new Vector3[zs.Count, across + 2];
            for (int i = 0; i < zs.Count; i++)
            {
                float z = zs[i], inner = HoleAt(z), outer = Form.HalfBreadth(z, Form.RailAt(z) - 1e-3f);
                for (int k = 0; k <= across; k++) { float x = Geo.Lerp(MathF.Min(inner, outer), outer, k / (float)across); grid[i, k] = new(x * side, Height(z, x) + 0.004f, z); }
                // Drawn down over the edge.
                grid[i, across + 1] = new((outer + 0.006f) * side, Form.RailAt(z) - 0.03f, z);
            }
            b.With(Colors.Hull * 1.06f, Atlas.Paint).Grid(grid, (i, k) => Atlas.Paint.Uv(grid[i, k].Z, Geo.Clamp01(MathF.Abs(grid[i, k].X) * 1.6f)), side < 0);
        }
        // The hoop around the hole
        int hoop = detail.Level switch { 0 => detail.Between(10, 18), 1 => 8, _ => 5 };
        b.With(Colors.Trim, Atlas.Timber);
        var rim = Enumerable.Range(0, hoop + 1).Select(i => { float a = MathF.Tau * i / hoop, x = MathF.Cos(a) * wide, z = Middle + MathF.Sin(a) * length; return new Vector3(x, Height(z, x), z); }).ToList();
        Vector3 Out(int i) { float a = MathF.Tau * i / hoop; return Geo.Safe(new Vector3(MathF.Cos(a) * length, 0, MathF.Sin(a) * wide), Vector3.UnitX); }
        b.Loft([.. rim.Select((p, i) => new[] { p + Out(i) * 0.016f + Vector3.UnitY * -0.01f, p + Out(i) * 0.022f + Vector3.UnitY * 0.05f, p - Out(i) * 0.004f + Vector3.UnitY * 0.05f, p - Out(i) * 0.004f + Vector3.UnitY * -0.03f })], [true, true, true, false], false, false);
        if (detail.Close)
        {
            // Lines across the deck to push things under, and seams along its ridge.
            foreach (float z in new[] { Middle + length + 0.32f, Middle + length + 0.62f, Middle - length - 0.3f })
            {
                float half = Form.HalfBreadth(z, Form.RailAt(z));
                b.With(Colors.Hull * 0.45f, Atlas.Rope).Tube([.. Enumerable.Range(0, 5).Select(i => { float x = (i / 2f - 1) * half; return new Vector3(x, Height(z, x) + 0.012f, z); })], _ => 0.006f, 3, false, false);
            }
            foreach (var (from, to) in new[] { (sternZ + 0.15f, Middle - length - 0.03f), (Middle + length + 0.03f, bowZ - 0.15f) })
            {
                var ridge = new Vector3[5, 2];
                for (int i = 0; i < 5; i++) for (int k = 0; k < 2; k++) { float z = Geo.Lerp(from, to, i / 4f), x = (k * 2 - 1) * 0.008f; ridge[i, k] = new(x, Height(z, 0) + 0.012f, z); }
                b.With(Colors.Hull * 0.6f, Atlas.Rope).Grid(ridge, (i, k) => Atlas.Rope.Uv(ridge[i, k].Z, k), true);
            }
        }
        if (R.OarPairs == 0) return;
        var p = parts["paddle"].With(Colors.Spar, Atlas.Timber);
        if (detail.Level > 1) { p.Beam(new(-PaddleHalf, 0, 0), new(PaddleHalf, 0, 0), 0.03f, 0.05f, Vector3.UnitY, false); return; }
        p.Tube([new(-PaddleHalf * 0.6f, 0, 0), new(PaddleHalf * 0.6f, 0, 0)], _ => 0.016f, detail.Close ? 6 : 3, false, false);
        foreach (int side in new[] { 1, -1 })
        {
            Vector3[] Ring(float x, float half, float thick) => [new(x * side, -half, -thick), new(x * side, half, -thick), new(x * side, half, thick), new(x * side, -half, thick)];
            p.With(Colors.Spar * 0.92f, Atlas.Timber).Loft([Ring(PaddleHalf * 0.55f, 0.016f, 0.016f), Ring(PaddleHalf * 0.74f, 0.05f, 0.01f), Ring(PaddleHalf * 0.96f, 0.052f, 0.007f), Ring(PaddleHalf, 0.03f, 0.005f)]);
        }
    }
}
