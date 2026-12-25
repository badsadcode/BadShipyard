using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Oars with their rowlocks and seats, and shields along the rail.</summary>
public sealed class OarFeature : Feature
{
    private readonly record struct Station(int Index, float Seat, float Lock);

    /// <summary>What rowers leave free at the bow for a gun.</summary>
    internal const float GunRoom = 4.6f;
    private const float Spacing = 0.96f;
    private readonly List<Station> _stations = [];
    private readonly bool _chests, _paddles;

    public OarFeature(ShipDesign design) : base(design)
    {
        var benches = DeckFeature.Thwarts(design);
        _paddles = R.Paddles && benches.Count > 0;
        if (_paddles) _stations.AddRange(benches.OrderBy(t => MathF.Abs(t.Z - design.MidZ)).Take(R.OarPairs).OrderBy(t => t.Z).Select((t, i) => new Station(i + 1, t.Z, t.Z + 0.3f)));
        else if (benches.Count > 0)
        {
            // From the middle outwards; the last bench aft is for a passenger.
            var rowing = benches.Skip(benches.Count > 1 ? 1 : 0).OrderBy(t => MathF.Abs(t.Z - design.MidZ)).Take(R.OarPairs).OrderBy(t => t.Z).ToList();
            _stations.AddRange(rowing.Select((t, i) => new Station(i + 1, t.Z, t.Z - 0.3f)));
        }
        else
        {
            _chests = true;
            var deck = design.Decks[0];
            // With a gun the rowers sit further aft, so that the foredeck is free for it and its crew.
            float aft = deck.Z0 + 1.5f, room = deck.Z1 - (R.Guns > 0 ? GunRoom : 0.45f) - aft;
            int pairs = Math.Min(R.OarPairs, Math.Max(0, (int)(room / Spacing) + 1));
            float first = aft + (room - (pairs - 1) * Spacing) / 2;
            for (int i = 0; i < pairs; i++) _stations.Add(new Station(i + 1, first + i * Spacing, first + i * Spacing - 0.36f));
        }
        if (_stations.Count < R.OarPairs) design.Notes.Add(_paddles ? $"There are benches for {_stations.Count} people with paddles, not {R.OarPairs}." : $"There is room for {_stations.Count} pairs of oars, not {R.OarPairs}.");
    }

    /// <summary>Oars come in pairs, paddles on one side after the other.</summary>
    private IEnumerable<Station> At(int side) => _stations.Where(s => !_paddles || s.Index % 2 == 1 == side > 0);

    private static string Name(int side) => side > 0 ? "port" : "starboard";

    /// <summary>Where the oar turns: on the rail.</summary>
    private Vector3 Lock(Station s, int side)
    {
        float rail = Form.RailAt(s.Lock);
        return new(side * (Form.HalfBreadth(s.Lock, rail) - Form.Wall / 2), rail + (_paddles ? 0.045f : _chests ? 0.09f : 0.07f), s.Lock);
    }

    private (float Out, float In, float Lifted, float Dip) Oar(Vector3 pivot)
    {
        // At rest a paddle lies across the boat; in the water it is held steeply.
        if (_paddles) return (0.95f, Math.Clamp(MathF.Abs(pivot.X) * 2 - 0.02f, 0.45f, 0.85f), 0, 58);
        float reach = Math.Clamp((pivot.Y + 0.1f) / MathF.Sin(Geo.Radians(17)), 1.55f, 5), inboard = MathF.Min(reach * 0.36f, MathF.Abs(pivot.X) - 0.06f);
        float Down(float tip) => MathF.Asin(Math.Clamp((pivot.Y - tip) / reach, -1, 1)) * 180 / MathF.PI;
        return (reach, inboard, Down(0.16f), Down(-0.13f));
    }

    private float SeatHeight(float floor) => floor + 0.34f;
    private float ChestX(float z, float floor) => MathF.Max(0.45f, Form.Inside(z, floor) - 0.42f);

