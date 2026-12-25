using System.Numerics;

namespace BadShipyard.Core;

/// <summary>What all rigs share: mast, standing ropes, flag and the colours of the cloth.</summary>
public abstract class RigFeature(ShipDesign design) : Feature(design)
{
    /// <summary>Lowest height of anything that swings over people's heads.</summary>
    protected const float OverHeads = 1.95f;

    public static RigFeature? Of(ShipDesign d) => d.R.Rig switch { Rig.Square => new SquareRig(d), Rig.Gaff => new GaffRig(d), _ => null };

    protected abstract float MastZ { get; }
    protected abstract float MastTop { get; }
    protected float MastRadius => 0.02f + 0.0085f * R.Length;
    protected float Foot => D.Cabin?.Sole ?? D.Decks[0].Height(0);
    internal (float Z, float Top, float Foot, float Radius) Pole => (MastZ, MastTop, Foot, MastRadius);
    /// <summary>What the main sail hangs on: half its length, its radius, and how far the sail reaches from it.</summary>
    internal abstract (float Half, float Radius, float Drop) Spar { get; }
    protected Vector3 Mast(float y) => new(0, y, MastZ);

    protected Vector3 Cloth(int panel, int panels) => R.SailPattern switch
    {
        SailPattern.Stripes => (R.Rig == Rig.Square ? panel % 2 : panel % 3 == 1 ? 1 : 0) == 1 ? Colors.Accent : Colors.Sail,
        SailPattern.Halves => panel < panels / 2 ? Colors.Accent : Colors.Sail,
        _ => Colors.Sail,
    };

    /// <summary>On the horizon a rip would be a hole as large as a whole cell, so sails are whole there.</summary>
    protected Tatters? Tatters(Detail detail, string sail, bool footAtEnd) => R.Wear > 0 && detail.Level < 2 ? new Tatters(R, Colors, sail, footAtEnd) : null;

    protected void DescribeMast(ShipStructure ship, Solids solids)
    {
        float r = MastRadius;
        solids.Box(new(-r, Foot, MastZ - r), new(r, MastTop, MastZ + r));
        ship.Add("flag", "flag", "Pennant", Mast(MastTop - 0.12f), surface: Surface.Cloth);
        ship.Turns("flag_turn", "flag", "Pennant", Vector3.UnitY, -180, 180, 12, 6);
    }

    protected void BuildMast(PartMeshes parts, Detail detail)
    {
        float r = MastRadius, low = detail.Rooms ? Foot : D.Cabin is null ? Foot : D.DeckY(MastZ) - 0.05f;
        var b = parts.Hull;
        b.With(Colors.Spar, Atlas.Timber).Tube([Mast(low), Mast(Geo.Lerp(low, MastTop, 0.6f)), Mast(MastTop)], k => r * (k == 0 ? 1 : k == 1 ? 0.92f : 0.55f), Math.Max(4, detail.Round));
        if (detail.Close)
        {
            float at = D.FloorAt(MastZ);
            b.With(Colors.Trim, Atlas.Timber).Box(new(-r * 1.9f, at, MastZ - r * 1.9f), new(r * 1.9f, at + 0.07f, MastZ + r * 1.9f), false);
        }
        if (detail.Level > 1) return;
        float length = 0.05f * R.Length + 0.35f, high = length * 0.17f;
        parts["flag"].With(Colors.Accent, Atlas.Cloth).Sail((p, q) => (new(0, (q - 0.5f) * high * (1 - p * 0.85f) - p * length * 0.06f, -0.03f - p * length), new Vector3(MathF.Sin(p * 6) * 0.1f * length * p, 0, 0)), 1, detail.Close ? 6 : 3, 1, _ => Colors.Accent);
    }

    protected void Rope(MeshBuilder b, Detail detail, Vector3 from, Vector3 to, float thick = 1)
    {
        if (detail.Level > 1) return;
        b.With(Palette.Hemp * 0.82f, Atlas.Rope).Tube([from, to], _ => (0.009f + R.Length * 0.0007f) * thick * (detail.Close ? 1 : 1.25f), 3, false, false);
    }

