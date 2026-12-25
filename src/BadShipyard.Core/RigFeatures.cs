using System.Numerics;

namespace BadShipyard.Core;

/// <summary>What all rigs share: mast, standing ropes, flag and the colours of the cloth.</summary>
public abstract class RigFeature(ShipDesign design, Stick stick) : Feature(design)
{
    protected Stick At { get; } = stick;
    /// <summary>Lowest height of anything that swings over people's heads.</summary>
    protected const float OverHeads = 1.95f;

    /// <summary>The main mast, or null without a rig.</summary>
    public static RigFeature? Of(ShipDesign d) => All(d).FirstOrDefault();
    /// <summary>One for every mast, the main mast first.</summary>
    public static IReadOnlyList<RigFeature> All(ShipDesign d) => [.. Stick.All(d).Select(s => (RigFeature)(d.Tall is not null ? new ShipRig(d, s) : d.R.Rig switch
    {
        Rig.Square => new SquareRig(d, s), Rig.Lateen or Rig.Settee => new LateenRig(d, s), Rig.Lug or Rig.Junk => new LugRig(d, s), Rig.Sprit => new SpritRig(d, s), _ => new GaffRig(d, s),
    }))];

    protected float MastZ => At.Z;
    protected abstract float MastTop { get; }
    protected float MastRadius => (0.02f + 0.0085f * R.Length) * (At.Main ? 1 : Geo.Lerp(0.45f, 1, At.Size));
    protected float Foot => D.Tall is { } t ? At.Main ? t.HoldY : t.GunDeckY(D, MastZ) : At.Main ? D.Cabin?.Sole ?? D.Decks[0].Height(0) : Floor;
    /// <summary>The floor around the mast. A mizzen can stand in the cockpit.</summary>
    protected float Floor => !At.Main && D.Cabin is { } c && MastZ > c.CockpitAft && MastZ < c.Aft ? c.CockpitSole : D.FloorAt(MastZ);
    /// <summary>How far the mast leans to the bow, in metres per metre.</summary>
    protected virtual float Rake => 0;
    /// <summary>Where the ropes meet the mast.</summary>
    protected virtual float Hounds => MastTop * 0.93f;
    internal (float Z, float Top, float Foot, float Radius, string Id, string Label) Pole => (MastZ, MastTop, Foot, MastRadius, At.Id, At.Label);
    /// <summary>What the main sail hangs on: half its length, its radius, and how far the sail reaches from it.</summary>
    internal abstract (float Half, float Radius, float Drop) Spar { get; }
    protected Vector3 Mast(float y) => new(At.X, y, MastZ + Rake * (y - Foot));

    /// <summary>Names as in the file: the main mast has the short ones.</summary>
    protected string Part(string name) => At.Main ? name : $"{name}_{At.Id}";
    protected string SailId => $"sail_{At.Id}";
    protected string Move(string what) => At.Main ? $"sail_{what}" : $"{At.Id}_{what}";
    protected string Of(string what) => At.Main ? what : $"{what} of the {At.Label}";
    /// <summary>A stowed sail holds no wind.</summary>
    protected static float Flat(float t) => Geo.Lerp(0.2f, 1, t);
    protected string SailName => At.Main ? "mainsail" : At.Id == "fore" ? "foresail" : At.Label;

    /// <summary>The lowest a boom or the foot of a sail may be.</summary>
    protected float Low
    {
        get
        {
            if (D.Cabin is not { } c) return R.Length < 9 ? MathF.Max(D.Decks[0].Height(0) + 1.25f, R.Freeboard + 0.5f) : D.Decks[0].Height(0) + OverHeads + 0.15f;
            return MathF.Max(c.RoofTop + 0.4f, MathF.Max(D.DeckY(c.Aft), D.DeckY(c.Front)) + OverHeads);
        }
    }

    /// <summary>Where someone stands to haul the ropes of this mast.</summary>
    protected Interaction Haul
    {
        get
        {
            float r = MastRadius, floor = Floor;
            Vector3 stand = new(D.Closed ? r + 0.45f : 0, floor, MastZ - (D.Closed ? 0 : 0.45f));
            // Behind a mast at the very stern there is nothing to stand on.
            if (At.Id == "mizzen" && R.SecondMast == SecondMast.Jigger)
            {
                float z = MathF.Max(MastZ + 0.5f, D.Decks.Min(d => d.Z0) + 0.3f);
                stand = D.Cabin is { } c ? new(0.3f, c.CockpitSole, c.CockpitAft + 0.33f) : new(0, D.FloorAt(z), z);
            }
            return new Interaction(stand, new(At.X, stand.Y + 1.1f, MastZ), "Haul");
        }
    }

