using System.Numerics;

namespace BadShipyard.Core.Tests;

public class CabinTests
{
    public static TheoryData<string, ulong> Cabins()
    {
        var data = new TheoryData<string, ulong>();
        foreach (var p in ShipPreset.All.Where(p => p.Recipe.Layout == Layout.Cabin)) foreach (ulong seed in new ulong[] { 1, 42 }) data.Add(p.Id, seed);
        return data;
    }

    /// <summary>With door and hatch closed, the only way to see outside is through a porthole.</summary>
    [Theory, MemberData(nameof(Cabins))]
    public void A_closed_cabin_has_no_gaps(string preset, ulong seed)
    {
        var ship = Ship.Generate(ShipPreset.All.First(p => p.Id == preset).Recipe with { Seed = seed });
        var c = ship.Design.Cabin!;
        var triangles = Closed(ship);
        // Portholes are in this strip of the side walls.
        float low = MathF.Max(ship.Design.DeckY(c.Aft), ship.Design.DeckY(c.Front)) + 0.09f, high = c.Roof - 0.06f;
        const int rays = 2500;
        int seen = 0;
        for (float z = c.HatchEnd - 0.3f; z < c.Front - 0.1f; z += 1.2f)
        {
            var eye = new Vector3(0.05f, c.Sole + 1.65f, z);
            for (int i = 0; i < rays; i++)
            {
                float y = 1 - 2 * (i + 0.5f) / rays, r = MathF.Sqrt(1 - y * y), turn = i * 2.399963f;
                var way = new Vector3(MathF.Cos(turn) * r, y, MathF.Sin(turn) * r);
                bool porthole = new[] { c.Half, c.Half - c.Thick }.Any(x => eye.Y + way.Y * x / MathF.Max(1e-5f, MathF.Abs(way.X)) is var at && at > low && at < high);
                if (porthole) continue;
                var end = eye + way * Nearest(triangles, eye, way);
                if (end.Y > c.RoofTop + 0.25f || end.Z < c.Aft - 0.15f || end.Z > c.Fore + 0.15f || MathF.Abs(end.X) > ship.Design.Form.HalfBreadth(end.Z, MathF.Min(end.Y, ship.Design.Form.RailAt(end.Z))) + 0.02f) seen++;
            }
        }
        Assert.Equal(0, seen);
    }

    public static TheoryData<string, ulong> Tall()
    {
        var data = new TheoryData<string, ulong>();
        foreach (var p in ShipPreset.All.Where(p => p.Recipe.Layout == Layout.Decks)) foreach (ulong seed in new ulong[] { 1, 42 }) data.Add(p.Id, seed);
        return data;
    }

