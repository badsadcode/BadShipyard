using System.Numerics;

namespace BadShipyard.Core;

/// <summary>What a big ship shows to those behind it: the captain's windows between gilded pillars, a carved crest with lanterns, and a gallery at each corner.</summary>
public sealed partial class CastleFeature
{
    private static readonly Vector3 Gold = Palette.Brass;
    private Hole[] SternWindows() => [.. T.SternWindows(D)];
    /// <summary>A place on the stern, raised from it.</summary>
    private Vector3 On(float y, float x, float off) => Stern(y, x) + Astern * off;

    // ---------------------------------------------------------------- lanterns

    /// <summary>One in the middle of the crest, and on a wide stern one at each corner.</summary>
    private IEnumerable<(string Id, string Label, float X, float Size)> Lamps()
    {
        yield return ("stern_lantern", "Stern lantern", 0, 2.6f);
        float x = Half(SternTop) * 0.8f;
        if (x < 1.6f) yield break;
        yield return ("stern_lantern_port", "Stern lantern, port", x, 2.1f);
        yield return ("stern_lantern_starboard", "Stern lantern, starboard", -x, 2.1f);
    }

    private void SternLanterns(ShipStructure ship)
    {
        foreach (var (id, label, x, size) in Lamps())
        {
            // The post is part of the lantern and stands on the crest.
            float high = 0.46f * size;
            var foot = Stern(SternTop, x) + new Vector3(0, 0.05f + Rises(x), Form.Wall / 2);
            ship.Add(id, "lantern", label, foot + new Vector3(0, high, 0), use: new Interaction(new(x, T.FloorAt(D, foot.Z + 0.6f), foot.Z + 0.6f), foot + new Vector3(0, high * 0.7f, 0), "Light"));
            ship.BelongsTo("prop_" + id);
            ship.AddProp("prop_" + id, "lantern", label, foot, Geo.Turn(Vector3.UnitY, 180), new(0.22f * size, high, 0.22f * size), Mount.Floor, Rng.For(R.Seed, "prop_" + id).Next(), ["metal", "light", "post"], null, new PropUse("light", new(0, high - 0.195f * size, 0)));
        }
    }

    // ---------------------------------------------------------------- crest

    /// <summary>How far the carved upper edge rises over the sides, highest in the middle.</summary>
    private float Rises(float x)
    {
        float s = MathF.Abs(x) / Half(SternTop);
        return s > 0.62f ? 0 : 0.62f * MathF.Pow(MathF.Cos(MathF.PI / 2 * s / 0.62f), 0.8f);
    }

    private void Crest(MeshBuilder b, Detail detail)
    {
        float half = Half(SternTop) + 0.05f, base_ = SternTop;
        int count = detail.Level switch { 0 => detail.Between(8, 20), 1 => 8, _ => 4 };
        float[] xs = [.. Enumerable.Range(0, count + 1).Select(i => Geo.Lerp(-half, half, i / (float)count))];
        Vector3 facing = Astern, thick = -facing * Form.Wall;
        // Upright from the stern on, so that it leans like the rest.
        Vector3 P(float x, float up) => Stern(base_ + up, x);
        for (int i = 0; i < count; i++)
        {
            float a = xs[i], c = xs[i + 1], ha = Rises(a), hc = Rises(c);
            if (ha + hc > 0.01f)
            {
                // Boards lie level and are cut along the curve.
                Vector2 Uv(float x, float up) => b.Band.Uv(x * 0.25f, 1 - up / 0.7f);
                Vector2[] uv() => [Uv(a, 0), Uv(c, 0), Uv(c, hc), Uv(a, ha)];
                Vector3[] at = [P(a, 0), P(c, 0), P(c, hc), P(a, ha)];
                b.With(Upper, Atlas.Boards).Face(at, uv(), facing);
                b.With(Colors.Inside, Atlas.Boards).Face([.. at.Select(p => p + thick)], uv(), -facing);
            }
        }
        // The cap that follows the curve.
        var out_ = facing * 0.06f;
        b.With(Gold, Atlas.Paint).Loft([.. xs.Select(x => { float up = Rises(x); return new[] { P(x, up - 0.05f) + out_, P(x, up + 0.06f) + out_, P(x, up + 0.06f) + thick - out_, P(x, up - 0.05f) + thick - out_ }; })]);
        if (detail.Level > 1) return;
        // In the middle what the ship is proud of.
        float s = 0.34f, y = base_ + 0.02f;
        Vector3 Place(Vector2 p, float off) => On(y + p.Y * s, p.X * s, off);
        if (R.Flag == Flag.JollyRoger) Emblem.Skull(b, Place, facing, Gold * 1.05f, Colors.Hull * 0.5f, detail.Close, Atlas.Paint, 0.035f);
        else if (detail.Close) Rosette(b, y, 0, 0.34f);
        if (!detail.Close) return;
        foreach (int side in new[] { 1, -1 }) { Scroll(b, base_ - 0.32f, side * 0.62f, side, half * 0.42f, 0.24f); Rosette(b, base_ - 0.36f, side * half * 0.8f, 0.17f); }
    }

