using System.Numerics;

namespace BadShipyard.Core;

/// <summary>One upright column of the hull. Its push is water density x gravity x <paramref name="Area"/> x depth, with the depth from 0 at <paramref name="Position"/> up to <paramref name="Height"/>.</summary>
public sealed record BuoyancyPoint(string Id, Vector3 Position, float Area, float Height)
{
    /// <summary>Cubic metres pushed aside when the water stands at the design waterline.</summary>
    public float RestVolume => Area * -Position.Y;
}

/// <summary>
/// Weight and floating, measured on the hull's own shape: the ship weighs exactly the water it pushes aside at its waterline,
/// so it floats level there. The height of the centre of gravity is an estimate; everything else follows from the form.
/// </summary>
public sealed class Hydrostatics
{
    public const float WaterDensity = 1025;

    /// <summary>Cubic metres under water, and the mass in kilograms that goes with it.</summary>
    public float Displacement { get; }
    public float Mass => Displacement * WaterDensity;
    public Vector3 CentreOfBuoyancy { get; }
    public Vector3 CentreOfGravity { get; }
    /// <summary>Metacentric height in metres. Positive means the ship rights itself; around 1 is stiff, 0.3 tender.</summary>
    public float Stability { get; }
    public float WaterlineLength { get; }
    public float WaterlineBeam { get; }
    /// <summary>Kilogram square metres around X (pitch), Y (yaw) and Z (roll).</summary>
    public Vector3 Inertia { get; }
    public IReadOnlyList<BuoyancyPoint> Points { get; }
    /// <summary>Height of each row of <see cref="CutOut"/>.</summary>
    public float[] CutOutHeights { get; }
    public float CutOutAft { get; }
    public float CutOutFore { get; }
    /// <summary>Half the room inside the hull for rows of heights and columns along the ship. Water inside of it should not be drawn.</summary>
    public float[][] CutOut { get; }

    private const int Slices = 160, Layers = 24;

    public Hydrostatics(ShipDesign design)
    {
        var form = design.Form;
        var r = design.R;
        float low = -r.Draft, aft = -r.Length / 2 - 0.1f, fore = r.Length / 2 + 0.1f, dz = (fore - aft) / Slices, dy = r.Draft / Layers;
        // Round logs leave gaps between them.
        bool logs = r.Hull == HullKind.Raft;
        float solid = logs ? 0.8f : 1;
        var volume = new float[Slices];
        var breadth = new float[Slices];
        var place = new float[Slices];
        var height = new float[Slices];
        for (int i = 0; i < Slices; i++)
        {
            float z = place[i] = aft + (i + 0.5f) * dz;
            breadth[i] = form.HalfBreadth(z, 0);
            for (int k = 0; k < Layers; k++)
            {
                float y = low + (k + 0.5f) * dy, area = 2 * form.HalfBreadth(z, y) * dy * solid;
                volume[i] += area * dz;
                height[i] += area * dz * y;
            }
        }
        Displacement = volume.Sum();
        float centre = Enumerable.Range(0, Slices).Sum(i => volume[i] * place[i]) / Displacement;
        CentreOfBuoyancy = new Vector3(0, height.Sum() / Displacement, centre);
        var wet = Enumerable.Range(0, Slices).Where(i => breadth[i] > 0.001f).ToArray();
        (int first, int last) = (wet[0], wet[^1]);
        WaterlineLength = (last - first + 1) * dz;
        WaterlineBeam = breadth.Max() * 2;

        float metacentre = CentreOfBuoyancy.Y + breadth.Sum(b => 2 * b * b * b / 3 * dz * solid) / Displacement;
        // Planks and people sit around the middle of the hull; ballast or cargo brings a tender ship down to a safe height.
        float gravity = MathF.Min(-0.35f * r.Draft + 0.3f * r.Freeboard, metacentre - 0.45f);
        float along = 0.25f * r.Length, across = 0.38f * r.Beam;
        Inertia = new Vector3(along * along, along * along * 1.05f, across * across) * Mass;

        int count = r.Length < 6 ? 2 : r.Length < 12 ? 3 : 4;
        var points = new List<BuoyancyPoint>();
        for (int k = 0; k < count; k++)
        {
            int from = first + (last + 1 - first) * k / count, to = first + (last + 1 - first) * (k + 1) / count;
            float v = 0, a = 0, vz = 0, ax = 0;
            for (int i = from; i < to; i++) { v += volume[i] / 2; a += breadth[i] * dz * solid; vz += volume[i] / 2 * place[i]; ax += breadth[i] * breadth[i] / 2 * dz * solid; }
            if (v < 1e-5f) continue;
            float depth = v / a, z = vz / v;
            foreach (int side in new[] { 1, -1 })
                points.Add(new BuoyancyPoint($"buoyancy_{(side > 0 ? "port" : "starboard")}_{k + 1}", new Vector3(side * ax / a, -depth, z), a, depth + form.RailAt(z)));
        }
        Points = points;
        // A big ship carries ballast. A game floats her on these few points, which right her less than the whole hull does, so they have the last word.
        if (design.Tall is not null) gravity = MathF.Min(gravity, points.Sum(p => p.Area * p.Position.X * p.Position.X + p.RestVolume * p.Position.Y) / points.Sum(p => p.RestVolume) - 0.35f);
        CentreOfGravity = new Vector3(0, gravity, centre);
        Stability = metacentre - gravity;

        CutOutAft = -r.Length / 2; CutOutFore = r.Length / 2;
        float bottom = -r.Draft, top = MathF.Max(form.RailY(0), form.RailY(1));
        CutOutHeights = [.. Enumerable.Range(0, 13).Select(i => Geo.Lerp(bottom, top, i / 12f))];
        CutOut = [.. CutOutHeights.Select(y => Enumerable.Range(0, 33).Select(i =>
        {
            float z = Geo.Lerp(CutOutAft, CutOutFore, i / 32f);
            return logs ? 0 : MathF.Max(0, form.HalfBreadth(z, y) - form.Wall * 0.3f);
        }).ToArray())];
    }
}
