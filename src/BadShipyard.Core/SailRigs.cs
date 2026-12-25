using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Rigs that can have jibs ahead of the foremost mast, on a spar over the bow.</summary>
public abstract class HeadsailRig(ShipDesign design, Stick stick) : RigFeature(design, stick)
{
    protected const float Furled = 0.08f;

    protected abstract float BoomLength { get; }
    protected float BoomRadius => (0.016f + 0.0042f * R.Length) * (At.Main ? 1 : Geo.Lerp(0.5f, 1, At.Size));
    /// <summary>Jibs belong to the mast nearest to the bow.</summary>
    internal bool HasBowsprit => Count > 0;
    private int Count => At.Id == (R.SecondMast == SecondMast.Foremast || D.Tall is not null ? "fore" : "main") ? R.Headsails : 0;

    protected static float Scaled(float t) => Geo.Lerp(Furled, 1, t);
    protected static float Along(float p) => MathF.Sin(MathF.PI * MathF.Pow(p, 0.8f));
    /// <summary>How far a loose-footed sail bulges from foot to head.</summary>
    protected static float Deep(float q) => Geo.Lerp(0.3f, 0, q) + 0.85f * MathF.Sin(MathF.PI * MathF.Pow(q, 0.9f));
    protected (int Panels, int Per, int Rows) Grid(Detail detail) =>
        (detail.Level switch { 0 => 6, 1 => 6, _ => R.SailPattern == SailPattern.Plain ? 2 : 6 }, detail.Level == 0 ? detail.Between(1, 4) : 1, detail.Level switch { 0 => detail.Between(5, 16), 1 => 5, _ => 3 });

    /// <summary>Share of its stay that a jib fills.</summary>
    protected virtual float Hoist => 0.84f;
    /// <summary>How high on the mast a jib is hoisted, counted from the outermost.</summary>
    protected virtual float JibHead(int i) => i == 0 ? Hounds : Geo.Lerp(Low, Hounds, 1 - 0.17f * i);

    protected virtual (Vector3 Root, Vector3 Tip) Bowsprit
    {
        get
        {
            var stem = Form.Point(1, 1);
            float rise = D.Cabin is null ? 0.1f : 0.16f;
            Vector3 over = stem + new Vector3(0, 0.05f + BoomRadius * 1.5f, 0), ahead = Vector3.Normalize(new Vector3(0, rise, 1));
            return (over - ahead * 0.11f * R.Length, over + ahead * (Count > 1 ? 0.13f + 0.03f * Count : 0.15f) * R.Length);
        }
    }

    protected readonly record struct Jib(string Id, string Label, Vector3 Foot, Vector3 Head, Vector3 Tack, Quaternion Turn, float Length, Vector3 Clew);

    /// <summary>From the outermost to the one over the bow.</summary>
    protected IEnumerable<Jib> Jibs()
    {
        int n = Count;
        if (n == 0) yield break;
        var (root, tip) = Bowsprit;
        var ahead = Vector3.Normalize(tip - root);
        Vector3 Foot(int i) => i == 0 ? tip - ahead * 0.08f : Vector3.Lerp(tip - ahead * 0.08f, root + ahead * 0.125f * R.Length, i / (n - 1f));
        for (int i = 0; i < n; i++)
        {
            float high = JibHead(i);
            Vector3 top = Mast(high) + new Vector3(0, 0, MastRadius), from = Foot(i), stay = top - from;
            var turn = Geo.Upright(stay);
            var tack = from + stay * 0.05f;
            float back = MastZ + 0.09f * R.Length * (2 - R.SailSize);
            // The outer ones end ahead of those behind them, so that they do not cross.
            if (n > 1) back = Geo.Lerp(MastZ + 0.05f * R.Length, from.Z, i == n - 1 ? 0.12f : 0.42f);
            var clew = new Vector3(0, MathF.Max(tack.Y + 0.25f, D.FloorAt(MastZ + 0.6f) + (R.Length < 9 ? 0.8f : 1.3f)), back);
            var (id, label) = i == 0 ? ("sail_jib", "Jib") : i == n - 1 ? ("sail_staysail", "Staysail") : ("sail_inner_jib", "Inner jib");
            yield return new(id, label, from, top, tack, turn, stay.Length() * Hoist * MathF.Min(1, 0.7f + 0.3f * R.SailSize), Vector3.Transform(clew - tack, Quaternion.Inverse(turn)));
        }
    }

