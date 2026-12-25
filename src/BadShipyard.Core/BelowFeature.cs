using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Gun deck and hold of a big ship: planking, ceilings, the ways down and the cargo hatches with their gratings.</summary>
public sealed class BelowFeature(ShipDesign design) : TallFeature(design)
{
    private const float Sill = 0.42f, Rail = 0.9f, Post = 0.075f;

    private float Gun(float z) => T.GunDeckY(D, z);
    private float Hold(float z) => T.HoldY;

    /// <summary>A room with walls across the ship at both ends.</summary>
    private readonly record struct Room(float Z0, float Z1, Func<float, float> Floor, Func<float, float> Above, IReadOnlyList<Rect> Openings);
    private Room[] Rooms => [new(T.GunRoom.Z0, T.GunRoom.Z1, Gun, D.DeckY, D.Decks[0].Openings), new(T.Hold.Z0, T.Hold.Z1, Hold, Gun, D.Decks.First(d => d.Id == "gundeck").Openings)];

    /// <summary>Hatches by deck, from above.</summary>
    private (string Id, string Label, Func<float, float> Deck)[] Hatches => [("cargo_hatch", "Cargo hatch", D.DeckY), ("hold_hatch", "Hatch to the hold", Gun)];

    private Vector3 Planking(float t, float y) => Form.Inward(Form.PointAtHeight(t, y), Form.Wall);

    /// <summary>Posts under the corners of the cargo hatches.</summary>
    private IEnumerable<Vector3> Posts(Func<float, float> floor)
    {
        foreach (float z in new[] { T.Hatch.MinZ - 0.05f, T.Hatch.MaxZ + 0.05f }) foreach (int side in new[] { 1, -1 }) yield return new(side * (T.Hatch.MaxX + 0.05f), floor(z), z);
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        foreach (var room in Rooms)
        {
            foreach (var (z, facing) in new[] { (room.Z0, 1), (room.Z1, -1) }) solids.Cells(Across(z, room.Floor(z) - 0.03f, room.Above(z) - 0.04f, 3), [], (y, x) => new(x, y, z), Vector3.UnitZ * facing);
            solids.Cells(Ceiling(room.Z0, room.Z1, room.Above, 5), [.. room.Openings.Select(o => new Hole(o.MinZ, o.MaxZ, o.MinX, o.MaxX))], (z, x) => new(x, room.Above(z) - TallPlan.Board, z), -Vector3.UnitY);
            foreach (int side in new[] { -1, 1 })
                foreach (var (a, b) in Between(room.Z0, room.Z1, 6))
                    foreach (var (l, h) in Between(0, 1, 2))
                    {
                        Vector3 P(float z, float s) { float y = Geo.Lerp(room.Floor(z) - 0.03f, room.Above(z) - 0.04f, s); return new(side * Form.Inside(z, y), y, z); }
                        solids.Quad(P(a, l), P(b, l), P(b, h), P(a, h), new(-side, 0, 0));
                    }
            foreach (var p in Posts(room.Floor)) solids.Box(p - new Vector3(Post, 0, Post), p + new Vector3(Post, room.Above(p.Z) - p.Y - TallPlan.Board, Post));
        }
        Solid(solids, T.ToGunDeck);
        Solid(solids, T.ToHold);
        foreach (var (f, deck) in new[] { (T.ToGunDeck, (Func<float, float>)D.DeckY), (T.ToHold, Gun) })
            foreach (var (from, to) in Guard(f, deck)) Barrier(solids, from, to, Rail);
        foreach (var (id, label, deck) in Hatches)
        {
            var o = T.Hatch;
            float y = deck((o.MinZ + o.MaxZ) / 2);
            foreach (int side in new[] { -1, 1 }) solids.Box(new(side > 0 ? o.MaxX : o.MinX - 0.09f, y - 0.1f, o.MinZ - 0.09f), new(side > 0 ? o.MaxX + 0.09f : o.MinX, y + Sill, o.MaxZ + 0.09f));
            foreach (int end in new[] { -1, 1 }) solids.Box(new(o.MinX, y - 0.1f, end > 0 ? o.MaxZ : o.MinZ - 0.09f), new(o.MaxX, y + Sill, end > 0 ? o.MaxZ + 0.09f : o.MinZ));
            // Two leaves that fold out to the sides.
            float x = o.MaxX + 0.09f, z = (o.MinZ + o.MaxZ) / 2, half = (o.MaxZ - o.MinZ) / 2 + 0.09f, beside = x + 0.42f;
            string port = id + "_port", starboard = id + "_starboard";
            float tilt = MathF.Atan((deck(o.MaxZ) - deck(o.MinZ)) / (o.MaxZ - o.MinZ)) * 180 / MathF.PI;
            var lie = Geo.Turn(Vector3.UnitX, -tilt);
            ship.Add(port, "hatch", label + ", port", new Vector3(x, y + Sill, z), lie, use: new Interaction(new(beside, deck(z), z), new(x, y + Sill, z), "Open"), box: (new(-x, 0, -half), new(0, 0.07f, half)));
            ship.Add(starboard, "hatch", label + ", starboard", new Vector3(-x, y + Sill, z), lie, use: new Interaction(new(-beside, deck(z), z), new(-x, y + Sill, z), "Open"), box: (new(0, 0, -half), new(x, 0.07f, half)));
            // Down to the deck beside the frame.
            ship.Turns(id, port, label, -Vector3.UnitZ, 0, 200, 0, 2, ship.Turning(starboard, Vector3.UnitZ, 0, 200, 0));
        }
        foreach (var (id, label, room) in new[] { ("gun_deck_lantern", "Lantern on the gun deck", Rooms[0]), ("hold_lantern", "Lantern in the hold", Rooms[1]) })
        {
            float z = T.Hatch.MaxZ + 0.6f, y = room.Above(z) - TallPlan.Board, x = 0.9f;
            Hanging(ship, id, label, new(x, y, z), room.Floor(z));
        }
    }

