using System.Numerics;

namespace BadShipyard.Core;

/// <summary>
/// Guns on small wheels behind the ports of a gun deck. They run back into the ship to be loaded there, from beside the muzzle, and are pushed out again.
/// All measurements are those of the "Ship's cannon" of NoorArmory, so that one can take the place of the other: its origin belongs on the carriage.
/// </summary>
public sealed class BroadsideFeature(ShipDesign design) : TallFeature(design)
{
    /// <summary>The same on every ship, for the animations. From the point on deck below the trunnions, which is where the gun turns: height of the barrel, its muzzle, and the way it runs back.</summary>
    public const float Axis = 0.612f, Muzzle = 1.218f, Length = 2.1f, Recoil = 1.0f;
    /// <summary>From that point to the side of the ship.</summary>
    public const float Side = 0.575f;
    /// <summary>Aiming and firing: to the side of the barrel, level with the vent.</summary>
    public const float Beside = 0.68f, Vent = -0.816f;
    /// <summary>Loading: beside the barrel, just behind the muzzle of a gun that is run in.</summary>
    public const float LoadBeside = 0.5f, LoadAhead = -0.05f;
    /// <summary>Pushing: behind the knob at the end of the barrel.</summary>
    public const float Knob = -1.03f, Pushing = 0.37f;
    /// <summary>Where the rope that stops the recoil passes behind a gun that is run out. It is held by the ship, and does not roll back.</summary>
    public static readonly Vector3 RopesAt = new(0, 0.3f, -0.818f);
    /// <summary>Between two guns: far enough from the loader of this one and from the gunner of the next.</summary>
    private const float Gap = 1.175f;
    /// <summary>How far it turns to each side in its port, in degrees.</summary>
    public const float Swing = 8;

    // The carriage: outside of its cheeks, its ends, and the wheels.
    private const float Out = 0.243f, Thick = 0.075f, Rear = -0.818f, Fore = 0.508f, Top = 0.602f, Bottom = 0.2f, FrontAxle = 0.332f, RearAxle = -0.685f, FrontWheel = 0.17f, RearWheel = 0.145f, Wheel = 0.328f;
    private readonly List<int> _guns = [];

    public override void Describe(ShipStructure ship, Solids solids)
    {
        foreach (var port in T.Ports) foreach (int side in new[] { 1, -1 }) Add(ship, solids, new(side * port.Pivot, port.Floor, port.Z), side, 1 + ship.Parts.Count(p => p.Type == "cannon"));
    }