    // ---------------------------------------------------------------- wall

    private void SternWall(MeshBuilder b, Detail detail)
    {
        float rail = Form.RailY(0) - 0.01f, floor = SternDeck + T.Rise;
        var windows = SternWindows();
        Vector3 facing = Astern, behind = -facing * Form.Wall;
        Vector3 Inner(float y, float x) => Stern(y, x) + behind;
        int first = b.TriangleCount;
        b.With(Upper, Atlas.Boards).Boarded(SternCells(rail, floor, 2), [], Stern, facing);
        if (detail.Rooms) b.With(Lining, Atlas.Boards).Boarded(SternCells(SternDeck - 0.06f, floor - 0.05f, 2), [], Inner, -facing);
        if (detail.Rooms) b.CutOut(first, T.SternHoles(D));
        b.With(Colors.Hull, Atlas.Boards).Boarded(SternCells(floor, SternTop, 1), [], Stern, facing);
        b.With(Colors.Inside, Atlas.Boards).Boarded(SternCells(floor - 0.05f, SternTop, 1), [], Inner, -facing);
        foreach (var w in windows)
        {
            if (!detail.Rooms) b.With(Pane, Atlas.Plain).Quad(On(w.A0, w.B0, 0.05f), On(w.A1, w.B0, 0.05f), On(w.A1, w.B1, 0.05f), On(w.A0, w.B1, 0.05f), facing);
            else
            {
                Reveal(b, w, Stern, Inner);
                Bars(b, w, (y, x) => Stern(y, x) + behind / 2, Colors.Sail * 0.9f, detail.Close ? 5 : 2, detail.Close ? 3 : 2);
                if (detail.Close) Casing(b, w, Inner, -facing, 0.07f);
            }
        }
        if (detail.Level > 1) return;

        // The painted field around the windows goes on below the rail of the hull.
        float low = windows.Length > 0 ? windows[0].A0 : rail, foot = low - 0.52f, high = windows.Length > 0 ? windows[0].A1 : floor - 0.3f;
        const float lift = 0.022f;
        if (low < rail)
        {
            first = b.TriangleCount;
            b.With(Upper, Atlas.Boards).Boarded(SternCells(foot, rail, 2), [], (y, x) => On(y, x, lift), facing);
            if (detail.Rooms) b.CutOut(first, T.SternHoles(D));
        }
        // Mouldings across, wood and gold by turns.
        void Across(float y, float thick, float deep, bool gold)
        {
            float half = Half(y) + 0.02f;
            b.With(gold ? Gold : Colors.Trim, gold ? Atlas.Paint : Atlas.Timber).Beam(On(y, -half, deep / 2), On(y, half, deep / 2), deep, thick, Vector3.UnitY);
        }
        Across(foot, 0.16f, 0.14f, false);
        Across(foot + 0.11f, 0.05f, 0.1f, true);
        Across(low - 0.09f, 0.1f, 0.2f, false);
        Across(low - 0.025f, 0.035f, 0.17f, true);
        Across(high + 0.08f, 0.09f, 0.14f, true);
        Across(floor + 0.02f, 0.13f, 0.18f, false);
        // Pillars between the windows, with a foot and a head.
        if (windows.Length > 0)
        {
            float gap = windows.Length > 1 ? windows[1].B0 - windows[0].B1 : 0.24f, wide = gap * 0.6f;
            for (int i = 0; i <= windows.Length; i++)
            {
                float x = i == 0 ? windows[0].B0 - gap / 2 : windows[i - 1].B1 + gap / 2;
                b.With(Colors.Trim, Atlas.Timber).Beam(On(low, x, 0.045f), On(high + 0.04f, x, 0.045f), wide, 0.09f, facing, false);
                if (!detail.Close) continue;
                b.With(Gold, Atlas.Paint);
                foreach (float y in new[] { low + 0.05f, high - 0.04f }) b.Beam(On(y - 0.045f, x, 0.055f), On(y + 0.045f, x, 0.055f), wide * 1.3f, 0.125f, facing);
                b.Beam(On(low + 0.12f, x, 0.09f), On(high - 0.11f, x, 0.09f), wide * 0.3f, 0.02f, facing);
            }
        }
        if (!detail.Close) return;
        // Carving below the windows: a rosette under each, and leaves between them.
        float mid = (foot + low) / 2 + 0.01f;
        for (int i = 0; i < windows.Length; i++)
        {
            float x = (windows[i].B0 + windows[i].B1) / 2;
            Rosette(b, mid, x, 0.13f);
            foreach (int side in new[] { 1, -1 }) Leaf(b, mid, x + side * 0.17f, side, 0.24f, 0.075f);
        }
        // Consoles that carry the lowest moulding.
        int feet = windows.Length + 1;
        float reach = Half(foot - 0.3f) - 0.2f;
        for (int i = 0; i < feet; i++)
        {
            float x = Geo.Lerp(-reach, reach, feet == 1 ? 0.5f : i / (feet - 1f));
            b.With(i % 2 == 0 ? Gold : Colors.Trim, i % 2 == 0 ? Atlas.Paint : Atlas.Timber);
            b.Loft([Ring(foot - 0.07f, 0.13f, 0.07f), Ring(foot - 0.2f, 0.09f, 0.06f), Ring(foot - 0.38f, 0.02f, 0.035f)]);
            Vector3[] Ring(float y, float deep, float half) => [On(y, x - half, 0), On(y, x + half, 0), On(y, x + half, deep), On(y, x - half, deep)];
        }
    }

