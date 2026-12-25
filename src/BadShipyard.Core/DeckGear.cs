using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Flat ends that fold down to the shore. They stand upright under way and close the opening in the side.</summary>
public sealed class RampFeature(ShipDesign design) : Feature(design)
{
    private const float Level = 90;
    private readonly record struct Ramp(string Id, string Label, int Sign, Vector3 Hinge, float Half, float Tall, float Lean);

    private IEnumerable<Ramp> Ramps()
    {
        foreach (int end in new[] { 1, 0 })
        {
            if (!D.Ramped(end)) continue;
            var sill = Form.PointAtHeight(end, D.EndTop(end));
            int sign = end == 1 ? 1 : -1;
            yield return new(end == 1 ? "ramp_bow" : "ramp_stern", end == 1 ? "Bow ramp" : "Stern ramp", sign, new(0, sill.Y + 0.01f, sill.Z + sign * 0.07f), sill.X - Form.Wall * 0.6f, MathF.Max(1.3f, D.EndTop(end) * 3.2f),
                // As far out as the ends of the sides lean, so that it closes them.
                Math.Clamp(MathF.Atan(MathF.Abs(end == 1 ? Form.StemZ(sill.Y + 0.1f) - sill.Z : Form.SternZ(sill.Y + 0.1f) - sill.Z) / 0.1f) * 180 / MathF.PI, 4, 50));
        }
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        foreach (var r in Ramps())
        {
            var axis = Vector3.UnitX * r.Sign;
            float z = r.Hinge.Z - r.Sign * 0.75f, floor = D.FloorAt(z);
            ship.Add(r.Id, "ramp", r.Label, r.Hinge, Geo.Turn(axis, r.Lean), use: new Interaction(new(r.Half * 0.4f, floor, z), r.Hinge + new Vector3(r.Half * 0.4f, 0.7f, 0), "Lower ramp"), box: (new(-r.Half, 0, -0.04f), new(r.Half, r.Tall, 0.04f)));
            ship.Turns(r.Id, r.Id, r.Label, axis, 0, Level + 12 - r.Lean, 0, 3);
        }
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        foreach (var r in Ramps())
        {
            var b = parts[r.Id];
            if (!detail.Close) { b.With(Colors.Deck * 0.9f, Atlas.Boards).Box(new(-r.Half, 0, -0.025f), new(r.Half, r.Tall, 0.025f)); continue; }
            int boards = Math.Max(4, detail.Between(5, Math.Max(6, Geo.Round(r.Half * 2 / 0.24f))));
            var rng = Rng.For(R.Seed, r.Id);
            float wide = r.Half * 2 / boards;
            for (int i = 0; i < boards; i++)
            {
                float x = -r.Half + i * wide;
                b.With(Colors.Deck * (0.9f + rng.Signed() * 0.07f), Atlas.Timber).Box(new(x + 0.004f, 0, -0.02f), new(x + wide - 0.004f, r.Tall - rng.Value() * 0.02f, 0.02f));
            }
            // Cross battens on the side one walks on give a foothold.
            for (float y = 0.18f; y < r.Tall - 0.05f; y += 0.33f) b.With(Colors.Trim, Atlas.Timber).Box(new(-r.Half + 0.03f, y, r.Sign > 0 ? -0.045f : 0.02f), new(r.Half - 0.03f, y + 0.06f, r.Sign > 0 ? -0.02f : 0.045f));
            b.With(Iron, Atlas.Metal);
            foreach (float x in new[] { -0.7f, 0.7f }) b.Box(new(x * r.Half - 0.04f, -0.03f, -0.03f), new(x * r.Half + 0.04f, 0.35f, 0.03f));
        }
    }
}

/// <summary>A cloth roof on posts over the middle of the boat, or behind the mast.</summary>
public sealed class AwningFeature(ShipDesign design) : Feature(design)
{
    private const float High = 2.05f;

