using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Walls, doors, stairs and railings that several features of a big ship need, once for looks and once for collision.</summary>
public abstract class TallFeature(ShipDesign design) : RoomFeature(design)
{
    protected TallPlan T => D.Tall!;
    protected Vector3 Lining => Vector3.Lerp(Colors.Inside, Vector3.One, 0.1f);
    protected static readonly Vector3 Dark = new(0.09f, 0.075f, 0.06f);
    protected static readonly Vector3 Pane = new(0.10f, 0.11f, 0.12f);

    protected static IEnumerable<(float A, float B)> Between(float from, float to, int count) => Enumerable.Range(0, count).Select(i => (Geo.Lerp(from, to, i / (float)count), Geo.Lerp(from, to, (i + 1) / (float)count)));

    /// <summary>A wall across the ship from planking to planking. A runs upwards, B to port.</summary>
    protected Cell[] Across(float z, float low, float high, int count) => [.. Between(low, high, count).Select(s => new Cell(s.A, s.B, -D.InWall(z, s.A), D.InWall(z, s.A), -D.InWall(z, s.B), D.InWall(z, s.B)))];

    /// <summary>The underside of a deck. A runs along the ship, B to port.</summary>
    protected Cell[] Ceiling(float z0, float z1, Func<float, float> deck, int count) => [.. Between(z0, z1, count).Select(s =>
    {
        float a = D.InWall(s.A, deck(s.A)), b = D.InWall(s.B, deck(s.B));
        return new Cell(s.A, s.B, -a, a, -b, b);
    })];

    /// <summary>Beams that carry a deck, with none where it is open.</summary>
    protected void DeckBeams(MeshBuilder b, Detail detail, float z0, float z1, Func<float, float> deck, IReadOnlyList<Rect> openings)
    {
        int count = Math.Max(2, Geo.Round((z1 - z0) / Geo.Lerp(2.2f, 1.1f, detail.Quality)));
        b.With(Colors.Trim * 0.9f, Atlas.Timber);
        for (int i = 1; i < count; i++)
        {
            float z = Geo.Lerp(z0, z1, i / (float)count), y = deck(z) - TallPlan.Board, half = D.InWall(z, y - TallPlan.Beams);
            var gap = openings.Where(o => z > o.MinZ - 0.15f && z < o.MaxZ + 0.15f).ToList();
            float from = gap.Count == 0 ? 0 : gap.Max(o => o.MaxX) + 0.05f;
            foreach (int side in new[] { 1, -1 })
            {
                if (gap.Count == 0 && side < 0) break;
                float x0 = gap.Count == 0 ? -half : side > 0 ? from : -half, x1 = gap.Count == 0 || side > 0 ? half : -from;
                b.Box(new(x0, y - TallPlan.Beams, z - 0.07f), new(x1, y + 0.01f, z + 0.07f), true, false);
            }
        }
    }

