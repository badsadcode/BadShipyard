using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Cockpit, stairs, door and hatch, and the cabin with its beds and lockers.</summary>
public sealed class CabinFeature(ShipDesign design) : Feature(design)
{
    private const float Camber = 0.07f, BenchHeight = 0.29f, BerthHeight = 0.42f, LockerHeight = 0.86f;

    private CabinPlan C => D.Cabin!;
    private float CockpitHalf => D.CockpitHalf(C);
    private float InWall(float z, float y) => Form.Inside(z, y) + Form.Wall * 0.55f;

    // ---------------------------------------------------------------- walls, once for looks and for collision

    private Cell[] AftWall()
    {
        float deck = D.DeckY(C.Aft);
        var cells = new List<Cell>();
        const int n = 4;
        for (int i = 0; i < n; i++)
        {
            float a = Geo.Lerp(C.Sole - 0.03f, deck, i / (float)n), b = Geo.Lerp(C.Sole - 0.03f, deck, (i + 1) / (float)n);
            cells.Add(new Cell(a, b, -InWall(C.Aft, a), InWall(C.Aft, a), -InWall(C.Aft, b), InWall(C.Aft, b)));
        }
        cells.Add(new Cell(deck, C.Roof + 0.02f, -C.Half, C.Half, -C.Half, C.Half));
        return [.. cells];
    }

    private Hole Doorway => new(C.CockpitSole, C.Roof + 1, -C.DoorHalf, C.DoorHalf);

    private Cell[] SideWall() => [.. Between(C.Aft, C.Front, 4).Select(s => new Cell(s.A, s.B, D.DeckY(s.A) - 0.09f, C.Roof + 0.02f, D.DeckY(s.B) - 0.09f, C.Roof + 0.02f))];

    private Cell[] RoofCells() => [new(C.Aft - 0.08f, C.Front + 0.06f, -C.Half - 0.05f, C.Half + 0.05f, -C.Half - 0.05f, C.Half + 0.05f)];
    private Hole Hatchway => new(C.Aft - 1, C.HatchEnd, -C.DoorHalf, C.DoorHalf);

    private Cell[] ForeWall() => [.. Between(C.Sole - 0.03f, D.DeckY(C.Fore), 4).Select(s => new Cell(s.A, s.B, -InWall(C.Fore, s.A), InWall(C.Fore, s.A), -InWall(C.Fore, s.B), InWall(C.Fore, s.B)))];

    private static IEnumerable<(float A, float B)> Between(float from, float to, int count) => Enumerable.Range(0, count).Select(i => (Geo.Lerp(from, to, i / (float)count), Geo.Lerp(from, to, (i + 1) / (float)count)));

    private float RoofAt(float x) => C.Roof + Camber * (1 - x * x / ((C.Half + 0.05f) * (C.Half + 0.05f)));

    /// <summary>Portholes, between deck and roof.</summary>
    private List<Hole> Windows()
    {
        float low = MathF.Max(D.DeckY(C.Aft), D.DeckY(C.Front)) + 0.12f, high = C.Roof - 0.1f;
        if (high - low < 0.14f) return [];
        high = MathF.Min(high, low + 0.3f);
        int count = Math.Max(2, (int)((C.Front - C.Aft) / 1.15f));
        float every = (C.Front - C.Aft) / count, half = MathF.Min(0.22f, every * 0.3f);
        return [.. Enumerable.Range(0, count).Select(i => C.Aft + (i + 0.5f) * every).Select(z => new Hole(z - half, z + half, low, high))];
    }

    /// <summary>Beds and lockers along the hull. They reach into the planking like the decks do.</summary>
    private IEnumerable<(string Id, float Z0, float Z1, int Side, float Height)> BuiltIns()
    {
        float berth = MathF.Min(1.95f, C.Fore - C.StairEnd - 0.5f), start = C.Front - berth + 0.35f;
        yield return ("berth_port", start, start + berth, 1, BerthHeight);
        yield return ("berth_starboard", start, start + berth, -1, BerthHeight);
        yield return ("table", C.Aft + C.Thick, start, 1, LockerHeight - 0.1f);
        yield return ("galley", C.Aft + C.Thick, start, -1, LockerHeight);
    }

    private (Vector3 Min, Vector3 Max) Chest => (new(-0.36f, C.Sole, C.Front + 0.02f), new(0.36f, C.Sole + 0.3f, C.Front + 0.42f));

    /// <summary>Mattress and blanket: middle and half of the width, from the board at the aisle to the hull.</summary>
    private (float Middle, float Half) Mattress(float z0, float z1, int side, float y)
    {
        float far = MathF.Min(Form.Inside(z0, y + 0.1f), Form.Inside(z1, y + 0.1f)) - 0.02f, near = C.AisleHalf + 0.06f;
        return ((near + far) / 2 * side, (far - near) / 2);
    }