    private (float Z0, float Z1, float Half, float Floor) Place()
    {
        var deck = D.Decks[0];
        float length = Math.Clamp(R.Length * 0.3f, 1.4f, 5), middle = (deck.Z0 + deck.Z1) / 2;
        if (R.Rig != Rig.None) middle = MathF.Min(middle, RigFeature.Of(D)!.Pole.Z - length / 2 - 0.35f);
        float first = Stick.All(D) is [_, { Id: "mizzen" } mizzen] ? MathF.Max(deck.Z0, mizzen.Z + 0.1f) : deck.Z0;
        float z0 = MathF.Max(first + 0.25f, middle - length / 2), z1 = MathF.Max(z0 + 0.8f, middle + length / 2), floor = deck.Height(middle);
        return (z0, z1, MathF.Max(0.3f, MathF.Min(Half(z0), Half(z1))), floor);
        float Half(float z) => MathF.Min(deck.Half(z), Form.Inside(z, floor)) - 0.06f;
    }

    private static IEnumerable<Vector3> Posts(float z0, float z1, float half, float floor)
    {
        int rows = z1 - z0 > 3.2f ? 3 : 2;
        for (int i = 0; i < rows; i++) foreach (int side in new[] { 1, -1 }) yield return new(side * half, floor, Geo.Lerp(z0, z1, i / (rows - 1f)));
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        var (z0, z1, half, floor) = Place();
        foreach (var p in Posts(z0, z1, half, floor)) solids.Box(p - new Vector3(0.04f, 0, 0.04f), p + new Vector3(0.04f, High, 0.04f));
        ship.Add("awning", "awning", "Awning", new Vector3(0, floor + High, (z0 + z1) / 2), surface: Surface.Cloth);
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        var (z0, z1, half, floor) = Place();
        float rise = half * 0.42f, reach = (z1 - z0) / 2 + 0.22f;
        // From side to side it is an arch; between the hoops the cloth sags a little.
        float Arch(float x) => rise * (1 - MathF.Pow(MathF.Abs(x), 2.4f));
        int panels = detail.Level > 1 ? 1 : 5, per = detail.Level == 0 ? detail.Between(1, 3) : 1, rows = detail.Level == 0 ? detail.Between(4, 8) : 4;
        parts["awning"].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            float z = (p * 2 - 1) * reach, x = q * 2 - 1, over = 1.07f;
            float sag = 0.035f * MathF.Sin(p * MathF.PI * 4) * MathF.Sin(p * MathF.PI * 4) * (1 - x * x);
            return (new Vector3(-x * half * over, Arch(x) - sag + 0.02f - (MathF.Abs(x) > 0.99f ? 0.12f : 0), z), Vector3.Zero);
        }, panels, per, rows, k => R.SailPattern == SailPattern.Plain ? Colors.Sail : k % 2 == 1 ? Colors.Accent : Colors.Sail, R.Wear > 0 && detail.Level < 2 ? new Tatters(R, Colors, "awning", true) : null);
        if (detail.Level > 1) return;
        var b = parts.Hull.With(Colors.Spar, Atlas.Timber);
        foreach (var p in Posts(z0, z1, half, floor))
        {
            b.Tube([p, p with { Y = floor + High }], _ => 0.03f, Math.Clamp(detail.Round, 3, 6), false, false);
            if (p.X > 0 && detail.Close) b.Tube([.. Enumerable.Range(0, 7).Select(i => { float x = 1 - i / 3f; return new Vector3(x * half, floor + High + Arch(x) - 0.03f, p.Z); })], _ => 0.02f, 4, false, false);
        }
        foreach (int side in new[] { 1, -1 }) b.Beam(new(side * half, floor + High - 0.02f, z0 - 0.15f), new(side * half, floor + High - 0.02f, z1 + 0.15f), 0.045f, 0.045f, Vector3.UnitY, detail.Close);
    }
}

/// <summary>
/// Goods or fishing gear along the sides. A way down the middle stays open, and nothing stands where someone has to stand to use a thing,
/// so this feature has to come after all others.
/// </summary>
public sealed class LoadFeature(ShipDesign design) : Feature(design)
{
    private enum Kind { Crate, Barrel, Sacks, FishBox, Net, Pot, Coil }
    /// <summary>Place of the foot, half the width across and along, and the height.</summary>
    private readonly record struct Item(Kind Kind, Vector3 At, float X, float Z, float High, float Turn, float Tone, ulong Seed, string Prop);

    private const float Aisle = 0.36f;
    private readonly List<Item> _items = [];

