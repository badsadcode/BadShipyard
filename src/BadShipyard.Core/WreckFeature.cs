using System.Numerics;

namespace BadShipyard.Core;

/// <summary>
/// A ship that sails no more, as one still object lying on sand at Y = 0. It takes the place of all other features: planks, ribs and decks
/// are built board by board from the same hull formula, so that some of them can be missing. What is missing depends only on the seed,
/// never on the level of detail.
/// </summary>
public sealed class WreckFeature : Feature
{
    /// <summary>How far the wreck goes on below the sand, for ground that is not flat.</summary>
    public const float Below = 0.6f;

    /// <summary>A length of hull that lies in one place, between two stations.</summary>
    private sealed record Piece(float From, float To, Matrix4x4 At);
    /// <summary>A hole knocked into one side, in stations and girths.</summary>
    private readonly record struct Hit(int Side, float T, float U, float Long, float High);
    /// <summary>What is left of one rib: up to which girth it stands.</summary>
    private readonly record struct Rib(int Side, float T, float Top, bool Snapped, float Lean, float Tone);
    /// <summary>A deck beam that still stands, and how far it reaches to both sides.</summary>
    private readonly record struct DeckBeam(float Z, float From, float To);
    private readonly record struct Run(float A, float B, bool BrokenA, bool BrokenB);

    private readonly List<Piece> _pieces = [];
    private readonly List<Hit> _hits = [];
    private readonly List<Rib> _ribs = [];
    private readonly List<DeckBeam> _beams = [];
    private readonly int _lee;
    private readonly float _loss;
    private readonly ulong _weed;
    /// <summary>Reeds hold together without ribs, so nothing but a torn body of bundles can be left of them.</summary>
    private bool Reeds => R.Cover == Cover.Reeds;
    private bool Bones => R.Wreck == Wreck.Skeleton && !Reeds;
    private float Plank => Reeds ? Form.Wall * 0.55f : Math.Clamp(0.014f + R.Length * 0.0016f, 0.018f, 0.055f);

    public WreckFeature(ShipDesign design) : base(design)
    {
        var rng = Rng.For(R.Seed, "wreck");
        _weed = rng.Next();
        _lee = rng.Chance(0.5f) ? 1 : -1;
        // R.Wear runs from 0.5 to 1 here.
        _loss = R.Wreck switch { Wreck.Skeleton => 0.42f + 0.4f * R.Wear, Wreck.Broken => 0.02f + 0.3f * R.Wear, _ => 0.3f * R.Wear - 0.04f };
        if (Reeds && R.Wreck == Wreck.Skeleton) _loss = 0.2f + 0.25f * R.Wear;
        for (int i = 0; i < 2 + Geo.Round(R.Length / 9); i++)
            _hits.Add(new(i % 3 == 2 ? _lee : -_lee, rng.Range(0.15f, 0.85f), rng.Range(0.4f, 0.85f), rng.Range(0.04f, 0.085f), rng.Range(0.12f, 0.26f)));

        int ribs = Math.Clamp(Geo.Round(R.Length * 0.88f / Math.Clamp(0.2f + R.Length * 0.03f, 0.32f, 0.95f)), 6, 30);
        for (int k = 0; k <= ribs; k++)
            for (int side = 1; side >= -1; side -= 2)
            {
                bool lost = rng.Chance(Bones ? 0.1f : 0.04f), snapped = rng.Chance(Bones ? 0.75f : 0.2f);
                float top = rng.Range(Bones ? 0.5f : 0.6f, 0.97f), lean = rng.Signed() * (Bones ? 0.012f : 0.003f), tone = 1 + rng.Signed() * 0.13f;
                if (!lost) _ribs.Add(new(side, Geo.Lerp(0.05f, 0.95f, k / (float)ribs), snapped ? top : 1, snapped, lean, tone));
            }
        if (D.Cabin is not null && !Bones)
            for (float z = D.Decks[0].Z0 + 0.4f; z < D.Decks[0].Z1 - 0.3f; z += 0.95f)
            {
                bool lost = rng.Chance(0.12f), snapped = rng.Chance(0.2f);
                float stop = rng.Range(-0.3f, 0.5f), half = Form.Inside(z, D.DeckY(z) - 0.1f);
                if (!lost && half > 0.2f) _beams.Add(new(z, -half, snapped ? half * stop : half));
            }

        if (R.Wreck == Wreck.Broken)
        {
            float at = rng.Range(0.42f, 0.6f), gap = R.Length * rng.Range(0.04f, 0.09f);
            int turn = rng.Chance(0.5f) ? 1 : -1;
            // The torn ends dig in, bow and stern point up.
            _pieces.Add(Lay(0, at, rng.Range(8, 20) * _lee, rng.Range(3, 7), rng.Range(-4, 4), new(0, 0, -gap / 2)));
            _pieces.Add(Lay(at, 1, rng.Range(20, 36) * (rng.Chance(0.6f) ? _lee : -_lee), -rng.Range(3, 8), rng.Range(9, 24) * turn, new(R.Beam * 0.3f * turn, 0, gap / 2)));
        }
        else _pieces.Add(Lay(0, 1, (Bones ? rng.Range(3, 13) : rng.Range(15, 30)) * _lee, rng.Range(-3, 3), 0, default));
    }