    protected void DescribeHeadsails(ShipStructure ship)
    {
        var jibs = Jibs().ToList();
        if (jibs.Count == 0) return;
        float side = D.Closed ? MastRadius + 0.45f : 0, deck = D.FloorAt(MastZ + 0.55f), floor = D.FloorAt(MastZ);
        var haul = Haul;
        foreach (var jib in jibs)
            ship.Add(jib.Id, "sail", jib.Label, jib.Tack, jib.Turn * Geo.Turn(Vector3.UnitY, 10), surface: Surface.Cloth, use: jib.Id != "sail_jib" ? null : haul with { Stand = haul.Stand with { X = -side, Z = MastZ + (D.Closed ? 0 : 0.55f), Y = D.Closed ? floor : deck } });
        string all = jibs.Count > 1 ? "headsails" : "jib";
        ship.Controls.Add(new Control("jib_raise", "sail_jib", $"Raise {all}", "stretch", Vector3.UnitY, 0, 1, 1, "share", 2.5f, false, [.. jibs.Select(j => ShipStructure.Sampled(j.Id, TrackPath.Scale, 1, t => new(Flat(t), Scaled(t), 1, 0)))]));
        ship.Turns("jib_swing", "sail_jib", $"Swing {all}", Vector3.UnitY, -35, 35, 10, 2, [.. jibs.Skip(1).Select(j => ship.Turning(j.Id, Vector3.UnitY, -35, 35, 10))]);
        ship.Controls.Add(Fills("jib_fill", $"Fill {all}", [.. jibs.Select(j => j.Id)]));
    }

    /// <summary>Lower end of the rope that holds the bowsprit down.</summary>
    protected virtual Vector3 Bobstay => Form.PointAtHeight(1, 0.15f);

    protected void BuildBowsprit(MeshBuilder b, Detail detail)
    {
        if (Count == 0) return;
        var (root, tip) = Bowsprit;
        b.With(Colors.Spar, Atlas.Timber).Tube([root, Vector3.Lerp(root, tip, 0.45f), tip], k => BoomRadius * (k == 2 ? 0.8f : 1.35f), Math.Max(3, detail.Round - 1));
    }

    protected void BuildHeadsails(PartMeshes parts, Detail detail)
    {
        var (_, per, rows) = Grid(detail);
        int jibPanels = detail.Level == 2 ? 1 : 3;
        foreach (var jib in Jibs())
        {
            float belly = new Vector2(jib.Clew.X, jib.Clew.Z).Length() * 0.3f * R.SailBelly;
            parts[jib.Id].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
            {
                var low = jib.Clew * p - new Vector3(0, MathF.Sin(MathF.PI * p) * 0.12f, 0);
                float down = Geo.Lerp(0.45f, 0, q) + 0.6f * MathF.Sin(MathF.PI * q);
                return (Vector3.Lerp(low, new(0, jib.Length, 0), q), new(-belly * Along(p) * down, 0, 0));
            }, jibPanels, per + 1, rows, k => R.SailPattern == SailPattern.Plain ? Colors.Sail : k == 1 ? Colors.Accent : Colors.Sail, Tatters(detail, jib.Id["sail_".Length..], false));
        }
    }

    protected void BuildStays(MeshBuilder b, Detail detail)
    {
        if (Count == 0) return;
        var (root, tip) = Bowsprit;
        Rope(b, detail, tip - Vector3.Normalize(tip - root) * 0.08f, Mast(Hounds));
        Rope(b, detail, tip - Vector3.Normalize(tip - root) * 0.1f, Bobstay, 1.2f);
        foreach (var jib in Jibs().Skip(1)) Rope(b, detail, jib.Foot, jib.Head);
    }

    /// <summary>Three ropes to each side on large ships, one on boats and at small masts.</summary>
    protected void BuildShrouds(MeshBuilder b, Detail detail, bool steps = true)
    {
        // A mast at the very stern has no room for them.
        if (R.SecondMast == SecondMast.Jigger && !At.Main) return;
        Shrouds(b, detail, Hounds, MastZ - 0.12f, R.Length * 0.045f, R.Length < 9 ? 1 : steps && At.Size > 0.7f ? 3 : 2, steps && At.Size > 0.7f);
    }
}