    /// <summary>Steps on two side boards. The collision has treads and risers only.</summary>
    protected static void Solid(Solids solids, Flight f)
    {
        for (int i = 0; i < f.Risers - 1; i++)
        {
            var (min, max) = f.Step(i);
            float face = f.Way > 0 ? max.Z - 0.02f : min.Z + 0.02f, low = max.Y - f.Riser;
            solids.Quad(new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z), Vector3.UnitY);
            solids.Quad(new(min.X, low, face), new(max.X, low, face), new(max.X, max.Y, face), new(min.X, max.Y, face), Vector3.UnitZ * f.Way);
        }
        float end = f.Foot + f.Way * 0.1f;
        solids.Reserve(new(f.X - f.Half - 0.05f, f.Low, MathF.Min(f.Top, end)), new(f.X + f.Half + 0.05f, f.High, MathF.Max(f.Top, end)));
        // Nobody walks in under the stairs.
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 foot = new(f.X + side * f.Half, f.Low, f.Foot), top = new(f.X + side * f.Half, f.High - f.Riser, f.Top);
            solids.Triangle(foot, top, top with { Y = f.Low });
            solids.Triangle(foot, top with { Y = f.Low }, top);
        }
    }

    protected void Stairs(MeshBuilder b, Detail detail, Flight f)
    {
        b.With(Colors.Deck * 0.95f, Atlas.Timber);
        for (int i = 0; i < f.Risers - 1; i++)
        {
            var (min, max) = f.Step(i);
            if (detail.Close) b.Box(min, max); else b.Quad(new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z), Vector3.UnitY);
            if (detail.Close && detail.Quality < 0.15f) continue;
            // The board under the front of a step.
            float z = f.Top + f.Way * (i * Flight.Tread + 0.015f), low = min.Y - f.Riser * 0.02f;
            b.Quad(new(min.X, low, z), new(max.X, low, z), new(max.X, low + f.Riser, z), new(min.X, low + f.Riser, z), Vector3.UnitZ * f.Way, 0.2f, 0.7f);
        }
        b.With(Colors.Trim, Atlas.Timber);
        // The side boards end at the deck and against the edge of the upper one.
        float reach = 0.2f / Flight.Tread * f.Riser;
        foreach (int side in new[] { -1, 1 })
        {
            float x = f.X + side * (f.Half + 0.02f), foot = f.Foot + f.Way * 0.32f;
            b.Loft([Ring(f.Top, f.High - f.Riser * 0.2f - reach * 1.7f, f.High - 0.01f), Ring(foot, f.Low - 0.005f, f.Low + reach * 0.9f)]);
            Vector3[] Ring(float z, float y0, float y1) => [new(x - 0.022f, y0, z), new(x + 0.022f, y0, z), new(x + 0.022f, y1, z), new(x - 0.022f, y1, z)];
        }
    }

    /// <summary>Posts with a rail on top.</summary>
    protected void Railing(MeshBuilder b, Detail detail, Vector3 from, Vector3 to, float high, float every = 0.32f)
    {
        var up = Vector3.UnitY * high;
        b.With(Colors.Trim, Atlas.Timber).Beam(from + up, to + up, 0.1f, 0.07f, Vector3.UnitY);
        if (!detail.Close) { b.Beam(from + up * 0.45f, to + up * 0.45f, 0.05f, high * 0.45f, Vector3.UnitY, false); return; }
        int count = Math.Max(1, Geo.Round(Vector3.Distance(from, to) / Geo.Lerp(every * 2.4f, every, detail.Quality)));
        for (int i = 0; i <= count; i++)
        {
            var foot = Vector3.Lerp(from, to, i / (float)count);
            bool end = i == 0 || i == count;
            if (end) { b.With(Colors.Trim, Atlas.Timber).Beam(foot, foot + up, 0.1f, 0.1f, Vector3.UnitZ, false); continue; }
            // Turned posts, thick in the middle.
            b.With(Colors.Spar, Atlas.Timber);
            if (detail.Quality > 0.4f) b.Tube([foot, foot + up * 0.18f, foot + up * 0.45f, foot + up * 0.75f, foot + up * 0.95f], k => k switch { 1 => 0.022f, 2 => 0.045f, 3 => 0.02f, _ => 0.035f }, 5, false, false);
            else b.Beam(foot, foot + up, 0.05f, 0.05f, Vector3.UnitZ, false);
        }
    }

    protected static void Barrier(Solids solids, Vector3 from, Vector3 to, float high)
    {
        var (min, max) = (Vector3.Min(from, to), Vector3.Max(from, to));
        solids.Box(min - new Vector3(0.04f, 0, 0.04f), max + new Vector3(0.04f, high, 0.04f));
    }

    /// <summary>A frame around an opening, from under the ceiling to a height above the deck. One side can stay at deck level, where stairs begin.</summary>
    protected void Coaming(MeshBuilder b, Rect o, Func<float, float> deck, float high, int open = 0)
    {
        const float wide = 0.09f;
        float low = TallPlan.Board + 0.03f;
        b.With(Colors.Trim, Atlas.Timber);
        foreach (int side in new[] { -1, 1 })
        {
            float x = side > 0 ? o.MaxX + wide / 2 : o.MinX - wide / 2;
            b.Loft([Ring(o.MinZ - wide), Ring(o.MaxZ + wide)]);
            Vector3[] Ring(float z) => [new(x - wide / 2, deck(z) - low, z), new(x + wide / 2, deck(z) - low, z), new(x + wide / 2, deck(z) + high, z), new(x - wide / 2, deck(z) + high, z)];
        }
        foreach (int end in new[] { -1, 1 })
        {
            float z0 = end > 0 ? o.MaxZ : o.MinZ - wide, y = deck(z0 + wide / 2);
            b.Box(new(o.MinX, y - low, z0), new(o.MaxX, y + (end == open ? 0.012f : high), z0 + wide));
        }
    }

    /// <summary>A door as a moving part, its hinge at the port side seen by someone who comes in from the stern.</summary>
    protected void DoorLeaf(MeshBuilder door, Detail detail, float wide, float tall, Vector3 panel)
    {
        door.With(Colors.Trim, Atlas.Timber).Box(new(-wide, 0, 0), new(0, tall, 0.045f));
        if (!detail.Close) return;
        door.With(panel, Atlas.Boards);
        foreach (float z in new[] { -0.008f, 0.053f })
            foreach (float low in new[] { 0.12f, tall * 0.55f })
                door.Boarded([new(low, low + tall * 0.36f, -wide + 0.11f, -0.11f, -wide + 0.11f, -0.11f)], [], (y, x) => new(x, y, z), new(0, 0, z < 0.02f ? -1 : 1), 0.12f);
        door.With(Palette.Brass, Atlas.Metal).Box(new(-wide + 0.035f, tall * 0.48f, -0.045f), new(-wide + 0.08f, tall * 0.48f + 0.045f, 0.09f));
        door.With(Iron, Atlas.Metal);
        foreach (float y in new[] { tall * 0.12f, tall * 0.88f }) { door.Box(new(-wide * 0.6f, y - 0.025f, -0.014f), new(0.01f, y + 0.025f, 0)); door.Box(new(-wide * 0.6f, y - 0.025f, 0.045f), new(0.01f, y + 0.025f, 0.059f)); }
    }

    /// <summary>A frame of flat boards around an opening. <paramref name="map"/> takes the two coordinates of the hole.</summary>
    protected void Casing(MeshBuilder b, Hole h, Func<float, float, Vector3> map, Vector3 facing, float wide)
    {
        b.With(Colors.Trim, Atlas.Timber);
        var lift = facing * 0.018f;
        Vector3 P(float a, float c) => map(a, c) + lift;
        float a0 = h.A0 - wide, a1 = h.A1 + wide, c0 = h.B0 - wide, c1 = h.B1 + wide;
        b.Quad(P(a0, c0), P(a1, c0), P(h.A1, h.B0), P(h.A0, h.B0), facing, 0.1f, 0.25f);
        b.Quad(P(a0, c1), P(a1, c1), P(h.A1, h.B1), P(h.A0, h.B1), facing, 0.3f, 0.45f);
        b.Quad(P(a0, c0), P(a0, c1), P(h.A0, h.B1), P(h.A0, h.B0), facing, 0.5f, 0.65f);
        b.Quad(P(a1, c0), P(a1, c1), P(h.A1, h.B1), P(h.A1, h.B0), facing, 0.7f, 0.85f);
    }

    /// <summary>Bars that divide a window. Seen from both sides.</summary>
    protected static void Bars(MeshBuilder b, Hole h, Func<float, float, Vector3> map, Vector3 color, int up, int across)
    {
        b.With(color, Atlas.Timber);
        var facing = Vector3.Normalize(Vector3.Cross(map(h.A1, h.B0) - map(h.A0, h.B0), map(h.A0, h.B1) - map(h.A0, h.B0)));
        for (int i = 1; i < up; i++) { float a = Geo.Lerp(h.A0, h.A1, i / (float)up); b.Beam(map(a, h.B0), map(a, h.B1), 0.028f, 0.028f, facing, false); }
        for (int i = 1; i < across; i++) { float c = Geo.Lerp(h.B0, h.B1, i / (float)across); b.Beam(map(h.A0, c), map(h.A1, c), 0.028f, 0.028f, facing, false); }
    }
}