    /// <summary>The middle of what stands on a locker.</summary>
    private (float X, float Z) Worktop(float z0, float z1, int side) => (side * (C.AisleHalf + 0.36f), (z0 + z1) / 2 + 0.1f);
    private static bool HasWorktop(float z0, float z1) => z1 - z0 >= 0.3f;

    private void DescribeProps(ShipStructure ship)
    {
        ulong Seed(string id) => Rng.For(R.Seed, id).Next();
        void Prop(string id, string type, string label, Vector3 at, float yaw, Vector3 size, Mount mount, string[] tags, string? on = null, params PropUse[] uses) =>
            ship.AddProp(id, type, label, at, Geo.Turn(Vector3.UnitY, yaw), size, mount, Seed(id), tags, on, uses);

        // The front of everything looks to where one stands.
        Prop("prop_chest", "chest", "Sea chest", new(0, C.Sole, (Chest.Min.Z + Chest.Max.Z) / 2), 180, new(0.76f, 0.43f, 0.43f), Mount.Floor, ["wood"], null, new PropUse("open", new(0, 0.3f, 0.2f), Vector3.UnitZ));
        foreach (var (id, z0, z1, side, height) in BuiltIns())
        {
            float y = C.Sole + height;
            if (id.StartsWith("berth", StringComparison.Ordinal))
            {
                var (middle, half) = Mattress(z0, z1, side, y);
                var size = new Vector3(half * 2 + 0.03f, 0.17f, z1 - z0 - 0.06f);
                Prop(id == "berth_port" ? "prop_bedding_port" : "prop_bedding_starboard", "bedding", id == "berth_port" ? "Bedding, port" : "Bedding, starboard", new(middle, y, (z0 + z1) / 2 - 0.01f), 180, size, Mount.Surface, ["cloth"], id, new PropUse("sleep", new(0, 0.115f, 0), Vector3.UnitZ));
                continue;
            }
            if (!HasWorktop(z0, z1)) continue;
            var (x, z) = Worktop(z0, z1, side);
            if (id == "galley") Prop("prop_stove", "stove", "Stove", new(x, y, z), side * -90, new(0.4f, 0.24f, 0.4f), Mount.Surface, ["metal"], id, new PropUse("fire", new(0, 0.035f, 0), Vector3.UnitZ));
            else
            {
                Prop("prop_chart", "chart", "Chart", new(x - 0.02f, y, z - 0.015f), side * -90, new(0.63f, 0.01f, 0.44f), Mount.Surface, ["paper"], id);
                Prop("prop_book", "book", "Logbook", new(x + 0.125f, y, z - 0.445f), side * -90, new(0.21f, 0.05f, 0.15f), Mount.Surface, ["paper"], id);
            }
        }
    }

    private (Vector3 Min, Vector3 Max) Step(int i)
    {
        float top = C.CockpitSole - (i + 1) * C.Riser, z = C.Aft + C.Thick + i * C.Tread;
        return (new(-C.DoorHalf + 0.02f, top - 0.045f, z), new(C.DoorHalf - 0.02f, top, z + C.Tread + 0.02f));
    }

    // ---------------------------------------------------------------- parts and collision