    /// <summary>Shrouds from the mast to the rail, with steps to climb on when there are faces to spare.</summary>
    protected void Shrouds(MeshBuilder b, Detail detail, float hounds, float first, float every, int count)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var feet = Enumerable.Range(0, count).Select(i =>
            {
                float z = first - i * every, rail = Form.RailAt(z);
                return new Vector3(side * (Form.HalfBreadth(z, rail) + 0.02f), rail + 0.02f, z);
            }).ToArray();
            foreach (var foot in feet)
            {
                Rope(b, detail, foot, Mast(hounds) + new Vector3(side * MastRadius * 0.5f, 0, 0));
                if (detail.Close && detail.Quality > 0.15f) b.With(Colors.Trim * 0.8f, Atlas.Timber).Box(foot - new Vector3(0.035f, 0.02f, 0.05f), foot + new Vector3(0.035f, 0.16f, 0.05f), false);
            }
            if (!detail.Close || detail.Quality < 0.45f || R.Length < 9) continue;
            var lost = Rng.For(R.Seed, $"lost steps {side}");
            for (float y = feet[0].Y + 0.55f; y < hounds - 0.9f; y += 0.42f)
            {
                if (lost.Chance(R.Wear * 0.4f)) continue;
                Vector3 At(int i) { var top = Mast(hounds); float s = (y - feet[i].Y) / (top.Y - feet[i].Y); return Vector3.Lerp(feet[i], top, s); }
                Rope(b, detail, At(0), At(count - 1), 0.75f);
            }
        }
    }
}

/// <summary>One broad sail under a yard, as on Norse ships. The yard comes down with the sail.</summary>
public sealed class SquareRig(ShipDesign design) : RigFeature(design)
{
    protected override float MastZ => D.MidZ + 0.03f * R.Length;
    protected override float MastTop => (1.7f + 0.49f * R.Length) * R.MastHeight;
    private float YardY => MastTop - 0.05f * MastTop;
    private float YardHalf => MathF.Min(0.215f * R.Length, R.Beam * 1.25f) * R.SailSize;
    private float Clear => D.Decks[0].Height(0) + (R.Length < 9 ? 1.25f : OverHeads + 0.15f);
    private float Drop => MathF.Max(0.8f, (YardY - Clear) * MathF.Min(1, 0.6f + 0.4f * R.SailSize));
    private const float Furled = 0.13f;
    internal override (float, float, float) Spar => (YardHalf, YardRadius, Drop);

    public override void Describe(ShipStructure ship, Solids solids)
    {
        DescribeMast(ship, solids);
        float r = MastRadius, floor = D.FloorAt(MastZ - 0.7f);
        ship.Add("yard", "yard", "Yard", new Vector3(0, YardY, MastZ + r + YardRadius + 0.01f), Geo.Turn(Vector3.UnitY, 10), use: new Interaction(new(0.35f, floor, MastZ - 0.7f), Mast(floor + 1.2f), "Haul"));
        ship.Add("sail_main", "sail", "Square sail", new Vector3(0, -YardRadius, 0.02f), Quaternion.Identity, "yard", Surface.Cloth);
        ship.Slides("sail_raise", "yard", "Raise sail", Vector3.UnitY, -(Drop * (1 - Furled) - 0.1f), 0, 0, 3.5f, new Track("sail_main", TrackPath.Scale, [0, 1], [new(1, Furled, 1, 0), new(1, 1, 1, 0)]));
        ship.Turns("sail_swing", "yard", "Turn yard", Vector3.UnitY, -40, 40, 10, 2.5f);
        ship.Controls.Add(new Control("sail_fill", "sail_main", "Fill sail", "fill", Vector3.UnitZ, 0, 1, 0, "share", 1.2f, false, [new Track("sail_main", TrackPath.Fill, [0, 1], [Vector4.Zero, Vector4.UnitX])]));
    }

    private float YardRadius => 0.018f + 0.0042f * R.Length;