    private void Add(ShipStructure ship, Solids solids, Vector3 at, int side, int number)
    {
        _guns.Add(number);
        string id = $"cannon_{number}", name = $"Cannon {number}, {(side > 0 ? "port" : "starboard")} side";
        Vector3 up = Vector3.UnitY;
        // From the gun's own directions to those of the ship.
        var home = Geo.Turn(up, side * 90);
        Vector3 On(float x, float z) { var p = at + Vector3.Transform(new Vector3(x, 0, z), home); return p with { Y = D.DeckY(p.Z) - T.Rise }; }

        // The part of the carriage that is there both when it is run in and when it is run out.
        Vector3 a = at + Vector3.Transform(new(-Out, 0, Rear), home), b = at + Vector3.Transform(new(Out, Top, -0.3f), home);
        solids.Box(Vector3.Min(a, b), Vector3.Max(a, b));

        Vector3 aim = On(Beside, Vent), fire = On(-Beside, Vent), load = On(LoadBeside, Muzzle - Recoil + LoadAhead), run = On(0, Knob - Recoil - Pushing);
        ship.Add(id, "cannon", name, at, home, use: new Interaction(aim, at + up * Axis, "Aim"), box: null);
        ship.Parts[^1] = ship.Parts[^1] with { Wheeled = true };
        ship.Add(id + "_carriage", "carriage", name + " carriage", Vector3.Zero, Quaternion.Identity, id, box: (new(-Wheel - 0.045f, 0, Rear), new(Wheel + 0.045f, Top, Fore)));
        ship.Add(id + "_barrel", "gun", name + " barrel", new(0, Axis, 0), Quaternion.Identity, id + "_carriage", box: (new(-0.145f, -0.145f, Knob), new(0.145f, 0.145f, Muzzle)));
        ship.Add(id + "_muzzle", "muzzle", name + " muzzle", new(0, 0, Muzzle), Quaternion.Identity, id + "_barrel");
        ship.Add(id + "_vent", "vent", name + " vent", new(0, 0.155f, Vent), Quaternion.Identity, id + "_barrel");

        Vector3 Gun(float y, float z) => at + Vector3.Transform(new Vector3(0, y, z), home);
        Station("fire", "Fire", fire, Gun(Axis + 0.155f, Vent), id, 0, null);
        Station("load", "Load", load, Gun(Axis, Muzzle - Recoil + LoadAhead), id, 0, In());
        // Goes along with the gun.
        if (Clear(run)) Station("run", "Run out", run, Gun(Axis, 0), id + "_carriage", Recoil, In());

        ship.Add(id + "_ropes", "ropes", name + " ropes", RopesAt, Quaternion.Identity, id);
        Things();

        ship.Turns(id + "_turn", id, "Turn " + name.ToLowerInvariant(), -up, -Swing, Swing, 0, 1.5f);
        ship.Turns(id + "_raise", id + "_barrel", "Raise " + name.ToLowerInvariant(), -Vector3.UnitX, -5, 15, 0, 2);
        ship.UsedAt(id);
        ship.Slides(id + "_recoil", id + "_carriage", name + " recoil", -Vector3.UnitZ, 0, Recoil, 0, 0.3f);
        ship.UsedAt(id + "_fire");

        Dictionary<string, float> In() => new() { [id + "_turn"] = 0, [id + "_raise"] = 0, [id + "_recoil"] = Recoil };
        // Places for what a game puts beside a gun: shot along the ship's side, and fire within reach of the gunner.
        void Things()
        {
            Vector3 rack = new(0.16f, 0.18f, 0.87f), tub = new(0.35f, 1.2f, 0.35f);
            foreach (int way in new[] { 1, -1 })
            {
                float z = On(way * Gap, 0).Z, half = rack.Z / 2;
                if (z - half < T.GunRoom.Z0 + 0.1f || z + half > T.GunRoom.Z1 - 0.1f) continue;
                float Wall(float at) => D.Form.Inside(at, T.GunDeckY(D, at) + 0.02f);
                float a = Wall(z - half), c = Wall(z + half);
                // Along the planking, which bends inwards towards the ends of the ship.
                var along = Geo.Turn(up, side * MathF.Atan2(c - a, 2 * half) * 180 / MathF.PI);
                var against = new Vector3(side * (MathF.Min(Wall(z), (a + c) / 2) - rack.X / 2 - 0.03f), T.GunDeckY(D, z), z);
                var inboard = On(way * Gap, Vent);
                if (!Free(against, half + 0.02f) || !Free(inboard, tub.X / 2 + 0.05f)) continue;
                Place("shot_rack", "shot rack", against, along, rack, "iron");
                Place("match_tub", "match tub", inboard, home, tub, "fire");
                return;
            }

            void Place(string type, string label, Vector3 where, Quaternion turn, Vector3 size, string tag)
            {
                string prop = $"prop_{type}_{number}";
                ship.AddProp(prop, type, $"{name}: {label}", where, turn, size, Mount.Floor, Rng.For(R.Seed, prop).Next(), ["gun", tag]);
                ship.Props[^1] = ship.Props[^1] with { Empty = true };
            }
        }
        bool Clear(Vector3 p) => Free(p, ShipDesign.PersonRadius + 0.03f);
        bool Free(Vector3 p, float room)
        {
            return !D.Decks.First(k => k.Id == "gundeck").Openings.Any(o => p.X + room > o.MinX && p.X - room < o.MaxX && p.Z + room > o.MinZ && p.Z - room < o.MaxZ)
                && !solids.Occupied(new(p.X - room, p.Y + 0.06f, p.Z - room), new(p.X + room, p.Y + ShipDesign.PersonHeight, p.Z + room));
        }
        void Station(string what, string verb, Vector3 stand, Vector3 look, string parent, float back, IReadOnlyDictionary<string, float>? when)
        {
            var use = new Interaction(stand, look, verb) { When = when };
            var inverse = Quaternion.Inverse(home);
            var facing = Vector3.Transform(use.Facing, inverse);
            ship.Add($"{id}_{what}", "station", $"{name}: {verb.ToLowerInvariant()}", Vector3.Transform(stand - at, inverse) + Vector3.UnitZ * back, Geo.Turn(up, MathF.Atan2(facing.X, facing.Z) * 180 / MathF.PI), parent, use: use);
        }
    }

    // ---------------------------------------------------------------- geometry

    public override void Build(PartMeshes parts, Detail detail)
    {
        // Only the muzzles are seen from outside, and nothing from the horizon.
        if (detail.Level > 1) return;
        foreach (int n in _guns)
        {
            if (detail.Rooms) Carriage(parts[$"cannon_{n}_carriage"], detail);
            Barrel(parts[$"cannon_{n}_barrel"], detail);
        }
    }

