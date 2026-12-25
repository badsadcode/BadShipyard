using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Logs side by side, beams tied across them and a floor of boards on top. Takes the place of the hull.</summary>
public sealed class RaftFeature : Feature
{
    /// <summary>Floor above the top of the logs.</summary>
    public const float FloorHigh = 0.13f;
    private const float Beam = 0.1f;

    private readonly record struct Log(float X, float Z0, float Z1, float Radius, float Bend, float Tone);
    private readonly record struct Board(float X0, float X1, float Z0, float Z1, float Tone);
    private readonly List<Log> _logs = [];
    private readonly List<Board> _boards = [];
    private readonly float[] _beams;
    private float Thick => R.Draft + R.Freeboard;
    private bool Bamboo => R.Cover == Cover.Bamboo;

    public RaftFeature(ShipDesign design) : base(design)
    {
        var rng = Rng.For(R.Seed, "raft");
        var (count, apart) = D.Logs;
        float half = R.Length / 2;
        for (int i = 0; i < count; i++)
            _logs.Add(new((i - (count - 1) / 2f) * apart, -half + rng.Value() * 0.06f * R.Length, half - rng.Value() * 0.08f * R.Length, MathF.Min(Thick / 2, apart * 0.52f) * rng.Range(0.93f, 1), rng.Signed() * apart * 0.06f, 1 + rng.Signed() * 0.13f));
        int beams = Math.Clamp(Geo.Round(R.Length / 1.5f), 3, 8);
        _beams = [.. Enumerable.Range(0, beams).Select(i => Geo.Lerp(D.Decks[0].Z0 + 0.12f, R.Length * (Bamboo ? 0.17f : 0.41f) - 0.12f, i / (beams - 1f)))];
        if (Bamboo) return;
        float wide = D.Decks[0].Half(0);
        int boards = Math.Max(5, Geo.Round(wide * 2 / 0.23f));
        for (int i = 0; i < boards; i++)
        {
            float x = -wide + i * wide * 2 / boards, gap = rng.Range(0.004f, 0.014f), tone = 1 + rng.Signed() * 0.09f;
            bool lost = rng.Chance(R.Wear * 0.12f);
            if (!lost || i < 2 || i > boards - 3) _boards.Add(new(x + gap / 2, x + wide * 2 / boards - gap / 2, D.Decks[0].Z0 - rng.Value() * 0.08f, D.Decks[0].Z1 + rng.Value() * 0.08f, tone));
        }
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        ship.Add("hull", "hull", "Raft", Vector3.Zero);
        float half = R.Beam / 2, deck = D.Decks[0].Half(0);
        solids.Box(new(-half, -R.Draft, -R.Length * 0.48f), new(half, R.Freeboard, R.Length * 0.47f));
        if (!Bamboo) foreach (int end in new[] { -1, 1 })
        {
            float z = end < 0 ? D.Decks[0].Z0 : D.Decks[0].Z1, y = D.Decks[0].Height(0);
            solids.Quad(new(-deck, R.Freeboard, z), new(deck, R.Freeboard, z), new(deck, y, z), new(-deck, y, z), new(0, 0, end));
        }
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        if (D.IsWreck) { Wrecked(parts.Hull, detail); return; }
        Logs(parts.Hull, detail, _ => true);
        Floor(parts.Hull, detail, _ => true, false);
    }

    private void Logs(MeshBuilder b, Detail detail, Func<Log, bool> which)
    {
        foreach (var log in _logs.Where(which)) Draw(b, detail, log);
    }

    private void Draw(MeshBuilder b, Detail detail, Log log)
    {
        if (Bamboo) { Pole(b, detail, log); return; }
        int sides = detail.Level switch { 0 => detail.Between(6, 12), 1 => 5, _ => 4 }, along = detail.Close ? 4 : 1;
        float y = R.Freeboard - log.Radius;
        // Trees taper, and none is quite straight.
        bool thinAhead = log.Tone > 1;
        Vector3 At(float s) => new(log.X + log.Bend * MathF.Sin(s * MathF.PI), y, Geo.Lerp(log.Z0, log.Z1, s));
        float Wide(float s) => log.Radius * Geo.Lerp(1, 0.86f, thinAhead ? s : 1 - s);
        var bark = Colors.Hull * log.Tone;
        b.With(D.IsWreck ? bark : D.Aged(bark, 0.1f), Atlas.Timber).Tube([.. Enumerable.Range(0, along + 1).Select(i => At(i / (float)along))], k => Wide(k / (float)along), sides, !detail.Close, !detail.Close);
        if (!detail.Close) return;
        // Sawn ends are pale, with a ring of bark around them.
        b.With(Colors.Deck * 1.05f * log.Tone, Atlas.Paint);
        foreach (int end in new[] { 0, 1 }) b.Tube([At(end) + new Vector3(0, 0, end == 0 ? 0.05f : -0.05f), At(end)], _ => Wide(end) * 0.995f, sides, false);
    }

