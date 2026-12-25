using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Frames and lids of the gun ports. The openings themselves are cut out of the planking by the hull and by the gun deck.</summary>
public sealed class GunportFeature(ShipDesign design) : TallFeature(design)
{
    /// <summary>How far a lid opens, and how thick it is.</summary>
    private const float Open = 100, Thick = 0.06f;
    private const float Edge = 0.08f, Proud = 0.04f;

    private static string Name(int side) => side > 0 ? "port" : "starboard";
    private static string Lid(int side, int i) => $"gunport_{Name(side)}_{i + 1}";

    private Vector3 Skin(float z, float y, int side, float out_ = 0) => new(side * (Form.HalfBreadth(z, y) + out_), y, z);

    /// <summary>Where a closed lid lies: +Y up along the planking, +Z forward, +X to port.</summary>
    private (Vector3 Hinge, Quaternion Turn) Seat(Port p, int side)
    {
        float middle = (p.Low + p.High) / 2;
        Vector3 ahead = Vector3.Normalize(Skin(p.Z + Port.Half, middle, side) - Skin(p.Z - Port.Half, middle, side)), up = Skin(p.Z, p.High, side) - Skin(p.Z, p.Low, side);
        up = Vector3.Normalize(up - ahead * Vector3.Dot(up, ahead));
        var across = Vector3.Cross(up, ahead);
        var turn = Quaternion.CreateFromRotationMatrix(new Matrix4x4(across.X, across.Y, across.Z, 0, up.X, up.Y, up.Z, 0, ahead.X, ahead.Y, ahead.Z, 0, 0, 0, 0, 1));
        return (Skin(p.Z, p.High + 0.03f, side, Proud + 0.012f), turn);
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        if (T.Ports.Count == 0) return;
        foreach (int side in new[] { 1, -1 })
        {
            for (int i = 0; i < T.Ports.Count; i++)
            {
                var (hinge, turn) = Seat(T.Ports[i], side);
                ship.Add(Lid(side, i), "gunport", $"Gun port {i + 1}, {Name(side)}", hinge, turn * Geo.Turn(Vector3.UnitZ * side, Open), box: (new(MathF.Min(0, side * Thick), -Port.Head + Port.Sill - 0.06f, -Port.Half - 0.03f), new(MathF.Max(0, side * Thick), 0, Port.Half + 0.03f)));
            }
            ship.Turns($"gunports_{Name(side)}", Lid(side, 0), $"Gun ports, {Name(side)}", Vector3.UnitZ * side, 0, Open, Open, 1.5f, [.. Enumerable.Range(1, T.Ports.Count - 1).Select(i => ship.Turning(Lid(side, i), Vector3.UnitZ * side, 0, Open, Open))]);
        }
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        foreach (int side in new[] { 1, -1 })
            for (int i = 0; i < T.Ports.Count; i++)
            {
                var p = T.Ports[i];
                float z0 = p.Z - Port.Half, z1 = p.Z + Port.Half;
                if (detail.Rooms) Frame(parts.Hull, p, side);
                else parts.Hull.With(Dark, Atlas.Plain).Quad(Skin(z0, p.Low, side, 0.02f), Skin(z1, p.Low, side, 0.02f), Skin(z1, p.High, side, 0.02f), Skin(z0, p.High, side, 0.02f), new(side, 0, 0));
                if (detail.Level < 2) Leaf(parts[Lid(side, i)], detail, side);
            }
    }

    /// <summary>Four timbers through the planking. They cover the cut edges on both sides.</summary>
    private void Frame(MeshBuilder b, Port p, int side)
    {
        float z0 = p.Z - Port.Half, z1 = p.Z + Port.Half;
        b.With(Colors.Trim, Atlas.Timber);
        Vector3 Out(float z, float y) => Skin(z, y, side, Proud);
        Vector3 In(float z, float y) => Skin(z, y, side, -Form.Wall - 0.03f);
        foreach (var (a, c) in new[] { (z0 - Edge, z0), (z1, z1 + Edge) })
            b.Loft([.. new[] { p.Low - Edge, (p.Low + p.High) / 2, p.High + Edge }.Select(y => new[] { In(a, y), In(c, y), Out(c, y), Out(a, y) })]);
        foreach (var (a, c) in new[] { (p.Low - Edge, p.Low), (p.High, p.High + Edge) })
            b.Loft([.. new[] { z0, z1 }.Select(z => new[] { In(z, a), In(z, c), Out(z, c), Out(z, a) })], null, false, false);
    }

    private void Leaf(MeshBuilder b, Detail detail, int side)
    {
        float low = -Port.Head + Port.Sill - 0.06f, half = Port.Half + 0.03f, x0 = MathF.Min(0, side * Thick), x1 = MathF.Max(0, side * Thick);
        b.With(Colors.Hull, Atlas.Boards).Box(new(x0, low, -half), new(x1, 0, half));
        // Red inside, as one sees it when it is open.
        float inner = -side * 0.004f;
        b.With(Colors.Accent, Atlas.Boards).Quad(new(inner, low + 0.03f, -half + 0.03f), new(inner, low + 0.03f, half - 0.03f), new(inner, -0.03f, half - 0.03f), new(inner, -0.03f, -half + 0.03f), new(-side, 0, 0), 0, 0.5f);
        if (!detail.Close) return;
        b.With(Iron, Atlas.Metal);
        foreach (float z in new[] { -half * 0.6f, half * 0.6f }) b.Box(new(MathF.Min(side * Thick, side * (Thick + 0.012f)), low + 0.08f, z - 0.025f), new(MathF.Max(side * Thick, side * (Thick + 0.012f)), 0.02f, z + 0.025f));
    }
}