/// <summary>A four-cornered mainsail between boom and gaff, and jibs ahead of the mast.</summary>
public sealed class GaffRig(ShipDesign design, Stick stick) : HeadsailRig(design, stick)
{
    protected override (float, float)? Stepped => At.Size > 0.7f && (R.SecondMast != SecondMast.Jigger || At.Main) ? (0.12f, R.Length * 0.045f) : null;
    private const float Peak = 36;

    private bool Topsail => R.Topsails && At.Size > 0.6f && MastTop > 7;
    protected override float MastTop => MathF.Max((0.6f + 0.97f * R.Length) * R.MastHeight * At.Size, At.Main ? 0 : BoomY + 2.4f);
    private float BoomY => Low;
    protected override float BoomLength => MathF.Min(MastZ - At.Aft, At.Longest * R.Length) * Geo.Lerp(0.75f, 1, (R.SailSize - 0.6f) / 0.6f);
    private float GaffLength => BoomLength * 0.66f;
    /// <summary>Length of the sail along the mast.</summary>
    private float Luff => MathF.Max(1, (MastTop * (Topsail ? 0.77f : 0.93f) - BoomY - GaffLength * MathF.Sin(Geo.Radians(Peak)) * (Topsail ? 0.55f : 0.95f)) * MathF.Min(1, 0.55f + 0.45f * R.SailSize));
    internal override (float, float, float) Spar => (GaffLength * 0.55f, BoomRadius, Luff);
    private float Lift => 0.05f + BoomRadius;
    protected override float Hounds => MathF.Min(MastTop * 0.9f, BoomY + Luff + GaffLength * 0.62f);

    public override void Describe(ShipStructure ship, Solids solids)
    {
        DescribeMast(ship, solids);
        string boom = Part("boom"), gaff = Part("gaff"), sail = SailId, top = Part("sail_top");
        ship.Add(boom, "boom", Of("Boom"), new Vector3(At.X, BoomY, MastZ - MastRadius - 0.03f), Geo.Turn(Vector3.UnitY, 14), use: Haul);
        ship.Add(sail, "sail", At.Main ? "Mainsail" : At.Id == "fore" ? "Foresail" : "Mizzen", new Vector3(0, Lift, 0), Quaternion.Identity, boom, Surface.Cloth);
        ship.Add(gaff, "gaff", Of("Gaff"), new Vector3(0, Lift + Luff, 0), Geo.Turn(Vector3.UnitX, Peak), boom);
        if (Topsail) ship.Add(top, "sail", Of("Topsail"), new Vector3(0, BoomRadius + 0.03f, 0), Quaternion.Identity, gaff, Surface.Cloth);
        ship.Turns(Move("swing"), boom, At.Main ? "Swing boom" : $"Swing {SailName}", Vector3.UnitY, -62, 62, 14, 3);

        // The gaff lies on the upper edge of the sail at every height.
        float up = GaffLength * MathF.Sin(Geo.Radians(Peak)), out_ = GaffLength * MathF.Cos(Geo.Radians(Peak));
        const int steps = 8;
        List<Track> raise =
        [
            ShipStructure.Sampled(sail, TrackPath.Scale, 1, t => new(Flat(t), Scaled(t), 1, 0)),
            ShipStructure.Sampled(gaff, TrackPath.Position, 1, t => new(0, Lift + Luff * Scaled(t), 0, 0)),
            ShipStructure.Sampled(gaff, TrackPath.Rotation, steps, t => { var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.Atan2(up * Scaled(t), out_)); return new(q.X, q.Y, q.Z, q.W); }),
        ];
        // The topsail goes up last and comes down first.
        if (Topsail) raise.Add(new Track(top, TrackPath.Scale, [0, 0.8f, 1], [new(0.2f, 0.02f, 1, 0), new(0.2f, 0.02f, 1, 0), Vector4.One with { W = 0 }]));
        ship.Controls.Add(new Control(Move("raise"), sail, $"Raise {SailName}", "stretch", Vector3.UnitY, 0, 1, 1, "share", 3.5f, false, raise) { UsedAt = boom });
        ship.UsedAt(boom);
        ship.Controls.Add(Fills(Move("fill"), $"Fill {SailName}", Topsail ? [sail, top] : [sail]));
        DescribeHeadsails(ship);
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        BuildMast(parts, detail);
        var b = parts.Hull;
        int sides = Math.Max(3, detail.Round - 1);
        float r = BoomRadius;
        parts[Part("boom")].With(Colors.Spar, Atlas.Timber).Tube([new(0, 0, 0.02f), new(0, 0, -BoomLength * 0.5f), new(0, 0, -BoomLength)], k => k == 1 ? r : r * 0.75f, sides);
        parts[Part("gaff")].With(Colors.Spar, Atlas.Timber).Tube([new(0, 0.02f, 0.02f), new(0, 0.02f, -GaffLength * 0.5f), new(0, 0.02f, -GaffLength * 1.03f)], k => r * (k == 1 ? 0.85f : 0.6f), sides);
        BuildBowsprit(b, detail);

