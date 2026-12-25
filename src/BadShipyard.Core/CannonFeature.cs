using System.Numerics;

namespace BadShipyard.Core;

/// <summary>
/// Guns on slides that turn on a pivot in the middle of the deck and fire over the rail, so the hull needs no ports.
/// Each looks for a place with a wide view, room for the crew, and room to load. Comes after everything that is fixed to the deck.
/// Guns behind ports are something else: <see cref="BroadsideFeature"/>.
/// </summary>
public sealed class CannonFeature(ShipDesign design) : Feature(design)
{
    /// <summary>The same on every ship, so that one set of animations fits all: height of the barrel above the deck, its length without the knob, and how far it runs back.</summary>
    public const float Axis = 1.0f, Length = 1.35f, Recoil = 0.42f;
    /// <summary>From the middle of the feet to the muzzle of a gun that is run in.</summary>
    public const float Loading = 1.5f;
    private const float Muzzle = 0.8f, RunOut = 0.28f, SlideAft = -0.86f, SlideFore = 0.64f, SlideHalf = 0.24f, SlideTop = 0.28f, Beside = 0.62f, Vent = -0.41f;
    private const int Step = 5;
    /// <summary>Behind the pivot, for whoever pushes the gun out again.</summary>
    public const float Pushing = 1.2f;

    /// <param name="Heading">Where it points at rest, in degrees from the bow towards port.</param>
    /// <param name="Min">How far it turns from there, positive to starboard.</param>
    /// <param name="Load">The turn at which it is loaded.</param>
    private readonly record struct Gun(Vector3 At, float Heading, float Min, float Max, float Load, Vector3 Loader, Vector3 Aimer, Vector3 Firer, Vector3? Runner);
    private readonly List<Gun> _guns = [];

    private static Vector3 Way(float degrees) => new(MathF.Sin(Geo.Radians(degrees)), 0, MathF.Cos(Geo.Radians(degrees)));