    /// <summary>Railings around an opening with stairs in it; they leave the side open where one goes down.</summary>
    private static IEnumerable<(Vector3 From, Vector3 To)> Guard(Flight f, Func<float, float> deck)
    {
        var o = f.Opening;
        float x0 = o.MinX - 0.045f, x1 = o.MaxX + 0.045f, near = f.Way > 0 ? o.MinZ : o.MaxZ, far = f.Way > 0 ? o.MaxZ + 0.045f : o.MinZ - 0.045f;
        yield return (new(x0, deck(near), near), new(x0, deck(far), far));
        yield return (new(x1, deck(near), near), new(x1, deck(far), far));
        yield return (new(x0, deck(far), far), new(x1, deck(far), far));
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        // On the main deck, seen from outside.
        Coaming(b, T.Hatch, D.DeckY, Sill);
        Coaming(b, T.ToGunDeck.Opening, D.DeckY, 0.1f, -T.ToGunDeck.Way);
        if (detail.Level < 2) foreach (var (from, to) in Guard(T.ToGunDeck, D.DeckY)) Railing(b, detail, from, to, Rail, 0.45f);
        Grating(parts, detail, "cargo_hatch");
        if (!detail.Rooms)
        {
            b.With(Dark, Atlas.Plain);
            foreach (var o in D.Decks[0].Openings) b.Quad(new(o.MinX, D.DeckY(o.MinZ) - 0.06f, o.MinZ), new(o.MaxX, D.DeckY(o.MinZ) - 0.06f, o.MinZ), new(o.MaxX, D.DeckY(o.MaxZ) - 0.06f, o.MaxZ), new(o.MinX, D.DeckY(o.MaxZ) - 0.06f, o.MaxZ), Vector3.UnitY);
            return;
        }
        Coaming(b, T.Hatch, Gun, Sill);
        Coaming(b, T.ToHold.Opening, Gun, 0.1f, -T.ToHold.Way);
        foreach (var (from, to) in Guard(T.ToHold, Gun)) Railing(b, detail, from, to, Rail, 0.45f);
        Grating(parts, detail, "hold_hatch");
        Stairs(b, detail, T.ToGunDeck);
        Stairs(b, detail, T.ToHold);
        int first = b.TriangleCount;
        Sides(b, detail);
        b.CutOut(first, T.Holes);
        foreach (var room in Rooms)
        {
            foreach (var (z, facing) in new[] { (room.Z0, 1), (room.Z1, -1) })
                b.With(Lining * 0.8f, Atlas.Boards).Boarded(Across(z, room.Floor(z) - 0.03f, room.Above(z) - 0.03f, 6), [], (y, x) => new(x, y, z), Vector3.UnitZ * facing);
            b.With(Lining * 0.85f, Atlas.Boards).Boarded(Ceiling(room.Z0, room.Z1, room.Above, detail.Between(6, 14)), [.. room.Openings.Select(o => new Hole(o.MinZ, o.MaxZ, o.MinX, o.MaxX))], (z, x) => new(x, room.Above(z) - TallPlan.Board, z), -Vector3.UnitY);
            DeckBeams(b, detail, room.Z0, room.Z1, room.Above, room.Openings);
            b.With(Colors.Trim, Atlas.Timber);
            foreach (var p in Posts(room.Floor)) b.Box(p - new Vector3(Post, 0.01f, Post), p + new Vector3(Post, room.Above(p.Z) - p.Y - TallPlan.Board, Post), false, false);
        }
        foreach (string id in new[] { "gun_deck_lantern", "hold_lantern" }) Lantern(parts[id], detail, 0, 1.3f);
    }

