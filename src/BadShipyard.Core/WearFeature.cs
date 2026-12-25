using System.Numerics;

namespace BadShipyard.Core;

/// <summary>What hard use does to surfaces: paint peels off grey wood and dirt settles. At wear 0 everything stays as painted.</summary>
public sealed class Stain(float wear, ulong seed)
{
    public static readonly Vector3 Driftwood = Geo.Color("#8d8475"), Rust = Geo.Color("#7d4a2c");
    private readonly ulong _peel = Rng.For(seed, "peel").Next(), _dirt = Rng.For(seed, "dirt").Next();

    public Vector3 On(Vector3 at, Vector3 color)
    {
        if (wear <= 0) return color;
        // Patches run along the ship, as the planks do.
        float along = at.Z * 0.9f, across = at.Y * 3.1f + at.X * 1.7f;
        float bare = Geo.Smooth((Noise.Value(along, across, _peel) - Geo.Lerp(1.02f, 0.42f, wear)) / 0.22f);
        float dirt = Noise.Value(along * 1.9f, across * 0.8f, _dirt);
        color = Vector3.Lerp(color, Driftwood * (0.8f + 0.35f * dirt), bare * 0.85f);
        return color * (1 - 0.42f * wear * dirt);
    }

    /// <summary>The colours of a ship nobody has painted for years.</summary>
    public static Palette Faded(Palette p, float wear)
    {
        Vector3 Old(Vector3 c, float much = 0.38f) => Vector3.Lerp(c, Driftwood * (0.55f + 0.6f * (c.X * 0.35f + c.Y * 0.5f + c.Z * 0.15f)), much * wear);
        Vector3 Cloth(Vector3 c) => Vector3.Lerp(c, c * new Vector3(0.80f, 0.73f, 0.60f), wear);
        return wear <= 0 ? p : p with { Hull = Old(p.Hull), Below = Old(p.Below), Trim = Old(p.Trim), Deck = Old(p.Deck, 0.6f), Inside = Old(p.Inside, 0.6f), Spar = Old(p.Spar, 0.6f), Accent = Old(p.Accent, 0.3f), Second = Old(p.Second, 0.3f), Sail = Cloth(p.Sail) };
    }
}

/// <summary>Repairs and rips in one sail. Places are shares of the sail, so all levels of detail agree about them.</summary>
public sealed class Tatters
{
    private readonly record struct Patch(Vector2 Min, Vector2 Max, Vector3 Color);
    private readonly record struct Rip(Vector2 At, Vector2 Size);
    private readonly List<Patch> _patches = [];
    private readonly List<Rip> _rips = [];
    private readonly float _wear;
    private readonly bool _footAtEnd;
    private readonly ulong _edge;

    /// <param name="footAtEnd">Whether the lower edge is at q = 1 rather than 0.</param>
    public Tatters(ShipRecipe r, Palette colors, string sail, bool footAtEnd)
    {
        var rng = Rng.For(r.Seed, "tatters " + sail);
        (_wear, _footAtEnd, _edge) = (r.Wear, footAtEnd, rng.Next());
        Vector3[] cloths = [Palette.Hemp * 0.85f, colors.Sail * 0.62f, Vector3.Lerp(colors.Accent, Palette.Hemp, 0.45f), new(0.45f, 0.47f, 0.46f)];
        for (int i = 0; i < Geo.Round(r.Wear * 6); i++)
        {
            Vector2 at = new(rng.Range(0.08f, 0.78f), rng.Range(0.08f, 0.78f)), size = new(rng.Range(0.07f, 0.15f), rng.Range(0.08f, 0.17f));
            _patches.Add(new(at, at + size, cloths[rng.Index(cloths.Length)]));
        }
        for (int i = 0; i < Geo.Round((r.Wear - 0.35f) * 9); i++) _rips.Add(new(new(rng.Range(0.1f, 0.95f), rng.Range(0.1f, 0.9f)), new(rng.Range(0.02f, 0.055f), rng.Range(0.05f, 0.13f))));
    }