        float foot = BoomLength * 0.93f, up = GaffLength * MathF.Sin(Geo.Radians(Peak)), out_ = GaffLength * MathF.Cos(Geo.Radians(Peak)), luff = Luff, deep = foot * 0.24f * R.SailBelly;
        var (panels, per, rows) = Grid(detail);
        parts[SailId].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            Vector3 low = new(0, 0.05f * foot * MathF.Pow(2 * p - 1, 2) - 0.05f * foot + 0.03f, -p * foot), high = new(0, luff + up * p, -p * out_);
            return (Vector3.Lerp(low, high, q), new(-deep * Along(p) * Deep(q), 0, 0));
        }, panels, per, rows, k => Cloth(k, panels), Tatters(detail, At.Id, false));

        if (Topsail)
        {
            // In the gaff's own directions, so straight up is not up here.
            Vector3 Own(float y, float z) => Vector3.Transform(new Vector3(0, y, z), Geo.Turn(Vector3.UnitX, -Peak));
            float tall = MathF.Max(0.6f, MastTop * 0.965f - BoomY - Lift - luff - r - 0.03f);
            Vector3 clew = new(0, 0, -GaffLength * 0.93f), head = Own(tall, -0.05f), tack = Own(0.12f, -0.05f);
            parts[Part("sail_top")].With(Colors.Sail, Atlas.Cloth).Sail((p, q) => (Vector3.Lerp(Vector3.Lerp(tack, clew, p), head, q), new(-GaffLength * 0.13f * R.SailBelly * Along(p) * Deep(q), 0, 0)),
                detail.Level == 2 ? 1 : 2, per, Math.Max(2, rows / 2), _ => Colors.Sail, Tatters(detail, At.Id + " top", false));
        }

        BuildHeadsails(parts, detail);
        BuildStays(b, detail);
        BuildShrouds(b, detail);
    }
}

/// <summary>
/// A long yard that crosses the mast aslant, low at the bow and high aft. The lateen sail under it has three corners, the settee has its foremost one cut off.
/// To stow it the sail is tied up to the yard, which stays aloft.
/// </summary>
public sealed class LateenRig(ShipDesign design, Stick stick) : RigFeature(design, stick)
{
    private const float Gathered = 0.09f;
    /// <summary>Share of the yard ahead of the mast.</summary>
    private const float Ahead = 0.4f;
    /// <summary>Length of the front edge of a settee, as a share of the yard.</summary>
    private const float Cut = 0.13f;