    /// <summary>The same for all rooms of a big ship: one sees out through hatches, stairs and windows only.</summary>
    [Theory, MemberData(nameof(Tall))]
    public void Rooms_of_a_big_ship_have_no_gaps(string preset, ulong seed)
    {
        var ship = Ship.Generate(ShipPreset.Get(preset).Recipe with { Seed = seed });
        var d = ship.Design;
        var t = d.Tall!;
        // With the gun ports shut.
        var triangles = Closed(ship, new Dictionary<string, float> { ["gunports_port"] = 0, ["gunports_starboard"] = 0 });
        var through = new List<string>();
        foreach (var (id, min, max) in d.Rooms)
        {
            var deck = d.Decks.First(k => k.Id == (id is "gundeck" or "hold" ? id : "deck"));
            var above = id switch { "hold" => d.Decks.First(k => k.Id == "gundeck"), "gundeck" => d.Decks[0], _ => null };
            float z0 = MathF.Max(min.Z, deck.Z0), z1 = MathF.Min(max.Z, deck.Z1);
            foreach (float share in new[] { 0.15f, 0.4f, 0.7f, 0.9f })
            {
                float z = Geo.Lerp(z0, z1, share);
                var eye = new Vector3(0.65f, deck.Height(z) + 1.6f, z);
                if (d.Form.Inside(z, eye.Y) < 0.9f) continue;
                const int rays = 3000;
                for (int i = 0; i < rays; i++)
                {
                    float y = 1 - 2 * (i + 0.5f) / rays, r = MathF.Sqrt(1 - y * y), turn = i * 2.399963f;
                    var way = new Vector3(MathF.Cos(turn) * r, y, MathF.Sin(turn) * r);
                    var end = eye + way * Nearest(triangles, eye, way);
                    float over = end.Y - d.DeckY(end.Z);
                    // Openings in the floor and in the ceiling.
                    bool Open(DeckArea? level, float depth)
                    {
                        if (level is null || MathF.Abs(way.Y) < 1e-4f) return false;
                        float far = (level.Height(z) - depth - eye.Y) / way.Y;
                        for (int k = 0; k < 6; k++) far = (level.Height(eye.Z + way.Z * far) - depth - eye.Y) / way.Y;
                        var at = eye + way * far;
                        return far > 0 && level.Openings.Any(o => at.X > o.MinX - 0.12f && at.X < o.MaxX + 0.12f && at.Z > o.MinZ - 0.12f && at.Z < o.MaxZ + 0.12f);
                    }
                    if (Open(above, 0.05f) || Open(above, -0.4f) || Open(deck, 0) || Open(deck, -0.4f)) continue;
                    bool outside = MathF.Abs(end.X) > d.Form.HalfBreadth(Math.Clamp(end.Z, d.Decks[0].Z0, d.Decks[0].Z1), end.Y) + 0.07f || end.Z < min.Z - 0.3f || end.Z > max.Z + 0.3f || end.Y < min.Y - 0.3f || end.Y > max.Y + 0.2f;
                    if (!outside) continue;
                    // Where the ray leaves the ship: windows lie in one strip all around the cabins.
                    if (above is null)
                    {
                        float far = 0;
                        while (far < 40) { var at = eye + way * far; if (at.Z < d.Form.SternZ(at.Y) || at.Z < min.Z || at.Z > max.Z || MathF.Abs(at.X) > d.Form.HalfBreadth(at.Z, at.Y)) break; far += 0.02f; }
                        var exit = eye + way * far;
                        float up = exit.Y - d.DeckY(exit.Z);
                        if (up > (exit.Z < d.Form.SternZ(exit.Y) + 0.4f ? 0.55f : 0.85f) && up < t.Rise - 0.25f) continue;
                    }
                    through.Add($"{id} from {eye} to {end}");
                }
            }
        }
        Assert.True(through.Count == 0, $"{through.Count}: {string.Join("; ", through.Take(12))}");
    }

    private static (Vector3 A, Vector3 U, Vector3 V, Vector3 N)[] Closed(Ship ship, IReadOnlyDictionary<string, float>? controls = null)
    {
        var pose = controls is null ? new Pose(ship.Structure) : new Pose(ship.Structure, controls);
        return [.. ship.Lods[0].Meshes.Where(m => !m.Key.StartsWith("sail", StringComparison.Ordinal)).SelectMany(m => m.Value.Triangles().Select(t =>
        {
            Vector3 a = Vector3.Transform(t.A, pose[m.Key]), u = Vector3.Transform(t.B, pose[m.Key]) - a, v = Vector3.Transform(t.C, pose[m.Key]) - a;
            return (a, u, v, Vector3.Cross(u, v));
        }))];
    }

    /// <summary>How far one sees, with faces visible from their front only, as in a game.</summary>
    private static float Nearest((Vector3 A, Vector3 U, Vector3 V, Vector3 N)[] triangles, Vector3 eye, Vector3 way)
    {
        float near = 50;
        foreach (var t in triangles)
        {
            if (Vector3.Dot(t.N, way) >= 0) continue;
            var p = Vector3.Cross(way, t.V);
            float det = Vector3.Dot(t.U, p);
            if (MathF.Abs(det) < 1e-10f) continue;
            var from = eye - t.A;
            float u = Vector3.Dot(from, p) / det;
            if (u < -1e-4f || u > 1.0001f) continue;
            var q = Vector3.Cross(from, t.U);
            float v = Vector3.Dot(way, q) / det, far = Vector3.Dot(t.V, q) / det;
            if (v >= -1e-4f && u + v <= 1.0001f && far > 1e-3f && far < near) near = far;
        }
        return near;
    }
}