    // ---------------------------------------------------------------- transom

    /// <summary>Below the windows: a painted band with the name of the ship, two ports that stay shut, and timbers along the edges.</summary>
    private void Transom(MeshBuilder b, Detail detail)
    {
        float rail = Form.RailY(0), top = SternDeck + 0.1f, bottom = SternDeck - 0.9f;
        Vector3 facing = Astern;
        const float lift = 0.022f;
        if (detail.Level > 1)
        {
            b.With(Upper, Atlas.Boards).Quad(On(bottom, -Half(bottom), 0.03f), On(bottom, Half(bottom), 0.03f), On(rail, Half(rail), 0.03f), On(rail, -Half(rail), 0.03f), facing, 0, 0.7f);
            return;
        }
        b.With(Upper, Atlas.Boards).Boarded(SternCells(bottom, top, 2), [], (y, x) => On(y, x, lift), facing);
        void Across(float y, float thick, float deep, bool gold, float gap)
        {
            b.With(gold ? Gold : Colors.Trim, gold ? Atlas.Paint : Atlas.Timber);
            float half = Half(y) + 0.02f;
            if (gap == 0) { b.Beam(On(y, -half, deep / 2), On(y, half, deep / 2), deep, thick, Vector3.UnitY); return; }
            foreach (int side in new[] { 1, -1 }) b.Beam(On(y, side * gap, deep / 2), On(y, side * half, deep / 2), deep, thick, Vector3.UnitY);
        }
        Across(bottom, 0.1f, 0.1f, false, 0);
        Across(bottom + 0.075f, 0.045f, 0.08f, true, 0);
        // The rudder turns between the halves of the lower one.
        float under = SternDeck - T.Rise + Port.Sill - 0.2f, water = MathF.Max(0.35f, under - 1.6f);
        Across(under, 0.1f, 0.08f, false, 0.2f);
        // Timbers along the edges, down to the water.
        foreach (int side in new[] { 1, -1 })
        {
            const int steps = 6;
            b.With(Colors.Trim, Atlas.Timber).Loft([.. Enumerable.Range(0, steps + 1).Select(i =>
            {
                float y = Geo.Lerp(water, top, i / (float)steps), x = Half(y);
                return new[] { On(y, side * (x - 0.2f), -0.01f), On(y, side * (x + 0.03f), -0.01f), On(y, side * (x + 0.03f), 0.07f), On(y, side * (x - 0.2f), 0.07f) };
            })]);
        }
        Board(b, detail, SternDeck - 0.56f);
        // Ports at the height of the gun deck.
        float low = SternDeck - T.Rise + Port.Sill, high = low + 0.62f, at = Half((low + high) / 2) * 0.52f, wide = MathF.Min(0.33f, at - 0.42f);
        if (low < 0.7f || wide < 0.2f) return;
        foreach (int side in new[] { 1, -1 })
        {
            float x0 = side * at - wide, x1 = side * at + wide, middle = side * at;
            b.With(Colors.Accent, Atlas.Boards).Quad(On(low, x0, 0.045f), On(low, x1, 0.045f), On(high, x1, 0.045f), On(high, x0, 0.045f), facing, 0, 0.5f);
            b.With(Colors.Trim, Atlas.Timber);
            foreach (float x in new[] { x0, x1 }) b.Beam(On(low - 0.08f, x, 0.03f), On(high + 0.08f, x, 0.03f), 0.09f, 0.08f, facing, false);
            foreach (float y in new[] { low - 0.04f, high + 0.04f }) b.Beam(On(y, x0 - 0.045f, 0.035f), On(y, x1 + 0.045f, 0.035f), 0.09f, 0.09f, Vector3.UnitY);
            if (!detail.Close) continue;
            b.With(Iron, Atlas.Metal);
            foreach (float x in new[] { middle - wide * 0.55f, middle + wide * 0.55f }) b.Beam(On(low + 0.12f, x, 0.05f), On(high + 0.05f, x, 0.05f), 0.05f, 0.03f, facing);
            Rosette(b, (low + high) / 2 - 0.04f, middle, 0.12f);
        }
    }