    public override void Describe(ShipStructure ship, Solids solids)
    {
        solids.Cells(AftWall(), [Doorway], (y, x) => new(x, y, C.Aft), -Vector3.UnitZ);
        solids.Cells(AftWall(), [Doorway], (y, x) => new(x, y, C.Aft + C.Thick), Vector3.UnitZ);
        foreach (int side in new[] { -1, 1 })
        {
            solids.Cells([new(C.CockpitSole, C.Roof, 0, C.Thick, 0, C.Thick)], [], (y, d) => new(side * C.DoorHalf, y, C.Aft + d), new(-side, 0, 0));
            solids.Cells(SideWall(), [], (z, y) => new(side * C.Half, y, z), new(side, 0, 0));
            solids.Cells(SideWall(), [], (z, y) => new(side * (C.Half - C.Thick), y, z), new(-side, 0, 0));
            solids.Box(new(side > 0 ? C.WellHalf : -CockpitHalf, C.CockpitSole, C.CockpitAft), new(side > 0 ? CockpitHalf : -C.WellHalf, C.CockpitSole + BenchHeight, C.Aft));
            solids.Cells(CockpitSide(), [], (z, y) => new(side * CockpitHalf, y, z), new(-side, 0, 0));
        }
        solids.Cells([new(C.CockpitSole, D.DeckY(C.CockpitAft), -CockpitHalf, CockpitHalf, -CockpitHalf, CockpitHalf)], [], (y, x) => new(x, y, C.CockpitAft), Vector3.UnitZ);
        float frontDeck = D.DeckY(C.Front) - 0.09f;
        solids.Cells([new(frontDeck, C.Roof, -C.Half, C.Half, -C.Half, C.Half)], [], (y, x) => new(x, y, C.Front), Vector3.UnitZ);
        solids.Cells([new(frontDeck, C.Roof, -C.Half, C.Half, -C.Half, C.Half)], [], (y, x) => new(x, y, C.Front - C.Thick), -Vector3.UnitZ);
        solids.Cells(ForeWall(), [], (y, x) => new(x, y, C.Fore), -Vector3.UnitZ);
        solids.Cells(RoofCells(), [Hatchway], (z, x) => new(x, C.RoofTop + Camber * 0.6f, z), Vector3.UnitY);
        solids.Cells(RoofCells(), [Hatchway], (z, x) => new(x, C.Roof, z), -Vector3.UnitY);
        var deck = D.Decks[0];
        solids.Cells(CeilingCells(6), deck.Holes, (z, x) => new(x, D.DeckY(z) - 0.06f, z), -Vector3.UnitY);
        foreach (int side in new[] { -1, 1 })
            foreach (var (a, b) in Between(C.Aft, C.Fore, 5))
                foreach (var (l, h) in Between(0, 1, 2))
                {
                    Vector3 P(float z, float s) { float y = Geo.Lerp(C.Sole - 0.03f, D.DeckY(z), s); return new(side * Form.Inside(z, y), y, z); }
                    solids.Quad(P(a, l), P(b, l), P(b, h), P(a, h), new(-side, 0, 0));
                }
        // The sill, as deep as the wall.
        solids.Cells([new(C.Aft, C.Aft + C.Thick, -C.DoorHalf, C.DoorHalf, -C.DoorHalf, C.DoorHalf)], [], (z, x) => new(x, C.CockpitSole, z), Vector3.UnitY);
        for (int i = 0; i < C.Risers - 1; i++) { var (min, max) = Step(i); solids.Box(min with { Y = C.Sole }, max with { Z = min.Z + C.Tread }); }
        foreach (var (id, z0, z1, side, height) in BuiltIns())
        {
            float y = C.Sole + height, far = MathF.Max(Form.Inside(z0, y), Form.Inside(z1, y));
            solids.Box(new(side > 0 ? C.AisleHalf : -far, C.Sole, z0), new(side > 0 ? far : -C.AisleHalf, y, z1));
            // The stairs leave no room beside the first half metre of the lockers.
            float z = Math.Clamp((z0 + z1) / 2, C.StairEnd + 0.3f, C.Front - 0.3f), x = side * (C.AisleHalf + 0.35f);
            var (type, label, verb) = id switch { "table" => ("table", "Chart table", "Read charts"), "galley" => ("galley", "Galley", "Cook"), "berth_port" => ("bed", "Bed, port", "Sleep"), _ => ("bed", "Bed, starboard", "Sleep") };
            ship.Add(id, type, label, new Vector3(x, y, (z0 + z1) / 2), use: new Interaction(new(side * 0.2f, C.Sole, z), new(x, y, (z0 + z1) / 2), verb));
        }
        var chestTop = Chest.Max + new Vector3(0, 0.12f, 0);
        solids.Loose(Chest.Min, chestTop, ("prop_chest", Chest.Min, chestTop));
        DescribeProps(ship);

        float leaf = C.DoorHalf * 2 - 0.02f, tall = C.RoofTop - C.CockpitSole - 0.02f;
        ship.Add("cabin_door", "door", "Cabin door", new Vector3(C.DoorHalf - 0.01f, C.CockpitSole + 0.01f, C.Aft + 0.005f),
            use: new Interaction(new(-0.1f, C.CockpitSole, C.Aft - 0.9f), new(0, C.CockpitSole + 0.8f, C.Aft), "Open"), box: (new(-leaf, 0, 0), new(0, tall, 0.04f)));
        ship.Turns("door", "cabin_door", "Cabin door", -Vector3.UnitY, 0, 95, 0, 0.9f);

        float length = C.HatchEnd - C.Aft + 0.12f, slide = MathF.Min(length - 0.05f, C.Front - C.HatchEnd + 0.05f);
        ship.Add("cabin_hatch", "hatch", "Sliding hatch", new Vector3(0, C.RoofTop + Camber + 0.035f, C.Aft - 0.09f),
            use: new Interaction(new(0.1f, C.CockpitSole, C.Aft - 0.9f), new(0, C.RoofTop, C.Aft + 0.2f), "Slide"), box: (new(-C.DoorHalf - 0.06f, 0, 0), new(C.DoorHalf + 0.06f, 0.05f, length)));
        ship.Slides("hatch", "cabin_hatch", "Sliding hatch", Vector3.UnitZ, 0, slide, 0, 1.1f);

        ship.Add("chest_lid", "container", "Sea chest", new Vector3(0, Chest.Max.Y, Chest.Max.Z),
            use: new Interaction(new(0, C.Sole, C.Front - 0.4f), Chest.Max with { X = 0 }, "Open"), box: (new(-0.38f, 0, -0.42f), new(0.38f, 0.12f, 0)));
        ship.BelongsTo("prop_chest");
        ship.Turns("chest", "chest_lid", "Sea chest", Vector3.UnitX, 0, 80, 0, 0.7f);

        float lamp = (C.HatchEnd + C.Front) / 2;
        ship.Add("cabin_lantern", "lantern", "Cabin lantern", new Vector3(C.Half - 0.17f, C.Roof - 0.05f, lamp), use: new Interaction(new(0.2f, C.Sole, lamp), new(C.Half - 0.17f, C.Roof - 0.25f, lamp), "Light"));
        ship.BelongsTo("prop_cabin_lantern");
        Vector3 lantern = new(0.2f, 0.31f, 0.2f);
        ship.AddProp("prop_cabin_lantern", "lantern", "Cabin lantern", ship["cabin_lantern"].Position, Geo.Turn(Vector3.UnitY, -90), lantern, Mount.Ceiling, Rng.For(R.Seed, "prop_cabin_lantern").Next(), ["metal", "light"], null, new PropUse("light", new(0, -0.195f, 0)));
        var post = Form.Point(0, 1);
        ship.Add("stern_lantern", "lantern", "Stern lantern", new Vector3(post.X * 0.72f, post.Y + 0.62f, post.Z + 0.1f),
            use: new Interaction(new(CockpitHalf - 0.2f, C.CockpitSole + BenchHeight, C.CockpitAft + 0.3f), new(post.X * 0.72f, post.Y + 0.4f, post.Z), "Light"));
        ship.BelongsTo("prop_stern_lantern");
        ship.AddProp("prop_stern_lantern", "lantern", "Stern lantern", ship["stern_lantern"].Position - new Vector3(0, 0.62f, 0), Geo.Turn(Vector3.UnitY, 180), lantern with { Y = 0.62f }, Mount.Floor, Rng.For(R.Seed, "prop_stern_lantern").Next(), ["metal", "light", "post"], null, new PropUse("light", new(0, 0.425f, 0)));
    }

