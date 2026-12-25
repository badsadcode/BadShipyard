using System.Numerics;

namespace BadShipyard.Core;

/// <summary>What the stems of a pointed ship grow into: a curl or a dragon at the bow, a curl at the stern.</summary>
public sealed class StemheadFeature(ShipDesign design) : Feature(design)
{
    public override void Build(PartMeshes parts, Detail detail)
    {
        BuildHead(parts.Hull, detail, true);
        BuildHead(parts.Hull, detail, false);
    }

    internal void BuildHead(MeshBuilder b, Detail detail, bool bow)
    {
        if (R.Figurehead == Figurehead.None || !bow && Form.HasTransom) return;
        if (R.Figurehead == Figurehead.Ferro) { if (bow) Ferro(b, detail); return; }
        if (bow && R.Figurehead == Figurehead.Dragon) Dragon(b, detail); else Curl(b, detail, bow);
    }

    /// <summary>Follows a heading that changes along the way, in the plane of the keel.</summary>
    /// <param name="turn">Degrees per metre at a share of the length; positive bends back over the ship.</param>
    private List<(Vector3 At, Vector3 Out)> Path(bool bow, float length, int steps, Func<float, float> turn)
    {
        float t = bow ? 1 : 0, ahead = bow ? 1 : -1;
        Vector3 at = Form.Point(t, 1), tangent = Geo.Safe(at - Form.Point(t, 0.97f), Vector3.UnitY);
        float heading = MathF.Atan2(tangent.Y, tangent.Z * ahead);
        var path = new List<(Vector3, Vector3)>();
        const int fine = 8;
        for (int i = 0; i <= steps * fine; i++)
        {
            var direction = new Vector3(0, MathF.Sin(heading), MathF.Cos(heading) * ahead);
            if (i % fine == 0) path.Add((at, new Vector3(0, -MathF.Cos(heading), MathF.Sin(heading) * ahead)));
            float step = length / (steps * fine);
            at += direction * step;
            heading += Geo.Radians(turn((i + 0.5f) / (steps * fine))) * step;
        }
        return path;
    }

    private (float Width, float Inner, float Outer) Stem => (HullFeature.KeelWidth(R), HullFeature.KeelWidth(R) * 0.8f, HullFeature.StemDepth(R));

    private Vector3[] Ring((Vector3 At, Vector3 Out) p, float scale)
    {
        var (width, inner, outer) = Stem;
        var side = Vector3.UnitX * width / 2 * scale;
        Vector3 low = p.At - p.Out * inner * scale, high = p.At + p.Out * outer * scale;
        return [low - side, low + side, high + side * 0.75f, high - side * 0.75f];
    }

    /// <summary>The iron at the bow of a gondola: a tall blade with a rounded head and six teeth that point ahead.</summary>
    private void Ferro(MeshBuilder b, Detail detail)
    {
        float s = R.Length * 0.078f;
        var foot = Form.Point(1, 1);
        var steel = Vector3.Lerp(new(0.62f, 0.65f, 0.68f), Stain.Rust, R.Wear * 0.8f);
        // Below the rail it follows the stem.
        float Stem(float y) => y >= 0 ? 0 : Form.StemZ(foot.Y + y * s) - foot.Z + HullFeature.StemDepth(R) * 0.75f * MathF.Min(1, -y * 3);
        Vector3 P(float y, float z) => foot + new Vector3(0, y * s, z * s + Stem(y));
        float thick = 0.012f + s * 0.02f;
        Vector3[] Ring(float y, float back, float front) => [P(y, back) - Vector3.UnitX * thick, P(y, back) + Vector3.UnitX * thick, P(y, front) + Vector3.UnitX * thick, P(y, front) - Vector3.UnitX * thick];
        b.With(steel, Atlas.Paint);
        b.Loft(detail.Level > 1 ? [Ring(-0.75f, -0.12f, 0.12f), Ring(0.95f, -0.1f, 0.42f)]
            : [Ring(-0.95f, -0.12f, 0.04f), Ring(-0.6f, -0.12f, 0.07f), Ring(-0.3f, -0.12f, 0.1f), Ring(0, -0.12f, 0.13f), Ring(0.42f, -0.1f, 0.13f), Ring(0.55f, -0.12f, 0.3f), Ring(0.78f, -0.14f, 0.5f), Ring(0.97f, -0.02f, 0.44f), Ring(1.04f, 0.1f, 0.3f)]);
        if (detail.Level > 1) return;
        for (int i = 0; i < 6; i++)
        {
            float y = 0.36f - i * 0.105f, root = 0.08f;
            b.Loft([Ring2(y, root), Ring2(y, 0.4f)]);
            Vector3[] Ring2(float at, float z) => [P(at - 0.036f, z) - Vector3.UnitX * thick, P(at - 0.036f, z) + Vector3.UnitX * thick, P(at + 0.036f, z) + Vector3.UnitX * thick, P(at + 0.036f, z) - Vector3.UnitX * thick];
        }
    }