/// <summary>The raised ends of a big ship: sides, stern with its windows, the walls towards the waist, stairs and railings.</summary>
public sealed partial class CastleFeature(ShipDesign design) : TallFeature(design)
{
    private const float Rail = 0.9f;
    private float Top => T.Rise + TallPlan.Breastwork;
    private float Low => R.Bulwark - 0.02f;

    /// <summary>Heights above the main deck where something changes: rail, raised deck, upper edge.</summary>
    private float[] Rows => [Low, T.Rise, Top];

    private Vector3 Skin(bool aft, float s, float up, float inward = 0) { var p = T.At(D, aft, s, up); return p with { X = MathF.Max(0, p.X - inward) }; }
    private static Vector3 Side(Vector3 v, int side) => v with { X = v.X * side };
    private float Length(bool aft) => aft ? T.Aft + R.Length / 2 : R.Length / 2 - T.Fore;

    // ---------------------------------------------------------------- stern

    /// <summary>The flat stern as a sheet: height and place across.</summary>
    private Vector3 Stern(float y, float x) => new(x, y, Form.SternZ(y));
    private Vector3 Astern { get { float y = D.EndTop(0); return Vector3.Normalize(new(0, Form.SternZ(y + 0.5f) - Form.SternZ(y - 0.5f), -1)); } }
    private float SternDeck => Skin(true, 0, 0).Y;
    private Cell[] SternCells(float low, float high, int count, float less = 0) => [.. Between(low, high, count).Select(s => { float a = Half(s.A) - less, b = Half(s.B) - less; return new Cell(s.A, s.B, -a, a, -b, b); })];
    private float Half(float y) => Form.HalfBreadth(Form.SternZ(y) + 0.003f, y);
    private float SternTop => Skin(true, 0, Top).Y;