    private Cell[] CockpitSide() => [.. Between(C.CockpitAft, C.Aft, 3).Select(s => new Cell(s.A, s.B, C.CockpitSole, D.DeckY(s.A), C.CockpitSole, D.DeckY(s.B)))];

    private IEnumerable<Cell> CeilingCells(int count) => Between(C.Aft, C.Fore, count).Select(s =>
    {
        float a = InWall(s.A, D.DeckY(s.A)), b = InWall(s.B, D.DeckY(s.B));
        return new Cell(s.A, s.B, -a, a, -b, b);
    });

    // ---------------------------------------------------------------- geometry

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        bool rooms = detail.Rooms;
        var wall = Colors.Decorated ? Colors.Hull : Vector3.Lerp(Colors.Hull, Colors.Trim, 0.12f);
        var inside = Vector3.Lerp(Colors.Inside, Vector3.One, 0.12f);
        var windows = Windows();

        // Cockpit
        b.Band = Atlas.Boards;
        foreach (int side in new[] { -1, 1 })
        {
            b.Color = inside * 0.92f;
            b.Boarded(CockpitSide(), [], (z, y) => new(side * CockpitHalf, y, z), new(-side, 0, 0));
            float x0 = side > 0 ? C.WellHalf : -CockpitHalf, x1 = side > 0 ? CockpitHalf : -C.WellHalf, top = C.CockpitSole + BenchHeight;
            b.With(Colors.Deck * 0.95f, Atlas.Timber).Box(new(x0, C.CockpitSole, C.CockpitAft), new(x1, top, C.Aft), false);
            if (detail.Close) b.With(Colors.Trim, Atlas.Timber).Beam(new(side * CockpitHalf, D.DeckY(C.CockpitAft) + 0.02f, C.CockpitAft), new(side * CockpitHalf, D.DeckY(C.Aft) + 0.02f, C.Aft), 0.07f, 0.06f, Vector3.UnitY, false);
        }
        b.With(inside * 0.92f, Atlas.Boards);
        b.Boarded([new(C.CockpitSole, D.DeckY(C.CockpitAft), -CockpitHalf, CockpitHalf, -CockpitHalf, CockpitHalf)], [], (y, x) => new(x, y, C.CockpitAft), Vector3.UnitZ);
        if (detail.Close) b.With(Colors.Trim, Atlas.Timber).Beam(new(-CockpitHalf - 0.03f, D.DeckY(C.CockpitAft) + 0.02f, C.CockpitAft), new(CockpitHalf + 0.03f, D.DeckY(C.CockpitAft) + 0.02f, C.CockpitAft), 0.07f, 0.06f, Vector3.UnitY);