    private bool Settee => R.Rig == Rig.Settee;
    private float Tilt => Settee ? 47 : 54;
    protected override float Rake => 0.09f;
    protected override float MastTop => MathF.Max((0.9f + 0.6f * R.Length) * R.MastHeight * At.Size, Low + 1.6f);
    private float Crossing => MastTop * 0.95f;
    private float Clear => MathF.Max(D.FloorAt(At.Fore) + 0.9f, Form.RailAt(MathF.Min(At.Fore, R.Length * 0.47f)) + 0.35f);
    /// <summary>As long as mast, bow and the next mast allow.</summary>
    private float YardLength
    {
        get
        {
            float tilt = Geo.Radians(Tilt), down = (Crossing - Clear) / (Ahead * MathF.Sin(tilt) + (Settee ? Cut : 0)), ahead = (At.Fore + (At.Id == "mizzen" ? 0 : 0.06f * R.Length) - Mast(Crossing).Z) / (Ahead * MathF.Cos(tilt));
            return MathF.Max(2, MathF.Min(down, ahead)) * Geo.Lerp(0.8f, 1, (R.SailSize - 0.6f) / 0.6f);
        }
    }
    private float YardRadius => (0.016f + 0.0036f * R.Length) * (At.Main ? 1 : Geo.Lerp(0.5f, 1, At.Size));
    /// <summary>How far the free corner is from the yard, and how far along it, seen from the low end.</summary>
    private (float Out, float Along) Clew
    {
        get
        {
            float tilt = Geo.Radians(Tilt), y = Low + 0.25f - Crossing, z = MathF.Max(At.Aft, MastZ - YardLength * (Settee ? 0.56f : 0.5f)) - Mast(Crossing).Z;
            // Along the yard is (sin, -cos) in (y, z); away from it, down and aft, is (-cos, -sin).
            return (MathF.Max(0.5f, -y * MathF.Cos(tilt) - z * MathF.Sin(tilt)), Ahead * YardLength + y * MathF.Sin(tilt) - z * MathF.Cos(tilt));
        }
    }
    internal override (float, float, float) Spar => (YardLength * 0.42f, YardRadius, Clew.Out);

    public override void Describe(ShipStructure ship, Solids solids)
    {
        DescribeMast(ship, solids);
        string yard = Part("yard"), sail = SailId;
        // On the side the wind blows to.
        ship.Add(yard, "yard", Of("Yard"), Mast(Crossing) - new Vector3(MastRadius * 0.7f + YardRadius + 0.01f, 0, 0), Geo.Turn(Vector3.UnitY, 12), use: Haul);
        ship.Add(sail, "sail", At.Main ? "Mainsail" : At.Id == "fore" ? "Foresail" : "Mizzen", Vector3.Zero, Geo.Turn(Vector3.UnitX, Tilt), yard, Surface.Cloth);
        ship.Turns(Move("swing"), yard, At.Main ? "Swing yard" : $"Swing {SailName}", Vector3.UnitY, -50, 50, 12, 3);
        ship.Controls.Add(new Control(Move("raise"), sail, $"Unfurl {SailName}", "stretch", Vector3.UnitY, 0, 1, 1, "share", 3.5f, false, [ShipStructure.Sampled(sail, TrackPath.Scale, 1, t => new(Flat(t), Geo.Lerp(Gathered, 1, t), 1, 0))]) { UsedAt = yard });
        ship.Controls.Add(Fills(Move("fill"), $"Fill {SailName}", sail));
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        BuildMast(parts, detail);
        float whole = YardLength, r = YardRadius, low = Ahead * whole;
        var ahead = Vector3.Transform(Vector3.UnitZ, Geo.Turn(Vector3.UnitX, Tilt));
        // Two spars tied together where they overlap; the thin ends bend a little.
        Vector3 At_(float s) => ahead * (low - s * whole) - Vector3.Transform(Vector3.UnitY, Geo.Turn(Vector3.UnitX, Tilt)) * (MathF.Pow(2 * s - 0.9f, 2) * whole * 0.02f);
        float[] places = detail.Level > 1 ? [0, 0.45f, 1.02f] : [-0.02f, 0.2f, 0.42f, 0.7f, 1.02f];
        var yard = parts[Part("yard")];
        yard.With(Colors.Spar, Atlas.Timber).Tube([.. places.Select(At_)], k => r * (places[k] is < 0.1f or > 0.9f ? 0.45f : places[k] is > 0.3f and < 0.5f ? 1.1f : 0.85f), Math.Max(3, detail.Round - 1));
        if (detail.Close) foreach (float s in new[] { 0.3f, 0.36f, 0.48f, 0.54f }) yard.With(Palette.Hemp, Atlas.Rope).Tube([At_(s - 0.006f), At_(s + 0.006f)], _ => r * 1.12f + 0.012f, 5, false, false);

        // In the sail's own directions the yard lies along Z, low end first, and the cloth hangs down along -Y.
        var (out_, along) = Clew;
        float cut = Settee ? Cut * whole : 0;
        Vector3 On(float s) => new(0, -MathF.Pow(2 * s - 0.9f, 2) * whole * 0.02f - r * 0.6f, low - s * whole);
        // The short front edge of a settee hangs straight down.
        float tilt = Geo.Radians(Tilt);
        Vector3 tack = On(0.01f) + new Vector3(0, -cut * MathF.Cos(tilt), cut * MathF.Sin(tilt)), clew = new(0, -out_, low - along);
        float deep = out_ * 0.2f * R.SailBelly;
        var (panels, per, rows) = (detail.Level > 1 && R.SailPattern == SailPattern.Plain ? 3 : 6, detail.Level == 0 ? detail.Between(1, 4) : 1, detail.Level switch { 0 => detail.Between(5, 16), 1 => 6, _ => 3 });
        parts[SailId].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            Vector3 foot = Vector3.Lerp(tack, clew, p) + new Vector3(0, -MathF.Sin(MathF.PI * p) * 0.05f * out_, 0), high = On(Geo.Lerp(0.01f, 0.98f, p));
            float across = MathF.Sin(MathF.PI * MathF.Pow(p, 0.9f)), down = Geo.Lerp(0.4f, 0, q) + 0.8f * MathF.Sin(MathF.PI * MathF.Pow(q, 0.9f));
            return (Vector3.Lerp(foot, high, q), new(-deep * across * down, 0, 0));
        }, panels, per, rows, k => Cloth(k, panels), Tatters(detail, At.Id, false));

        // Two ropes to each side, set well aft against the pull of the yard.
        if (R.SecondMast != SecondMast.Jigger || At.Main) Shrouds(parts.Hull, detail, Hounds, MastZ - 0.03f * R.Length, R.Length * 0.06f, R.Length < 9 ? 1 : 2, false);
    }
}