    public override void Build(PartMeshes parts, Detail detail)
    {
        BuildMast(parts, detail);
        float half = YardHalf + 0.18f, r = YardRadius;
        parts["yard"].With(Colors.Spar, Atlas.Timber).Tube([new(-half, 0, 0), new(0, 0, 0), new(half, 0, 0)], k => k == 1 ? r : r * 0.55f, Math.Max(3, detail.Round - 1));
        if (detail.Close)
            for (int i = -4; i <= 4; i++) parts["yard"].With(Palette.Hemp, Atlas.Rope).Tube([new(i * YardHalf / 4.2f - 0.03f, 0, 0), new(i * YardHalf / 4.2f + 0.03f, 0, 0)], _ => r * 1.15f + 0.008f, 5, false, false);

        int panels = R.SailPattern == SailPattern.Plain ? 6 : 8;
        float w = YardHalf, tall = Drop, deep = w * 0.55f * R.SailBelly;
        int per = detail.Level == 0 ? detail.Between(1, 4) : 1, rows = detail.Level switch { 0 => detail.Between(5, 16), 1 => 5, _ => 3 };
        if (detail.Level == 2 && R.SailPattern == SailPattern.Plain) panels = 3;
        parts["sail_main"].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            float across = MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * p)), 0.75f), down = MathF.Sin(MathF.PI * (0.02f + 0.80f * q)), foot = 0.05f * tall * MathF.Sin(MathF.PI * p) * q * q;
            return (new((p * 2 - 1) * w * (1 + 0.04f * q), -tall * q + foot, 0), new(0, 0, deep * across * down));
        }, panels, per, rows, k => Cloth(k, panels), Tatters(detail, "main", true));

        float hounds = MastTop * 0.93f;
        Shrouds(parts.Hull, detail, hounds, MastZ - 0.35f, R.Length * 0.045f, R.Length < 9 ? 1 : 3);
        Vector3 bow = Form.Point(1, 1), stern = Form.Point(0, 1);
        Rope(parts.Hull, detail, bow + new Vector3(0, 0.05f, 0), Mast(hounds));
        Rope(parts.Hull, detail, stern + new Vector3(0, 0.05f, 0), Mast(hounds));
    }
}

/// <summary>A four-cornered mainsail between boom and gaff, and a jib ahead of the mast.</summary>
public sealed class GaffRig(ShipDesign design) : RigFeature(design)
{
    private const float Peak = 36, Furled = 0.08f;

    public static float MastPlace(ShipDesign d) => d.Cabin is { } c ? c.Front + 0.72f : d.MidZ + 0.2f * d.R.Length;

    protected override float MastZ => MastPlace(D);
    protected override float MastTop => (0.6f + 0.97f * R.Length) * R.MastHeight;

    private float BoomY
    {
        get
        {
            if (D.Cabin is not { } c) return R.Length < 9 ? MathF.Max(D.Decks[0].Height(0) + 1.25f, R.Freeboard + 0.5f) : D.Decks[0].Height(0) + OverHeads + 0.15f;
            return MathF.Max(c.RoofTop + 0.4f, MathF.Max(D.DeckY(c.Aft), D.DeckY(c.Front)) + OverHeads);
        }
    }

    private float BoomLength => MathF.Min(MastZ + R.Length / 2 + 0.03f * R.Length, 0.68f * R.Length) * Geo.Lerp(0.75f, 1, (R.SailSize - 0.6f) / 0.6f);
    private float BoomRadius => 0.016f + 0.0042f * R.Length;
    private float GaffLength => BoomLength * 0.66f;
    /// <summary>Length of the sail along the mast.</summary>
    private float Luff => MathF.Max(1, (MastTop * 0.93f - BoomY - GaffLength * MathF.Sin(Geo.Radians(Peak)) * 0.95f) * MathF.Min(1, 0.55f + 0.45f * R.SailSize));
    internal override (float, float, float) Spar => (GaffLength * 0.55f, BoomRadius, Luff);
    private float Lift => 0.05f + BoomRadius;
    private float Hounds => MathF.Min(MastTop * 0.9f, BoomY + Luff + GaffLength * 0.62f);

