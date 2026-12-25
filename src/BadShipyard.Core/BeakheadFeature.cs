using System.Numerics;

namespace BadShipyard.Core;

/// <summary>What a big ship carries ahead of its bow: a knee of timber under the bowsprit, rails that sweep up to it from both sides, a platform between them, and a figurehead.</summary>
public sealed class BeakheadFeature(ShipDesign design) : TallFeature(design)
{
    private static readonly Vector3 Gold = Palette.Brass;
    private float Size => SizeOf(D);
    private float Base => BaseOf(D);
    private static float SizeOf(ShipDesign d) => Math.Clamp(d.R.Length / 34, 0.8f, 1.3f);
    private static float BaseOf(ShipDesign d) => d.Tall!.At(d, false, 1, 0).Y;

    /// <summary>In the middle of the ship: height above the main deck at the bow, and how far ahead of the stem.</summary>
    private static Vector3 At(ShipDesign d, float up, float ahead) { float y = BaseOf(d) + up * SizeOf(d); return new(0, y, d.Form.StemZ(y) + ahead * SizeOf(d)); }
    private Vector3 At(float up, float ahead) => At(D, up, ahead);

    /// <summary>Where the rope that holds the bowsprit down is made fast.</summary>
    public static Vector3 Bobstay(ShipDesign d) => At(d, 0.46f, 1.15f);

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        Knee(b, detail);
        if (detail.Level < 2) Rails(b, detail);
        if (R.Figurehead == Figurehead.Mermaid) Mermaid(b, detail);
        else if (detail.Close) { var tip = At(0.95f, 2.4f); float r = 0.17f * Size; b.With(Gold, Atlas.Paint).Tube([tip - Vector3.UnitY * r, tip - Vector3.UnitY * r * 0.6f, tip, tip + Vector3.UnitY * r * 0.6f, tip + Vector3.UnitY * r], k => r * (k is 0 or 4 ? 0.15f : k == 2 ? 1 : 0.8f), detail.Round); }
    }

    /// <summary>Front edge and back edge, from the water up to the tip.</summary>
    private static readonly (float Up, float Ahead, float BackUp, float Back)[] Outline =
        [(-3, 0.02f, -2.9f, -0.05f), (-2, 0.24f, -1.9f, -0.1f), (-1.1f, 0.62f, -0.9f, -0.1f), (-0.35f, 1.15f, 0.5f, -0.05f), (0.25f, 1.8f, 0.44f, 1.05f), (0.75f, 2.4f, 0.9f, 2.05f)];

    private void Knee(MeshBuilder b, Detail detail)
    {
        float half = HullFeature.KeelWidth(R) * 0.5f;
        var rows = detail.Level < 2 ? Outline : [Outline[0], Outline[2], Outline[3], Outline[5]];
        b.With(Colors.Trim, Atlas.Timber).Loft([.. rows.Select((r, i) =>
        {
            Vector3 front = At(r.Up, r.Ahead), back = At(r.BackUp, r.Back), x = Vector3.UnitX * half * Geo.Lerp(1, 0.7f, i / (rows.Length - 1f));
            return new[] { back - x, back + x, front + x * 0.8f, front - x * 0.8f };
        })]);
        if (!detail.Close) return;
        // A gilded line along both sides, following the upper edge.
        b.With(Gold, Atlas.Paint);
        foreach (int side in new[] { 1, -1 })
        {
            Vector3 x = Vector3.UnitX * side * half;
            Vector3[] line = [At(-0.5f, 0.35f), At(-0.1f, 0.85f), At(0.3f, 1.45f), At(0.72f, 2.1f)];
            b.Tube([.. line.Select((p, i) => p + x * Geo.Lerp(0.92f, 0.72f, i / 3f))], _ => 0.03f * Size, 5);
        }
    }

    /// <summary>One of the rails on the port side, from the planking to the knee.</summary>
    private Vector3 Rail(bool upper, float t)
    {
        float s = Size, stem = At(0, 0).Z;
        float up = upper ? R.Bulwark / s - 0.3f : 0.12f, back = upper ? -2.4f : -1.7f;
        float y = Base + up * s, z = stem + back * s;
        var from = new Vector3(Form.HalfBreadth(z, y) + 0.01f, y, z);
        var to = At(upper ? 0.98f : 0.52f, upper ? 1.95f : 1.7f) + Vector3.UnitX * 0.13f * s;
        var bend = new Vector3(Form.HalfBreadth(stem - 1.2f * s, y) + 0.32f * s, MathF.Min(from.Y, to.Y) - (upper ? 0.5f : 0.22f) * s, stem + 0.1f * s);
        return Vector3.Lerp(Vector3.Lerp(from, bend, t), Vector3.Lerp(bend, to, t), t);
    }

    private void Rails(MeshBuilder b, Detail detail)
    {
        int count = detail.Close ? detail.Between(6, 12) : 5;
        float s = Size;
        foreach (int side in new[] { 1, -1 })
        {
            Vector3 S(Vector3 p) => p with { X = p.X * side };
            foreach (bool upper in new[] { true, false })
            {
                float broad = 0.065f * s, tall = (upper ? 0.1f : 0.075f) * s;
                b.With(upper ? Gold : Colors.Trim, upper ? Atlas.Paint : Atlas.Timber).Loft([.. Enumerable.Range(0, count + 1).Select(i =>
                {
                    // It grows out of the planking.
                    float t = i / (float)count, grown = Geo.Lerp(0.3f, 1, Geo.Smooth(t / 0.3f)), wide = broad * grown, high = tall * grown;
                    Vector3 p = Rail(upper, t), way = Vector3.Normalize((Rail(upper, MathF.Min(1, t + 0.05f)) - Rail(upper, MathF.Max(0, t - 0.05f))) with { Y = 0 }), across = new Vector3(way.Z, 0, -way.X) * wide, up = Vector3.UnitY * high;
                    return new[] { S(p - across - up), S(p + across - up), S(p + across + up), S(p - across + up) };
                })]);
            }
            if (!detail.Close) continue;
            // Timbers from the upper rail over the lower one and in to the knee.
            b.With(Colors.Trim, Atlas.Timber);
            foreach (float t in new[] { 0.42f, 0.6f, 0.78f })
            {
                Vector3 a = Rail(true, t), c = Rail(false, t), foot = At(Geo.Lerp(-1.25f, 0.25f, (t - 0.42f) / 0.36f), Geo.Lerp(0.42f, 1.5f, (t - 0.42f) / 0.36f)) + Vector3.UnitX * 0.08f;
                b.Tube([S(a), S(c + new Vector3(0.03f, 0, 0)), S(Vector3.Lerp(c, foot, 0.55f) + new Vector3(0.1f, -0.12f, 0) * s), S(foot)], k => Geo.Lerp(0.055f, 0.045f, k / 3f) * s, 5);
            }
        }
        // The platform between the lower rails, open at the stem.
        const int rows = 6;
        var floor = new Vector3[rows + 1, 2];
        for (int i = 0; i <= rows; i++) { var p = Rail(false, Geo.Lerp(0.2f, 0.93f, i / (float)rows)); (floor[i, 0], floor[i, 1]) = (p with { X = -p.X }, p); }
        foreach (float down in new[] { 0, 0.05f })
        {
            var sheet = new Vector3[rows + 1, 2];
            for (int i = 0; i <= rows; i++) for (int k = 0; k < 2; k++) sheet[i, k] = floor[i, k] - Vector3.UnitY * down;
            b.With(Colors.Deck, Atlas.Boards).Grid(sheet, (i, k) => Atlas.Boards.Uv(sheet[i, 0].Z, k), down > 0);
        }
    }

    // ---------------------------------------------------------------- figurehead

    /// <summary>She leans ahead under the bowsprit, her arms along the rails, her tail around the knee.</summary>
    private void Mermaid(MeshBuilder b, Detail detail)
    {
        float h = 2.3f * Size;
        Vector3 hip = At(0.55f, 2.5f), up = Vector3.Normalize(new(0, 1, 0.42f)), ahead = Vector3.Normalize(new(0, -0.42f, 1));
        int round = detail.Level switch { 0 => detail.Between(7, 12), 1 => 6, _ => 4 };
        Vector3 P(float x, float y, float z) => hip + (Vector3.UnitX * x + up * y + ahead * z) * h;
        Vector3 skin = Gold * 1.08f, robe = Colors.Accent, scale = new(0.16f, 0.36f, 0.33f), hair = Gold * 0.62f;
        // Rounds across the body: height, half width, half depth, and how far ahead the middle is.
        void Body(Vector3 color, params (float Y, float X, float Z, float Ahead)[] rings) => b.With(color, Atlas.Paint).Loft([.. rings.Select(r => Enumerable.Range(0, round).Select(i => { float a = MathF.Tau * i / round; return P(r.X * MathF.Cos(a), r.Y, r.Ahead + r.Z * MathF.Sin(a)); }).ToArray())]);

        // Tail, hips first, along the front of the knee and out to a fin.
        (Vector3 At, float R)[] tail = [(P(0, 0.05f, 0), 0.1f * h), (At(0.2f, 2.12f), 0.1f * h), (At(-0.3f, 1.42f), 0.083f * h), (At(-0.95f, 0.88f), 0.058f * h), (At(-1.55f, 0.72f), 0.036f * h), (At(-1.95f, 0.78f), 0.02f * h)];
        b.With(scale, Atlas.Paint).Tube([.. tail.Select(t => t.At)], k => tail[k].R, round);
        if (detail.Level < 2)
        {
            Vector3 root = tail[^1].At, down = Vector3.Normalize(tail[^1].At - tail[^2].At);
            foreach (int side in new[] { 1, -1 })
            {
                Vector3 tip = root + down * 0.2f * h + new Vector3(side * 0.17f * h, 0, 0.05f * h), low = root + down * 0.11f * h, high = root + new Vector3(side * 0.1f * h, 0, 0.03f * h) + down * 0.01f * h;
                foreach (int face in new[] { 1, -1 }) b.Quad(root, low, tip, high, Vector3.UnitZ * face, 0.2f, 0.6f);
            }
        }
        Body(robe, (0.02f, 0.108f, 0.095f, 0), (0.09f, 0.1f, 0.085f, 0), (0.18f, 0.074f, 0.064f, 0), (0.28f, 0.092f, 0.084f, 0.012f), (0.345f, 0.1f, 0.08f, 0.008f), (0.385f, 0.098f, 0.06f, 0));
        Body(skin, (0.375f, 0.1f, 0.055f, 0), (0.41f, 0.106f, 0.046f, -0.004f), (0.435f, 0.06f, 0.036f, 0), (0.455f, 0.032f, 0.032f, 0), (0.49f, 0.031f, 0.031f, 0.006f));
        Body(skin, (0.476f, 0.022f, 0.026f, 0.022f), (0.495f, 0.045f, 0.05f, 0.014f), (0.535f, 0.055f, 0.064f, 0.012f), (0.575f, 0.055f, 0.064f, 0.008f), (0.612f, 0.036f, 0.044f, 0.002f));
        // Hair, over the head and down her back.
        Body(hair, (0.632f, 0.02f, 0.03f, -0.006f), (0.61f, 0.052f, 0.056f, -0.01f), (0.56f, 0.066f, 0.05f, -0.03f), (0.48f, 0.075f, 0.036f, -0.05f), (0.38f, 0.095f, 0.032f, -0.075f), (0.27f, 0.075f, 0.026f, -0.1f), (0.19f, 0.02f, 0.012f, -0.12f));
        if (detail.Level > 1) return;
        foreach (int side in new[] { 1, -1 })
        {
            var hand = Rail(true, 0.88f);
            Vector3 shoulder = P(side * 0.098f, 0.4f, -0.004f), elbow = P(side * 0.17f, 0.27f, -0.03f), end = new(hand.X * side, hand.Y + 0.06f * h, hand.Z);
            b.With(skin, Atlas.Paint).Tube([shoulder, elbow, end], k => h * (k == 0 ? 0.034f : k == 1 ? 0.027f : 0.021f), Math.Max(4, round - 3));
            if (!detail.Close) continue;
            b.With(robe, Atlas.Paint).Tube([shoulder + (shoulder - elbow) * 0.12f, Vector3.Lerp(shoulder, elbow, 0.45f)], k => h * (k == 0 ? 0.042f : 0.04f), Math.Max(4, round - 3));
        }
        if (!detail.Close) return;
        // A belt, a crown, and a face to speak of.
        Body(skin, (0.0f, 0.115f, 0.102f, 0), (0.03f, 0.117f, 0.104f, 0));
        for (int i = 0; i < 7; i++)
        {
            float a = MathF.PI * (i / 6f), x = 0.053f * MathF.Cos(a), z = 0.05f * MathF.Sin(a) - 0.004f;
            b.With(skin, Atlas.Paint).Tube([P(x, 0.612f, z), P(x * 1.12f, 0.612f + (i % 2 == 0 ? 0.022f : 0.036f), z * 1.12f)], k => h * (k == 0 ? 0.012f : 0.002f), 4, false);
        }
        b.With(skin, Atlas.Paint).Tube([P(0, 0.556f, 0.07f), P(0, 0.531f, 0.082f)], k => h * (k == 0 ? 0.005f : 0.011f), 4);
        foreach (int side in new[] { 1, -1 }) b.With(new Vector3(0.12f), Atlas.Plain).Tube([P(side * 0.022f, 0.556f, 0.062f), P(side * 0.0225f, 0.556f, 0.0715f)], _ => h * 0.0065f, 5, false);
    }
}