    protected static Control Fills(string id, string label, params string[] sails) => new(id, sails[0], label, "fill", Vector3.UnitX, 0, 1, 0, "share", 1, false, [.. sails.Select(s => new Track(s, TrackPath.Fill, [0, 1], [Vector4.Zero, Vector4.UnitX]))]);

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
        // A person only meets the foot of a leaning mast.
        float z = Rake == 0 ? MastZ : Mast(Floor + 1).Z;
        solids.Box(new(At.X - r, Foot, z - r), new(At.X + r, Rake == 0 ? MastTop : Floor + 2.4f, z + r));
        if (!At.Main) return;
        ship.Add("flag", "flag", "Pennant", Mast(MastTop - 0.12f), surface: Surface.Cloth);
        ship.Turns("flag_turn", "flag", "Pennant", Vector3.UnitY, -180, 180, 12, 6);
    }

    protected void BuildMast(PartMeshes parts, Detail detail)
    {
        float r = MastRadius, low = detail.Rooms || !At.Main ? Foot : D.Cabin is null ? Foot : D.DeckY(MastZ) - 0.05f;
        var b = parts.Hull;
        b.With(Colors.Spar, Atlas.Timber).Tube([Mast(low), Mast(Geo.Lerp(low, MastTop, 0.6f)), Mast(MastTop)], k => r * (k == 0 ? 1 : k == 1 ? 0.92f : 0.55f), Math.Max(4, detail.Round));
        if (detail.Close)
        {
            float at = Floor;
            b.With(Colors.Trim, Atlas.Timber).Box(new(At.X - r * 1.9f, at, MastZ - r * 1.9f), new(At.X + r * 1.9f, at + 0.07f, MastZ + r * 1.9f), false);
        }
        if (detail.Level > 1 || !At.Main) return;
        float length = 0.05f * R.Length + 0.35f, high = length * 0.17f;
        parts["flag"].With(Colors.Accent, Atlas.Cloth).Sail((p, q) => (new(0, (q - 0.5f) * high * (1 - p * 0.85f) - p * length * 0.06f, -0.03f - p * length), new Vector3(MathF.Sin(p * 6) * 0.1f * length * p, 0, 0)), 1, detail.Close ? 6 : 3, 1, _ => Colors.Accent);
    }

    protected void Rope(MeshBuilder b, Detail detail, Vector3 from, Vector3 to, float thick = 1)
    {
        if (detail.Level > 1) return;
        b.With(Palette.Hemp * 0.82f, Atlas.Rope).Tube([from, to], _ => (0.009f + R.Length * 0.0007f) * thick * (detail.Close ? 1 : 1.25f), 3, false, false);
    }

    /// <summary>Height between two steps in the shrouds, and of the first above the rail.</summary>
    internal const float StepEvery = 0.42f;
    private const float StepFirst = 0.55f;

    /// <summary>Where the shrouds with steps are fixed: distance from the mast, and between them. Null without steps.</summary>
    protected virtual (float Behind, float Every)? Stepped => null;

    /// <summary>The ropes on one side that carry steps, and how high these are.</summary>
    internal (Vector3[] Feet, Vector3 Top, float[] Heights)? Steps(int side)
    {
        if (Stepped is not { } s || R.Length < 9) return null;
        Vector3[] feet = [.. Enumerable.Range(0, 3).Select(i => ShroudFoot(side, MastZ - s.Behind - i * s.Every))];
        var heights = new List<float>();
        for (float y = feet[0].Y + StepFirst; y < Hounds - 0.9f; y += StepEvery) heights.Add(y);
        return heights.Count == 0 ? null : (feet, ShroudTop(side, Hounds), [.. heights]);
    }

    private Vector3 ShroudFoot(int side, float z)
    {
        float rail = D.TopAt(z);
        return new Vector3(side * (Form.HalfBreadth(z, rail) + 0.02f), rail + 0.02f, z);
    }

    private Vector3 ShroudTop(int side, float hounds) => Mast(hounds) + new Vector3(side * MastRadius * 0.5f, 0, 0);

    /// <summary>Shrouds from the mast to the rail, with steps to climb on when there are faces to spare.</summary>
    protected void Shrouds(MeshBuilder b, Detail detail, float hounds, float first, float every, int count, bool steps = true)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var feet = Enumerable.Range(0, count).Select(i => ShroudFoot(side, first - i * every)).ToArray();
            foreach (var foot in feet)
            {
                Rope(b, detail, foot, ShroudTop(side, hounds));
                if (detail.Close && detail.Quality > 0.15f) b.With(Colors.Trim * 0.8f, Atlas.Timber).Box(foot - new Vector3(0.035f, 0.02f, 0.05f), foot + new Vector3(0.035f, 0.16f, 0.05f), false);
            }
            if (!steps || !detail.Close || detail.Quality < 0.45f || R.Length < 9) continue;
            var lost = Rng.For(R.Seed, $"lost steps {side}");
            for (float y = feet[0].Y + StepFirst; y < hounds - 0.9f; y += StepEvery)
            {
                if (lost.Chance(R.Wear * 0.4f)) continue;
                Vector3 At(int i) { var top = Mast(hounds); float s = (y - feet[i].Y) / (top.Y - feet[i].Y); return Vector3.Lerp(feet[i], top, s); }
                Rope(b, detail, At(0), At(count - 1), 0.75f);
            }
        }
    }
}

/// <summary>One broad sail under a yard, as on Norse ships. The yard comes down with the sail.</summary>
public sealed class SquareRig(ShipDesign design, Stick stick) : RigFeature(design, stick)
{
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

    protected override (float, float)? Stepped => (0.35f, R.Length * 0.045f);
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