    // ---------------------------------------------------------------- sides

    /// <summary>The side aft of the waist: metres from the stern along it, and height above the main deck.</summary>
    private Vector3 Quarter(float along, float up, int side, float inward = 0) => Side(Skin(true, Geo.Clamp01(along / Length(true)), up, inward), side);
    private List<Hole> SideWindows()
    {
        float low = R.Bulwark + 0.12f, high = T.Rise - 0.38f, length = Length(true);
        if (high - low < 0.35f) return [];
        return [.. new[] { 0.32f, 0.55f, 0.78f }.Select(s => s * length).Select(a => new Hole(a - 0.27f, a + 0.27f, low, high))];
    }

    // ---------------------------------------------------------------- walls to the waist

    private float WallZ(bool aft) => aft ? T.Aft : T.Fore;
    private Vector3 Outward(bool aft) => aft ? Vector3.UnitZ : -Vector3.UnitZ;
    private Hole Doorway(bool aft) { float y = D.DeckY(WallZ(aft)); return new(y - 0.1f, y + TallPlan.DoorHigh, -TallPlan.DoorHalf, TallPlan.DoorHalf); }
    private List<Hole> WallWindows(bool aft)
    {
        float z = WallZ(aft), y = D.DeckY(z), free = MathF.Abs(T.Outdoors[aft ? 0 : 2].X) - T.Outdoors[0].Half - 0.12f, x = (TallPlan.DoorHalf + free) / 2, half = MathF.Min(0.38f, (free - TallPlan.DoorHalf) / 2 - 0.16f);
        return half < 0.14f ? [] : [.. new[] { -1, 1 }.Select(s => new Hole(y + 1.05f, y + 1.7f, s * x - half, s * x + half))];
    }
    private Cell[] WallCells(bool aft) { float z = WallZ(aft), y = D.DeckY(z); return Across(z, y - 0.05f, y + T.Rise - 0.01f, 4); }

