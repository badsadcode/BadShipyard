using System.Numerics;

namespace BadShipyard.Core;

/// <summary>What stands in the captain's cabin and in the crew's quarters under the forecastle.</summary>
public sealed class QuartersFeature(ShipDesign design) : TallFeature(design)
{
    private const float BedHigh = 0.55f, DeskHigh = 0.78f, BunkHigh = 0.5f;

    private float Floor(float z) => D.DeckY(z);
    /// <summary>The stern wall inside, at the height of a table.</summary>
    private float Stern => Form.SternZ(Floor(-R.Length / 2) + 0.8f) + Form.Wall;

    /// <summary>How far a thing can go to the side between two places, also at its upper edge.</summary>
    private float Room(float z0, float z1, float high)
    {
        float room = float.MaxValue;
        foreach (float z in new[] { z0, (z0 + z1) / 2, z1 }) foreach (float up in new[] { 0.05f, high }) room = MathF.Min(room, Form.Inside(z, Floor(z) + up));
        // The ribs of the bulwark stand in the room.
        return room - 0.1f;
    }

    private readonly record struct Item(string Id, Vector3 Min, Vector3 Max) { public Vector3 Middle => (Min + Max) / 2; }

    private Item Desk { get { float z = Stern + 1.35f, y = Floor(z); return new("captain_desk", new(-0.85f, y, z - 0.4f), new(0.85f, y + DeskHigh, z + 0.4f)); } }
    private Item Bed { get { float z1 = T.Aft - 0.9f, z0 = z1 - 2.05f, x = Room(z0, z1, 1), y = Floor((z0 + z1) / 2); return new("captain_bed", new(x - 1.15f, y, z0), new(x, y + BedHigh, z1)); } }
    private Item Shelf { get { float z1 = T.Aft - 0.9f, z0 = z1 - 1.7f, x = Room(z0, z1, 1), y = Floor((z0 + z1) / 2); return new("captain_cupboard", new(-x, y, z0), new(-x + 0.5f, y + 0.95f, z1)); } }
    private Item Chair { get { float z = Desk.Min.Z - 0.42f, y = Floor(z); return new("captain_chair", new(-0.25f, y, z - 0.24f), new(0.25f, y + 0.46f, z + 0.24f)); } }
    private (Vector3 Min, Vector3 Max) Chest { get { var b = Bed; float z = b.Min.Z - 0.62f, y = Floor(z + 0.42f), x = MathF.Min(b.Middle.X, Room(z - 0.05f, z + 0.45f, 0.5f) - 0.42f); return (new(x - 0.36f, y, z), new(x + 0.36f, y + 0.36f, z + 0.42f)); } }

