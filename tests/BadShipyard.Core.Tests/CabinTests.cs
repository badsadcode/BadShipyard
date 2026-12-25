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
        var pose = new Pose(ship.Structure);
        var triangles = ship.Lods[0].Meshes.Where(m => !m.Key.StartsWith("sail", StringComparison.Ordinal)).SelectMany(m => m.Value.Triangles().Select(t =>
        {
            Vector3 a = Vector3.Transform(t.Item1, pose[m.Key]), u = Vector3.Transform(t.Item2, pose[m.Key]) - a, v = Vector3.Transform(t.Item3, pose[m.Key]) - a;
            return (A: a, U: u, V: v, N: Vector3.Cross(u, v));
        })).ToArray();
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
                float near = 50;
                foreach (var t in triangles)
                {
                    // Only the side a game draws.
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
                var end = eye + way * near;
                if (end.Y > c.RoofTop + 0.25f || end.Z < c.Aft - 0.15f || end.Z > c.Fore + 0.15f || MathF.Abs(end.X) > ship.Design.Form.HalfBreadth(end.Z, MathF.Min(end.Y, ship.Design.Form.RailAt(end.Z))) + 0.02f) seen++;
            }
        }
        Assert.Equal(0, seen);
    }
}
