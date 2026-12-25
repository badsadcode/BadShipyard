using System.Numerics;

namespace BadShipyard.Core;

/// <summary>
/// One of the three masts of a big ship. Fore and main mast carry a course, a topsail and a topgallant above each other; the mizzen has a
/// four-cornered sail over the stern and a topsail. Yards stay aloft and turn together, the sails are gathered up to them.
/// A platform on every mast, where the shrouds end, is the place for a lookout.
/// </summary>
public sealed class ShipRig(ShipDesign design, Stick stick) : HeadsailRig(design, stick)
{
    private const float Gathered = 0.07f, Peak = 38, Rail = 0.95f;
    /// <summary>The platform: half its width, and how far it reaches behind and ahead of the mast.</summary>
    private const float Wide = 1.15f, Behind = 1.35f, Ahead = 0.4f, Thick = 0.08f;

    private bool Mizzen => At.Id == "mizzen";
    private float Deck => D.DeckY(D.MidZ);
    /// <summary>All heights are shares of the mast's length above the main deck.</summary>
    private float High(float share) => Geo.Lerp(Deck, MastTop, share);
    protected override float MastTop => Deck + 0.92f * R.Length * R.MastHeight * At.Size;
    protected override float Hounds => High(Mizzen ? 0.5f : 0.45f);
    private float Platform => Hounds + 0.02f;
    private float YardRadius(int k) => (0.016f + 0.0042f * R.Length) * MathF.Sqrt(At.Size) * (k == 0 ? 1 : k == 1 ? 0.75f : 0.55f);
    /// <summary>How far ahead of the middle of the mast the yards hang.</summary>
    private float Off => MastRadius + YardRadius(0) + 0.05f;

    private readonly record struct Yard(string Sail, string Label, float Y, float Half, float Foot, float FootHalf, float Radius);

    /// <summary>From below. Without a sail on it, the lowest yard of the mizzen only spreads the foot of the topsail.</summary>
    private List<Yard> Yards()
    {
        float half = 0.25f * R.Length * MathF.Sqrt(At.Size), size = Geo.Lerp(0.8f, 1.07f, Geo.Clamp01((R.SailSize - 0.6f) / 0.6f)), clear = D.FloorAt(MastZ) + OverHeads + 0.75f;
        half *= size;
        (float Y, float Half, string Name)[] spars = Mizzen ? [(0.47f, 0.62f, ""), (0.85f, 0.45f, "topsail")] : [(0.4f, 1, "course"), (0.7f, 0.74f, "topsail"), (0.93f, 0.5f, "topgallant")];
        var yards = new List<Yard>();
        for (int k = 0; k < spars.Length; k++)
        {
            var (at, wide, name) = spars[k];
            float y = High(at), under = k == 0 ? clear : High(spars[k - 1].Y) + YardRadius(k - 1) + 0.12f, foot = Geo.Lerp(y, under, MathF.Min(1, 0.7f + 0.3f * R.SailSize));
            // The corners of a sail are pulled out to the yard below it; a course is as wide at its foot as at its head.
            string id = name switch { "" => "", "course" => SailId, _ => $"{SailId}_{name}" };
            yards.Add(new(id, name switch { "course" => At.Main ? "Main course" : "Fore course", "" => "", _ => $"{(At.Main ? "Main" : Mizzen ? "Mizzen" : "Fore")} {name}" }, y, half * wide, MathF.Min(foot, y - 0.6f), half * (k == 0 ? wide * 0.97f : spars[k - 1].Half * 0.9f), YardRadius(k)));
        }
        return yards;
    }

    // ---------------------------------------------------------------- the sail over the stern

    private float BoomY => D.FloorAt(MastZ) + 2.45f;
    protected override float BoomLength => 0.19f * R.Length * Geo.Lerp(0.8f, 1.05f, Geo.Clamp01((R.SailSize - 0.6f) / 0.6f));
    private float GaffLength => BoomLength * 0.7f;
    private float Luff => MathF.Max(1.2f, High(0.43f) - BoomY);
    /// <summary>The boom rises aft, over the lantern.</summary>
    private const float Rise = 0.2f;