    public override void Describe(ShipStructure ship, Solids solids)
    {
        var rng = Rng.For(R.Seed, "load");
        var deck = D.Tall is null ? D.Decks[0] : D.Decks.First(d => d.Id == "hold");
        var masts = Stick.All(D);
        var stands = ship.Parts.Where(p => p.Use is not null).Select(p => p.Use!.Stand).ToList();
        var benches = DeckFeature.Thwarts(D);
        // A wide hold has room for a second row.
        foreach (var (side, row) in new[] { (1, 0), (-1, 0), (1, 1), (-1, 1) })
            for (float z = deck.Z0 + 0.25f; z < deck.Z1 - 0.4f;)
            {
                var kind = R.Load == Load.Fishing ? (rng.Index(6) switch { 0 or 1 => Kind.FishBox, 2 or 3 => Kind.Net, 4 => Kind.Pot, _ => Kind.Coil }) : rng.Index(6) switch { 0 or 1 or 2 => Kind.Crate, 3 or 4 => Kind.Barrel, _ => Kind.Sacks };
                float size = rng.Range(0.85f, 1.15f), gap = rng.Range(0.03f, R.Load == Load.Fishing ? 0.35f : 0.18f), tone = 1 + rng.Signed() * 0.1f, turn = rng.Signed() * 5;
                bool stacked = rng.Chance(0.4f), skip = rng.Chance(row > 0 ? 0.3f : R.Load == Load.Fishing ? 0.04f : 0.12f);
                ulong seed = rng.Next();
                var (x, along, high) = kind switch
                {
                    Kind.Crate => (0.33f * size, 0.36f * size, 0.56f * size), Kind.Barrel => (0.29f, 0.29f, 0.84f), Kind.Sacks => (0.3f, 0.42f, 0.42f * size),
                    Kind.FishBox => (0.21f, 0.32f, 0.2f), Kind.Net => (0.24f * size, 0.42f * size, 0.34f * size), Kind.Pot => (0.21f, 0.3f, 0.34f), _ => (0.22f, 0.22f, 0.16f),
                };
                float middle = z + along, floor = deck.Height(middle);
                z += along * 2 + gap;
                float wall = MathF.Min(MathF.Min(Room(middle - along), Room(middle + along)), MathF.Min(deck.Half(middle - along), deck.Half(middle + along)) - 0.04f - row * 0.78f);
                float Room(float at) => MathF.Min(Form.Inside(at, floor + 0.02f), Form.Inside(at, floor + high)) - 0.05f - row * 0.78f;
                if (skip || middle + along > deck.Z1 - 0.2f || wall - x * 2 < Aisle) continue;
                // Whoever comes down the stairs has to get past them into the hold: clear at the foot, and all along their port side.
                if (D.Tall is { } tall && middle - along < tall.ToHold.Top + 0.6f && (side > 0 || middle - along < tall.ToHold.Foot + 0.3f) && wall - x * 2 < tall.ToHold.Half + 0.65f) continue;
                float across = side * (wall - x);
                bool Near(float other, float room) => MathF.Abs(other - middle) < along + room;
                if (benches.Any(b => Near(b.Z, 0.18f)) || masts.Any(m => Near(m.Z, 0.45f))) continue;
                if (stands.Any(s => Near(s.Z, 0.34f) && MathF.Abs(s.Y - floor) < 0.7f && (s.X * side > 0.2f || MathF.Abs(s.X) + ShipDesign.PersonRadius > MathF.Abs(across) - x))) continue;
                // Posts, chests and whatever else is already solid there.
                if (solids.Occupied(new(across - x, floor + 0.06f, middle - along), new(across + x, floor + high, middle + along))) continue;
                string foot = Place(kind, new(across, floor, middle), x, along, high, turn, tone, seed), above = "";
                float top = high;
                if (stacked && kind is Kind.Crate or Kind.FishBox)
                {
                    float less = kind == Kind.Crate ? 0.82f : 1;
                    above = Place(kind, new(across, floor + high, middle), x * less, along * less, high * less, -turn, tone * 0.94f, seed + 1, foot);
                    top += high * less;
                }
                Vector3 min = new(across - x, floor, middle - along), max = new(across + x, floor + top, middle + along), split = max with { Y = floor + high };
                if (above == "") solids.Loose(min, max, (foot, min, max)); else solids.Loose(min, max, (foot, min, split), (above, min with { Y = split.Y }, max));
            }

        string Place(Kind kind, Vector3 at, float x, float z, float high, float turn, float tone, ulong seed, string? on = null)
        {
            var (type, label, tags) = About(kind);
            int number = _items.Count(i => i.Kind == kind) + 1;
            string id = $"prop_{type}_{number}";
            _items.Add(new(kind, at, x, z, high, turn, tone, seed, id));
            // Its back is to the side of the ship, its front to the way through.
            ship.AddProp(id, type, $"{label} {number}", at, Geo.Turn(Vector3.UnitY, turn - MathF.Sign(at.X) * 90), new(z * 2, high, x * 2), on is null ? Mount.Floor : Mount.Surface, seed, tags, on);
            return id;
        }
    }