    public override void Describe(ShipStructure ship, Solids solids)
    {
        foreach (int side in new[] { 1, -1 })
        {
            var tracks = new List<Track>();
            foreach (var s in At(side))
            {
                var pivot = Lock(s, side);
                var (reach, inboard, rest, dip) = Oar(pivot);
                var outward = side > 0 ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
                string id = $"oar_{Name(side)}_{s.Index}";
                float floor = D.FloorAt(s.Seat), x = _chests ? ChestX(s.Seat, floor) * side : 0;
                var use = new Interaction(_chests ? new(MathF.Max(0, MathF.Abs(x) - 0.5f) * side, floor, s.Seat) : new(0, floor, s.Seat - 0.42f), new(x, SeatHeight(floor), s.Seat), "Row");
                ship.Add(id, "oar", _paddles ? $"Paddle {s.Index}" : $"Oar {s.Index}, {Name(side)}", pivot, outward * Geo.Turn(Vector3.UnitZ, -rest), use: use);
                tracks.Add(ShipStructure.Sampled(id, TrackPath.Rotation, 16, t =>
                {
                    var (sweep, down) = Stroke(t);
                    var q = _paddles ? Geo.Turn(Vector3.UnitX, -sweep * 0.9f) * outward * Geo.Turn(Vector3.UnitZ, -Geo.Lerp(rest, dip, down)) : outward * Geo.Turn(Vector3.UnitY, -side * sweep) * Geo.Turn(Vector3.UnitZ, -Geo.Lerp(rest, dip, down));
                    return new Vector4(q.X, q.Y, q.Z, q.W);
                }));
                if (!_chests) continue;
                ship.Add($"seat_{Name(side)}_{s.Index}", "seat", $"Rower's chest {s.Index}, {Name(side)}", new Vector3(x, SeatHeight(floor), s.Seat), use: use with { Verb = "Sit" });
                string prop = $"prop_chest_{Name(side)}_{s.Index}";
                ship.BelongsTo(prop);
                // Rowers look aft, and so does the front of the chest.
                ship.AddProp(prop, "chest", $"Rower's chest {s.Index}, {Name(side)}", new(x, floor, s.Seat), Geo.Turn(Vector3.UnitY, 180), new(0.62f, SeatHeight(0), 0.36f), Mount.Floor, Rng.For(R.Seed, prop).Next(), ["wood", "seat"], null, new PropUse("sit", new(0, SeatHeight(0), 0), Vector3.UnitZ));
                Vector3 low = new(x - 0.3f, floor, s.Seat - 0.17f), high = new(x + 0.3f, SeatHeight(floor), s.Seat + 0.17f);
                solids.Loose(low, high, (prop, low, high));
            }
            if (tracks.Count > 0) ship.Controls.Add(new Control($"row_{Name(side)}", tracks[0].Part, $"{(_paddles ? "Paddles" : "Oars")}, {Name(side)}", "cycle", Vector3.UnitY, 0, 1, 0, "strokes", _chests ? 2.6f : 2, true, tracks));
        }
        if (!R.Shields) return;
        foreach (var s in Shields())
        {
            // It hangs against the side, and its front looks outward.
            var x = Vector3.Cross(s.Up, s.Normal);
            var turn = Quaternion.CreateFromRotationMatrix(new(x.X, x.Y, x.Z, 0, s.Up.X, s.Up.Y, s.Up.Z, 0, s.Normal.X, s.Normal.Y, s.Normal.Z, 0, 0, 0, 0, 1));
            ship.AddProp(s.Prop, "shield", $"Shield {s.Index + 1}, {Name(s.Side)}", s.Middle - s.Normal * 0.012f, turn, new(ShieldRadius * 2, ShieldRadius * 2, 0.14f), Mount.Wall, Rng.For(R.Seed, s.Prop).Next(), ["wood"]);
        }
    }