    public override void Describe(ShipStructure ship, Solids solids)
    {
        var masts = RigFeature.All(D).Select(r => r.Pole).ToList();
        // Cleats are for the harbour, where nobody fires.
        var stands = ship.Parts.Where(p => p.Use is not null && p.Type is not ("mooring" or "boarding")).Select(p => p.Use!.Stand).ToList();
        var helmsmen = ship.Parts.Where(p => p.Use is not null && (p.Type is "helm" or "tiller" || p.Id == "sweep")).Select(p => p.Use!.Stand).ToList();
        var pose = new Pose(ship);
        // What moves on deck is not among the solids.
        var moving = ship.Parts.Where(p => p.Box is not null).Select(p => Bounds(p.Box!.Value, pose[p.Id])).ToList();
        float sprit = RigFeature.All(D).Any(r => r is HeadsailRig { HasBowsprit: true }) ? 0.45f : 0;
        for (int n = 1; n <= R.Guns; n++)
        {
            Gun? best = null;
            float most = 0;
            foreach (var deck in D.Decks.Where(k => k.Id is not ("sole" or "cockpit")))
                for (float z = deck.Z0 + 0.9f; z < deck.Z1 - 0.7f; z += 0.1f)
                {
                    var (gun, good) = Try(deck, z);
                    if (gun is not null && good > most) (best, most) = (gun, good);
                }
            if (best is not { } found)
            {
                D.Notes.Add(n == 1 ? "No cannon: there is no free place on deck from where it can fire over the rail and be loaded." : $"There is room for {n - 1} of {R.Guns} cannons.");
                break;
            }
            _guns.Add(found);
            Add(ship, solids, found, n);
        }

        (Gun?, float) Try(DeckArea deck, float z)
        {
            float y = deck.Height(z);
            var at = new Vector3(0, y, z);
            if (MathF.Abs(deck.Height(MathF.Min(z + 0.9f, deck.Z1)) - deck.Height(MathF.Max(z - 0.9f, deck.Z0))) > 0.2f) return default;
            if (_guns.Any(g => MathF.Abs(g.At.Z - z) < 2.4f) || stands.Any(s => MathF.Abs(s.Y - y) < 1 && Vector2.Distance(new(s.X, s.Z), new(0, z)) < 1.1f)) return default;
            // The longest arc without a gap, looked for twice around because it may pass the stern.
            int all = 360 / Step, start = 0, longest = 0;
            var free = Enumerable.Range(0, all).Select(i => Turns(deck, at, i * Step)).ToArray();
            for (int i = 0, run = 0; i < all * 2; i++) { run = free[i % all] ? run + 1 : 0; if (run > longest && run <= all) (longest, start) = (run, i - run + 1); }
            float from = start * Step, wide = (longest - 1) * Step;
            if (wide < 40) return default;
            bool round = longest >= all;
            // Over the nearer end of the ship if it can, else to a side.
            float heading = float.NaN;
            foreach (float wish in z >= 0 ? new[] { 0f, 90, 270, 180 } : [180, 90, 270, 0])
                if (round || new[] { wish, wish + 360, wish + 720 }.Any(w => w >= from + 8 && w <= from + wide - 8)) { heading = wish; break; }
            if (float.IsNaN(heading)) heading = (from + wide / 2) % 360;
            float lead = ((heading - from) % 360 + 360) % 360, min = round ? -180 : lead - wide, max = round ? 180 : lead;
            Vector3 port = Way(heading + 90), aft = -Way(heading) * (-Vent - RunOut);
            if (Stand(at + port * Beside + aft) is not { } aimer || Stand(at - port * Beside + aft) is not { } firer) return default;
            foreach (float turn in Enumerable.Range(0, 37).SelectMany(i => new[] { i * 5f, i * -5f }).Where(t => t >= min && t <= max))
                if (Stand(at + Way(heading - turn) * (RunOut + Muzzle - Recoil + Loading)) is { } loader)
                    return (new Gun(at, heading, min, max, turn, loader, aimer, firer, Stand(at - Way(heading) * Pushing)), MathF.Min(wide, 240) + 300 * z / R.Length);
            return default;
        }

        // Whether the slide fits at this angle and the shot leaves the ship over the rail.
        bool Turns(DeckArea deck, Vector3 at, float angle)
        {
            Vector3 way = Way(angle), across = Way(angle + 90) * SlideHalf;
            foreach (float s in new[] { SlideAft - 0.04f, SlideAft / 2, SlideFore / 2, SlideFore + 0.04f })
                foreach (int side in new[] { -1, 1 })
                    if (!Free(deck, at + way * s + across * side, 0.03f, 0.75f)) return false;
            for (float s = 0.3f; s < R.Length; s += 0.12f)
            {
                var p = at + way * s;
                if (helmsmen.Any(h => Vector2.Distance(new(p.X, p.Z), new(h.X, h.Z)) < 0.35f)) return false;
                if (p.Z > 0.36f * R.Length && MathF.Abs(p.X) < sprit) return false;
                if (masts.Any(m => Vector2.Distance(new(p.X, p.Z), new(0, m.Z)) < m.Radius + 0.25f)) return false;
                bool outside = p.Z > Form.StemZ(at.Y + Axis) || p.Z < Form.SternZ(at.Y + Axis) || MathF.Abs(p.X) > Form.HalfBreadth(p.Z, Form.RailAt(p.Z)) + 0.05f;
                if (!outside && Form.RailAt(p.Z) > at.Y + Axis - 0.06f && MathF.Abs(p.X) > Form.HalfBreadth(p.Z, Form.RailAt(p.Z)) - 0.25f) return false;
                if (D.Cabin is { } c && p.Z > c.Aft && p.Z < c.Front && MathF.Abs(p.X) < c.Half && c.RoofTop > at.Y + Axis - 0.2f) return false;
                if (outside) break;
            }
            return true;
        }

        Vector3? Stand(Vector3 p)
        {
            if (helmsmen.Any(h => MathF.Abs(h.X - p.X) < 0.55f && p.Z < h.Z + 0.55f && h.Z < 0)) return null;
            var deck = D.Decks.FirstOrDefault(k => k.Id is not ("sole" or "cockpit") && p.Z >= k.Z0 && p.Z <= k.Z1);
            return deck is not null && Free(deck, p, ShipDesign.PersonRadius + 0.03f, ShipDesign.PersonHeight) ? p with { Y = deck.Height(p.Z) } : null;
        }

        bool Free(DeckArea deck, Vector3 p, float room, float high)
        {
            float y = deck.Height(p.Z);
            foreach (float z in new[] { p.Z - room, p.Z, p.Z + room })
            {
                if (z < deck.Z0 || z > deck.Z1 || MathF.Abs(p.X) + room > MathF.Min(deck.Half(z), MathF.Min(Form.Inside(z, y), Form.Inside(z, y + 0.3f)))) return false;
                if (deck.Openings.Any(o => z > o.MinZ && z < o.MaxZ && MathF.Abs(p.X) - room < o.MaxX)) return false;
            }
            if (masts.Any(m => Vector2.Distance(new(p.X, p.Z), new(0, m.Z)) < m.Radius + room + 0.13f)) return false;
            Vector3 min = new(p.X - room, y + 0.06f, p.Z - room), max = new(p.X + room, y + high, p.Z + room);
            return !solids.Occupied(min, max) && !moving.Any(b => b.Min.X < max.X && b.Max.X > min.X && b.Min.Y < max.Y && b.Max.Y > min.Y && b.Min.Z < max.Z && b.Max.Z > min.Z);
        }
    }