        // Walls and roof of the cabin
        b.Wall(rooms ? AftWall() : [AftWall()[^1], new(C.CockpitSole, D.DeckY(C.Aft), -CockpitHalf, CockpitHalf, -CockpitHalf, CockpitHalf)], [Doorway], (y, x) => new(x, y, C.Aft), -Vector3.UnitZ, C.Thick, wall, inside, rooms);
        foreach (int side in new[] { -1, 1 })
        {
            b.Band = Atlas.Boards;
            b.Wall(SideWall(), rooms ? windows : [], (z, y) => new(side * C.Half, y, z), new(side, 0, 0), C.Thick, wall, inside, rooms);
            foreach (var w in windows)
            {
                float x = side * (C.Half + 0.012f);
                if (!rooms)
                {
                    b.With(new Vector3(0.10f, 0.11f, 0.12f), Atlas.Plain).Quad(new(x, w.B0, w.A0), new(x, w.B0, w.A1), new(x, w.B1, w.A1), new(x, w.B1, w.A0), new(side, 0, 0));
                    continue;
                }
                Frame(b, w, x, side, 0.045f);
                b.Beam(new(side * (C.Half - 0.035f), w.B0, (w.A0 + w.A1) / 2), new(side * (C.Half - 0.035f), w.B1, (w.A0 + w.A1) / 2), 0.03f, 0.03f, Vector3.UnitZ, false);
            }
        }
        if (rooms)
        {
            // From below one looks under the foot of the side walls, past the edge of the ceiling.
            b.With(inside * 0.8f, Atlas.Timber);
            foreach (int side in new[] { -1, 1 })
                foreach (var w in SideWall())
                    b.Quad(new(side * C.Half, w.Lo0, w.A0), new(side * C.Half, w.Lo1, w.A1), new(side * (C.Half - C.Thick), w.Lo1, w.A1), new(side * (C.Half - C.Thick), w.Lo0, w.A0), -Vector3.UnitY, 0.2f, 0.4f);
            // The door closes against these, and the hatch above a sill.
            foreach (int side in new[] { -1, 1 })
                b.With(Colors.Trim, Atlas.Timber).Box(new(MathF.Min(side * C.DoorHalf, side * (C.DoorHalf - 0.025f)), C.CockpitSole, C.Aft + 0.05f), new(MathF.Max(side * C.DoorHalf, side * (C.DoorHalf - 0.025f)), C.RoofTop, C.Aft + C.Thick), false);
            b.Box(new(-C.DoorHalf, C.CockpitSole - 0.01f, C.Aft + 0.05f), new(C.DoorHalf, C.CockpitSole + 0.02f, C.Aft + C.Thick), false);
            b.Box(new(-C.DoorHalf - 0.02f, C.RoofTop + Camber - 0.03f, C.HatchEnd), new(C.DoorHalf + 0.02f, C.RoofTop + Camber + 0.032f, C.HatchEnd + 0.025f), false);
        }
        b.Band = Atlas.Boards;
        b.Wall([new(D.DeckY(C.Front) - 0.09f, C.Roof + 0.02f, -C.Half, C.Half, -C.Half, C.Half)], [], (y, x) => new(x, y, C.Front), Vector3.UnitZ, C.Thick, wall, inside, rooms);
        float[] bends = detail.Close ? [-C.Half * 0.55f, 0, C.Half * 0.55f] : [0];
        b.Band = Atlas.Boards;
        b.Wall(RoofCells(), [Hatchway], (z, x) => new(x, RoofAt(x) + C.Thick, z), Vector3.UnitY, C.Thick, Colors.Deck * 1.04f, inside, rooms, bends);
        Fascia(b, detail);
        if (!rooms)
        {
            // Nothing below: the way down looks dark.
            b.With(new Vector3(0.09f, 0.075f, 0.06f), Atlas.Plain);
            float far = C.HatchEnd, x = C.DoorHalf;
            b.Quad(new(-x, C.CockpitSole, C.Aft + 0.03f), new(x, C.CockpitSole, C.Aft + 0.03f), new(x, C.Roof + 0.02f, far), new(-x, C.Roof + 0.02f, far), new(0, 1, -1));
        }
        Moving(parts, detail, wall);
        if (rooms) Below(parts, detail, inside);
        if (detail.Close) Lantern(parts["stern_lantern"], detail, 0.62f);
    }

    private void Frame(MeshBuilder b, Hole w, float x, int side, float wide)
    {
        b.With(Colors.Trim, Atlas.Timber);
        Vector3 P(float z, float y) => new(x, y, z);
        var out_ = new Vector3(side, 0, 0);
        b.Quad(P(w.A0 - wide, w.B0 - wide), P(w.A1 + wide, w.B0 - wide), P(w.A1, w.B0), P(w.A0, w.B0), out_, 0.1f, 0.2f);
        b.Quad(P(w.A0 - wide, w.B1 + wide), P(w.A1 + wide, w.B1 + wide), P(w.A1, w.B1), P(w.A0, w.B1), out_, 0.3f, 0.4f);
        b.Quad(P(w.A0 - wide, w.B0 - wide), P(w.A0 - wide, w.B1 + wide), P(w.A0, w.B1), P(w.A0, w.B0), out_, 0.5f, 0.6f);
        b.Quad(P(w.A1 + wide, w.B0 - wide), P(w.A1 + wide, w.B1 + wide), P(w.A1, w.B1), P(w.A1, w.B0), out_, 0.7f, 0.8f);
    }

    private void Fascia(MeshBuilder b, Detail detail)
    {
        if (detail.Level > 1) return;
        float x = C.Half + 0.05f, y = C.Roof + C.Thick / 2, z0 = C.Aft - 0.08f, z1 = C.Front + 0.06f, tall = C.Thick + 0.035f;
        b.With(Colors.Trim, Atlas.Timber);
        foreach (int side in new[] { -1, 1 }) b.Beam(new(side * x, y, z0 - 0.02f), new(side * x, y, z1 + 0.02f), 0.05f, tall, Vector3.UnitY);
        Arch(z1, -x, x);
        Arch(z0, -x, -C.DoorHalf); Arch(z0, C.DoorHalf, x);
        if (!detail.Close) return;
        // Runners for the hatch.
        float end = MathF.Min(C.Front, C.HatchEnd * 2 - C.Aft);
        foreach (int side in new[] { -1, 1 }) b.Beam(new(side * (C.DoorHalf + 0.03f), C.RoofTop + Camber * 0.95f, z0), new(side * (C.DoorHalf + 0.03f), C.RoofTop + Camber * 0.95f, end), 0.05f, 0.074f, Vector3.UnitY);

        void Arch(float z, float from, float to)
        {
            const int n = 4;
            var rings = Enumerable.Range(0, n + 1).Select(i =>
            {
                float at = Geo.Lerp(from, to, i / (float)n), low = RoofAt(at) - 0.015f, high = low + tall;
                return new Vector3[] { new(at, low, z - 0.025f), new(at, high, z - 0.025f), new(at, high, z + 0.025f), new(at, low, z + 0.025f) };
            }).ToList();
            b.Loft(rings);
        }
    }

    private void Moving(PartMeshes parts, Detail detail, Vector3 wall)
    {
        float leaf = C.DoorHalf * 2 - 0.02f, tall = C.RoofTop - C.CockpitSole - 0.02f;
        var door = parts["cabin_door"];
        door.With(Colors.Trim, Atlas.Timber).Box(new(-leaf, 0, 0), new(0, tall, 0.04f));
        if (detail.Close)
        {
            // Two panels, a knob and hinges.
            door.With(Vector3.Lerp(Colors.Trim, wall, 0.6f), Atlas.Boards);
            foreach (float z in new[] { -0.008f, 0.048f })
                foreach (float low in new[] { 0.1f, tall * 0.55f })
                    door.Boarded([new(low, low + tall * 0.36f, -leaf + 0.1f, -0.1f, -leaf + 0.1f, -0.1f)], [], (y, x) => new(x, y, z), new(0, 0, z < 0.02f ? -1 : 1), 0.12f);
            door.With(Palette.Brass, Atlas.Metal);
            door.Box(new(-leaf + 0.03f, tall * 0.48f, -0.045f), new(-leaf + 0.075f, tall * 0.48f + 0.045f, 0.085f));
        }
        float length = C.HatchEnd - C.Aft + 0.12f, half = C.DoorHalf + 0.06f;
        var hatch = parts["cabin_hatch"];
        hatch.With(Colors.Deck * 0.94f, Atlas.Boards).Boarded([new(0, length, -half, half, -half, half)], [], (z, x) => new(x, 0.05f, z), Vector3.UnitY);
        if (detail.Rooms) hatch.Boarded([new(0, length, -half, half, -half, half)], [], (z, x) => new(x, 0, z), -Vector3.UnitY);
        hatch.With(Colors.Trim, Atlas.Timber);
        // Hangs down to the top of the door.
        if (detail.Rooms) hatch.Box(new(-C.DoorHalf + 0.01f, -Camber - 0.03f, 0), new(C.DoorHalf - 0.01f, 0, 0.03f), false);
        Vector3[] c = [new(-half, 0, 0), new(half, 0, 0), new(half, 0, length), new(-half, 0, length)];
        for (int i = 0; i < 4; i++) hatch.Quad(c[i], c[(i + 1) % 4], c[(i + 1) % 4] + new Vector3(0, 0.05f, 0), c[i] + new Vector3(0, 0.05f, 0), (c[i] + c[(i + 1) % 4]) / 2 - new Vector3(0, 0, length / 2), 0.1f, 0.25f);
        if (detail.Close) hatch.Box(new(-0.14f, 0.05f, 0.05f), new(0.14f, 0.085f, 0.09f), false);
    }

    // ---------------------------------------------------------------- below deck

    private void Below(PartMeshes parts, Detail detail, Vector3 inside)
    {
        var b = parts.Hull;
        // Planking of the hull from the inside
        int along = detail.Between(4, 9), rows = detail.Between(2, 5);
        foreach (int side in new[] { -1, 1 })
        {
            var strip = new Vector3[along + 1, 2];
            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i <= along; i++)
                    for (int k = 0; k < 2; k++)
                    {
                        float z = Geo.Lerp(C.Aft + 0.02f, C.Fore + 0.02f, i / (float)along), y = Geo.Lerp(C.Sole - 0.05f, D.DeckY(z) - 0.04f, (j + k) / (float)rows);
                        strip[i, k] = new(side * Form.Inside(z, y), y, z);
                    }
                b.With(inside, Atlas.Boards);
                float shift = j * 1.3f;
                b.Grid(strip, (i, k) => Atlas.Boards.Uv(strip[i, k].Z + shift, k == 0 ? 0.375f : 0), side < 0, (_, k) => inside * Geo.Lerp(0.8f, 0.95f, (j + k) / (float)rows));
            }
        }
        b.With(inside * 0.9f, Atlas.Boards);
        b.Boarded(CeilingCells(along), D.Decks[0].Holes, (z, x) => new(x, D.DeckY(z) - 0.06f, z), -Vector3.UnitY);
        b.With(inside * 0.88f, Atlas.Boards);
        b.Boarded(ForeWall(), [], (y, x) => new(x, y, C.Fore), -Vector3.UnitZ);

        // Beams under roof and foredeck
        b.With(Colors.Trim, Atlas.Timber);
        int beams = detail.Between(1, 4);
        for (int i = 0; i < beams; i++)
        {
            float z = Geo.Lerp(C.HatchEnd + 0.12f, C.Front - 0.25f, beams == 1 ? 0.5f : i / (beams - 1f));
            b.Beam(new(-C.Half + C.Thick, C.Roof + 0.02f, z), new(C.Half - C.Thick, C.Roof + 0.02f, z), 0.08f, 0.08f, Vector3.UnitY, false);
        }
        float under = D.DeckY(C.Front) - 0.1f;
        b.Beam(new(-InWall(C.Front, under), under, C.Front - 0.03f), new(InWall(C.Front, under), under, C.Front - 0.03f), 0.12f, 0.1f, Vector3.UnitY, false);

        // Stairs
        for (int i = 0; i < C.Risers - 1; i++) { var (min, max) = Step(i); b.With(Colors.Deck, Atlas.Timber).Box(min, max); }
        if (C.Risers > 1)
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (C.DoorHalf - 0.03f);
                b.With(Colors.Trim, Atlas.Timber).Beam(new(x, C.CockpitSole - C.Riser - 0.12f, C.Aft + C.Thick), new(x, C.Sole + 0.06f, C.StairEnd), 0.04f, 0.16f, Vector3.UnitY);
            }

        foreach (var (id, z0, z1, side, height) in BuiltIns()) BuiltIn(b, detail, inside, id, z0, z1, side, C.Sole + height);

        var (chestMin, chestMax) = Chest;
        b.Begin("prop_chest").With(Vector3.Lerp(Colors.Trim, Colors.Accent, 0.25f), Atlas.Timber).Box(chestMin, chestMax, false);
        // Dark inside, seen when the lid is open.
        b.With(new Vector3(0.12f, 0.09f, 0.07f), Atlas.Plain).Quad(new(chestMin.X + 0.03f, chestMax.Y + 0.002f, chestMin.Z + 0.03f), new(chestMax.X - 0.03f, chestMax.Y + 0.002f, chestMin.Z + 0.03f),
            new(chestMax.X - 0.03f, chestMax.Y + 0.002f, chestMax.Z - 0.03f), new(chestMin.X + 0.03f, chestMax.Y + 0.002f, chestMax.Z - 0.03f), Vector3.UnitY);
        b.End();
        var lid = parts["chest_lid"];
        lid.With(Vector3.Lerp(Colors.Trim, Colors.Accent, 0.25f) * 1.05f, Atlas.Timber).Loft([Curve(-0.375f), Curve(0.375f)]);
        lid.With(Iron, Atlas.Metal).Box(new(-0.04f, -0.05f, -0.425f), new(0.04f, 0.05f, -0.405f));
        Lantern(parts["cabin_lantern"], detail, 0);

        static Vector3[] Curve(float x) => [new(x, 0, 0.005f), new(x, 0.09f, -0.03f), new(x, 0.13f, -0.2f), new(x, 0.09f, -0.38f), new(x, 0, -0.41f)];
    }

    private void BuiltIn(MeshBuilder b, Detail detail, Vector3 inside, string id, float z0, float z1, int side, float y)
    {
        bool bed = id.StartsWith("berth", StringComparison.Ordinal);
        float x = side * C.AisleHalf;
        var toAisle = new Vector3(-side, 0, 0);
        b.With(bed ? inside * 0.9f : inside, Atlas.Boards);
        b.Boarded([new(z0, z1, C.Sole, y, C.Sole, y)], [], (z, h) => new(x, h, z), toAisle);
        // The end that stands above or beside its neighbour.
        foreach (var (z, facing) in new[] { (z0, -1f), (z1, 1f) })
            b.Boarded([new(C.Sole, y, C.AisleHalf, InWall(z, C.Sole), C.AisleHalf, InWall(z, y))], [], (h, w) => new(side * w, h, z), new(0, 0, facing));
        int n = detail.Between(2, 4);
        b.With(bed ? Colors.Trim : Colors.Deck, Atlas.Boards);
        b.Boarded(Between(z0, z1, n).Select(s => new Cell(s.A, s.B, C.AisleHalf - 0.02f, InWall(s.A, y), C.AisleHalf - 0.02f, InWall(s.B, y))), [], (z, w) => new(side * w, y, z), Vector3.UnitY);
        if (bed)
        {
            var (middle, half) = Mattress(z0, z1, side, y);
            b.Begin(side > 0 ? "prop_bedding_port" : "prop_bedding_starboard").With(Colors.Sail * 0.95f, Atlas.Cloth).Box(new(middle - half, y, z0 + 0.05f), new(middle + half, y + 0.09f, z1 - 0.05f), false);
            b.With(Vector3.Lerp(Colors.Accent, new(0.5f), 0.15f), Atlas.Cloth).Box(new(middle - half - 0.015f, y + 0.02f, z0 + 0.03f), new(middle + half + 0.01f, y + 0.115f, z1 - 0.62f), false);
            b.With(Vector3.One * 0.93f, Atlas.Cloth).Box(new(middle - half * 0.75f, y + 0.09f, z1 - 0.42f), new(middle + half * 0.75f, y + 0.17f, z1 - 0.12f), false);
            b.End();
            b.With(Colors.Trim, Atlas.Timber).Beam(new(x, y + 0.05f, z0), new(x, y + 0.05f, z1), 0.04f, 0.12f, Vector3.UnitY);
            return;
        }
        if (!detail.Close || !HasWorktop(z0, z1)) return;
        b.With(Colors.Trim, Atlas.Timber).Beam(new(x, y, z0), new(x, y, z1), 0.06f, 0.05f, Vector3.UnitY);
        int doors = Math.Max(1, Geo.Round((z1 - z0) / 0.5f));
        foreach (var (a, c) in Between(z0 + 0.05f, z1 - 0.05f, doors))
        {
            float face = x - side * 0.012f;
            b.With(Vector3.Lerp(inside, Colors.Trim, 0.45f), Atlas.Timber).Quad(new(face, C.Sole + 0.08f, a + 0.03f), new(face, y - 0.1f, a + 0.03f), new(face, y - 0.1f, c - 0.03f), new(face, C.Sole + 0.08f, c - 0.03f), toAisle);
            b.With(Palette.Brass, Atlas.Metal).Box(new(MathF.Min(face, face - side * 0.025f), y - 0.32f, c - 0.1f), new(MathF.Max(face, face - side * 0.025f), y - 0.29f, c - 0.07f));
        }
        var (back, work) = Worktop(z0, z1, side);
        if (id == "galley")
        {
            b.Begin("prop_stove").With(Iron, Atlas.Metal).Box(new(back - 0.2f, y, work - 0.2f), new(back + 0.2f, y + 0.07f, work + 0.2f), false);
            b.With(Iron * 1.2f, Atlas.Metal).Tube([new(back, y + 0.07f, work), new(back, y + 0.13f, work), new(back, y + 0.24f, work)], k => k == 0 ? 0.09f : k == 1 ? 0.13f : 0.12f, detail.Round);
        }
        else
        {
            b.Begin("prop_chart").With(new Vector3(0.90f, 0.83f, 0.66f), Atlas.Cloth).Quad(new(back - 0.24f, y + 0.008f, work - 0.32f), new(back - 0.2f, y + 0.008f, work + 0.3f), new(back + 0.2f, y + 0.008f, work + 0.28f), new(back + 0.18f, y + 0.008f, work - 0.33f), Vector3.UnitY, 0.2f, 0.6f);
            b.Begin("prop_book").With(Colors.Accent, Atlas.Paint).Box(new(back + 0.05f, y, work - 0.55f), new(back + 0.2f, y + 0.05f, work - 0.34f), false);
        }
        b.End();
    }

    /// <summary>Hangs from its pivot, or stands on a post of the given height below it.</summary>
    private void Lantern(MeshBuilder b, Detail detail, float post)
    {
        int sides = Math.Max(4, Math.Min(6, detail.Round));
        const float r = 0.075f;
        b.With(new Vector3(1, 0.86f, 0.52f), Atlas.Plain).Tube([new(0, -0.27f, 0), new(0, -0.12f, 0)], _ => r * 0.9f, sides, false, false);
        b.With(Iron, Atlas.Metal).Tube([new(0, -0.31f, 0), new(0, -0.27f, 0)], _ => r * 1.15f, sides);
        b.Tube([new(0, -0.12f, 0), new(0, -0.04f, 0)], k => k == 0 ? r * 1.35f : r * 0.3f, sides);
        b.Tube([new(0, -0.04f, 0), new(0, 0, 0)], _ => 0.012f, 3, false, false);
        if (post > 0) b.Tube([new(0, -post - 0.1f, 0), new(0, -0.31f, 0)], _ => 0.022f, 4, false, false);
    }
}