    /// <summary>Bunks along both sides, as many as the bow leaves room for, and a table between them.</summary>
    private IEnumerable<(Item Bunk, int Side, int Number)> Bunks()
    {
        int number = 0;
        for (int k = 0; k < 2; k++)
        {
            float z0 = T.Fore + 0.85f + k * 2.15f, z1 = z0 + 1.95f, x = Room(z0, z1, BunkHigh + 0.2f), y = Floor((z0 + z1) / 2);
            if (x < 1.25f) yield break;
            foreach (int side in new[] { 1, -1 }) yield return (new($"bunk_{++number}", new(side > 0 ? x - 0.75f : -x, y, z0), new(side > 0 ? x : -x + 0.75f, y + BunkHigh, z1)), side, number);
        }
    }
    private Item? Table
    {
        get
        {
            var bunks = Bunks().ToList();
            float z = T.Fore + 2.4f, half = bunks.Count == 0 ? 0 : bunks.Where(b => b.Side > 0 && b.Bunk.Min.Z < z + 0.7f).Min(b => b.Bunk.Min.X);
            return half < 1.0f ? null : new("mess_table", new(-0.32f, Floor(z), z - 0.65f), new(0.32f, Floor(z) + 0.74f, z + 0.65f));
        }
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        void Prop(string id, string type, string label, Vector3 at, float yaw, Vector3 size, Mount mount, string[] tags, string? on = null, params PropUse[] uses) =>
            ship.AddProp(id, type, label, at, Geo.Turn(Vector3.UnitY, yaw), size, mount, Rng.For(R.Seed, id).Next(), tags, on, uses);
        void Fixed(Item i, string type, string label, Vector3 stand, string verb)
        {
            solids.Box(i.Min, i.Max);
            Vector3 top = i.Middle with { Y = i.Max.Y };
            ship.Add(i.Id, type, label, top, use: new Interaction(stand, top, verb));
        }

        Item desk = Desk, bed = Bed, shelf = Shelf, chair = Chair;
        float front = desk.Max.Z + 0.38f;
        Fixed(desk, "table", "Captain's desk", new(0.2f, Floor(front), front), "Read charts");
        solids.Box(chair.Min, chair.Max);
        ship.Add("captain_chair", "seat", "Captain's chair", chair.Middle with { Y = chair.Max.Y }, use: new Interaction(new(0.62f, Floor(chair.Middle.Z), chair.Middle.Z), chair.Middle with { Y = chair.Max.Y }, "Sit"));
        float x = bed.Min.X - 0.36f, z = bed.Middle.Z;
        Fixed(bed, "bed", "Captain's bed", new(x, Floor(z), z), "Sleep");
        z = shelf.Middle.Z;
        Fixed(shelf, "cupboard", "Cupboard", new(shelf.Max.X + 0.38f, Floor(z), z), "Open");
        Prop("prop_bedding", "bedding", "Bedding", bed.Middle with { Y = bed.Max.Y }, 180, new(1.0f, 0.2f, 1.9f), Mount.Surface, ["cloth"], "captain_bed", new PropUse("sleep", new(0, 0.12f, 0), Vector3.UnitZ));
        Vector3 top = desk.Middle with { Y = desk.Max.Y };
        Prop("prop_chart", "chart", "Chart", top + new Vector3(-0.12f, 0, 0), 0, new(0.9f, 0.01f, 0.56f), Mount.Surface, ["paper"], "captain_desk");
        Prop("prop_book", "book", "Logbook", top + new Vector3(0.58f, 0, 0.12f), 0, new(0.21f, 0.05f, 0.28f), Mount.Surface, ["paper"], "captain_desk");
        var chest = Chest;
        var lid = chest.Max + new Vector3(0, 0.13f, 0);
        solids.Loose(chest.Min, lid, ("prop_chest", chest.Min, lid));
        float cx = (chest.Min.X + chest.Max.X) / 2;
        Prop("prop_chest", "chest", "Treasure chest", new(cx, chest.Min.Y, (chest.Min.Z + chest.Max.Z) / 2), 180, new(0.76f, 0.49f, 0.43f), Mount.Floor, ["wood"], null, new PropUse("open", new(0, 0.36f, 0.2f), Vector3.UnitZ));
        ship.Add("chest_lid", "container", "Treasure chest", new Vector3(cx, chest.Max.Y, chest.Max.Z), use: new Interaction(new(cx - 0.1f, Floor(chest.Min.Z - 0.42f), chest.Min.Z - 0.42f), chest.Max with { X = cx }, "Open"), box: (new(-0.38f, 0, -0.42f), new(0.38f, 0.13f, 0)));
        ship.BelongsTo("prop_chest");
        ship.Turns("chest", "chest_lid", "Treasure chest", Vector3.UnitX, 0, 80, 0, 0.7f);
        z = (desk.Max.Z + T.Aft) / 2;
        Hanging(ship, "cabin_lantern", "Cabin lantern", new(0.5f, Floor(z) + T.Rise - TallPlan.Board, z), Floor(z));

        foreach (var (bunk, side, number) in Bunks())
        {
            z = bunk.Middle.Z;
            Fixed(bunk, "bed", $"Bunk {number}", new((MathF.Abs(bunk.Middle.X) - 0.375f - 0.31f) * side, Floor(z), z), "Sleep");
            Prop($"prop_bedding_{number}", "bedding", $"Bedding {number}", bunk.Middle with { Y = bunk.Max.Y }, 180, new(0.66f, 0.17f, 1.85f), Mount.Surface, ["cloth"], bunk.Id, new PropUse("sleep", new(0, 0.1f, 0), Vector3.UnitZ));
        }
        if (Table is { } table) Fixed(table, "table", "Mess table", new(0, Floor(table.Max.Z + 0.35f), table.Max.Z + 0.35f), "Eat");
        z = T.Fore + 1.2f;
        Hanging(ship, "forecastle_lantern", "Lantern in the crew's quarters", new(0.45f, Floor(z) + T.Rise - TallPlan.Board, z), Floor(z));
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        if (!detail.Rooms) return;
        var b = parts.Hull;
        var wood = Vector3.Lerp(Colors.Trim, Colors.Spar, 0.35f);
        bool fine = detail.Quality > 0.2f;
        Legs(Desk, wood, true);
        Bedstead(Bed, true);
        Bedding("prop_bedding", Bed, 0.5f, 0.95f, 0.2f);

        // A cupboard with doors towards the room.
        var s = Shelf;
        b.With(wood, Atlas.Timber); Body(s.Min, s.Max with { Y = s.Max.Y - 0.04f });
        b.With(Colors.Trim, Atlas.Timber).Box(new(s.Min.X, s.Max.Y - 0.04f, s.Min.Z - 0.02f), s.Max + new Vector3(0.03f, 0, 0.02f));
        if (fine) foreach (var (z0, z1) in Between(s.Min.Z + 0.04f, s.Max.Z - 0.04f, 3))
        {
            float x = s.Max.X + 0.008f;
            b.With(Vector3.Lerp(wood, Colors.Accent, 0.35f), Atlas.Timber).Quad(new(x, s.Min.Y + 0.1f, z0 + 0.03f), new(x, s.Min.Y + 0.1f, z1 - 0.03f), new(x, s.Max.Y - 0.1f, z1 - 0.03f), new(x, s.Max.Y - 0.1f, z0 + 0.03f), Vector3.UnitX);
            b.With(Palette.Brass, Atlas.Metal).Box(new(x, s.Max.Y - 0.42f, z1 - 0.1f), new(x + 0.025f, s.Max.Y - 0.38f, z1 - 0.06f));
        }

        var c = Chair;
        b.With(wood, Atlas.Timber).Box(new(c.Min.X, c.Max.Y - 0.05f, c.Min.Z), c.Max);
        foreach (float x in new[] { c.Min.X, c.Max.X - 0.05f })
        {
            // Its back is to the windows.
            Body(new(x, c.Min.Y, c.Min.Z), new(x + 0.05f, c.Max.Y + 0.6f, c.Min.Z + 0.05f));
            Body(new(x, c.Min.Y, c.Max.Z - 0.05f), new(x + 0.05f, c.Max.Y - 0.05f, c.Max.Z));
        }
        b.With(Colors.Accent, Atlas.Cloth).Box(new(c.Min.X + 0.05f, c.Max.Y + 0.12f, c.Min.Z + 0.008f), new(c.Max.X - 0.05f, c.Max.Y + 0.55f, c.Min.Z + 0.042f));
        b.Box(new(c.Min.X + 0.03f, c.Max.Y, c.Min.Z + 0.06f), new(c.Max.X - 0.03f, c.Max.Y + 0.035f, c.Max.Z - 0.03f), false);

        Vector3 top = Desk.Middle with { Y = Desk.Max.Y }, map = top + new Vector3(-0.12f, 0.008f, 0);
        b.Begin("prop_chart").With(new Vector3(0.90f, 0.83f, 0.66f), Atlas.Cloth).Quad(map + new Vector3(-0.45f, 0, -0.26f), map + new Vector3(0.43f, 0, -0.28f), map + new Vector3(0.45f, 0, 0.27f), map + new Vector3(-0.43f, 0, 0.28f), Vector3.UnitY, 0.2f, 0.6f);
        Vector3 book = top + new Vector3(0.58f, 0, 0.12f);
        b.Begin("prop_book").With(Colors.Accent * 0.8f, Atlas.Paint).Box(book - new Vector3(0.1f, 0, 0.135f), book + new Vector3(0.1f, 0.05f, 0.135f), false);
        b.End();
        ChestBox(parts, "prop_chest", "chest_lid", Chest.Min, Chest.Max);
        Lantern(parts["cabin_lantern"], detail, 0, 1.3f);
        Lantern(parts["forecastle_lantern"], detail, 0, 1.3f);

        // A carpet, thin enough to walk over.
        float from = Desk.Min.Z - 0.7f, to = Desk.Max.Z + 1.1f;
        foreach (var (half, less, lift, color) in new[] { (1.5f, 0f, 0.012f, Palette.Brass * 0.8f), (1.4f, 0.1f, 0.017f, Colors.Accent * 0.75f) })
        {
            Vector3 P(float x, float z) => new(x, Floor(z) + lift, z);
            foreach (var (z0, z1) in Between(from + less, to - less, 3)) b.With(color, Atlas.Cloth).Quad(P(-half, z0), P(-half, z1), P(half, z1), P(half, z0), Vector3.UnitY);
        }

        foreach (var (bunk, _, number) in Bunks()) { Bedstead(bunk, false); Bedding($"prop_bedding_{number}", bunk, 0.33f, 0.92f, 0.17f); }
        if (Table is { } table) Legs(table, wood, false);

        // The deck rises towards the ends of the ship, so whatever stands on it is cut to fit.
        void Body(Vector3 min, Vector3 max) => b.Loft([Ring(min.Z, min, max), Ring(max.Z, min, max)], [false, true, true, true]);
        Vector3[] Ring(float z, Vector3 min, Vector3 max) => [new(min.X, Floor(z) - 0.01f, z), new(max.X, Floor(z) - 0.01f, z), new(max.X, max.Y, z), new(min.X, max.Y, z)];

        void Legs(Item i, Vector3 color, bool closed)
        {
            b.With(color * 1.1f, Atlas.Boards).Box(i.Min with { Y = i.Max.Y - 0.05f }, i.Max);
            if (closed)
            {
                // Drawers on both sides, room for the knees between them.
                foreach (int side in new[] { -1, 1 })
                {
                    float x0 = side > 0 ? i.Max.X - 0.48f : i.Min.X + 0.05f, x1 = x0 + 0.43f;
                    b.With(color, Atlas.Timber); Body(new(x0, i.Min.Y, i.Min.Z + 0.05f), new(x1, i.Max.Y - 0.05f, i.Max.Z - 0.05f));
                    if (!fine) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        float y = i.Min.Y + 0.08f + k * 0.21f, z = i.Min.Z + 0.042f;
                        b.With(Vector3.Lerp(color, Colors.Accent, 0.35f), Atlas.Timber).Quad(new(x0 + 0.03f, y, z), new(x1 - 0.03f, y, z), new(x1 - 0.03f, y + 0.18f, z), new(x0 + 0.03f, y + 0.18f, z), -Vector3.UnitZ);
                        b.With(Palette.Brass, Atlas.Metal).Box(new((x0 + x1) / 2 - 0.03f, y + 0.08f, z - 0.02f), new((x0 + x1) / 2 + 0.03f, y + 0.1f, z), false);
                    }
                }
                b.With(color, Atlas.Boards).Box(new(i.Min.X + 0.45f, i.Min.Y + 0.1f, i.Max.Z - 0.09f), new(i.Max.X - 0.45f, i.Max.Y - 0.05f, i.Max.Z - 0.06f), true, false);
                return;
            }
            b.With(color, Atlas.Timber);
            foreach (float x in new[] { i.Min.X + 0.03f, i.Max.X - 0.1f }) foreach (float z in new[] { i.Min.Z + 0.05f, i.Max.Z - 0.12f }) Body(new(x, i.Min.Y, z), new(x + 0.07f, i.Max.Y - 0.05f, z + 0.07f));
        }