    private void Carriage(MeshBuilder b, Detail detail)
    {
        var paint = Colors.Accent * 0.8f;
        // Cheeks with four steps behind the trunnions: where each begins, and how high it is.
        const float step = 0.0705f;
        (float Z, float Y)[] steps = [(Rear, Top - 3 * step), (-0.553f, Top - 2 * step), (-0.354f, Top - step), (-0.133f, Top), (Fore, 0)];
        foreach (int side in new[] { -1, 1 })
        {
            float x0 = side * (Out - Thick), x1 = side * Out;
            b.With(paint, Atlas.Timber);
            for (int i = 0; i + 1 < steps.Length; i++)
            {
                float z0 = steps[i].Z, z1 = steps[i + 1].Z, y = steps[i].Y, end = i == 3 ? y - 0.05f : y;
                foreach (float x in new[] { x0, x1 }) b.Quad(new(x, Bottom, z0), new(x, Bottom, z1), new(x, end, z1), new(x, y, z0), new(x == x1 ? side : -side, 0, 0), 0, 0.7f);
                b.Quad(new(x0, y, z0), new(x0, end, z1), new(x1, end, z1), new(x1, y, z0), Vector3.UnitY, 0, 0.2f);
                float under = i == 0 ? Bottom : steps[i - 1].Y;
                b.Quad(new(x0, under, z0), new(x1, under, z0), new(x1, y, z0), new(x0, y, z0), -Vector3.UnitZ, 0, 0.2f);
            }
            b.Quad(new(x0, Bottom, Fore), new(x1, Bottom, Fore), new(x1, Top - 0.05f, Fore), new(x0, Top - 0.05f, Fore), Vector3.UnitZ, 0, 0.2f);
            if (!detail.Close) continue;
            b.With(Iron, Atlas.Metal);
            // The strap over the trunnion, and the ring for the rope.
            float xm = side * (Out - Thick / 2);
            b.Box(new(xm - 0.028f, Top - 0.012f, -0.1f), new(xm + 0.028f, Top + 0.012f, 0.1f), false);
            b.Box(new(xm - 0.026f, Top, -0.055f), new(xm + 0.026f, Axis + 0.07f, 0.055f), false);
            b.Box(new(side > 0 ? x1 : x1 - 0.02f, Bottom + 0.12f, -0.26f), new(side > 0 ? x1 + 0.02f : x1, Bottom + 0.2f, -0.18f));
        }
        b.With(Colors.Trim, Atlas.Timber);
        float inside = Out - Thick;
        foreach (var (z, r) in new[] { (FrontAxle, FrontWheel), (RearAxle, RearWheel) })
        {
            b.With(Colors.Trim, Atlas.Timber).Box(new(-Out - 0.015f, r - 0.015f, z - 0.072f), new(Out + 0.015f, r + 0.112f, z + 0.072f));
            int round = detail.Between(8, 14);
            foreach (int side in new[] { -1, 1 })
            {
                b.With(Vector3.Lerp(Colors.Trim, Colors.Spar, 0.4f), Atlas.Timber).Tube([new(side * (Wheel - 0.045f), r, z), new(side * (Wheel + 0.045f), r, z)], _ => r, round);
                if (detail.Close) b.With(Iron, Atlas.Metal).Tube([new(side * (Wheel + 0.04f), r, z), new(side * (Wheel + 0.065f), r, z)], _ => 0.032f, 6);
            }
        }
        b.With(Colors.Trim, Atlas.Timber).Box(new(-inside, Bottom + 0.02f, 0.34f), new(inside, Bottom + 0.18f, 0.41f));
        // The bed under the breech with the wedge that sets the height.
        b.Box(new(-inside, Bottom + 0.105f, -0.763f), new(inside, Bottom + 0.155f, 0.01f));
        if (detail.Close) b.Box(new(-0.066f, Bottom + 0.155f, -0.79f), new(0.066f, Axis - 0.148f, -0.49f));
    }

    private void Barrel(MeshBuilder b, Detail detail)
    {
        const float breech = Muzzle - Length, c = 0.12f;
        int round = detail.Level == 0 ? detail.Between(8, 16) : 6;
        b.With(Iron * 0.8f, Atlas.Metal);
        (float Z, float R)[] shape = detail.Close
            ? [(Knob, 0.02f), (Knob + 0.02f, 0.05f), (Knob + 0.065f, 0.05f), (Knob + 0.09f, 0.032f), (breech - 0.01f, 0.09f), (breech + 0.02f, 0.144f), (-0.32f, 0.138f), (0.1f, 0.125f), (Muzzle - 0.2f, 0.088f), (Muzzle - 0.08f, 0.112f), (Muzzle - 0.02f, 0.112f), (Muzzle, 0.095f)]
            : [(breech - 0.06f, 0.05f), (breech, 0.14f), (0.1f, 0.125f), (Muzzle - 0.17f, 0.09f), (Muzzle, 0.108f)];
        b.Tube([.. shape.Select(s => new Vector3(0, 0, s.Z))], k => shape[k].R, round, true, true);
        if (detail.Rooms) b.Tube([new(-Out - 0.004f, 0, 0), new(Out + 0.004f, 0, 0)], _ => c * 0.46f, detail.Close ? 8 : 4);
        // The bore, black against the face of the muzzle.
        b.With(new Vector3(0.03f), Atlas.Metal).Tube([new(0, 0, Muzzle - 0.02f), new(0, 0, Muzzle + 0.002f)], _ => c / 2, round, false);
        if (!detail.Close) return;
        b.With(Iron * 0.92f, Atlas.Metal);
        foreach (var (z, r) in new[] { (breech + 0.1f, 0.149f), (-0.32f, 0.146f), (0.1f, 0.133f), (0.62f, 0.112f) }) b.Tube([new(0, 0, z - 0.017f), new(0, 0, z + 0.017f)], _ => r, round);
        b.Box(new(-0.025f, 0.125f, Vent - 0.03f), new(0.025f, 0.155f, Vent + 0.03f));
    }
}