    /// <summary>Turns a length of hull and lets it sink into the sand as far as the recipe asks.</summary>
    /// <param name="lean">Degrees towards port, or starboard if negative.</param>
    /// <param name="pitch">Degrees the bow goes down.</param>
    private Piece Lay(float from, float to, float lean, float pitch, float yaw, Vector3 shift)
    {
        var middle = Form.Point((from + to) / 2, 0);
        var turned = Matrix4x4.CreateTranslation(-middle) * Matrix4x4.CreateRotationZ(-Geo.Radians(lean)) * Matrix4x4.CreateRotationX(Geo.Radians(pitch)) * Matrix4x4.CreateRotationY(Geo.Radians(yaw));
        float low = float.MaxValue;
        for (int i = 0; i <= 12; i++)
            for (int j = 0; j <= 8; j++)
                for (int side = -1; side <= 1; side += 2) low = MathF.Min(low, Vector3.Transform(Side(Form.Point(Geo.Lerp(from, to, i / 12f), j / 8f), side), turned).Y);
        float sunk = (R.Draft + R.Freeboard) * Geo.Lerp(Bones ? 0.14f : 0.08f, Bones ? 0.8f : 0.7f, R.Buried);
        return new Piece(from, to, turned * Matrix4x4.CreateTranslation(shift + new Vector3(0, -low - sunk, middle.Z)));
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        ship.Add("hull", "wreck", "Wreck", Vector3.Zero);
        if (HasCloth) ship.Add("rags", "sail", "Torn sail", Vector3.Zero, surface: Surface.Cloth);
    }