    private void Board(MeshBuilder b, Detail detail, float y)
    {
        string text = NameBoard.Plain(D.ShipName);
        float free = Half(y) - 0.42f, high = 0.27f;
        if (text == "") return;
        high = MathF.Min(high, 2 * free / (NameBoard.Length(text) + 1));
        float half = NameBoard.Length(text) * high / 2 + 0.16f, up = 0.2f;
        Vector3 facing = Astern;
        b.With(Colors.Hull * 0.55f, Atlas.Timber).Quad(On(y - up, -half, 0.05f), On(y - up, half, 0.05f), On(y + up, half, 0.05f), On(y + up, -half, 0.05f), facing, 0, 1);
        b.With(Gold, Atlas.Paint);
        foreach (int s in new[] { 1, -1 })
        {
            b.Beam(On(y + s * up, -half - 0.02f, 0.035f), On(y + s * up, half + 0.02f, 0.035f), 0.07f, 0.045f, Vector3.UnitY);
            b.Beam(On(y - up, s * half, 0.035f), On(y + up, s * half, 0.035f), 0.045f, 0.07f, facing, false);
        }
        if (!detail.Close) return;
        // One who reads it looks ahead and has port at the left.
        NameBoard.Write(b, text, high, (x, v) => On(y + v, -x, 0.056f), facing);
        foreach (int side in new[] { 1, -1 })
            for (float x = half + 0.16f; x + 0.3f < Half(y) - 0.24f; x += 0.34f) Leaf(b, y, side * x, side, 0.28f, 0.085f);
    }

    // ---------------------------------------------------------------- ornaments