/// <summary>
/// A four-cornered sail that reaches ahead of its mast, under a yard and over a boom. A junk sail is the same with battens across it, on which it folds like a blind.
/// </summary>
public sealed class LugRig(ShipDesign design, Stick stick) : HeadsailRig(design, stick)
{
    private bool Junk => R.Rig == Rig.Junk;
    /// <summary>Share of the foot, and of the yard, that is ahead of the mast.</summary>
    private float Lead => Junk ? 0.16f : 0.13f;
    private float Peak => Junk ? 48 : 38;

    protected override float Rake => At.Id == "fore" && Junk ? 0.12f : 0;
    protected override float MastTop => MathF.Max((0.6f + (Junk ? 0.86f : 0.8f) * R.Length) * R.MastHeight * At.Size, At.Main ? 0 : Low + 2.4f);
    protected override float BoomLength => MathF.Min(MathF.Min((MastZ - At.Aft) / (1 - Lead), (At.Fore + 0.03f * R.Length - MastZ) / Lead), At.Longest * R.Length * (Junk ? 0.82f : 0.8f)) * Geo.Lerp(0.75f, 1, (R.SailSize - 0.6f) / 0.6f);
    private float YardLength => BoomLength * (Junk ? 0.62f : 0.78f);
    private float YardAhead => MathF.Min(Lead * BoomLength, YardLength * 0.3f);
    private float Lift => 0.05f + BoomRadius;
    /// <summary>From the boom to where the yard crosses the mast.</summary>
    private float Tall => MathF.Max(1, (MastTop * 0.93f - Low - Lift) * MathF.Min(1, 0.55f + 0.45f * R.SailSize));
    private float Beside => MastRadius + BoomRadius + 0.01f;
    internal override (float, float, float) Spar => (YardLength * 0.55f, BoomRadius, Tall);