    public bool Torn(float p, float q)
    {
        if (_wear <= 0.3f) return false;
        float foot = _footAtEnd ? 1 - q : q, frayed = Noise.Value(p * 13, 0.5f, _edge) * (_wear - 0.3f) * 0.3f;
        return foot < frayed || _rips.Any(r => ((new Vector2(p, q) - r.At) / r.Size).LengthSquared() < 1);
    }

    /// <summary>The colour of a repair here, or null where the cloth is still the old one.</summary>
    public Vector3? Mended(float p, float q)
    {
        foreach (var c in _patches) if (p > c.Min.X && p < c.Max.X && q > c.Min.Y && q < c.Max.Y) return c.Color;
        return null;
    }
}

/// <summary>Odd boards nailed over the holes in hull and deck.</summary>
public sealed class WearFeature(ShipDesign design) : Feature(design)
{
    private const float Thick = 0.022f;

    public override void Build(PartMeshes parts, Detail detail)
    {
        if (detail.Level > 1) return;
        var rng = Rng.For(R.Seed, "repairs");
        int onHull = Geo.Round(R.Wear * (4 + R.Length)), onDeck = Geo.Round(R.Wear * (1 + R.Length * 0.4f));
        // Reeds are not mended with boards but tied anew.
        if (R.Hull != HullKind.Raft && R.Cover != Cover.Reeds) for (int i = 0; i < onHull; i++) HullBoard(parts.Hull, detail, rng);
        if (detail.Close && R.Cover is not (Cover.Reeds or Cover.Bamboo) && R.Layout != Layout.Covered && !Form.Bowl) for (int tries = onDeck * 8; tries > 0 && onDeck > 0; tries--) if (DeckBoard(parts.Hull, detail, rng)) onDeck--;
    }

    private Vector3 Odd(Rng rng) => rng.Index(5) switch
    {
        0 => Colors.Trim, 1 => Colors.Accent * 0.8f, 2 => Stain.Driftwood * 0.7f, 3 => Vector3.Lerp(Colors.Deck, Stain.Driftwood, 0.3f), _ => Stain.Driftwood * 1.15f,
    };

    private float BoardLength(Rng rng) => Math.Clamp(R.Length * 0.075f, 0.35f, 1.1f) * rng.Range(0.7f, 1.6f);
    private float BoardWidth(Rng rng) => Math.Clamp(R.Length * 0.013f, 0.08f, 0.16f) * rng.Range(0.8f, 1.3f);

    private void HullBoard(MeshBuilder b, Detail detail, Rng rng)
    {
        int side = rng.Chance(0.5f) ? 1 : -1;
        float t = rng.Range(0.12f, 0.88f), length = BoardLength(rng), width = BoardWidth(rng), tilt = rng.Signed() * 0.07f, high = rng.Value();
        var color = Odd(rng);
        // A skin is patched with skin, and a patch is not as long as a board.
        bool soft = R.Cover != Cover.Planks;
        if (soft) (length, width, color) = (length * 0.5f, width * 1.7f, Colors.Hull * (0.55f + 0.6f * MathF.Abs(tilt) / 0.07f));
        float z = Form.Point(t, 0.8f).Z, rail = Form.RailAt(z), top = D.Cabin is null ? rail - 0.09f - width : D.DeckY(z) - 0.14f - width, low = 0.04f + width / 2;
        if (top <= low) return;
        float y = Geo.Lerp(low, top, high);
        // Lapped planks stand out by up to three centimetres, and the board lies over them.
        float lift = soft ? 0.012f : Thick + (R.Clinker ? 0.03f : 0.004f);
        int pieces = detail.Close ? 3 : 1;
        var rings = new List<Vector3[]>();
        for (int i = 0; i <= pieces; i++)
        {
            float s = i / (float)pieces - 0.5f, at = z + s * length, middle = y + s * length * tilt;
            Vector3 Skin(float h) => new(Form.HalfBreadth(at, h), h, at);
            Vector3 p = Skin(middle - width / 2), q = Skin(middle + width / 2);
            float station = Form.StationAt(at, middle);
            var out_ = Form.Normal(station, Form.GirthAt(station, middle)) * lift;
            rings.Add([.. new[] { p, p + out_, q + out_, q }.Select(v => v with { X = v.X * side })]);
        }
        b.With(color, Atlas.Timber).Loft(rings, [true, true, true, false]);
        if (!detail.Close || detail.Quality < 0.25f || soft) return;
        b.With(Iron * 0.8f, Atlas.Metal);
        foreach (int end in new[] { 0, pieces })
            foreach (float up in new[] { 0.25f, 0.75f })
            {
                Vector3 inward = Vector3.Normalize(rings[end == 0 ? 1 : pieces - 1][1] - rings[end][1]), facing = rings[end][1] - rings[end][0], rise = Vector3.Normalize(rings[end][2] - rings[end][1]);
                Nail(b, Vector3.Lerp(rings[end][1], rings[end][2], up) + inward * 0.05f, inward, rise, facing);
            }
    }