        void Bedstead(Item i, bool rich)
        {
            b.With(wood, Atlas.Boards); Body(i.Min, i.Max with { Y = i.Max.Y - 0.02f });
            b.With(Colors.Trim, Atlas.Timber);
            float side = i.Middle.X > 0 ? i.Min.X : i.Max.X;
            b.Beam(new(side, i.Max.Y + 0.03f, i.Min.Z), new(side, i.Max.Y + 0.03f, i.Max.Z), 0.05f, 0.14f, Vector3.UnitY);
            foreach (float z in new[] { i.Min.Z, i.Max.Z - 0.05f }) Body(new(i.Min.X, i.Min.Y, z), new(i.Max.X, i.Max.Y + (rich ? 0.45f : 0.22f), z + 0.05f));
        }

        void Bedding(string id, Item i, float half, float reach, float high)
        {
            Vector3 m = i.Middle with { Y = i.Max.Y };
            b.Begin(id).With(Colors.Sail * 0.95f, Atlas.Cloth).Box(m - new Vector3(half - 0.02f, 0.02f, reach), m + new Vector3(half - 0.02f, high * 0.5f, reach), false);
            b.With(Vector3.Lerp(Colors.Accent, new(0.45f), 0.15f), Atlas.Cloth).Box(m + new Vector3(-half, 0.02f, -reach), m + new Vector3(half, high * 0.64f, reach - 0.6f), false);
            b.With(Vector3.One * 0.93f, Atlas.Cloth).Box(m + new Vector3(-half * 0.75f, high * 0.45f, reach - 0.45f), m + new Vector3(half * 0.75f, high, reach - 0.1f), false);
            b.End();
        }
    }
}