    /// <summary>Petals around a boss.</summary>
    private void Rosette(MeshBuilder b, float y, float x, float r)
    {
        Vector3 facing = Astern, top = On(y, x, 0.075f);
        const int petals = 8;
        b.With(Gold, Atlas.Paint);
        for (int i = 0; i < petals; i++)
        {
            float a = MathF.Tau * i / petals, wide = MathF.PI / petals * 0.92f;
            Vector3 P(float at, float far, float off) => On(y + MathF.Sin(at) * far, x + MathF.Cos(at) * far, off);
            Vector3 tip = P(a, r, 0.03f), left = P(a - wide, r * 0.72f, 0.024f), right = P(a + wide, r * 0.72f, 0.024f);
            // Each petal has a ridge along its middle.
            b.Face([top, left, tip], [b.Band.Uv(0, 0.5f), b.Band.Uv(0.1f, 0.3f), b.Band.Uv(0.1f, 0.6f)], facing);
            b.Face([top, tip, right], [b.Band.Uv(0, 0.5f), b.Band.Uv(0.1f, 0.6f), b.Band.Uv(0.1f, 0.8f)], facing);
        }
    }

    /// <summary>A pointed leaf with a ridge.</summary>
    private void Leaf(MeshBuilder b, float y, float x, int side, float length, float half)
    {
        b.With(Gold, Atlas.Paint);
        Vector3 root = On(y, x, 0.028f), tip = On(y, x + side * length, 0.028f), ridge = On(y, x + side * length * 0.4f, 0.06f);
        foreach (int up in new[] { 1, -1 })
        {
            var edge = On(y + up * half, x + side * length * 0.4f, 0.028f);
            b.Face([root, edge, ridge], [b.Band.Uv(0, 0.2f), b.Band.Uv(0.1f, 0.5f), b.Band.Uv(0.1f, 0.8f)], Astern);
            b.Face([ridge, edge, tip], [b.Band.Uv(0, 0.2f), b.Band.Uv(0.1f, 0.5f), b.Band.Uv(0.1f, 0.8f)], Astern);
        }
    }

    /// <summary>A vine that rolls itself up at its outer end.</summary>
    private void Scroll(MeshBuilder b, float y, float x, int side, float length, float high)
    {
        const int points = 15;
        var path = new Vector3[points];
        for (int i = 0; i < points; i++)
        {
            float t = i / (points - 1f);
            float along, up;
            if (t < 0.45f) { along = t / 0.45f * (length - high / 2); up = -high / 2 * MathF.Cos(MathF.PI * 0 + MathF.PI * t / 0.45f * 0) + MathF.Sin(MathF.PI * t / 0.45f) * high * 0.3f; }
            else { float s = (t - 0.45f) / 0.55f, a = -MathF.PI / 2 + s * MathF.PI * 2.4f, r = high / 2 * (1 - 0.72f * s); along = length - high / 2 + MathF.Cos(a) * r; up = MathF.Sin(a) * r; }
            path[i] = On(y + up, x + side * along, 0.03f);
        }
        b.With(Gold, Atlas.Paint).Tube(path, k => Geo.Lerp(0.038f, 0.02f, k / (points - 1f)), 5);
    }

    // ---------------------------------------------------------------- galleries