    /// <summary>One pole of bamboo and another below it, with their knots. The bow bends up.</summary>
    private void Pole(MeshBuilder b, Detail detail, Log log)
    {
        float r = MathF.Min(Thick / 4, D.Logs.Apart * 0.52f), up = MathF.Min(0.55f, R.Length * 0.07f);
        int sides = detail.Level switch { 0 => detail.Between(4, 8), 1 => 4, _ => 3 }, along = detail.Level switch { 0 => detail.Between(4, 8), 1 => 4, _ => 3 };
        var color = Vector3.Lerp(Colors.Hull, new Vector3(0.52f, 0.54f, 0.32f), Geo.Clamp01((log.Tone - 0.95f) * 3.5f)) * log.Tone;
        Vector3 At(float s, int layer) => new(log.X + log.Bend * 0.6f * MathF.Sin(s * MathF.PI), R.Freeboard - r * (1 + layer * 2) + up * MathF.Pow(Geo.Clamp01((s - 0.68f) / 0.32f), 2), Geo.Lerp(log.Z0, log.Z1, s));
        for (int layer = 0; layer < (detail.Level > 1 ? 1 : 2); layer++)
        {
            float thick = detail.Level > 1 ? 1.6f : 1;
            // Straight up to the bend, then in short pieces.
            var path = Enumerable.Range(0, along + 1).Select(i => i == 0 ? 0 : Geo.Lerp(0.66f, 1, (i - 1) / (along - 1f))).Select(s => At(s, layer) - new Vector3(0, (thick - 1) * r, 0)).ToList();
            b.With(layer == 0 ? color : D.Aged(Colors.Below, 0), Atlas.Paint).Tube(path, _ => r * 0.98f * (thick > 1 ? 1.25f : 1), layer == 0 ? sides : 3, detail.Level < 2, detail.Level < 2);
        }
        if (!detail.Close || detail.Quality < 0.3f) return;
        // Every pole has its knots in other places.
        float gap = 0.62f / detail.Quality, first = (log.Tone * 37.7f) % 1 * gap;
        b.With(color * 0.62f, Atlas.Paint);
        for (float z = log.Z0 + 0.1f + first; z < log.Z1 - 0.1f; z += gap)
        {
            float s = (z - log.Z0) / (log.Z1 - log.Z0), half = 0.012f / (log.Z1 - log.Z0);
            b.Tube([At(s - half, 0), At(s + half, 0)], _ => r * 1.06f, sides, false, false);
        }
    }

    private void Floor(MeshBuilder b, Detail detail, Func<float, bool> x, bool torn)
    {
        var deck = D.Decks[0];
        float half = R.Beam / 2 - 0.02f, top = R.Freeboard + FloorHigh;
        if (detail.Level > 1 && Bamboo) return;
        if (detail.Level > 1 && !torn) { b.With(Colors.Deck, Atlas.Boards).Box(new(-deck.Half(0), R.Freeboard, deck.Z0), new(deck.Half(0), top, deck.Z1), false); return; }
        var rng = Rng.For(R.Seed, "raft floor");
        var (count, apart) = D.Logs;
        if (detail.Level < 2) foreach (float z in _beams)
        {
            // Where the raft is torn, its beams are too.
            float from = -half, to = half;
            while (from < to && !x(from)) from += 0.05f;
            while (to > from && !x(to)) to -= 0.05f;
            if (to - from < 0.4f) continue;
            b.With(Colors.Spar * 0.85f, Atlas.Timber).Tube([new(from, R.Freeboard + Beam * 0.42f, z), new(to, R.Freeboard + Beam * 0.42f, z)], _ => Bamboo ? Beam * 0.3f : Beam / 2, detail.Close ? Math.Clamp(detail.Round, 5, 8) : 4);
            if (!detail.Close || detail.Quality < 0.12f) continue;
            // Rope over the beam and around each log, where it can be seen past the floor.
            foreach (var log in _logs)
            {
                if (!x(log.X) || detail.Quality < 0.5f && MathF.Abs(log.X) < deck.Half(0) - apart) continue;
                float r = log.Radius;
                b.With(Palette.Hemp, Atlas.Rope);
                foreach (float skew in new[] { -0.07f, 0.07f })
                    b.Tube([new(log.X - r * 0.8f, R.Freeboard - r * 0.35f, z + skew), new(log.X - r * 0.3f, R.Freeboard + 0.02f, z + skew * 0.8f), new(log.X, R.Freeboard + Beam + 0.004f, z), new(log.X + r * 0.3f, R.Freeboard + 0.02f, z - skew * 0.8f), new(log.X + r * 0.8f, R.Freeboard - r * 0.35f, z - skew)], _ => 0.013f, 3, false, false);
            }
        }
        foreach (var board in _boards)
        {
            bool lost = rng.Chance(0.12f + 0.3f * R.Wear), snapped = rng.Chance(0.35f);
            float stop = rng.Range(0.35f, 0.8f), z1 = torn && snapped ? Geo.Lerp(board.Z0, board.Z1, stop) : board.Z1;
            if (torn && lost || !x(board.X0) || !x(board.X1)) continue;
            b.With(Colors.Deck * board.Tone, Atlas.Timber).Box(new(board.X0, top - 0.032f, board.Z0), new(board.X1, top, z1), detail.Close);
        }
    }