    private static (Vector3 Min, Vector3 Max) Bounds((Vector3 Min, Vector3 Max) box, Matrix4x4 at)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var p = Vector3.Transform(new((i & 1) == 0 ? box.Min.X : box.Max.X, (i & 2) == 0 ? box.Min.Y : box.Max.Y, (i & 4) == 0 ? box.Min.Z : box.Max.Z), at);
            (min, max) = (Vector3.Min(min, p), Vector3.Max(max, p));
        }
        return (min, max);
    }

    private void Add(ShipStructure ship, Solids solids, Gun gun, int number)
    {
        string id = $"cannon_{number}", name = R.Guns == 1 ? "Cannon" : $"Cannon {number}";
        // Only what is solid at every angle; the rest turns.
        solids.Box(gun.At - new Vector3(0.24f, 0.02f, 0.24f), gun.At + new Vector3(0.24f, 0.8f, 0.24f));
        solids.Reserve(gun.At - new Vector3(0.95f, 0, 0.95f), gun.At + new Vector3(0.95f, 1.8f, 0.95f));
        foreach (var p in new[] { gun.Aimer, gun.Firer, gun.Loader, gun.Runner ?? gun.Aimer }) solids.Reserve(p - new Vector3(0.28f, 0, 0.28f), p + new Vector3(0.28f, 1.8f, 0.28f));

        var home = Geo.Turn(Vector3.UnitY, gun.Heading);
        Vector3 ahead = Way(gun.Heading), up = Vector3.UnitY;
        ship.Add(id, "cannon", name, gun.At, home, use: new Interaction(gun.Aimer, gun.At + ahead * 0.2f + up * Axis, "Aim"), box: (new(-SlideHalf, 0.1f, SlideAft), new(SlideHalf, SlideTop, SlideFore)));
        ship.Add(id + "_carriage", "carriage", name + " carriage", new(0, SlideTop, RunOut), Quaternion.Identity, id, box: (new(-0.22f, 0, -0.5f), new(0.22f, 0.5f, 0.32f)));
        ship.Add(id + "_barrel", "gun", name + " barrel", new(0, Axis - SlideTop, 0), Quaternion.Identity, id + "_carriage", box: (new(-0.13f, -0.13f, Muzzle - Length - 0.09f), new(0.13f, 0.13f, Muzzle)));
        ship.Add(id + "_muzzle", "muzzle", name + " muzzle", new(0, 0, Muzzle), Quaternion.Identity, id + "_barrel");
        ship.Add(id + "_vent", "vent", name + " vent", new(0, 0.13f, Vent), Quaternion.Identity, id + "_barrel");

        Station("fire", "Fire", gun.Firer, gun.At - ahead * (-Vent - RunOut) + up * (Axis + 0.13f), 0, null);
        var loading = Way(gun.Heading - gun.Load);
        Station("load", "Load", gun.Loader, gun.At + loading * (RunOut + Muzzle - Recoil) + up * Axis, gun.Load, new Dictionary<string, float> { [id + "_turn"] = gun.Load, [id + "_raise"] = 0, [id + "_recoil"] = Recoil });

        // Where the gun is after a shot; from there it is pushed out.
        if (gun.Runner is { } runner) Station("run", "Run out", runner, gun.At + up * 0.7f, 0, new Dictionary<string, float> { [id + "_turn"] = 0, [id + "_recoil"] = Recoil });

        ship.Turns(id + "_turn", id, "Turn " + name.ToLowerInvariant(), -up, gun.Min, gun.Max, 0, MathF.Max(2, (gun.Max - gun.Min) / 45));
        ship.Turns(id + "_raise", id + "_barrel", "Raise " + name.ToLowerInvariant(), -Vector3.UnitX, -5, 15, 0, 2);
        ship.UsedAt(id);
        ship.Slides(id + "_recoil", id + "_carriage", name + " recoil", -Vector3.UnitZ, 0, Recoil, 0, 0.16f);
        ship.UsedAt(id + "_fire");

        // A place that goes round with the gun; the stand is where it is when the gun is turned to be used from there.
        void Station(string what, string verb, Vector3 stand, Vector3 look, float turn, IReadOnlyDictionary<string, float>? when)
        {
            var use = new Interaction(stand, look, verb) { When = when };
            var back = Quaternion.Inverse(Geo.Turn(up, gun.Heading - turn));
            var facing = Vector3.Transform(use.Facing, back);
            ship.Add($"{id}_{what}", "station", $"{name}: {verb.ToLowerInvariant()}", Vector3.Transform(stand - gun.At, back), Geo.Turn(up, MathF.Atan2(facing.X, facing.Z) * 180 / MathF.PI), id, use: use);
        }
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        for (int n = 0; n < _guns.Count; n++)
        {
            string id = $"cannon_{n + 1}";
            var at = _guns[n].At;
            int round = detail.Level == 0 ? detail.Between(7, 14) : detail.Level == 1 ? 6 : 4;
            Slide(parts, detail, id, at);
            Carriage(parts[id + "_carriage"], detail);
            Barrel(parts[id + "_barrel"], detail, round);
        }
    }

    private void Slide(PartMeshes parts, Detail detail, string id, Vector3 at)
    {
        var b = parts[id].With(Colors.Trim, Atlas.Timber);
        foreach (int side in new[] { -1, 1 }) b.Beam(new(side * 0.17f, 0.2f, SlideAft), new(side * 0.17f, 0.2f, SlideFore), 0.11f, 0.16f, Vector3.UnitY);
        if (detail.Level > 1) return;
        foreach (float z in new[] { SlideAft + 0.07f, SlideFore - 0.07f }) b.Box(new(-0.12f, 0.13f, z - 0.06f), new(0.12f, 0.25f, z + 0.06f));
        b.Box(new(-0.12f, 0.12f, -0.12f), new(0.12f, 0.24f, 0.12f));
        // The pivot, which stays with the ship.
        parts.Hull.With(Iron, Atlas.Metal).Tube([at - new Vector3(0, 0.03f, 0), at + new Vector3(0, 0.13f, 0)], _ => 0.1f, detail.Close ? 8 : 5, false, false);
        if (!detail.Close) return;
        b.With(Iron, Atlas.Metal);
        foreach (float z in new[] { SlideAft + 0.12f, SlideFore - 0.1f }) foreach (int side in new[] { -1, 1 }) b.Tube([new(side * 0.13f, 0.075f, z), new(side * 0.21f, 0.075f, z)], _ => 0.075f, 8);
        foreach (int side in new[] { -1, 1 }) foreach (float z in new[] { SlideAft, SlideFore }) b.Box(new(side * 0.17f - 0.06f, 0.115f, z - 0.012f), new(side * 0.17f + 0.06f, 0.285f, z + 0.012f));
    }

    private void Carriage(MeshBuilder b, Detail detail)
    {
        b.With(Colors.Accent * 0.8f, Atlas.Timber);
        // Two cheeks with steps behind the trunnions.
        Vector2[] cheek = detail.Level > 1 ? [new(-0.48f, 0.02f), new(0.28f, 0.02f), new(0.28f, 0.72f), new(-0.1f, 0.72f)]
            : [new(-0.48f, 0.02f), new(0.28f, 0.02f), new(0.28f, 0.6f), new(0.14f, 0.74f), new(-0.1f, 0.74f), new(-0.1f, 0.56f), new(-0.23f, 0.56f), new(-0.23f, 0.38f), new(-0.36f, 0.38f), new(-0.36f, 0.2f), new(-0.48f, 0.2f)];
        foreach (int side in new[] { -1, 1 }) Cheek(b, cheek, side * 0.17f, 0.07f, detail.Level > 1);
        if (detail.Level > 1) return;
        b.With(Colors.Trim, Atlas.Timber).Box(new(-0.14f, 0.03f, -0.44f), new(0.14f, 0.13f, -0.32f));
        b.Box(new(-0.14f, 0.03f, 0.14f), new(0.14f, 0.36f, 0.24f));
        if (!detail.Close) return;
        // The bed under the breech, with the wedge that sets the height.
        b.Box(new(-0.13f, 0.4f, -0.36f), new(0.13f, 0.45f, 0.14f));
        b.Box(new(-0.06f, 0.45f, -0.5f), new(0.06f, 0.575f, -0.3f));
        b.With(Iron, Atlas.Metal);
        foreach (int side in new[] { -1, 1 }) b.Box(new(side * 0.17f - 0.045f, 0.735f, -0.08f), new(side * 0.17f + 0.045f, 0.785f, 0.08f));
    }

    /// <summary>A plank cut to a stepped outline. The outline is not convex, so it is filled column by column.</summary>
    private static void Cheek(MeshBuilder b, Vector2[] zy, float x, float thick, bool simple)
    {
        float half = thick / 2;
        for (int side = -1; side <= 1; side += 2)
        {
            float at = x + side * half;
            Vector3 P(float z, float y) => new(at, y, z);
            if (simple) { b.Quad(P(zy[0].X, zy[0].Y), P(zy[1].X, zy[1].Y), P(zy[2].X, zy[2].Y), P(zy[3].X, zy[3].Y), new(side, 0, 0)); continue; }
            b.Quad(P(-0.48f, 0.02f), P(-0.36f, 0.02f), P(-0.36f, 0.2f), P(-0.48f, 0.2f), new(side, 0, 0));
            b.Quad(P(-0.36f, 0.02f), P(-0.23f, 0.02f), P(-0.23f, 0.38f), P(-0.36f, 0.38f), new(side, 0, 0));
            b.Quad(P(-0.23f, 0.02f), P(-0.1f, 0.02f), P(-0.1f, 0.56f), P(-0.23f, 0.56f), new(side, 0, 0));
            b.Quad(P(-0.1f, 0.02f), P(0.14f, 0.02f), P(0.14f, 0.74f), P(-0.1f, 0.74f), new(side, 0, 0));
            b.Quad(P(0.14f, 0.02f), P(0.28f, 0.02f), P(0.28f, 0.6f), P(0.14f, 0.74f), new(side, 0, 0));
        }
        for (int i = 0; i < zy.Length; i++)
        {
            Vector2 p = zy[i], q = zy[(i + 1) % zy.Length], way = q - p;
            // The outline goes from the back along the bottom, so its outside is on the right.
            b.Quad(new(x - half, p.Y, p.X), new(x + half, p.Y, p.X), new(x + half, q.Y, q.X), new(x - half, q.Y, q.X), new(0, -way.X, way.Y));
        }
    }

    private void Barrel(MeshBuilder b, Detail detail, int round)
    {
        const float breech = Muzzle - Length;
        b.With(Iron * 0.8f, Atlas.Metal);
        if (detail.Level > 1) { b.Tube([new(0, 0, breech), new(0, 0, Muzzle)], k => k == 0 ? 0.13f : 0.085f, round); return; }
        (float Z, float R)[] shape = detail.Close
            ? [(breech - 0.09f, 0.02f), (breech - 0.075f, 0.042f), (breech - 0.045f, 0.042f), (breech - 0.025f, 0.028f), (breech, 0.095f), (breech + 0.035f, 0.132f), (-0.15f, 0.122f), (0.2f, 0.103f), (Muzzle - 0.13f, 0.078f), (Muzzle - 0.05f, 0.1f), (Muzzle - 0.015f, 0.1f), (Muzzle, 0.085f)]
            : [(breech - 0.06f, 0.03f), (breech, 0.12f), (0.1f, 0.11f), (Muzzle - 0.12f, 0.08f), (Muzzle, 0.098f)];
        b.Tube([.. shape.Select(s => new Vector3(0, 0, s.Z))], k => shape[k].R, round, true, true);
        b.Tube([new(-0.215f, 0, 0), new(0.215f, 0, 0)], _ => 0.045f, detail.Close ? 8 : 4);
        // The bore, black against the face of the muzzle.
        b.With(new Vector3(0.03f), Atlas.Metal).Tube([new(0, 0, Muzzle - 0.02f), new(0, 0, Muzzle + 0.002f)], _ => 0.05f, round, false);
        if (!detail.Close) return;
        b.With(Iron * 0.92f, Atlas.Metal);
        foreach (var (z, r) in new[] { (breech + 0.07f, 0.137f), (-0.15f, 0.13f), (0.2f, 0.111f) }) b.Tube([new(0, 0, z - 0.014f), new(0, 0, z + 0.014f)], _ => r, round);
        b.Box(new(-0.018f, 0.11f, Vent - 0.025f), new(0.018f, 0.14f, Vent + 0.025f));
    }
}