    private static (string Type, string Label, string[] Tags) About(Kind kind) => kind switch
    {
        Kind.Crate => ("crate", "Crate", ["wood", "cargo"]), Kind.Barrel => ("barrel", "Barrel", ["wood", "cargo"]), Kind.Sacks => ("sacks", "Sacks", ["cloth", "cargo"]),
        Kind.FishBox => ("fish_crate", "Fish crate", ["wood", "fishing"]), Kind.Net => ("net_pile", "Net", ["rope", "fishing"]), Kind.Pot => ("lobster_pot", "Lobster pot", ["wood", "fishing"]), _ => ("rope_coil", "Coil of rope", ["rope"]),
    };

    public override void Build(PartMeshes parts, Detail detail)
    {
        if (D.Tall is not null && !detail.Rooms) return;
        var b = parts.Hull;
        foreach (var item in _items)
        {
            b.Begin(item.Prop);
            b.Transform = Matrix4x4.CreateRotationY(Geo.Radians(item.Turn)) * Matrix4x4.CreateTranslation(item.At);
            if (detail.Level > 1) { if (item.High > 0.3f) b.With(Tint(item), Atlas.Timber).Box(new(-item.X * 0.9f, 0, -item.Z * 0.9f), new(item.X * 0.9f, item.High * 0.92f, item.Z * 0.9f), false); }
            else Draw(b, detail, item);
        }
        b.End();
        b.Transform = Matrix4x4.Identity;
        if (R.Load == Load.Fishing && R.Hull != HullKind.Raft && D.Tall is null) Draped(b, detail);
    }

    /// <summary>A net hung over the port rail to dry, with floats along its upper edge.</summary>
    private void Draped(MeshBuilder b, Detail detail)
    {
        float middle = D.MidZ - 0.13f * R.Length, half = Math.Clamp(R.Length * 0.1f, 0.4f, 1.3f);
        ulong seed = Rng.For(R.Seed, "drying net").Next();
        int along = detail.Level switch { 0 => detail.Between(5, 12), 1 => 4, _ => 2 };
        // Up the inside, over the rail and down towards the water.
        float[] steps = detail.Level > 1 ? [-0.6f, 0, 1] : [-1, -0.45f, -0.12f, 0.12f, 0.5f, 1];
        var grid = new Vector3[along + 1, steps.Length];
        for (int i = 0; i <= along; i++)
        {
            float z = middle + (i * 2f / along - 1) * half, rail = Form.RailAt(z), lift = 0.06f + 0.0022f * R.Length, wave = Noise.Value(z * 3.1f, 0.3f, seed);
            for (int k = 0; k < steps.Length; k++)
            {
                float s = steps[k], down = s < 0 ? -s * 0.32f * (0.7f + 0.6f * wave) : s * MathF.Min(0.5f, rail * 0.62f) * (0.72f + 0.5f * wave), y = rail + lift - (MathF.Abs(s) < 0.2f ? 0 : down + 0.03f);
                float x = s < 0 ? Form.HalfBreadth(z, MathF.Min(y, rail)) - Form.Wall - 0.06f : Form.HalfBreadth(z, MathF.Min(y, rail)) + 0.055f + 0.03f * Noise.Value(z * 7, s * 3, seed);
                grid[i, k] = new(x, y, z);
            }
        }
        var color = new Vector3(0.36f, 0.52f, 0.47f);
        b.With(color, Atlas.Rope).Grid(grid, (i, k) => Atlas.Rope.Uv(i * 0.17f, k / (steps.Length - 1f)), true, (i, k) => color * (0.8f + 0.35f * Noise.Value(i * 1.9f, k * 1.7f, seed)));
        if (!detail.Close) return;
        for (int i = 0; i <= along; i++)
        {
            b.With(i % 2 == 0 ? Colors.Accent : Geo.Color("#d9c49a"), Atlas.Paint);
            Blob(b, grid[i, steps.Length - 1] + new Vector3(0.02f, 0, 0), new(0.045f, 0.045f, 0.065f), 5, 3);
        }
    }