    public override void Describe(ShipStructure ship, Solids solids)
    {
        DescribeMast(ship, solids);
        string boom = Part("boom"), yard = Part("yard"), sail = SailId;
        ship.Add(boom, "boom", Of("Boom"), new Vector3(At.X, Low, Mast(Low).Z), Geo.Turn(Vector3.UnitY, 14), use: Haul);
        ship.Add(sail, "sail", At.Main ? "Mainsail" : At.Id == "fore" ? "Foresail" : "Mizzen", new Vector3(-Beside, Lift, 0), Quaternion.Identity, boom, Surface.Cloth);
        ship.Add(yard, "yard", Of("Yard"), new Vector3(-Beside, Lift + Tall, 0), Geo.Turn(Vector3.UnitX, Peak), boom);
        ship.Turns(Move("swing"), boom, At.Main ? "Swing boom" : $"Swing {SailName}", Vector3.UnitY, -62, 62, 14, 3);
        float slope = MathF.Tan(Geo.Radians(Peak));
        ship.Controls.Add(new Control(Move("raise"), sail, $"Raise {SailName}", "stretch", Vector3.UnitY, 0, 1, 1, "share", 3.5f, false,
        [
            ShipStructure.Sampled(sail, TrackPath.Scale, 1, t => new(Flat(t), Scaled(t), 1, 0)),
            ShipStructure.Sampled(yard, TrackPath.Position, 1, t => new(-Beside, Lift + Tall * Scaled(t), 0, 0)),
            ShipStructure.Sampled(yard, TrackPath.Rotation, 8, t => { var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.Atan(slope * Scaled(t))); return new(q.X, q.Y, q.Z, q.W); }),
        ]) { UsedAt = boom });
        ship.Controls.Add(Fills(Move("fill"), $"Fill {SailName}", sail));
        DescribeHeadsails(ship);
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        BuildMast(parts, detail);
        var b = parts.Hull;
        int sides = Math.Max(3, detail.Round - 1);
        float r = BoomRadius, foot = BoomLength, ahead = foot * Lead, yard = YardLength, before = YardAhead, sin = MathF.Sin(Geo.Radians(Peak)), cos = MathF.Cos(Geo.Radians(Peak)), tall = Tall;
        parts[Part("boom")].With(Colors.Spar, Atlas.Timber).Tube([new(-Beside, 0, ahead * 1.05f), new(-Beside, 0, ahead - foot * 0.5f), new(-Beside, 0, ahead - foot * 1.02f)], k => k == 1 ? r : r * 0.7f, sides);
        parts[Part("yard")].With(Colors.Spar, Atlas.Timber).Tube([new(0, 0.02f, before * 1.06f), new(0, 0.02f, before - yard * 0.45f), new(0, 0.02f, before - yard * 1.03f)], k => r * (k == 1 ? 0.95f : 0.6f), sides);
        BuildBowsprit(b, detail);

        // The after edge of a junk sail is round.
        Vector3 On(float p, float q)
        {
            Vector3 low = new(0, 0.02f, ahead - p * foot), high = new(0, tall + (p * yard - before) * sin, before * cos - p * yard * cos);
            var at = Vector3.Lerp(low, high, q);
            if (Junk) at.Z -= p * p * MathF.Sin(MathF.PI * MathF.Min(1, q * 1.05f)) * foot * 0.15f;
            else at.Y -= (1 - q) * MathF.Sin(MathF.PI * p) * 0.04f * foot;
            return at;
        }
        float deep = foot * (Junk ? 0.1f : 0.22f) * R.SailBelly;
        Vector3 Push(float p, float q) => new(-deep * Along(p) * (Junk ? 0.5f + 0.5f * MathF.Sin(MathF.PI * q) : Deep(q)), 0, 0);
        var (panels, per, rows) = Grid(detail);
        const int battens = 6;
        if (Junk) rows = detail.Level switch { 0 => detail.Quality > 0.4f ? battens * 2 : battens, 1 => battens, _ => 3 };
        var cloth = parts[SailId].With(Colors.Sail, Atlas.Cloth);
        cloth.Sail((p, q) => (On(p, q), Push(p, q)), panels, per, rows, k => Cloth(k, panels), Tatters(detail, At.Id, false));
        // Battens are strips on both faces, because they have to bend with the cloth.
        if (Junk && detail.Level < 2)
            for (int i = 1; i < battens; i++)
                foreach (float side in new[] { -1f, 1 })
                {
                    float q = i / (float)battens, half = (0.011f + 0.0016f * R.Length) / tall;
                    cloth.With(Colors.Spar * 0.8f, Atlas.Cloth).Sail((p, k) => (On(Geo.Lerp(-0.01f, 1.015f, p), q + (k * 2 - 1) * half) + new Vector3(side * 0.02f, 0, 0), Push(Geo.Clamp01(p), q)), 1, detail.Level == 0 ? panels * per : panels, 1, _ => Colors.Spar * 0.8f);
                }
        BuildHeadsails(parts, detail);
        BuildStays(b, detail);
        // Junk masts stand on their own.
        if (!Junk) BuildShrouds(b, detail, false);
    }
}