    /// <summary>One stroke from the resting pose and back to it: reach forward, dip, pull, lift.</summary>
    /// <returns>Degrees towards the bow, and how deep the blade is from 0 to 1.</returns>
    private static (float Sweep, float Down) Stroke(float t)
    {
        const float reach = 33, finish = -27;
        float sweep = t < 0.22f ? Geo.Lerp(0, reach, Geo.Smooth(t / 0.22f)) : t < 0.70f ? Geo.Lerp(reach, finish, Geo.Smooth((t - 0.22f) / 0.48f)) : Geo.Lerp(finish, 0, Geo.Smooth((t - 0.70f) / 0.3f));
        float down = t < 0.19f ? 0 : t < 0.30f ? Geo.Smooth((t - 0.19f) / 0.11f) : t < 0.64f ? 1 : t < 0.74f ? 1 - Geo.Smooth((t - 0.64f) / 0.1f) : 0;
        return (sweep, down);
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        foreach (int side in new[] { 1, -1 })
            foreach (var s in At(side))
            {
                var pivot = Lock(s, side);
                var (reach, inboard, _, _) = Oar(pivot);
                var oar = parts[$"oar_{Name(side)}_{s.Index}"];
                float r = 0.016f + reach * 0.003f, blade = reach * (_paddles ? 0.42f : 0.24f);
                oar.With(Colors.Spar, Atlas.Timber);
                if (detail.Level < 2)
                {
                    oar.Tube([new(-inboard, 0, 0), new(-inboard + 0.13f, 0, 0), new(-inboard + 0.16f, 0, 0), new(reach - blade, 0, 0)], k => k < 2 ? r * 0.7f : k == 2 ? r * 1.15f : r * 0.8f, detail.Close ? Math.Clamp(detail.Round - 2, 4, 6) : 3);
                    oar.With(Colors.Decorated || R.Cover != Cover.Planks ? Colors.Spar * 0.94f : Colors.Accent, Atlas.Paint);
                    oar.Loft([Blade(reach - blade - 0.02f, r * 0.8f, r * 0.8f), Blade(reach - blade * 0.7f, (_paddles ? 0.085f : 0.055f) + reach * 0.008f, 0.014f), Blade(reach, (_paddles ? 0.07f : 0.06f) + reach * 0.01f, 0.008f)]);
                }
                else oar.Beam(new(-inboard, 0, 0), new(reach, 0, 0), r * 1.6f, r * 2.6f, Vector3.UnitY, false);

                if (detail.Level > 1 || _paddles) continue;
                b.With(Colors.Trim, Atlas.Timber);
                if (detail.Close)
                {
                    float back = pivot.Z - 0.06f, high = pivot.Y + 0.05f, low = Form.RailAt(pivot.Z);
                    b.Box(new(pivot.X - 0.022f, low, back - 0.02f), new(pivot.X + 0.022f, high, back + 0.012f), false);
                    b.Box(new(pivot.X - 0.022f, low, back + 0.105f), new(pivot.X + 0.022f, high, back + 0.137f), false);
                }
                if (!_chests) continue;
                float floor = D.FloorAt(s.Seat), x = ChestX(s.Seat, floor) * side;
                var tone = Rng.For(R.Seed, $"chest {side} {s.Index}");
                b.With(Vector3.Lerp(Colors.Trim, Colors.Deck, tone.Range(0.15f, 0.6f)), Atlas.Timber);
                b.Begin($"prop_chest_{Name(side)}_{s.Index}");
                b.Box(new(x - 0.29f, floor, s.Seat - 0.16f), new(x + 0.29f, SeatHeight(floor) - 0.04f, s.Seat + 0.16f), false, !detail.Close);
                if (detail.Close) b.Box(new(x - 0.31f, SeatHeight(floor) - 0.05f, s.Seat - 0.18f), new(x + 0.31f, SeatHeight(floor), s.Seat + 0.18f), false);
                b.End();
            }
        if (R.Shields) BuildShields(b, detail);

        static Vector3[] Blade(float x, float high, float thick) => [new(x, -high, -thick), new(x, high, -thick), new(x, high, thick), new(x, -high, thick)];
    }