    private (Vector3 Root, Vector3 Tip) Bowsprit
    {
        get
        {
            var stem = Form.Point(1, 1);
            float rise = D.Cabin is null ? 0.1f : 0.16f;
            Vector3 over = stem + new Vector3(0, 0.05f + BoomRadius * 1.5f, 0), ahead = Vector3.Normalize(new Vector3(0, rise, 1));
            return (over - ahead * 0.11f * R.Length, over + ahead * 0.15f * R.Length);
        }
    }

    private (Vector3 Tack, Quaternion Turn, float Length, Vector3 Clew) Jib
    {
        get
        {
            var (_, tip) = Bowsprit;
            Vector3 top = Mast(Hounds) + new Vector3(0, 0, MastRadius), from = tip - Vector3.Normalize(tip - Bowsprit.Root) * 0.08f, stay = top - from;
            var turn = Geo.Upright(stay);
            var tack = from + stay * 0.05f;
            var clew = new Vector3(0, MathF.Max(tack.Y + 0.25f, D.FloorAt(MastZ + 0.6f) + (R.Length < 9 ? 0.8f : 1.3f)), MastZ + 0.09f * R.Length * (2 - R.SailSize));
            return (tack, turn, stay.Length() * 0.84f * MathF.Min(1, 0.7f + 0.3f * R.SailSize), Vector3.Transform(clew - tack, Quaternion.Inverse(turn)));
        }
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        DescribeMast(ship, solids);
        float r = MastRadius, floor = D.FloorAt(MastZ);
        float side = D.Cabin is null ? 0 : r + 0.45f, back = D.Cabin is null ? 0.45f : 0;
        var haul = new Interaction(new(side, floor, MastZ - back), Mast(floor + 1.1f), "Haul");
        ship.Add("boom", "boom", "Boom", new Vector3(0, BoomY, MastZ - r - 0.03f), Geo.Turn(Vector3.UnitY, 14), use: haul);
        ship.Add("sail_main", "sail", "Mainsail", new Vector3(0, Lift, 0), Quaternion.Identity, "boom", Surface.Cloth);
        ship.Add("gaff", "gaff", "Gaff", new Vector3(0, Lift + Luff, 0), Geo.Turn(Vector3.UnitX, Peak), "boom");
        ship.Turns("sail_swing", "boom", "Swing boom", Vector3.UnitY, -62, 62, 14, 3);

        // The gaff lies on the upper edge of the sail at every height.
        float up = GaffLength * MathF.Sin(Geo.Radians(Peak)), out_ = GaffLength * MathF.Cos(Geo.Radians(Peak));
        float Scale(float t) => Geo.Lerp(Furled, 1, t);
        const int steps = 8;
        ship.Controls.Add(new Control("sail_raise", "sail_main", "Raise mainsail", "stretch", Vector3.UnitY, 0, 1, 1, "share", 3.5f, false,
        [
            ShipStructure.Sampled("sail_main", TrackPath.Scale, 1, t => new(1, Scale(t), 1, 0)),
            ShipStructure.Sampled("gaff", TrackPath.Position, 1, t => new(0, Lift + Luff * Scale(t), 0, 0)),
            ShipStructure.Sampled("gaff", TrackPath.Rotation, steps, t => { var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.Atan2(up * Scale(t), out_)); return new(q.X, q.Y, q.Z, q.W); }),
        ]) { UsedAt = "boom" });
        ship.UsedAt("boom");
        ship.Controls.Add(Fill("sail_fill", "sail_main", "Fill mainsail"));

        var jib = Jib;
        float deck = D.FloorAt(MastZ + 0.55f);
        ship.Add("sail_jib", "sail", "Jib", jib.Tack, jib.Turn * Geo.Turn(Vector3.UnitY, 10), surface: Surface.Cloth, use: haul with { Stand = haul.Stand with { X = -side, Z = MastZ + (D.Cabin is null ? 0.55f : 0), Y = D.Cabin is null ? deck : floor } });
        ship.Controls.Add(new Control("jib_raise", "sail_jib", "Raise jib", "stretch", Vector3.UnitY, 0, 1, 1, "share", 2.5f, false, [ShipStructure.Sampled("sail_jib", TrackPath.Scale, 1, t => new(1, Scale(t), 1, 0))]));
        ship.Turns("jib_swing", "sail_jib", "Swing jib", Vector3.UnitY, -35, 35, 10, 2);
        ship.Controls.Add(Fill("jib_fill", "sail_jib", "Fill jib"));