    private bool HasCloth => R.Rig != Rig.None && !Bones;

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        b.Settle = Settle;
        foreach (var piece in _pieces)
        {
            b.Transform = piece.At;
            Skin(b, detail, piece);
            if (!Reeds) Ribs(b, detail, piece);
            new HullFeature(D).Backbone(b, detail, piece.From, piece.To);
            if (piece.From == 0 && Form.HasTransom) End(b, detail, 0);
            if (piece.To == 1 && Form.HasFlatBow) End(b, detail, 1);
            var head = new StemheadFeature(D);
            if (piece.To == 1) head.BuildHead(b, detail, true);
            if (piece.From == 0) head.BuildHead(b, detail, false);
            if (Reeds) foreach (bool bow in new[] { true, false }) if (bow ? piece.To == 1 : piece.From == 0) new CoverFeature(D).Tip(b, detail, bow);
            Decks(b, detail, piece);
        }
        b.Transform = Matrix4x4.Identity;
        Mast(parts, detail);
        // Loose things are thrown about by the tide, so little grows on them.
        b.Settle = (at, color) => Vector3.Lerp(color, Settle(at, color), 0.35f);
        if (detail.Level < 2) Loose(b, detail);
        b.DropBelow(-Below);
    }

    /// <summary>Weed as high as the tide comes, and sand at the foot.</summary>
    internal static Vector3 Settled(ShipRecipe r, ulong weeds, Vector3 at, Vector3 color)
    {
        float patch = Noise.Value(at.Z * 1.3f + at.X, at.Y * 2 + at.X * 1.1f, weeds), tide = 0.1f + 0.10f * r.Length * patch * patch;
        float weed = Geo.Smooth(1 - (at.Y - tide * 0.5f) / MathF.Max(0.15f, tide)) * (0.25f + 0.5f * r.Wear);
        color = Vector3.Lerp(color, new Vector3(0.30f, 0.36f, 0.17f) * (0.6f + 0.7f * patch), weed);
        return Vector3.Lerp(color, new Vector3(0.80f, 0.70f, 0.52f), Geo.Smooth(1 - at.Y / 0.1f) * 0.5f);
    }

    private Vector3 Settle(Vector3 at, Vector3 color) => Settled(R, _weed, at, color);

    private static Vector3 Side(Vector3 v, int side) => v with { X = v.X * side };

    // ---------------------------------------------------------------- what is left

    private float Loss(float t, float height) => _loss + (Bones ? 0.55f : 0.12f) * (height - 0.45f) + 0.06f * MathF.Abs(2 * t - 1) * (Bones ? -3 : 0);

    /// <summary>The lengths of plank that remain in one row, from stern to bow.</summary>
    private List<Run> Remains(Piece piece, float u, int side, Rng rng, float loss)
    {
        var runs = new List<Run>();
        bool tornAft = piece.From > 0, tornFore = piece.To < 1;
        float t = piece.From + (tornAft ? rng.Value() * 0.05f : 0), end = piece.To - (tornFore ? rng.Value() * 0.05f : 0);
        bool first = true;
        while (t < end - 1e-4f)
        {
            float next = t + rng.Range(0.14f, 0.3f);
            if (end - next < 0.07f) next = end;
            if (!rng.Chance(loss)) runs.Add(new(t, next, first && tornAft, next == end && tornFore));
            t = next; first = false;
        }
        foreach (var h in _hits.Where(h => h.Side == side))
        {
            float off = (u - h.U) / h.High, ragged = rng.Range(0.75f, 1.25f), shift = rng.Signed() * 0.012f;
            if (MathF.Abs(off) >= 1) continue;
            float half = h.Long * MathF.Sqrt(1 - off * off) * ragged, a = h.T + shift - half, b = h.T + shift + half;
            runs = [.. runs.SelectMany(r => b <= r.A || a >= r.B ? [r] : new[] { r with { B = a, BrokenB = true }, r with { A = b, BrokenA = true } })];
        }
        return [.. runs.Where(r => r.B - r.A > 0.02f)];
    }

    // ---------------------------------------------------------------- planks, ribs, stern

    private void Skin(MeshBuilder b, Detail detail, Piece piece)
    {
        var edges = Form.StrakeEdges(R.Strakes);
        int stations = detail.Stations(R.Length);
        float lap = R.Clinker ? Plank * 0.8f : 0;
        for (int side = 1; side >= -1; side -= 2)
            for (int j = 0; j < R.Strakes; j++)
            {
                var rng = Rng.For(R.Seed, $"wreck plank {side} {j}");
                float u0 = edges[j], u1 = edges[j + 1], u = (u0 + u1) / 2;
                // Dry planks shrink: light falls through the seams of a flush hull.
                if (!R.Clinker) u1 -= (u1 - u0) * 0.05f;
                var tone = 1 + rng.Signed() * 0.16f;
                foreach (var run in Remains(piece, u, side, rng, Loss(0.5f, u)))
                {
                    if (!Held(piece, run, side, u)) continue;
                    // Broken ends are not square, and some planks have sprung from the ribs at one end.
                    float a0 = run.A + (run.BrokenA ? rng.Value() * 0.022f : 0), a1 = run.A + (run.BrokenA ? rng.Value() * 0.022f : 0), b0 = run.B - (run.BrokenB ? rng.Value() * 0.022f : 0), b1 = run.B - (run.BrokenB ? rng.Value() * 0.022f : 0);
                    float sprung = rng.Chance(0.16f) ? R.Beam * rng.Range(0.02f, 0.1f) : 0;
                    bool atBow = rng.Chance(0.5f);
                    if (atBow ? run.B > 0.97f : run.A < 0.03f) sprung = 0;
                    int n = Math.Max(1, Geo.Round((run.B - run.A) * stations));
                    var rings = new List<Vector3[]>();
                    var heights = new float[n + 1];
                    for (int i = 0; i <= n; i++)
                    {
                        float s = i / (float)n, tl = Geo.Lerp(a0, b0, s), th = Geo.Lerp(a1, b1, s), away = atBow ? s : 1 - s;
                        Vector3 normal = Form.Normal((tl + th) / 2, u), lift = normal * sprung * away * away;
                        Vector3 low = Form.Point(tl, u0) + normal * lap + lift, high = Form.Point(th, u1) + lift, behind = normal * Plank;
                        heights[i] = (low.Y + high.Y) / 2;
                        rings.Add([.. new[] { low, high, high - behind, low - behind }.Select(v => Side(v with { X = MathF.Max(0, v.X) }, side))]);
                    }
                    var paint = (j == R.Strakes - 1 && !Colors.Decorated && D.Cabin is null ? Colors.Trim : Colors.Hull) * tone;
                    b.Band = Atlas.Timber;
                    b.Loft(rings, [true, false, false, false], false, false, i => D.Aged(heights[i] < 0.03f ? Colors.Below * tone : paint, heights[i]));
                    b.Color = Colors.Inside * 0.72f * tone;
                    b.Loft(rings, [false, detail.Close, true, detail.Close], detail.Close, detail.Close);
                    if (j == R.Strakes - 1 && detail.Level < 2) Rail(b, run, side, n);
                }
            }
    }

    /// <summary>Planks need two things to hang on: ribs, the stems or a flat stern.</summary>
    private bool Held(Piece piece, Run run, int side, float u) =>
        _ribs.Count(r => r.Side == side && r.Top >= u && r.T > run.A && r.T < run.B && r.T > piece.From && r.T < piece.To) + (run.A < 0.01f ? 1 : 0) + (run.B > 0.99f ? 1 : 0) >= 2;

    private void Rail(MeshBuilder b, Run run, int side, int n)
    {
        float lip = Math.Clamp(0.012f + R.Length * 0.002f, 0.018f, 0.045f), high = lip * 1.2f;
        b.With(Colors.Trim, Atlas.Timber).Loft([.. Enumerable.Range(0, n + 1).Select(i =>
        {
            var p = Form.Point(Geo.Lerp(run.A, run.B, i / (float)n), 1);
            float outer = p.X + lip, inner = MathF.Max(0, p.X - Form.Wall - lip * 0.6f);
            return new[] { Side(new(outer, p.Y - high, p.Z), side), Side(new(outer, p.Y + high, p.Z), side), Side(new(inner, p.Y + high, p.Z), side), Side(new(inner, p.Y - high, p.Z), side) };
        })]);
    }

    private void Ribs(MeshBuilder b, Detail detail, Piece piece)
    {
        float wide = Math.Clamp(0.028f + R.Length * 0.0046f, 0.035f, 0.14f), deep = wide * 1.15f;
        int segments = detail.Level switch { 0 => detail.Between(4, 9), 1 => detail.Between(2, 4), _ => 2 };
        foreach (var (side, t, top, snapped, lean, tone) in _ribs)
        {
            if (t < piece.From + 0.005f || t > piece.To - 0.005f) continue;
            b.With(Vector3.Lerp(Colors.Inside, Stain.Driftwood, 0.35f) * 0.85f * tone, Atlas.Timber);
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= segments; i++)
            {
                float s = i / (float)segments, u = Geo.Lerp(0.03f, top, s), at = Math.Clamp(t + lean * s * s, 0.01f, 0.99f), thin = snapped && i == segments ? 0.35f : Geo.Lerp(1.1f, 0.85f, s);
                Vector3 p = Form.Point(at, u), n = Form.Normal(at, u), along = Vector3.UnitZ * wide / 2 * thin;
                p -= n * Plank; var q = p - n * deep * thin;
                if (snapped && i == segments) { p += Vector3.UnitY * wide * 0.5f; }
                Vector3 In(Vector3 v) => Side(v with { X = MathF.Max(0, v.X) }, side);
                rings.Add(detail.Level < 2 ? [In(p - along), In(p + along), In(q + along), In(q - along)] : [In(p - along), In(p + along), In(q)]);
            }
            b.Loft(rings, null, false, detail.Close);
        }
    }

    /// <summary>What is left of a flat stern (0) or bow (1).</summary>
    private void End(MeshBuilder b, Detail detail, int t)
    {
        var edges = Form.StrakeEdges(R.Strakes);
        var rng = Rng.For(R.Seed, t == 0 ? "wreck stern" : "wreck bow");
        bool gone = false;
        for (int j = 0; j < R.Strakes; j++)
        {
            bool lost = rng.Chance(Loss(0.5f, edges[j]) * 1.2f), snapped = rng.Chance(0.25f);
            float reach = snapped ? rng.Range(-0.5f, 0.6f) : 1, slant = snapped ? rng.Range(0.05f, 0.2f) : 0, tone = 1 + rng.Signed() * 0.14f;
            Vector3 low = Form.Point(t, edges[j]), high = Form.Point(t, edges[j + 1]), ahead = new(0, 0, Plank * (t == 0 ? 1.5f : -1.5f));
            // Without sides a board needs the one below it.
            gone |= lost && Bones && Form.Corner > 0;
            if (lost || gone || high.X < 0.03f) continue;
            Vector3[] Ring(float x, float skew) => [low with { X = low.X * x }, high with { X = high.X * (x - skew) }, high with { X = high.X * (x - skew), Z = high.Z + ahead.Z }, low with { X = low.X * x, Z = low.Z + ahead.Z }];
            b.With(D.Aged(high.Y < 0.09f ? Colors.Below : Colors.Hull, high.Y) * tone, Atlas.Timber);
            b.Loft([Ring(-1, 0), Ring(reach, slant)], [true, detail.Close, true, detail.Close], detail.Close, detail.Close);
        }
    }

    // ---------------------------------------------------------------- decks, benches, cabin

    private void Decks(MeshBuilder b, Detail detail, Piece piece)
    {
        // Around bare ribs the decks have long gone; their boards lie on the sand.
        if (Bones) return;
        float loss = _loss + 0.12f;
        foreach (var deck in D.Decks) if (deck.Id is not ("sole" or "cockpit")) Boards(b, detail, piece, deck, loss, Colors.Deck);
        if (detail.Level > 1) return;

        var rng = Rng.For(R.Seed, "wreck beams");
        if (D.Cabin is { } c)
        {
            float high = 0.05f + R.Length * 0.005f;
            foreach (var beam in _beams)
            {
                float y = D.DeckY(beam.Z) - 0.045f - high / 2;
                if (!Holds(piece, beam.Z, y)) continue;
                b.With(Colors.Inside * 0.75f, Atlas.Timber);
                var hole = D.Decks[0].Openings.FirstOrDefault(o => beam.Z > o.MinZ && beam.Z < o.MaxZ);
                if (hole.Width > 0) { Bar(hole.MinX, beam.From); Bar(hole.MaxX, -beam.From); }
                else Bar(beam.From, beam.To);
                void Bar(float from, float to) => b.Beam(new(from, y, beam.Z), new(to, y, beam.Z), high * 0.8f, high, Vector3.UnitY, detail.Close);
            }
            Boards(b, detail, piece, new DeckArea("roof", "", c.Aft, c.Front, _ => c.RoofTop, _ => c.Half + 0.05f, [Rect.Wide(0.5f, c.Aft, c.HatchEnd)]), loss + 0.25f, Colors.Deck);
            for (float z = c.Aft + 0.1f; z < c.Front; z += 0.8f)
                if (!rng.Chance(0.25f) && Holds(piece, z, c.Roof)) b.With(Colors.Inside * 0.75f, Atlas.Timber).Beam(new(-c.Half, c.Roof - 0.03f, z), new(c.Half, c.Roof - 0.03f, z), 0.07f, 0.09f, Vector3.UnitY, detail.Close);
            // Uprights around the cabin
            const float board = 0.32f;
            foreach (int side in new[] { -1, 1 })
            {
                for (float z = c.Aft; z < c.Front - 0.1f; z += board) Upright(new(side * c.Half, 0, z + board / 2), Vector3.UnitZ);
                for (float x = side < 0 ? c.DoorHalf : 0; x < c.Half - 0.1f; x += board) foreach (int hand in new[] { -1, 1 }) Upright(new(hand * (x + board / 2), 0, side < 0 ? c.Aft : c.Front), Vector3.UnitX);
            }
            void Upright(Vector3 at, Vector3 along)
            {
                bool lost = rng.Chance(loss + 0.05f), snapped = rng.Chance(0.3f);
                float low = D.DeckY(at.Z) - 0.05f, h0 = snapped ? rng.Range(0.2f, 0.8f) : 1, h1 = snapped ? rng.Range(0.2f, 0.8f) : 1, tone = 1 + rng.Signed() * 0.14f;
                if (lost || !Holds(piece, at.Z, low)) return;
                Vector3 half = along * (board / 2 - 0.006f), thick = Vector3.Cross(along, Vector3.UnitY) * 0.02f;
                Vector3[] Ring(Vector3 p, float a, float z) => [p with { Y = a } - half - thick, p with { Y = z } + half - thick, p with { Y = z } + half + thick, p with { Y = a } - half + thick];
                b.With(Colors.Hull * tone, Atlas.Timber).Loft([Ring(at, low, low), Ring(at, Geo.Lerp(low, c.Roof, h0), Geo.Lerp(low, c.Roof, h1))], [true, detail.Close, true, detail.Close], false, detail.Close);
            }
        }
        else foreach (var (z, y) in DeckFeature.Thwarts(D))
        {
            bool lost = rng.Chance(0.3f), snapped = rng.Chance(0.3f);
            float half = Form.Inside(z, y - 0.04f), stop = snapped ? rng.Range(-0.2f, 0.4f) : 1, drop = snapped ? half * 0.35f : 0;
            if (lost || !Holds(piece, z, y)) continue;
            b.With(Vector3.Lerp(Colors.Inside, Colors.Trim, 0.35f), Atlas.Timber).Beam(new(-half, y - 0.02f, z), new(half * stop, y - 0.02f - drop, z), 0.24f, 0.035f, Vector3.UnitY);
        }
    }

    private bool Holds(Piece piece, float z, float y) { float t = Form.StationAt(z, y); return t >= piece.From - 1e-3f && t <= piece.To + 1e-3f; }

    /// <summary>A deck, board by board along the ship.</summary>
    private void Boards(MeshBuilder b, Detail detail, Piece piece, DeckArea deck, float loss, Vector3 color)
    {
        const int steps = 48;
        float middle = (deck.Z0 + deck.Z1) / 2, y = deck.Height(middle);
        float Z(float s) => Geo.Lerp(deck.Z0, deck.Z1, s);
        float z0 = MathF.Max(deck.Z0, piece.From > 0 ? Form.PointAtHeight(piece.From, y).Z : deck.Z0), z1 = MathF.Min(deck.Z1, piece.To < 1 ? Form.PointAtHeight(piece.To, y).Z : deck.Z1);
        if (z1 - z0 < 0.2f) return;
        float widest = Enumerable.Range(0, steps + 1).Max(i => deck.Half(Z(i / (float)steps))), lane = Math.Clamp(R.Beam * 0.055f, 0.11f, 0.26f), typical = MathF.Max(0.6f, R.Length * 0.2f);
        int lanes = (int)MathF.Ceiling(widest / lane);
        for (int k = -lanes; k < lanes; k++)
        {
            var rng = Rng.For(R.Seed, $"wreck {deck.Id} {k} {piece.From > 0}");
            float x0 = k * lane + 0.004f, x1 = x0 + lane - 0.008f, edge = MathF.Max(MathF.Abs(x0), MathF.Abs(x1)) - lane * 0.4f;
            var wide = Enumerable.Range(0, steps + 1).Select(i => Z(i / (float)steps)).Where(z => deck.Half(z) >= edge).ToList();
            if (wide.Count < 2) continue;
            float from = MathF.Max(z0, wide[0]), to = MathF.Min(z1, wide[^1]);
            if (piece.From > 0) from += rng.Value() * R.Length * 0.04f;
            if (piece.To < 1) to -= rng.Value() * R.Length * 0.04f;
            var spans = new List<(float A, float B)>();
            for (float z = from; z < to - 0.05f;)
            {
                float next = z + typical * rng.Range(0.6f, 1.5f);
                if (to - next < typical * 0.3f) next = to;
                if (!rng.Chance(loss)) spans.Add((z, next));
                z = next;
            }
            foreach (var o in deck.Openings.Where(o => x1 > o.MinX + 0.02f && x0 < o.MaxX - 0.02f))
                spans = [.. spans.SelectMany(s => o.MaxZ <= s.A || o.MinZ >= s.B ? [s] : new[] { (s.A, o.MinZ), (o.MaxZ, s.B) })];
            foreach (var (za, zb) in spans)
            {
                float skew = rng.Signed() * lane * 0.3f, tone = 1 + rng.Signed() * 0.16f, sag = rng.Chance(0.2f) ? rng.Range(0.02f, 0.09f) : 0;
                if (zb - za < 0.12f || deck.Id == "deck" && _beams.Count(m => m.Z > za && m.Z < zb && Holds(piece, m.Z, y) && (m.To > x1 || deck.Openings.Any(o => m.Z > o.MinZ && m.Z < o.MaxZ))) < 2) continue;
                int n = detail.Level > 1 ? 1 : Math.Max(1, Geo.Round((zb - za) / R.Length * 7));
                var rings = Enumerable.Range(0, n + 1).Select(i =>
                {
                    float s = i / (float)n, z = Geo.Lerp(za, zb, s), top = deck.Height(z) - sag * s, end = i == n ? skew : 0;
                    return new Vector3[] { new(x0, top, z - end), new(x1, top, z + end), new(x1, top - 0.035f, z + end), new(x0, top - 0.035f, z - end) };
                }).ToList();
                b.With(color * tone, Atlas.Timber).Loft(rings, [true, detail.Close, detail.Level < 2, detail.Close], detail.Close, detail.Close);
            }
        }
    }

    // ---------------------------------------------------------------- mast, sail and what lies around

    private void Mast(PartMeshes parts, Detail detail)
    {
        var rig = RigFeature.Of(D);
        if (rig is null) return;
        var rng = Rng.For(R.Seed, "wreck mast");
        var (z, top, _, r, _, _) = rig.Pole;
        float snap = MathF.Min(top * 0.5f, D.FloorAt(z) + rng.Range(0.9f, 1.9f) * Math.Clamp(R.Length / 12, 0.6f, 1.25f)), turn = rng.Range(-0.7f, 0.5f);
        var piece = _pieces.First(p => Holds(p, z, snap) || p.To == 1);
        var b = parts.Hull;
        int sides = Math.Max(4, detail.Round);
        b.With(Colors.Spar, Atlas.Timber);
        b.Transform = piece.At;
        // The stump goes down to the keel and ends in splinters.
        b.Tube([new(0, -R.Draft, z), new(0, snap, z)], _ => r, sides, false);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 1.7f + turn, off = r * 0.5f, high = r * (i == 0 ? 3.4f : rng.Range(0.8f, 2.2f));
            if (detail.Level > 1) continue;
            Vector3 at = new(MathF.Cos(a) * off, 0, z + MathF.Sin(a) * off);
            b.Tube([at with { Y = snap - r * 0.3f }, at + new Vector3(MathF.Cos(a) * r * 0.25f, snap + high, MathF.Sin(a) * r * 0.25f)], k => r * (k == 0 ? 0.48f : 0.05f), 4, false);
        }
        // Of a second mast only the stump is left.
        foreach (var (at, _, _, stout, _, _) in RigFeature.All(D).Skip(1).Select(o => o.Pole))
        {
            var part = _pieces.FirstOrDefault(p => Holds(p, at, D.FloorAt(at)), piece);
            float high = D.FloorAt(at) + Rng.For(R.Seed, "second stump").Range(0.4f, 1.6f);
            b.Transform = part.At;
            b.Tube([new(0, -R.Draft * 0.6f, at), new(0, high, at), new(stout * 0.4f, high + stout * 2.6f, at)], k => k == 2 ? stout * 0.08f : stout, sides, false);
        }
        b.Transform = Matrix4x4.Identity;

        // The rest came down to the low side. It hangs on the stump and lies on the sand or across the rail.
        float length = top - snap;
        Vector3 root = Vector3.Transform(new(0, snap + r, z), piece.At), edge = Form.Point(Geo.Clamp01(Form.StationAt(z, R.Freeboard)), 1), port = Vector3.Transform(edge, piece.At), starboard = Vector3.Transform(Geo.Mirror(edge), piece.At);
        int lee = port.Y < starboard.Y ? 1 : -1;
        Vector3 rail = lee > 0 ? port : starboard, way = Vector3.Normalize(new Vector3(lee, 0, MathF.Tan(turn) * 0.8f));
        Vector3 tip;
        if (Bones)
        {
            root = new(lee * R.Beam * rng.Range(0.75f, 1.05f), r * 0.2f, -length * rng.Range(0.3f, 0.7f));
            tip = root + Vector3.Normalize(new Vector3(lee * rng.Range(0, 0.3f), -0.02f, 1)) * length;
        }
        else
        {
            float down = MathF.Asin(Math.Clamp((root.Y - r * 0.3f) / length, 0, 1)), across = MathF.Max(0.1f, MathF.Abs(rail.X - root.X) / MathF.Abs(way.X)), held = MathF.Atan((root.Y - rail.Y - r * 1.5f) / across);
            float angle = MathF.Min(down, held);
            tip = root + (way * MathF.Cos(angle) - Vector3.UnitY * MathF.Sin(angle)) * length;
        }
        b.With(Colors.Spar, Atlas.Timber).Tube([root, Vector3.Lerp(root, tip, 0.5f), tip], k => r * (k == 0 ? 0.9f : k == 1 ? 0.8f : 0.5f), sides);
        if (Bones) return;

        // Yard or gaff still cross the mast, one end in the sand.
        var (half, thick, drop) = rig.Spar;
        Vector3 cross = Vector3.Lerp(root, tip, 0.88f), beside = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitY));
        cross.Y = MathF.Max(cross.Y, 0) + r + thick * 0.6f;
        float slope = MathF.Min(0.5f, cross.Y / half);
        Vector3 Along(float p) => cross + beside * p * half + Vector3.UnitY * p * half * slope;
        b.Tube([Along(-1), Along(0), Along(1)], k => thick * (k == 1 ? 1 : 0.6f), Math.Max(3, sides - 1));

        int panels = detail.Level == 2 ? 4 : 6, per = detail.Level == 0 ? detail.Between(2, 4) : 1, rows = detail.Level switch { 0 => detail.Between(7, 16), 1 => 6, _ => 3 };
        float reach = MathF.Min(drop, length * 0.5f);
        ulong folds = rng.Next();
        int Pattern(int k) => R.SailPattern == SailPattern.Halves ? k < panels / 2 ? 1 : 0 : R.SailPattern == SailPattern.Stripes ? k % 2 : 0;
        parts["rags"].With(Colors.Sail, Atlas.Cloth).Sail((p, q) =>
        {
            float side = (p * 2 - 1) * (1 - 0.18f * q), off = MathF.Abs(side) * half;
            Vector3 yard = Along(side), at = yard - way * reach * q;
            float fold = Noise.Value(p * 7, q * 5, folds), mast = Geo.Lerp(root.Y, tip.Y, 0.88f - reach * q / length) + r * 1.2f;
            float draped = MathF.Max(0.02f + 0.16f * fold * fold, mast - off * (0.9f + 0.5f * fold));
            return (at with { Y = Geo.Lerp(yard.Y - thick * 0.5f, draped, Geo.Smooth(q * 3.5f)) }, Vector3.Zero);
        }, panels, per, rows, k => Pattern(k) == 1 ? Colors.Accent : Colors.Sail, detail.Level < 2 ? new Tatters(R, Colors, "wreck", true) : null);
    }

    /// <summary>Boards and casks on the sand around the wreck.</summary>
    private void Loose(MeshBuilder b, Detail detail)
    {
        var rng = Rng.For(R.Seed, "wreck loose");
        Vector3 Spot()
        {
            float angle = rng.Range(0, MathF.Tau), far = rng.Range(0.95f, 1.3f);
            return new Vector3(MathF.Cos(angle) * (R.Beam * 0.75f + 0.4f) * far, 0, MathF.Sin(angle) * R.Length * 0.5f * far);
        }
        int outside = 4 + Geo.Round(R.Length * 0.4f), inside = Bones ? 3 + Geo.Round(R.Length * 0.5f) : 0;
        for (int i = 0; i < outside + inside; i++)
        {
            var at = (i < outside ? Spot() : new Vector3(rng.Signed() * R.Beam * 0.3f, 0, rng.Signed() * R.Length * 0.33f)) with { Y = rng.Range(-0.02f, 0.03f) };
            float yaw = rng.Range(0, MathF.Tau), length = R.Length * rng.Range(0.05f, 0.15f) + 0.2f, width = Math.Clamp(R.Length * 0.013f, 0.08f, 0.2f) * rng.Range(0.8f, 1.4f), rise = rng.Signed() * 0.09f, roll = rng.Signed() * 0.25f;
            var ahead = Vector3.Normalize(new Vector3(MathF.Sin(yaw), rise, MathF.Cos(yaw)));
            b.With(rng.Index(4) switch { 0 => Colors.Hull, 1 => Colors.Deck, 2 => Colors.Trim, _ => Stain.Driftwood }, Atlas.Timber).Beam(at - ahead * length / 2, at + ahead * length / 2, width, 0.035f, Vector3.Normalize(new(roll, 1, 0)));
        }
        if (R.Length < 9) return;
        for (int i = rng.Index(4); i > 0; i--)
        {
            var at = Spot() with { Y = rng.Range(0.02f, 0.16f) };
            float yaw = rng.Range(0, MathF.Tau), size = rng.Range(0.8f, 1.1f);
            var ahead = Vector3.Normalize(new Vector3(MathF.Sin(yaw), rng.Signed() * 0.3f, MathF.Cos(yaw))) * 0.4f * size;
            float Round(float s) => (0.31f - 0.08f * s * s) * size;
            b.With(Colors.Deck * 0.7f, Atlas.Timber).Tube([.. new[] { -1, -0.4f, 0.4f, 1 }.Select(s => at + ahead * s)], k => Round(k is 0 or 3 ? 1 : 0.4f), detail.Close ? 10 : 6);
            if (detail.Close) foreach (float s in new[] { -0.75f, 0.75f }) b.With(Iron, Atlas.Metal).Tube([at + ahead * (s - 0.07f), at + ahead * (s + 0.07f)], _ => Round(s) + 0.022f, 10);
        }
    }
}