    internal override (float, float, float) Spar { get { var y = Yards()[0]; return (y.Half, y.Radius, y.Y - y.Foot); } }
    protected override (float, float)? Stepped => (First, Every * 2);
    private float First => At.Id == "fore" ? 0.05f : 0.3f;
    /// <summary>The shrouds of the foremast all end on the raised side, though the mast stands near its end.</summary>
    private float Every => At.Id == "fore" ? 0.22f : R.Length * 0.016f;

    // ---------------------------------------------------------------- bow

    /// <summary>They end before the square sails behind them, whichever way those are turned.</summary>
    protected override float Hoist => 0.66f;
    protected override float JibHead(int i) => High(i switch { 0 => 0.76f, 1 => 0.6f, _ => 0.44f });
    protected override (Vector3 Root, Vector3 Tip) Bowsprit
    {
        get
        {
            float thick = BoomRadius * 1.35f;
            var head = D.Tall!.At(D, false, 1, D.Tall.Rise + TallPlan.Breastwork + 0.24f) with { X = 0 };
            head.Y += thick;
            // Its foot is on the forecastle, behind the bow and clear of the capstan.
            float z = head.Z - 0.12f * R.Length;
            if (CapstanFeature.Place(D) is { } capstan) z = MathF.Max(z, capstan.Z + CapstanFeature.Room + 0.15f);
            z = MathF.Min(z, head.Z - 1);
            var root = new Vector3(0, D.FloorAt(z) + thick + 0.05f, z);
            return (root, head + Vector3.Normalize(head - root) * 0.27f * R.Length);
        }
    }

    protected override Vector3 Bobstay => BeakheadFeature.Bobstay(D);

    // ---------------------------------------------------------------- parts

    public override void Describe(ShipStructure ship, Solids solids)
    {
        DescribeMast(ship, solids);
        Lookout(ship, solids);
        var yards = Yards();
        string yard = Part("yard");
        ship.Add(yard, "yard", $"Yards of the {At.Label}", new Vector3(0, yards[0].Y, MastZ), Geo.Turn(Vector3.UnitY, 10), use: Haul);
        var sails = new List<string>();
        foreach (var y in yards.Where(y => y.Sail != ""))
        {
            ship.Add(y.Sail, "sail", y.Label, new Vector3(0, y.Y - yards[0].Y - y.Radius, Off), Quaternion.Identity, yard, Surface.Cloth);
            sails.Add(y.Sail);
        }
        var raise = sails.Select(s => ShipStructure.Sampled(s, TrackPath.Scale, 1, t => new(1, Geo.Lerp(Gathered, 1, t), Geo.Lerp(0.35f, 1, t), 0))).ToList();
        string name = Mizzen ? "mizzen sails" : At.Main ? "main sails" : "fore sails";
        if (!Mizzen) ship.Turns(Move("swing"), yard, $"Turn {(At.Main ? "main" : "fore")} yards", Vector3.UnitY, -40, 40, 10, 4);
        else
        {
            string boom = Part("boom");
            ship.Add(boom, "boom", "Boom and gaff of the mizzen", new Vector3(0, BoomY, MastZ - MastRadius - 0.04f), Geo.Turn(Vector3.UnitY, 10));
            ship.Add(SailId, "sail", "Mizzen", new Vector3(0, BoomRadius + 0.05f, 0), Quaternion.Identity, boom, Surface.Cloth);
            // Tied up towards the mast.
            raise.Add(ShipStructure.Sampled(SailId, TrackPath.Scale, 1, t => new(Flat(t), 1, Geo.Lerp(Gathered, 1, t), 0)));
            sails.Insert(0, SailId);
            ship.Turns(Move("swing"), boom, "Swing mizzen", Vector3.UnitY, -40, 40, 10, 3, ship.Turning(yard, Vector3.UnitY, -40, 40, 10));
            ship.UsedAt(yard);
        }
        ship.Controls.Add(new Control(Move("raise"), sails[0], $"Set {name}", "stretch", Vector3.UnitY, 0, 1, 1, "share", 4, false, raise) { UsedAt = yard });
        ship.Controls.Add(Fills(Move("fill"), $"Fill {name}", [.. sails]));
        DescribeHeadsails(ship);
        if (!HasBowsprit) return;
        // Nobody walks through the bowsprit; short boxes follow its slope.
        var (root, tip) = Bowsprit;
        float thick = BoomRadius * 1.35f;
        var way = Vector3.Normalize(tip - root);
        for (var at = root; at.Z < Form.StemZ(at.Y); at += way * 0.6f) solids.Box(new(-thick, at.Y - thick - 0.05f, at.Z), new(thick, at.Y + way.Y * 0.6f + thick, at.Z + way.Z * 0.6f));
    }