    /// <summary>The planking inside from the hold up to the main deck, with the ribs.</summary>
    private void Sides(MeshBuilder b, Detail detail)
    {
        const int above = 4;
        int along = detail.Between(12, 26), below = detail.Between(4, 7);
        float z0 = MathF.Min(T.GunRoom.Z0, T.Hold.Z0) - 0.3f, z1 = MathF.Max(T.GunRoom.Z1, T.Hold.Z1) + 0.3f;
        float from = Geo.Clamp01(Form.StationAt(z0, T.HoldY)), to = Geo.Clamp01(Form.StationAt(z1, T.HoldY + T.Rise));
        // The gun deck cuts the planking in two, each with rows of its own.
        foreach (var (low, high, rows, light, guns) in new (Func<float, float>, Func<float, float>, int, float, bool)[] { (_ => T.HoldY - 0.06f, z => Gun(z) - 0.03f, below, 0.72f, false), (z => Gun(z) - 0.03f, z => D.DeckY(z) - 0.03f, above, 0.85f, true) })
            foreach (int side in new[] { 1, -1 })
            {
                Vector3 At(int i, float s)
                {
                    float t = Geo.Lerp(from, to, i / (float)along), y = low(0), z = 0;
                    for (int k = 0; k < 5; k++) { z = Form.PointAtHeight(t, y).Z; y = Geo.Lerp(low(z), high(z), s); }
                    var p = Planking(t, y);
                    return p with { X = p.X * side };
                }
                for (int r = 0; r < rows; r++)
                {
                    var grid = new Vector3[along + 1, 2];
                    for (int i = 0; i <= along; i++) (grid[i, 0], grid[i, 1]) = (At(i, r / (float)rows), At(i, (r + 1) / (float)rows));
                    float v = r % 2 * 0.375f;
                    b.With(Colors.Inside * Geo.Lerp(light, light + 0.12f, r / (float)rows), Atlas.Boards).Grid(grid, (i, k) => Atlas.Boards.Uv(grid[i, 0].Z, k == 0 ? v + 0.5f : v), side < 0);
                }
                if (detail.Quality < 0.15f) continue;
                b.With(Colors.Trim * 0.85f, Atlas.Timber);
                for (int i = 1; i < along; i += 2)
                {
                    int n = Math.Max(2, rows - 1);
                    // A gun turns there.
                    if (guns && T.Ports.Any(p => MathF.Abs(p.Z - At(i, 0.4f).Z) < 0.6f)) continue;
                    var rings = Enumerable.Range(0, n + 1).Select(k => { var p = At(i, k / (float)n); float x = MathF.Max(0, MathF.Abs(p.X) - 0.09f) * side; return new[] { p with { Z = p.Z - 0.08f, X = p.X + side * 0.02f }, new(x, p.Y, p.Z - 0.08f), new(x, p.Y, p.Z + 0.08f), p with { Z = p.Z + 0.08f, X = p.X + side * 0.02f } }; }).ToList();
                    b.Loft(rings, [true, true, true, false], false, false);
                }
            }
    }

    /// <summary>Both leaves of a hatch: crossed bars that let light and air through.</summary>
    private void Grating(PartMeshes parts, Detail detail, string id)
    {
        float x = T.Hatch.MaxX + 0.09f, half = (T.Hatch.MaxZ - T.Hatch.MinZ) / 2 + 0.09f;
        foreach (int side in new[] { 1, -1 })
        {
            var b = parts[id + (side > 0 ? "_port" : "_starboard")];
            float x0 = side > 0 ? -x + 0.006f : 0, x1 = side > 0 ? 0 : x - 0.006f;
            if (detail.Level > 0) { b.With(Colors.Deck * 0.5f, Atlas.Boards).Box(new(x0, 0, -half), new(x1, 0.06f, half)); continue; }
            b.With(Colors.Trim, Atlas.Timber);
            foreach (float z in new[] { -half, half - 0.08f }) b.Box(new(x0, 0, z), new(x1, 0.06f, z + 0.08f));
            foreach (float at in new[] { x0, x1 - 0.08f }) b.Box(new(at, 0, -half + 0.08f), new(at + 0.08f, 0.06f, half - 0.08f));
            int across = detail.Between(3, 6), along = detail.Between(5, 13);
            b.With(Colors.Deck * 0.85f, Atlas.Timber);
            for (int i = 1; i < across; i++) { float at = Geo.Lerp(x0 + 0.04f, x1 - 0.04f, i / (float)across); b.Box(new(at - 0.022f, 0.005f, -half + 0.08f), new(at + 0.022f, 0.045f, half - 0.08f)); }
            for (int i = 1; i < along; i++) { float at = Geo.Lerp(-half + 0.04f, half - 0.04f, i / (float)along); b.Box(new(x0 + 0.08f, 0.01f, at - 0.022f), new(x1 - 0.08f, 0.055f, at + 0.022f)); }
            b.With(Iron, Atlas.Metal);
            foreach (float z in new[] { -half * 0.6f, half * 0.6f }) b.Box(new(side > 0 ? -0.2f : -0.012f, 0.055f, z - 0.025f), new(side > 0 ? 0.012f : 0.2f, 0.07f, z + 0.025f));
        }
    }
}