    /// <summary>Railings at the edge of a raised deck, between the stairs.</summary>
    private (Vector3 From, Vector3 To) Edge(bool aft)
    {
        var f = T.Outdoors[aft ? 0 : 2];
        float x = MathF.Abs(f.X) - f.Half - 0.09f, z = WallZ(aft) - Outward(aft).Z * 0.08f, y = D.DeckY(WallZ(aft)) + T.Rise;
        return (new(-x, y, z), new(x, y, z));
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        foreach (bool aft in new[] { true, false })
        {
            float z = WallZ(aft), y = D.DeckY(z);
            Vector3 outward = Outward(aft);
            solids.Cells(WallCells(aft), [Doorway(aft)], (h, x) => new(x, h, z), outward);
            solids.Cells(WallCells(aft), [Doorway(aft)], (h, x) => new(x, h, z - outward.Z * TallPlan.Thick), -outward);
            foreach (int side in new[] { -1, 1 })
                solids.Cells([new(y, y + TallPlan.DoorHigh, 0, TallPlan.Thick, 0, TallPlan.Thick)], [], (h, d) => new(side * TallPlan.DoorHalf, h, z - outward.Z * d), new(-side, 0, 0));
            float z0 = aft ? Form.SternZ(y) : z, z1 = aft ? z : R.Length / 2;
            foreach (int side in new[] { -1, 1 })
                foreach (var (a, b) in Between(0, 1, 4))
                {
                    solids.Quad(Side(Skin(aft, a, Low, Form.Wall), side), Side(Skin(aft, b, Low, Form.Wall), side), Side(Skin(aft, b, Top, Form.Wall), side), Side(Skin(aft, a, Top, Form.Wall), side), new(-side, 0, 0));
                    solids.Quad(Side(Skin(aft, a, Low), side), Side(Skin(aft, b, Low), side), Side(Skin(aft, b, Top), side), Side(Skin(aft, a, Top), side), new(side, 0, 0));
                }
            var deck = D.Decks.First(d => d.Id == (aft ? "quarterdeck" : "forecastle"));
            solids.Cells(Ceiling(deck.Z0, deck.Z1, deck.Height, 3), [], (at, x) => new(x, deck.Height(at) - TallPlan.Board, at), -Vector3.UnitY);
            var (from, to) = Edge(aft);
            Barrier(solids, from, to, Rail);
            Door(ship, aft);
        }
        Vector3 behind = -Astern * Form.Wall;
        solids.Cells(SternCells(SternDeck, SternTop, 2), [], Stern, Astern);
        solids.Cells(SternCells(SternDeck - 0.05f, SternTop, 2), [], (y, x) => Stern(y, x) + behind, -Astern);
        foreach (var f in T.Outdoors)
        {
            Solid(solids, f);
            // Halfway up, the ship's rail is only a step away: nobody walks out on it.
            int side = MathF.Sign(f.X);
            Vector3 On(float z, float y) => new(side * (Form.HalfBreadth(z, Form.RailAt(z)) - Form.Wall - 0.02f), y, z);
            solids.Quad(On(f.Foot, Form.RailAt(f.Foot) - 0.1f), On(f.Top, Form.RailAt(f.Top) - 0.1f), On(f.Top, f.High + Rail), On(f.Foot, f.High + Rail), new(-side, 0, 0));
        }
        SternLanterns(ship);
    }

    private void Door(ShipStructure ship, bool aft)
    {
        float z = WallZ(aft), y = D.DeckY(z), leaf = TallPlan.DoorHalf * 2 - 0.02f, tall = TallPlan.DoorHigh - 0.015f, out_ = Outward(aft).Z;
        string id = aft ? "cabin_door" : "forecastle_door", label = aft ? "Door of the captain's cabin" : "Door of the crew's quarters";
        ship.Add(id, "door", label, new Vector3(-out_ * (TallPlan.DoorHalf - 0.01f), y + 0.01f, z - out_ * 0.005f), aft ? Geo.Turn(Vector3.UnitY, 180) : Quaternion.Identity,
            use: new Interaction(new(0.1f, D.DeckY(z + out_ * 0.9f), z + out_ * 0.9f), new(0, y + 1, z), "Open"), box: (new(-leaf, 0, 0), new(0, tall, 0.045f)));
        // Out to the waist.
        ship.Turns(aft ? "door" : "forecastle_door", id, label, -Vector3.UnitY, 0, 95, 0, 0.9f);
    }