    private void Curl(MeshBuilder b, Detail detail, bool bow)
    {
        float size = R.Length * 0.075f, length = size * 2.9f;
        int steps = detail.Level switch { 0 => detail.Between(10, 20), 1 => 9, _ => 5 };
        // Straight at first, then ever tighter.
        var path = Path(bow, length, steps, s => s < 0.18f ? 12 / size : Geo.Lerp(70, 520, MathF.Pow((s - 0.18f) / 0.82f, 1.7f)) / size);
        b.With(Colors.Trim, Atlas.Timber).Loft([.. path.Select((p, i) => Ring(p, Geo.Lerp(1, 0.38f, i / (float)steps)))], null, false, true);
        if (!detail.Close) return;
        var (end, _) = path[^1];
        float r = Stem.Width * 0.42f;
        b.With(Colors.Decorated ? Colors.Accent : Colors.Trim, Atlas.Paint).Tube([end - Vector3.UnitX * r * 0.9f, end - Vector3.UnitX * r * 0.6f, end + Vector3.UnitX * r * 0.6f, end + Vector3.UnitX * r * 0.9f], k => k is 0 or 3 ? r * 0.6f : r, 6);
    }

    private void Dragon(MeshBuilder b, Detail detail)
    {
        float size = R.Length * 0.075f, length = size * 1.75f;
        int steps = detail.Level switch { 0 => detail.Between(6, 11), 1 => 5, _ => 3 };
        // An S: back over the ship, then forward again to the head.
        var path = Path(true, length, steps, s => s < 0.45f ? 38 / size : -Geo.Lerp(30, 175, (s - 0.45f) / 0.55f) / size);
        b.With(Colors.Trim, Atlas.Timber).Loft([.. path.Select((p, i) => Ring(p, Geo.Lerp(1, 0.72f, i / (float)steps)))], null, false, false);

        var (neck, back) = path[^1];
        // The head looks ahead and a little down; "top" is where the neck's front edge led.
        var ahead = Vector3.Normalize(new Vector3(0, -0.12f, 1));
        var up = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitX));
        if (up.Y < 0) up = -up;
        float unit = size * 0.36f;
        neck -= up * unit * 0.1f;
        Vector3 P(float x, float y, float z) => neck + Vector3.UnitX * x * unit + up * y * unit + ahead * z * unit;
        Vector3[] Head(float z, float half, float low, float high) => [P(-half, low, z), P(half, low, z), P(half * 0.72f, high, z), P(-half * 0.72f, high, z)];
        b.Loft([Head(-0.55f, 0.30f, -0.45f, 0.30f), Head(0, 0.44f, -0.30f, 0.62f), Head(0.55f, 0.40f, -0.06f, 0.58f), Head(1.15f, 0.27f, 0.04f, 0.36f), Head(1.75f, 0.24f, 0.08f, 0.44f), Head(1.95f, 0.15f, 0.12f, 0.30f)]);
        if (detail.Level > 1) return;
        b.Loft([Head(-0.2f, 0.32f, -0.52f, -0.22f), Head(0.5f, 0.27f, -0.50f, -0.28f), Head(1.35f, 0.18f, -0.42f, -0.24f), Head(1.6f, 0.10f, -0.33f, -0.22f)]);
        b.With(Colors.Accent, Atlas.Paint).Loft([Head(0.2f, 0.12f, -0.2f, -0.12f), Head(1.3f, 0.10f, -0.13f, -0.06f), Head(1.95f, 0.04f, -0.26f, -0.2f)]);
        if (!detail.Close) return;
        b.With(Colors.Second * 1.05f, Atlas.Paint);
        foreach (int side in new[] { -1, 1 })
        {
            // Eyes, and ears that lie back.
            b.Color = Colors.Second * 1.05f;
            b.Tube([P(side * 0.28f, 0.42f, 0.32f), P(side * 0.43f, 0.44f, 0.36f)], k => unit * (k == 0 ? 0.13f : 0.07f), 6, false);
            b.Color = Colors.Trim * 0.9f;
            b.Loft([[P(side * 0.14f, 0.5f, 0.1f), P(side * 0.34f, 0.42f, 0.1f), P(side * 0.3f, 0.42f, -0.2f), P(side * 0.14f, 0.5f, -0.2f)], [P(side * 0.36f, 1.0f, -0.55f), P(side * 0.44f, 0.96f, -0.55f), P(side * 0.43f, 0.95f, -0.66f), P(side * 0.36f, 0.99f, -0.66f)]]);
            // Teeth
            b.Color = new Vector3(0.93f, 0.89f, 0.78f);
            foreach (float z in new[] { 0.95f, 1.6f }) b.Tube([P(side * 0.19f, 0.08f, z), P(side * 0.17f, -0.14f, z + 0.03f)], k => unit * (k == 0 ? 0.05f : 0.002f), 3, false, false);
        }
        // A crest down the back of the neck
        b.With(Colors.Accent, Atlas.Paint);
        for (int i = 1; i < path.Count - 1; i++)
        {
            Vector3 one = path[i].At - path[i].Out * Stem.Inner * 0.8f, two = path[i + 1].At - path[i + 1].Out * Stem.Inner * 0.75f, tip = Vector3.Lerp(one, two, 0.1f) - path[i].Out * size * 0.17f;
            float x = Stem.Width * 0.16f;
            Vector3 w = Vector3.UnitX * x;
            b.Face([one + w, two + w, tip], [default, default, default], Vector3.UnitX);
            b.Face([one - w, two - w, tip], [default, default, default], -Vector3.UnitX);
            b.Face([two - w, two + w, tip], [default, default, default], two - one);
            b.Face([one - w, one + w, tip], [default, default, default], one - two);
        }
    }
}