    private void Lookout(ShipStructure ship, Solids solids)
    {
        string mast = At.Main ? "" : "_" + At.Id;
        ship.Add("lookout" + mast, "lookout", $"Lookout on the {At.Label}", new Vector3(0, Platform + Thick, MastZ - MastRadius - 0.45f));
        solids.Box(new(-Wide, Platform, MastZ - Behind), new(Wide, Platform + Thick, MastZ + Ahead));
        foreach (int side in new[] { 1, -1 }) solids.Box(new(side > 0 ? Wide - 0.05f : -Wide, Platform + Thick, MastZ - Behind), new(side > 0 ? Wide : -Wide + 0.05f, Platform + Rail, MastZ + Ahead));
        solids.Box(new(-Wide, Platform + Thick, MastZ - Behind), new(Wide, Platform + Rail, MastZ - Behind + 0.05f));
    }

    // ---------------------------------------------------------------- geometry

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        Mast(b, detail);
        Top(b, detail);
        Ropes(b, detail);
        if (At.Main) Ensign(parts["flag"], detail);
        var yards = Yards();
        var spars = parts[Part("yard")];
        foreach (var y in yards)
        {
            float half = y.Half + 0.25f, up = y.Y - yards[0].Y;
            spars.With(Colors.Spar, Atlas.Timber).Tube([new(-half, up, Off), new(-half * 0.5f, up, Off), new(half * 0.5f, up, Off), new(half, up, Off)], k => k is 1 or 2 ? y.Radius : y.Radius * 0.5f, detail.Level == 2 ? 3 : Math.Max(4, detail.Round - 2));
            // The iron that holds it to the mast.
            if (detail.Close) spars.With(Iron, Atlas.Metal).Box(new(-0.07f, up - y.Radius - 0.02f, 0), new(0.07f, up + y.Radius + 0.02f, Off + y.Radius + 0.015f));
            if (y.Sail != "") Square(parts[y.Sail], detail, y);
        }
        if (Mizzen) Spanker(parts, detail);
        if (!HasBowsprit) return;
        BuildBowsprit(b, detail);
        BuildHeadsails(parts, detail);
    }

    /// <summary>A lower mast, a topmast and a topgallant mast, each set on the one below it.</summary>
    private void Mast(MeshBuilder b, Detail detail)
    {
        float r = MastRadius, foot = detail.Rooms ? Foot : Floor - 0.05f;
        int sides = detail.Level == 2 ? 4 : detail.Close ? Math.Max(6, detail.Round) : 5;
        b.With(Colors.Spar, Atlas.Timber);
        if (detail.Level == 2) { b.Tube([Mast(foot), Mast(High(0.7f)), Mast(MastTop)], k => r * (k == 0 ? 1 : k == 1 ? 0.6f : 0.25f), sides); return; }
        float cap = Hounds + 0.05f * (MastTop - Deck), upper = High(0.77f), next = upper + 0.03f * (MastTop - Deck);
        b.Tube([Mast(foot), Mast(cap)], k => r * (k == 0 ? 1 : 0.82f), sides, false);
        b.Tube([Mast(cap - 0.05f), Mast(next)], k => r * (k == 0 ? 0.6f : 0.48f), sides, false);
        b.Tube([Mast(next - 0.05f), Mast(MastTop)], k => r * (k == 0 ? 0.36f : 0.2f), sides, false);
        b.With(Colors.Trim, Atlas.Timber);
        foreach (var (y, wide) in new[] { (cap, r * 1.15f), (next, r * 0.7f) }) b.Box(Mast(y) - new Vector3(wide, 0.14f, wide), Mast(y) + new Vector3(wide, 0.02f, wide));
        if (!detail.Close) return;
        // Hoops, and collars where it goes through the decks.
        b.With(Iron, Atlas.Metal);
        for (float y = Floor + 1.1f; y < Hounds - 1; y += 1.9f) b.Tube([Mast(y - 0.04f), Mast(y + 0.04f)], _ => r * Geo.Lerp(1, 0.82f, (y - foot) / (cap - foot)) + 0.012f, sides, true, true);
        b.With(Colors.Trim, Atlas.Timber);
        foreach (float y in Floors(detail)) b.Box(new(-r * 1.6f, y, MastZ - r * 1.6f), new(r * 1.6f, y + 0.07f, MastZ + r * 1.6f), false);
    }

    /// <summary>The decks a mast goes through or stands on.</summary>
    private IEnumerable<float> Floors(Detail detail) => D.Decks.Where(k => MastZ > k.Z0 && MastZ < k.Z1 && k.Height(MastZ) > Foot - 0.01f && (detail.Rooms || k.Height(MastZ) > Floor - 0.01f)).Select(k => k.Height(MastZ));

    /// <summary>The platform with its railing. It is open in front, where the topsail passes.</summary>
    private void Top(MeshBuilder b, Detail detail)
    {
        if (detail.Level == 2) { b.With(Colors.Trim, Atlas.Timber).Box(new(-Wide, Platform, MastZ - Behind), new(Wide, Platform + Thick * 2, MastZ + Ahead)); return; }
        float y = Platform, z0 = MastZ - Behind, z1 = MastZ + Ahead;
        // Rounded at the back.
        Vector2[] outline = [new(z1, Wide * 0.8f), new(z1 - 0.3f, Wide), new(z0 + 0.45f, Wide), new(z0, Wide * 0.55f), new(z0, -Wide * 0.55f), new(z0 + 0.45f, -Wide), new(z1 - 0.3f, -Wide), new(z1, -Wide * 0.8f)];
        Vector3 P(Vector2 p, float at) => new(p.Y, at, p.X);
        foreach (var (at, facing) in new[] { (y, -1), (y + Thick, 1) })
            b.With(Colors.Deck, Atlas.Timber).Face([.. outline.Select(p => P(p, at))], [.. outline.Select(p => Atlas.Timber.Uv(p.X, Geo.Clamp01(0.5f + p.Y / Wide / 2.2f)))], Vector3.UnitY * facing);
        b.With(Colors.Trim, Atlas.Timber);
        for (int i = 0; i < outline.Length; i++) { Vector2 p = outline[i], q = outline[(i + 1) % outline.Length]; var middle = (P(p, y) + P(q, y)) / 2; b.Quad(P(p, y), P(q, y), P(q, y + Thick), P(p, y + Thick), middle - Mast(y), 0.1f, 0.3f); }
        // Timbers under it.
        foreach (int side in new[] { 1, -1 }) b.Beam(new(side * MastRadius * 1.05f, y - 0.09f, z0 + 0.1f), new(side * MastRadius * 1.05f, y - 0.09f, z1 - 0.05f), 0.12f, 0.18f, Vector3.UnitY);
        for (int i = 1; i < 6; i++)
        {
            Vector3 p = P(outline[i] * new Vector2(1, 0.97f), y + Rail), q = P(outline[i + 1] * new Vector2(1, 0.97f), y + Rail);
            b.Beam(p, q, 0.07f, 0.05f, Vector3.UnitY);
            if (!detail.Close) continue;
            b.Beam(p - Vector3.UnitY * (Rail - Thick), p, 0.055f, 0.055f, Vector3.UnitZ, false);
            if (i == 5) b.Beam(q - Vector3.UnitY * (Rail - Thick), q, 0.055f, 0.055f, Vector3.UnitZ, false);
            if (detail.Quality > 0.3f) b.Beam((p + P(outline[i], y)) / 2, (q + P(outline[i + 1], y)) / 2, 0.035f, 0.035f, Vector3.UnitY, false);
        }
    }

    private void Ropes(MeshBuilder b, Detail detail)
    {
        if (detail.Level > 1) return;
        Shrouds(b, detail, Hounds, MastZ - First, Every, 5);
        float upper = High(0.76f);
        foreach (int side in new[] { 1, -1 })
        {
            // From the platform to the topmast, and long ones from there to the side.
            foreach (float back in detail.Close ? new[] { 0.35f, 0.8f, 1.2f } : [0.8f]) Rope(b, detail, new(side * Wide * 0.95f, Platform + Thick, MastZ - back), Mast(upper), 0.7f);
            float z = MathF.Max(MastZ - First - Every * 4 - 0.045f * R.Length, Form.SternZ(D.DeckY(-R.Length / 2) + D.Tall!.Rise) + 0.5f), top = D.TopAt(z);
            Rope(b, detail, new(side * (Form.HalfBreadth(z, top) + 0.02f), top + 0.02f, z), Mast(upper), 0.8f);
            if (!detail.Close) continue;
            foreach (var y in Yards()) Rope(b, detail, new(0, MathF.Min(MastTop - 0.1f, y.Y + y.Half * 0.45f), MastZ), Mast(y.Y) + Vector3.Transform(new Vector3(side * y.Half * 0.95f, 0, Off), Geo.Turn(Vector3.UnitY, 10)), 0.45f);
        }
        // Forward: to the foot of the next mast, or out to the bowsprit.
        var ahead = Vector3.UnitZ * MastRadius * 0.6f;
        if (HasBowsprit)
        {
            var (root, tip) = Bowsprit;
            foreach (var jib in Jibs()) Rope(b, detail, jib.Foot, jib.Head);
            Rope(b, detail, tip - Vector3.Normalize(tip - root) * 0.1f, Mast(High(0.95f)), 0.7f);
            Rope(b, detail, tip - Vector3.Normalize(tip - root) * 0.2f, Form.PointAtHeight(1, 0.4f), 1.2f);
        }
        else if (At.Id == "fore") Rope(b, detail, Mast(Hounds) + ahead, D.Tall!.At(D, false, 1, D.Tall.Rise + TallPlan.Breastwork) with { X = 0 });
        else
        {
            var next = new ShipRig(D, Stick.All(D).First(s => s.Id == (Mizzen ? "main" : "fore")));
            Rope(b, detail, Mast(Hounds) + ahead, new(0, next.Floor + 2.5f, next.MastZ - next.MastRadius * 0.8f), 1.2f);
            Rope(b, detail, Mast(upper) + ahead * 0.5f, new(0, next.Hounds + 0.25f, next.MastZ - next.MastRadius * 0.7f), 0.8f);
        }
    }

    private void Square(MeshBuilder b, Detail detail, Yard y)
    {
        int panels = R.SailPattern == SailPattern.Plain ? 6 : 8, per = detail.Level == 0 ? detail.Between(1, 3) : 1, rows = detail.Level switch { 0 => detail.Between(4, 12), 1 => 4, _ => 2 };
        if (detail.Level > 0 && R.SailPattern == SailPattern.Plain) panels = detail.Level == 1 ? 4 : 2;
        float tall = y.Y - y.Foot, deep = MathF.Min(y.Half * 0.45f, tall * 0.4f) * R.SailBelly;
        b.With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            float s = p * 2 - 1, across = MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * p)), 0.75f), arch = 0.09f * tall * MathF.Sin(MathF.PI * p) * q * q;
            return (new(s * Geo.Lerp(y.Half, y.FootHalf, q), -tall * q + arch, 0), new(0, 0, deep * across * MathF.Sin(MathF.PI * (0.02f + 0.8f * q))));
        }, panels, per, rows, k => Cloth(k, panels), Tatters(detail, y.Sail["sail_".Length..], true));
    }

    private void Spanker(PartMeshes parts, Detail detail)
    {
        float r = BoomRadius, length = BoomLength, luff = Luff, up = GaffLength * MathF.Sin(Geo.Radians(Peak)), back = GaffLength * MathF.Cos(Geo.Radians(Peak)), lift = r + 0.05f;
        int sides = detail.Level == 2 ? 3 : Math.Max(4, detail.Round - 2);
        var spars = parts[Part("boom")].With(Colors.Spar, Atlas.Timber);
        spars.Tube([new(0, 0, 0.02f), new(0, Rise * length * 0.5f, -length * 0.5f), new(0, Rise * length, -length)], k => k == 1 ? r : r * 0.7f, sides);
        spars.Tube([new(0, lift + luff, 0.02f), new(0, lift + luff + up * 0.5f, -back * 0.5f), new(0, lift + luff + up * 1.04f, -back * 1.04f)], k => r * (k == 1 ? 0.8f : 0.55f), sides);
        var (_, per, rows) = Grid(detail);
        int panels = detail.Level == 2 ? 2 : 6;
        float foot = length * 0.93f, deep = foot * 0.2f * R.SailBelly;
        parts[SailId].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            Vector3 low = new(0, Rise * foot * p + 0.02f, -p * foot), high = new(0, luff + up * p, -p * back);
            return (Vector3.Lerp(low, high, q), new(-deep * Along(p) * Deep(q), 0, 0));
        }, panels, Math.Min(per, 3), Math.Min(rows, 10), k => Cloth(k, panels), Tatters(detail, At.Id, false));
    }

    // ---------------------------------------------------------------- flag

    private void Ensign(MeshBuilder b, Detail detail)
    {
        bool roger = R.Flag == Flag.JollyRoger;
        float length = (roger ? 0.065f : 0.075f) * R.Length + 0.4f, high = roger ? length * 0.66f : length * 0.17f;
        // Along the flag, up from its middle, and off the cloth.
        Vector3 On(float along, float up, float off = 0)
        {
            float p = along / length, wave = MathF.Sin(p * 6.5f) * 0.09f * length * p, slope = (MathF.Cos(p * 6.5f) * 6.5f * p + MathF.Sin(p * 6.5f)) * 0.09f;
            return new Vector3(wave, up * (roger ? 1 : 1 - p * 0.85f) - p * length * 0.05f, -0.04f - along) + Vector3.Normalize(new Vector3(1, 0, slope)) * off;
        }
        int columns = detail.Close ? 10 : detail.Level == 1 ? 4 : 2;
        var sheet = new Vector3[columns + 1, 2];
        for (int i = 0; i <= columns; i++) for (int k = 0; k < 2; k++) sheet[i, k] = On(length * i / columns, (k - 0.5f) * high);
        b.With(roger ? new Vector3(0.09f, 0.085f, 0.09f) : Colors.Accent, Atlas.Cloth).Grid(sheet, (i, k) => Atlas.Cloth.Uv(length * i / columns, k), false);
        if (!roger || detail.Level == 2) return;
        float s = high * 0.3f, mid = length * 0.48f;
        foreach (int side in new[] { 1, -1 }) Emblem.Skull(b, (p, off) => On(mid + p.X * s, p.Y * s, off * side), Vector3.UnitX * side, new(0.9f, 0.88f, 0.8f), new(0.07f), detail.Close, Atlas.Plain);
    }
}