/// <summary>A four-cornered sail held up by a spar from the foot of the mast to its far upper corner. To stow it the sail is pulled in to the mast and the spar stays up.</summary>
public sealed class SpritRig(ShipDesign design, Stick stick) : HeadsailRig(design, stick)
{
    protected override (float, float)? Stepped => At.Size > 0.7f && (R.SecondMast != SecondMast.Jigger || At.Main) ? (0.12f, R.Length * 0.045f) : null;
    private const float Rise = 0.42f, Gathered = 0.1f;

    protected override float MastTop => MathF.Max((0.6f + 0.8f * R.Length) * R.MastHeight * At.Size, At.Main ? 0 : Low + 2.4f);
    protected override float BoomLength => MathF.Min(MastZ - At.Aft, At.Longest * R.Length * 0.8f) * Geo.Lerp(0.75f, 1, (R.SailSize - 0.6f) / 0.6f);
    /// <summary>The foot of the spar, near the deck.</summary>
    private float Heel => MathF.Max(Floor + 0.6f, Low - 0.9f);
    private float Luff => MathF.Max(1, (MastTop * 0.9f - Low) * MathF.Min(1, 0.55f + 0.45f * R.SailSize));
    /// <summary>The far upper corner, from the lower front corner of the sail.</summary>
    private Vector3 Top => new(0, Luff + BoomLength * Rise, -BoomLength * 0.86f);
    internal override (float, float, float) Spar => (Top.Length() * 0.5f, BoomRadius, Luff);

    public override void Describe(ShipStructure ship, Solids solids)
    {
        DescribeMast(ship, solids);
        string sprit = Part("sprit"), sail = SailId;
        ship.Add(sprit, "sprit", Of("Sprit"), new Vector3(At.X, Heel, MastZ - MastRadius - 0.03f), Geo.Turn(Vector3.UnitY, 14), use: Haul);
        ship.Add(sail, "sail", At.Main ? "Mainsail" : At.Id == "fore" ? "Foresail" : "Mizzen", new Vector3(0, Low - Heel, 0), Quaternion.Identity, sprit, Surface.Cloth);
        ship.Turns(Move("swing"), sprit, At.Main ? "Swing sprit" : $"Swing {SailName}", Vector3.UnitY, -62, 62, 14, 3);
        ship.Controls.Add(new Control(Move("raise"), sail, $"Unfurl {SailName}", "stretch", Vector3.UnitZ, 0, 1, 1, "share", 3, false, [ShipStructure.Sampled(sail, TrackPath.Scale, 1, t => new(Flat(t), 1, Geo.Lerp(Gathered, 1, t), 0))]) { UsedAt = sprit });
        ship.Controls.Add(Fills(Move("fill"), $"Fill {SailName}", sail));
        DescribeHeadsails(ship);
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        BuildMast(parts, detail);
        var b = parts.Hull;
        float foot = BoomLength * 0.96f, r = BoomRadius, luff = Luff, deep = foot * 0.2f * R.SailBelly;
        // The spar lies against the windward face of the sail.
        Vector3 top = Top, end = top + new Vector3(r + 0.02f, Low - Heel, 0), start = new(r + 0.02f, 0, 0);
        parts[Part("sprit")].With(Colors.Spar, Atlas.Timber).Tube([start, Vector3.Lerp(start, end, 0.45f), end + Vector3.Normalize(end - start) * 0.15f], k => r * (k == 1 ? 1.1f : 0.65f), Math.Max(3, detail.Round - 1));
        BuildBowsprit(b, detail);
        var (panels, per, rows) = Grid(detail);
        parts[SailId].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            Vector3 low = new(0, 0.03f - MathF.Sin(MathF.PI * p) * 0.05f * foot + 0.04f * foot * p, -p * foot), high = new(0, luff + (top.Y - luff) * p, top.Z * p);
            return (Vector3.Lerp(low, high, q), new(-deep * Along(p) * Deep(q), 0, 0));
        }, panels, per, rows, k => Cloth(k, panels), Tatters(detail, At.Id, false));
        BuildHeadsails(parts, detail);
        BuildStays(b, detail);
        BuildShrouds(b, detail);
    }
}