    private Vector3 Tint(Item i) => i.Tone * (i.Kind switch { Kind.Crate => Colors.Deck, Kind.Barrel => Colors.Spar * 0.75f, Kind.Sacks => Palette.Hemp * 1.1f, Kind.FishBox => Colors.Deck * 1.05f, Kind.Net => new Vector3(0.36f, 0.50f, 0.45f), Kind.Pot => Colors.Spar * 0.8f, _ => Palette.Hemp });

    private void Draw(MeshBuilder b, Detail detail, Item i)
    {
        var rng = new Rng(i.Seed);
        var color = Tint(i);
        bool fine = detail.Close && detail.Quality > 0.2f;
        switch (i.Kind)
        {
            case Kind.Crate:
                b.With(color, Atlas.Boards).Box(new(-i.X, 0, -i.Z), new(i.X, i.High, i.Z), false);
                if (!fine) break;
                b.With(color * 0.78f, Atlas.Timber);
                foreach (float x in new[] { -1f, 1 }) foreach (float z in new[] { -1f, 1 }) b.Box(new(x * i.X - 0.03f, 0, z * i.Z - 0.03f), new(x * i.X + 0.03f, i.High + 0.012f, z * i.Z + 0.03f), false);
                foreach (float y in new[] { 0.03f, i.High - 0.06f }) foreach (float z in new[] { -1f, 1 }) b.Box(new(-i.X, y, z * i.Z - 0.015f), new(i.X, y + 0.06f, z * i.Z + 0.015f), false, false);
                break;
            case Kind.Barrel:
                int around = detail.Close ? detail.Between(7, 12) : 6;
                b.With(color, Atlas.Boards).Tube([new(0, 0, 0), new(0, i.High * 0.3f, 0), new(0, i.High * 0.7f, 0), new(0, i.High, 0)], k => i.X * (k is 0 or 3 ? 0.78f : 0.98f), around, false);
                if (fine) foreach (float y in new[] { 0.1f, 0.34f, 0.66f, 0.9f }) b.With(Iron, Atlas.Metal).Tube([new(0, i.High * y - 0.02f, 0), new(0, i.High * y + 0.02f, 0)], _ => i.X * (y is 0.1f or 0.9f ? 0.87f : 0.99f) + 0.008f, around, false, false);
                break;
            case Kind.Sacks:
                for (int k = 0; k < 4; k++)
                {
                    bool top = k == 3;
                    float z = top ? 0 : (k - 1) * i.Z * 0.62f, y = top ? i.High * 0.45f : 0, lean = rng.Signed() * 0.05f;
                    b.With(color * rng.Range(0.88f, 1.06f), Atlas.Cloth);
                    Blob(b, new(lean, y + i.High * 0.27f, z), new(i.X * 0.95f, i.High * 0.29f, i.Z * 0.36f), detail.Close ? 6 : 4, detail.Close ? 4 : 2);
                }
                break;
            case Kind.Net:
                // A heap with a wavy skin, and the floats of its headline on top.
                b.With(color, Atlas.Rope);
                Blob(b, new(0, i.High * 0.32f, 0), new(i.X, i.High * 0.62f, i.Z), detail.Close ? detail.Between(6, 10) : 5, detail.Close ? 5 : 3, 0.16f, i.Seed);
                if (!fine) break;
                for (int k = 0; k < 6; k++)
                {
                    float a = k * 1.05f + 0.4f, far = 0.62f;
                    b.With(k % 2 == 0 ? Colors.Accent : Geo.Color("#d9c49a"), Atlas.Paint);
                    Blob(b, new(MathF.Cos(a) * i.X * far, i.High * 0.82f, MathF.Sin(a) * i.Z * far), new(0.05f, 0.045f, 0.065f), 5, 3);
                }
                break;
            case Kind.FishBox:
                b.With(color, Atlas.Timber).Box(new(-i.X, 0, -i.Z), new(i.X, 0.03f, i.Z), false);
                foreach (int s in new[] { -1, 1 })
                {
                    b.Box(new(s * i.X - 0.012f, 0, -i.Z), new(s * i.X + 0.012f, i.High, i.Z), false);
                    b.Box(new(-i.X, 0, s * i.Z - 0.012f), new(i.X, i.High, s * i.Z + 0.012f), false);
                }
                if (detail.Close)
                    for (int k = 0; k < 7; k += fine ? 1 : 2)
                    {
                        float z = (k - 3) * i.Z * 0.26f, skew = rng.Signed() * 0.05f, x = rng.Signed() * 0.02f;
                        b.With(new Vector3(0.62f, 0.68f, 0.72f) * rng.Range(0.85f, 1.15f), Atlas.Metal).Tube([new(x - i.X * 0.8f, 0.13f, z), new(x - i.X * 0.3f, 0.145f, z + skew * 0.5f), new(x + i.X * 0.45f, 0.14f, z + skew), new(x + i.X * 0.6f, 0.14f, z + skew), new(x + i.X * 0.82f, 0.14f, z + skew)], n => n switch { 0 => 0.008f, 1 => 0.034f, 2 => 0.016f, 3 => 0.008f, _ => 0.024f }, 4, false);
                    }
                else b.With(new Vector3(0.6f, 0.66f, 0.7f), Atlas.Metal).Box(new(-i.X, 0.1f, -i.Z), new(i.X, 0.14f, i.Z), false);
                break;
            case Kind.Pot:
                // Hoops over a flat base, with slats.
                b.With(color, Atlas.Timber).Box(new(-i.X, 0, -i.Z), new(i.X, 0.03f, i.Z), false);
                int slats = detail.Close ? 7 : 4;
                for (int k = 0; k < slats; k++)
                {
                    float a = MathF.PI * k / (slats - 1);
                    Vector3 at = new(MathF.Cos(a) * i.X * 0.94f, 0.03f + MathF.Sin(a) * (i.High - 0.05f), 0);
                    b.Beam(at with { Z = -i.Z }, at with { Z = i.Z }, detail.Close ? 0.03f : 0.07f, 0.014f, Vector3.Normalize(new(MathF.Cos(a), MathF.Sin(a) + 0.01f, 0)), false);
                }
                if (detail.Close) foreach (float z in new[] { -0.94f, 0, 0.94f }) b.With(color * 0.8f, Atlas.Timber).Tube([.. Enumerable.Range(0, 7).Select(k => { float a = MathF.PI * k / 6; return new Vector3(MathF.Cos(a) * i.X, 0.02f + MathF.Sin(a) * (i.High - 0.03f), z * i.Z); })], _ => 0.012f, 3, false, false);
                break;
            default:
                for (int k = 0; k < (detail.Close ? 3 : 1); k++)
                {
                    float r = i.X * (0.86f - k * 0.1f), y = 0.035f + k * 0.05f;
                    int n = detail.Close ? 9 : 6;
                    b.With(color * (1 - k * 0.04f), Atlas.Rope).Tube([.. Enumerable.Range(0, n + 1).Select(s => new Vector3(MathF.Cos(MathF.Tau * s / n) * r, y, MathF.Sin(MathF.Tau * s / n) * r))], _ => detail.Close ? 0.032f : 0.06f, detail.Close ? 4 : 3, false, false);
                }
                break;
        }
    }

    /// <summary>A soft lump: an ellipsoid, wavy if asked.</summary>
    private static void Blob(MeshBuilder b, Vector3 at, Vector3 half, int around, int rows, float wave = 0, ulong seed = 0)
    {
        var grid = new Vector3[around + 1, rows + 1];
        for (int i = 0; i <= around; i++)
            for (int j = 0; j <= rows; j++)
            {
                float a = MathF.Tau * (i % around) / around, up = Geo.Lerp(-1.2f, MathF.PI / 2, j / (float)rows), r = 1 + wave * (j == rows ? 0 : Noise.Value(i % around * 1.7f, j * 1.3f, seed) * 2 - 1);
                grid[i, j] = at + new Vector3(MathF.Cos(a) * MathF.Cos(up) * half.X, MathF.Sin(up) * half.Y, MathF.Sin(a) * MathF.Cos(up) * half.Z) * r;
            }
        b.Grid(grid, (i, j) => b.Band.Uv(i * 0.12f, j / (float)rows), true);
    }
}