    /// <summary>A bay at each corner of the stern, closed and only for show, with a foot that runs out below and a small roof.</summary>
    private void Galleries(MeshBuilder b, Detail detail)
    {
        float length = Length(true), from = 0.12f, to = MathF.Min(1.62f, 0.32f * length - 0.55f), deep = 0.5f, sill = 0.55f, head = T.Rise - 0.28f;
        if (to - from < 0.9f) return;
        foreach (int side in new[] { 1, -1 })
        {
            // Outline of the bay seen from above: metres along the side, and out of it.
            Vector2[] plan = [new(from, 0), new(from, deep), new(to - 0.4f, deep), new(to, 0)];
            Vector3 P(Vector2 p, float up, float wide = 1) { float mid = (from + to) / 2; return Bay(mid + (p.X - mid) * wide, up, side, p.Y * wide); }
            Vector3[] Ring(float up, float wide) => [.. plan.Select(p => P(p, up, wide))];
            // Sides from below: a foot like a drop, the painted part, the wall with windows, and the roof.
            (float Up, float Wide, Vector3 Color, Band Band)[] rows =
            [
                (sill - 1.15f, 0.12f, Colors.Trim, Atlas.Timber), (sill - 0.85f, 0.55f, Colors.Trim, Atlas.Timber), (sill - 0.45f, 1, Upper, Atlas.Boards), (sill, 1, Upper, Atlas.Boards),
                (head, 1, Colors.Trim, Atlas.Timber), (head + 0.22f, 0.8f, Colors.Trim, Atlas.Timber), (head + 0.5f, 0.42f, Colors.Trim, Atlas.Timber), (head + 0.78f, 0.05f, Colors.Trim, Atlas.Timber),
            ];
            for (int r = 0; r + 1 < rows.Length; r++)
            {
                Vector3[] low = Ring(rows[r].Up, rows[r].Wide), high = Ring(rows[r + 1].Up, rows[r + 1].Wide);
                for (int i = 0; i < 3; i++)
                {
                    var out_ = Outer(i);
                    b.With(rows[r].Color, rows[r].Band).Quad(low[i], low[i + 1], high[i + 1], high[i], out_, 0, 0.7f);
                }
            }
            // Windows, dark from outside.
            for (int i = 0; i < 3; i++)
            {
                var out_ = Outer(i);
                Vector3 a = P(plan[i], sill + 0.12f), c = P(plan[i + 1], sill + 0.12f), a1 = P(plan[i], head - 0.1f), c1 = P(plan[i + 1], head - 0.1f);
                float wide = Vector3.Distance(a, c);
                // Where the bay meets the ship there is a post.
                (float s, float e) = i switch { 0 => (0.42f, 0.9f), 2 => (0.1f, 0.62f), _ => (0, 1) };
                int panes = i == 1 && wide > 0.75f ? 2 : 1;
                for (int k = 0; k < panes; k++)
                {
                    float s0 = i == 1 ? k / (float)panes + 0.07f / wide : s, s1 = i == 1 ? (k + 1f) / panes - 0.07f / wide : e;
                    Vector3 W(float u, float t) => Vector3.Lerp(Vector3.Lerp(a, c, Geo.Lerp(s0, s1, u)), Vector3.Lerp(a1, c1, Geo.Lerp(s0, s1, u)), t) + out_ * 0.012f;
                    b.With(Pane * 1.6f, Atlas.Plain).Quad(W(0, 0), W(1, 0), W(1, 1), W(0, 1), out_);
                    if (!detail.Close) continue;
                    b.With(Colors.Sail * 0.9f, Atlas.Timber);
                    foreach (float u in i == 1 ? new[] { 0, 0.5f, 1 } : [0, 1]) b.Beam(W(u, 0), W(u, 1), 0.035f, 0.035f, out_, false);
                    foreach (float t in new[] { 0, 0.33f, 0.67f, 1 }) b.Beam(W(0, t), W(1, t), 0.035f, 0.035f, out_, false);
                }
            }
            // Gilded edges.
            foreach (var (up, thick, gold) in new[] { (sill - 0.45f, 0.09f, false), (sill, 0.06f, true), (head, 0.1f, true) })
            {
                b.With(gold ? Gold : Colors.Trim, gold ? Atlas.Paint : Atlas.Timber);
                var ring = Ring(up, 1.04f);
                for (int i = 0; i < 3; i++) b.Beam(ring[i], ring[i + 1], 0.09f, thick, Vector3.UnitY);
            }
            if (detail.Close)
            {
                var (tip, drop) = (P(new((from + to) / 2, deep * 0.5f), head + 0.8f, 0.1f), P(new((from + to) / 2, deep * 0.5f), sill - 1.2f, 0.1f));
                foreach (var (at, r) in new[] { (tip, 0.08f), (drop, 0.09f) }) b.With(Gold, Atlas.Paint).Tube([at - Vector3.UnitY * r, at - Vector3.UnitY * r * 0.6f, at, at + Vector3.UnitY * r * 0.6f, at + Vector3.UnitY * r], k => r * (k switch { 0 or 4 => 0.15f, 2 => 1, _ => 0.8f }), 7);
            }
            Vector3 Outer(int i) => Vector3.Normalize(new Vector3(side * (plan[i + 1].X - plan[i].X), 0, -(plan[i + 1].Y - plan[i].Y)));
        }
    }

    /// <summary>Beside the hull at any height, also below the rail, where the raised side does not reach.</summary>
    private Vector3 Bay(float along, float up, int side, float out_)
    {
        float y = SternDeck + up, z = Form.SternZ(y) + along;
        // Upright, over the widest part of the hull below the roof.
        return new(side * (Form.HalfBreadth(z, y) - 0.03f + out_), y, z);
    }
}