    /// <returns>False if the place it was meant for has no room.</returns>
    private bool DeckBoard(MeshBuilder b, Detail detail, Rng rng)
    {
        var deck = D.Decks[rng.Index(D.Decks.Count)];
        float length = BoardLength(rng), width = BoardWidth(rng) * 1.15f, z = rng.Range(deck.Z0 + 0.2f, deck.Z1 - 0.2f), across = rng.Signed(), turn = rng.Signed() * 0.12f;
        // The deck is grey itself, so its repairs are fresh pale wood or old tarred boards.
        var color = rng.Chance(0.6f) ? Geo.Color("#d9b98a") : Stain.Driftwood * 0.45f;
        if (deck.Id == "sole" && !detail.Rooms) return true;
        Vector3 ahead = new(MathF.Sin(turn), 0, MathF.Cos(turn)), wide = new(ahead.Z, 0, -ahead.X);
        float z0 = z - length / 2, z1 = z + length / 2;
        if (z0 < deck.Z0 + 0.05f || z1 > deck.Z1 - 0.05f) return false;
        float room = MathF.Min(deck.Half(z0), deck.Half(z1)) - width / 2 - length * 0.07f - Form.Wall - 0.04f;
        if (room < 0) return false;
        float x = across * room, reach = width / 2 + length * 0.07f;
        if (deck.Openings.Any(o => x + reach > o.MinX - 0.06f && x - reach < o.MaxX + 0.06f && z1 > o.MinZ - 0.06f && z0 < o.MaxZ + 0.06f)) return false;
        Vector3[] Ring(float s)
        {
            var at = new Vector3(x, 0, z) + ahead * length * s;
            float y = deck.Height(at.Z);
            Vector3 p = at - wide * width / 2, q = at + wide * width / 2;
            return [p with { Y = y - 0.01f }, q with { Y = y - 0.01f }, q with { Y = y + Thick }, p with { Y = y + Thick }];
        }
        Vector3[] first = Ring(-0.5f), last = Ring(0.5f);
        b.With(color, Atlas.Timber).Loft([first, last], [false, true, true, true]);
        if (detail.Quality < 0.25f) return true;
        b.With(Iron * 0.8f, Atlas.Metal);
        foreach (var (ring, inward) in new[] { (first, ahead), (last, -ahead) })
            foreach (float s in new[] { 0.25f, 0.75f }) Nail(b, Vector3.Lerp(ring[2], ring[3], s) + inward * 0.05f, inward, wide, Vector3.UnitY);
        return true;
    }

    private static void Nail(MeshBuilder b, Vector3 at, Vector3 along, Vector3 across, Vector3 facing)
    {
        const float half = 0.009f;
        at += Vector3.Normalize(facing) * 0.003f;
        b.Quad(at - (along + across) * half, at + (along - across) * half, at + (along + across) * half, at - (along - across) * half, facing);
    }
}