        static Control Fill(string id, string part, string label) => new(id, part, label, "fill", Vector3.UnitX, 0, 1, 0, "share", 1, false, [new Track(part, TrackPath.Fill, [0, 1], [Vector4.Zero, Vector4.UnitX])]);
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        BuildMast(parts, detail);
        var b = parts.Hull;
        int sides = Math.Max(3, detail.Round - 1);
        float r = BoomRadius;
        parts["boom"].With(Colors.Spar, Atlas.Timber).Tube([new(0, 0, 0.02f), new(0, 0, -BoomLength * 0.5f), new(0, 0, -BoomLength)], k => k == 1 ? r : r * 0.75f, sides);
        parts["gaff"].With(Colors.Spar, Atlas.Timber).Tube([new(0, 0.02f, 0.02f), new(0, 0.02f, -GaffLength * 0.5f), new(0, 0.02f, -GaffLength * 1.03f)], k => r * (k == 1 ? 0.85f : 0.6f), sides);
        var (root, tip) = Bowsprit;
        b.With(Colors.Spar, Atlas.Timber).Tube([root, Vector3.Lerp(root, tip, 0.45f), tip], k => r * (k == 2 ? 0.8f : 1.35f), sides);

        float foot = BoomLength * 0.93f, up = GaffLength * MathF.Sin(Geo.Radians(Peak)), out_ = GaffLength * MathF.Cos(Geo.Radians(Peak)), luff = Luff, deep = foot * 0.24f * R.SailBelly;
        int panels = detail.Level switch { 0 => 6, 1 => 6, _ => R.SailPattern == SailPattern.Plain ? 2 : 6 }, per = detail.Level == 0 ? detail.Between(1, 4) : 1, rows = detail.Level switch { 0 => detail.Between(5, 16), 1 => 5, _ => 3 };
        parts["sail_main"].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            Vector3 low = new(0, 0.05f * foot * MathF.Pow(2 * p - 1, 2) - 0.05f * foot + 0.03f, -p * foot), high = new(0, luff + up * p, -p * out_);
            float across = MathF.Sin(MathF.PI * MathF.Pow(p, 0.8f)), down = Geo.Lerp(0.3f, 0, q) + 0.85f * MathF.Sin(MathF.PI * MathF.Pow(q, 0.9f));
            return (Vector3.Lerp(low, high, q), new(-deep * across * down, 0, 0));
        }, panels, per, rows, k => Cloth(k, panels), Tatters(detail, "main", false));

        var jib = Jib;
        float belly = new Vector2(jib.Clew.X, jib.Clew.Z).Length() * 0.3f * R.SailBelly;
        int jibPanels = detail.Level == 2 ? 1 : 3;
        parts["sail_jib"].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            var low = jib.Clew * p - new Vector3(0, MathF.Sin(MathF.PI * p) * 0.12f, 0);
            float across = MathF.Sin(MathF.PI * MathF.Pow(p, 0.8f)), down = Geo.Lerp(0.45f, 0, q) + 0.6f * MathF.Sin(MathF.PI * q);
            return (Vector3.Lerp(low, new(0, jib.Length, 0), q), new(-belly * across * down, 0, 0));
        }, jibPanels, per + 1, rows, k => R.SailPattern == SailPattern.Plain ? Colors.Sail : k == 1 ? Colors.Accent : Colors.Sail, Tatters(detail, "jib", false));

        Rope(b, detail, tip - Vector3.Normalize(tip - root) * 0.08f, Mast(Hounds));
        Rope(b, detail, tip - Vector3.Normalize(tip - root) * 0.1f, Form.PointAtHeight(1, 0.15f), 1.2f);
        Shrouds(b, detail, Hounds, MastZ - 0.12f, R.Length * 0.045f, R.Length < 9 ? 1 : 3);
    }
}