    private const float ShieldRadius = 0.4f;
    private readonly record struct Shield(string Prop, int Side, int Index, Vector3 Middle, Vector3 Normal, Vector3 Along, Vector3 Up);

    private IEnumerable<Shield> Shields()
    {
        // Between the oars, or evenly along the side.
        var places = _stations.Count > 1 ? _stations.Select(s => s.Lock + Spacing / 2).Prepend(_stations[0].Lock - Spacing / 2).ToList()
            : [.. Enumerable.Range(0, Math.Max(0, (int)((D.Decks[0].Z1 - D.Decks[0].Z0 - 1) / Spacing))).Select(i => D.Decks[0].Z0 + 1 + i * Spacing)];
        var lost = Rng.For(R.Seed, "lost shields");
        foreach (int side in new[] { 1, -1 })
            for (int k = 0; k < places.Count; k++)
            {
                if (lost.Chance(R.Wear * 0.55f)) continue;
                float z = places[k], rail = Form.RailAt(z), y = rail - 0.14f, t = Form.StationAt(z, y);
                var normal = Form.Normal(t, Form.GirthAt(t, y));
                normal = Vector3.Normalize(normal with { X = normal.X * side });
                // The rim rests against the edge of the rail.
                var middle = new Vector3(side * (Form.HalfBreadth(z, rail) + 0.085f), y, z);
                var along = Vector3.Normalize(Vector3.UnitZ - normal * normal.Z);
                var up = Vector3.Normalize(Vector3.Cross(along, normal));
                if (up.Y < 0) up = -up;
                yield return new($"prop_shield_{Name(side)}_{k + 1}", side, k, middle, normal, along, up);
            }
    }

    private void BuildShields(MeshBuilder b, Detail detail)
    {
        int style = Rng.For(R.Seed, "shields").Index(3), sectors = detail.Level switch { 0 => detail.Between(8, 12), 1 => 8, _ => 4 };
        sectors -= sectors % 4;
        foreach (var (prop, _, k, middle, normal, along, up) in Shields())
        {
            b.Begin(prop);
            Vector3 one = k % 2 == 0 ? Colors.Accent : Colors.Second, two = k % 2 == 0 ? Colors.Second : style == 1 ? Colors.Accent : Colors.Trim;
            Vector3 Rim(int i) { float a = MathF.Tau * (i + 0.5f) / sectors; return middle + (along * MathF.Cos(a) + up * MathF.Sin(a)) * ShieldRadius; }
            b.Band = Atlas.Boards;
            var face = middle + normal * 0.05f;
            for (int i = 0; i < sectors; i++)
            {
                bool first = style switch { 0 => i * 4 / sectors % 2 == 0, 1 => i * 2 / sectors == 0, _ => true };
                b.Color = first ? one : two;
                Vector3 p = Rim(i), q = Rim(i + 1);
                Vector2 Uv(Vector3 v) => Atlas.Boards.Uv(Vector3.Dot(v - middle, up) + k * 0.7f, 0.5f + Vector3.Dot(v - middle, along) / (ShieldRadius * 2) * 0.6f);
                b.Face([face, p, q], [Uv(face), Uv(p), Uv(q)], normal);
                b.Color = Colors.Inside * 0.8f;
                b.Face([middle - normal * 0.012f, p, q], [Uv(face), Uv(p), Uv(q)], -normal);
            }
            if (detail.Level < 2) b.With(Iron * 1.35f, Atlas.Metal).Tube([middle + normal * 0.03f, middle + normal * 0.085f, middle + normal * 0.125f], n => n == 2 ? 0.02f : n == 1 ? 0.07f : 0.085f, detail.Close ? 6 : 4, false);
        }
        b.End();
    }
}