    // ---------------------------------------------------------------- washed ashore

    /// <summary>One raft on its side, two halves, or the logs alone.</summary>
    private void Wrecked(MeshBuilder b, Detail detail)
    {
        var rng = Rng.For(R.Seed, "wreck raft");
        ulong weed = rng.Next();
        b.Settle = (at, color) => WreckFeature.Settled(R, weed, at, color);
        float sunk = Thick * Geo.Lerp(0.12f, 0.6f, R.Buried);
        if (R.Wreck == Wreck.Skeleton)
        {
            var kept = _logs.Where(_ => !rng.Chance(0.3f * R.Wear)).ToList();
            for (int i = 0; i < kept.Count; i++)
            {
                var log = kept[i];
                float yaw = rng.Signed() * 17, pitch = rng.Signed() * 2.5f, x = log.X * 1.5f, z = rng.Signed() * R.Length * 0.13f, deep = rng.Range(0.8f, 1.2f);
                b.Transform = Matrix4x4.CreateTranslation(-log.X, log.Radius * 2 - R.Freeboard, 0) * Matrix4x4.CreateRotationX(Geo.Radians(pitch)) * Matrix4x4.CreateRotationY(Geo.Radians(yaw)) * Matrix4x4.CreateTranslation(x, -sunk * deep, z);
                Draw(b, detail, log);
            }
            b.Transform = Matrix4x4.Identity;
        }
        else
        {
            float cut = R.Wreck == Wreck.Broken ? (rng.Range(-0.18f, 0.18f) * R.Beam) : R.Beam;
            Group(x => x <= cut, rng.Range(4, 9), rng.Signed() * 6, new(R.Wreck == Wreck.Broken ? -R.Beam * 0.08f : 0, 0, 0));
            if (R.Wreck == Wreck.Broken) Group(x => x > cut, rng.Range(-4, 3), rng.Range(14, 30) * (rng.Chance(0.5f) ? 1 : -1), new(R.Beam * 0.38f, 0, rng.Signed() * R.Length * 0.12f));
        }
        if (detail.Level < 2)
        {
            int loose = 3 + Geo.Round(R.Length * 0.4f);
            for (int i = 0; i < loose; i++)
            {
                float angle = rng.Range(0, MathF.Tau), yaw = rng.Range(0, MathF.Tau), length = rng.Range(0.5f, 1.6f), rise = rng.Signed() * 0.07f;
                var at = new Vector3(MathF.Cos(angle) * (R.Beam * 0.8f + 0.5f), 0.01f, MathF.Sin(angle) * R.Length * 0.6f);
                var ahead = Vector3.Normalize(new Vector3(MathF.Sin(yaw), rise, MathF.Cos(yaw)));
                b.With(rng.Chance(0.5f) ? Colors.Deck : Colors.Spar, Atlas.Timber).Beam(at - ahead * length / 2, at + ahead * length / 2, 0.17f, 0.035f, Vector3.UnitY);
            }
        }
        b.DropBelow(-WreckFeature.Below);

        void Group(Func<float, bool> which, float lean, float yaw, Vector3 shift)
        {
            var logs = _logs.Where(l => which(l.X)).ToList();
            if (logs.Count == 0) return;
            float middle = logs.Average(l => l.X);
            var turned = Matrix4x4.CreateTranslation(-middle, R.Draft, 0) * Matrix4x4.CreateRotationZ(Geo.Radians(lean)) * Matrix4x4.CreateRotationY(Geo.Radians(yaw));
            float low = logs.Min(l => Vector3.Transform(new(l.X, -R.Draft, 0), turned).Y);
            b.Transform = turned * Matrix4x4.CreateTranslation(shift + new Vector3(middle, -low - sunk, 0));
            Logs(b, detail, l => which(l.X));
            Floor(b, detail, which, true);
            b.Transform = Matrix4x4.Identity;
        }
    }
}