    // ---------------------------------------------------------------- geometry

    /// <summary>The raised sides are painted, the hull below them mostly tarred.</summary>
    private Vector3 Upper => Vector3.Lerp(Colors.Hull, Colors.Accent, 0.8f);

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        AftSides(b, detail);
        ForeSides(b, detail);
        SternWall(b, detail);
        foreach (bool aft in new[] { true, false })
        {
            Caps(b, detail, aft);
            FrontWall(b, detail, aft);
            var deck = D.Decks.First(d => d.Id == (aft ? "quarterdeck" : "forecastle"));
            var (from, to) = Edge(aft);
            // The edge of the raised deck.
            float z = WallZ(aft), y = D.DeckY(z) + T.Rise, half = D.InWall(z, y);
            b.With(Colors.Trim, Atlas.Timber).Box(new(-half, y - 0.17f, MathF.Min(z, z + Outward(aft).Z * 0.05f)), new(half, y + 0.012f, MathF.Max(z, z + Outward(aft).Z * 0.05f)));
            if (detail.Level < 2) Railing(b, detail, from, to, Rail);
            if (detail.Rooms)
            {
                b.With(Lining * 0.95f, Atlas.Boards).Boarded(Ceiling(deck.Z0, deck.Z1, deck.Height, detail.Between(4, 10)), [], (at, x) => new(x, deck.Height(at) - TallPlan.Board, at), -Vector3.UnitY);
                DeckBeams(b, detail, deck.Z0, deck.Z1, deck.Height, []);
            }
            DoorLeaf(parts[aft ? "cabin_door" : "forecastle_door"], detail, TallPlan.DoorHalf * 2 - 0.02f, TallPlan.DoorHigh - 0.015f, Vector3.Lerp(Colors.Trim, Upper, 0.6f));
        }
        if (detail.Level < 2) foreach (var f in T.Outdoors)
        {
            Stairs(b, detail, f);
            if (!detail.Close) continue;
            // A handrail towards the middle of the ship.
            float x = f.X - MathF.Sign(f.X) * (f.Half + 0.02f);
            Vector3 low = new(x, f.Low, f.Foot + f.Way * 0.25f), high = new(x, f.High, f.Top + f.Way * 0.05f);
            Railing(b, detail, low, high, 0.85f, 0.6f);
        }
        Transom(b, detail);
        if (detail.Level < 2) Galleries(b, detail);
        if (detail.Level < 2) foreach (var (id, _, _, size) in Lamps()) Lantern(parts[id], detail, 0.36f, size);
    }

    private void AftSides(MeshBuilder b, Detail detail)
    {
        int count = detail.Level switch { 0 => detail.Between(5, 10), 1 => 5, _ => 3 };
        float length = Length(true);
        var windows = SideWindows();
        foreach (int side in new[] { 1, -1 })
        {
            Vector3 facing = new(side, 0, 0);
            var rows = Rows;
            for (int r = 0; r + 1 < rows.Length; r++)
            {
                var cells = Between(0, length, count).Select(s => new Cell(s.A, s.B, rows[r], rows[r + 1], rows[r], rows[r + 1])).ToArray();
                b.With(r == 0 ? Upper : Colors.Hull, Atlas.Boards).Boarded(cells, detail.Rooms && r == 0 ? windows : [], (a, up) => Quarter(a, up, side), facing);
                b.With(r == 0 ? Lining : Colors.Inside, Atlas.Boards);
                if (detail.Rooms || r > 0) b.Boarded(cells, detail.Rooms && r == 0 ? windows : [], (a, up) => Quarter(a, up, side, Form.Wall), -facing);
            }
            foreach (var w in windows)
            {
                Vector3 Out(float a, float up) => Quarter(a, up, side);
                if (detail.Level < 2) Casing(b, w, Out, facing, 0.075f);
                if (!detail.Rooms) { b.With(Pane, Atlas.Plain).Quad(Out(w.A0, w.B0) + facing * 0.01f, Out(w.A1, w.B0) + facing * 0.01f, Out(w.A1, w.B1) + facing * 0.01f, Out(w.A0, w.B1) + facing * 0.01f, facing); continue; }
                Reveal(b, w, Out, (a, up) => Quarter(a, up, side, Form.Wall));
                Bars(b, w, (a, up) => Quarter(a, up, side, Form.Wall / 2), Colors.Sail * 0.9f, 2, 3);
            }
        }
    }

    /// <summary>The edges of an opening between two skins.</summary>
    private void Reveal(MeshBuilder b, Hole w, Func<float, float, Vector3> outer, Func<float, float, Vector3> inner)
    {
        b.With(Colors.Trim, Atlas.Timber);
        (float A, float B)[] c = [(w.A0, w.B0), (w.A1, w.B0), (w.A1, w.B1), (w.A0, w.B1)];
        var middle = (outer(w.A0, w.B0) + outer(w.A1, w.B1)) / 2;
        for (int i = 0; i < 4; i++)
        {
            var (p, q) = (c[i], c[(i + 1) % 4]);
            Vector3 a = outer(p.A, p.B), d = outer(q.A, q.B);
            b.Quad(a, d, inner(q.A, q.B), inner(p.A, p.B), middle - (a + d) / 2, 0.2f, 0.5f);
        }
    }

    private void ForeSides(MeshBuilder b, Detail detail)
    {
        int count = detail.Level switch { 0 => detail.Between(6, 14), 1 => 6, _ => 3 };
        var rows = Rows;
        foreach (int side in new[] { 1, -1 })
            for (int r = 0; r + 1 < rows.Length; r++)
                foreach (bool outer in new[] { true, false })
                {
                    if (!outer && r == 0 && !detail.Rooms) continue;
                    var grid = new Vector3[count + 1, 2];
                    for (int i = 0; i <= count; i++) for (int k = 0; k < 2; k++)
                    {
                        // Closer together where the bow curves.
                        float s = i / (float)count;
                        grid[i, k] = Side(Skin(false, s, rows[r + k], outer ? 0 : Form.Wall), side);
                    }
                    int boards = Math.Clamp(Geo.Round((rows[r + 1] - rows[r]) / 0.17f), 1, 8);
                    b.With(outer ? r == 0 ? Upper : Colors.Hull : r == 0 ? Lining : Colors.Inside, Atlas.Boards)
                        .Grid(grid, (i, k) => Atlas.Boards.Uv(grid[i, 0].Z, k == 0 ? boards / 8f : 0), side > 0 == outer);
                }
    }

    /// <summary>Mouldings along the sides, the cap on their upper edge and the posts where they end at the waist.</summary>
    private void Caps(MeshBuilder b, Detail detail, bool aft)
    {
        int count = detail.Level switch { 0 => detail.Between(5, 12), 1 => 5, _ => 3 };
        const float lip = 0.05f;
        b.With(Colors.Trim, Atlas.Timber);
        foreach (int side in new[] { 1, -1 })
        {
            var cap = Enumerable.Range(0, count + 1).Select(i =>
            {
                var p = Skin(aft, i / (float)count, Top);
                float inner = MathF.Max(-0.005f, p.X - Form.Wall - lip);
                return new[] { Side(new(p.X + lip, p.Y - 0.05f, p.Z), side), Side(new(p.X + lip, p.Y + 0.06f, p.Z), side), Side(new(inner, p.Y + 0.06f, p.Z), side), Side(new(inner, p.Y - 0.05f, p.Z), side) };
            }).ToList();
            b.With(Colors.Trim, Atlas.Timber).Loft(cap, [true, true, true, detail.Close]);
            if (detail.Level > 1) continue;
            var strake = Enumerable.Range(0, count + 1).Select(i =>
            {
                Vector3 p = Skin(aft, i / (float)count, T.Rise - 0.06f), q = Skin(aft, i / (float)count, T.Rise + 0.06f);
                return new[] { Side(p, side), Side(p with { X = p.X + 0.055f }, side), Side(q with { X = q.X + 0.055f }, side), Side(q, side) };
            }).ToList();
            b.With(Palette.Brass, Atlas.Paint).Loft(strake, [true, true, true, false]);
            // The end of the raised side.
            float s = aft ? 1 : 0;
            Vector3 low = Skin(aft, s, Low - 0.05f), high = Skin(aft, s, Top - 0.02f), across = new(Form.Wall / 2, 0, 0);
            b.With(Colors.Trim, Atlas.Timber).Beam(Side(low - across, side), Side(high - across, side), Form.Wall + 0.05f, Form.Wall + 0.05f, Vector3.UnitZ);
        }
        if (!aft)
        {
            // The stem goes on to the raised rail, and a little beyond.
            float wide = HullFeature.KeelWidth(R), deep = HullFeature.StemDepth(R);
            Vector3 foot = Skin(false, 1, Low - 0.3f), head = Skin(false, 1, Top + 0.22f);
            b.With(Colors.Trim, Atlas.Timber).Beam(foot with { X = 0, Z = foot.Z + deep * 0.2f }, head with { X = 0, Z = head.Z + deep * 0.2f }, wide * 1.02f, deep * 1.62f, Vector3.UnitZ);
            return;
        }
        Crest(b, detail);
    }

    private void FrontWall(MeshBuilder b, Detail detail, bool aft)
    {
        float z = WallZ(aft);
        Vector3 outward = Outward(aft);
        Vector3 Map(float y, float x) => new(x, y, z);
        var windows = WallWindows(aft);
        b.Band = Atlas.Boards;
        b.Wall(WallCells(aft), detail.Rooms ? [Doorway(aft), .. windows] : [Doorway(aft)], Map, outward, TallPlan.Thick, Upper, Lining, detail.Rooms);
        if (detail.Level < 2) Casing(b, Doorway(aft), Map, outward, 0.09f);
        foreach (var w in windows)
        {
            if (detail.Level < 2) Casing(b, w, Map, outward, 0.06f);
            if (detail.Rooms) Bars(b, w, (y, x) => Map(y, x) - outward * TallPlan.Thick / 2, Colors.Sail * 0.9f, 3, 3);
            else { var lift = outward * 0.01f; b.With(Pane, Atlas.Plain).Quad(Map(w.A0, w.B0) + lift, Map(w.A1, w.B0) + lift, Map(w.A1, w.B1) + lift, Map(w.A0, w.B1) + lift, outward); }
        }
        var d = Doorway(aft);
        if (!detail.Rooms) { b.With(Dark, Atlas.Plain).Quad(new(d.B0, d.A0, z - outward.Z * 0.08f), new(d.B1, d.A0, z - outward.Z * 0.08f), new(d.B1, d.A1, z - outward.Z * 0.08f), new(d.B0, d.A1, z - outward.Z * 0.08f), outward); return; }
        // The door closes against these.
        b.With(Colors.Trim, Atlas.Timber);
        float z0 = z - outward.Z * 0.052f, z1 = z - outward.Z * TallPlan.Thick, floor = D.DeckY(z);
        foreach (int side in new[] { -1, 1 }) b.Box(new(MathF.Min(side * d.B1, side * (d.B1 - 0.03f)), floor, MathF.Min(z0, z1)), new(MathF.Max(side * d.B1, side * (d.B1 - 0.03f)), d.A1, MathF.Max(z0, z1)), false);
        b.Box(new(d.B0, d.A1 - 0.03f, MathF.Min(z0, z1)), new(d.B1, d.A1, MathF.Max(z0, z1)));
        b.Box(new(d.B0, floor - 0.02f, MathF.Min(z, z1)), new(d.B1, floor + 0.012f, MathF.Max(z, z1)));
    }
}
