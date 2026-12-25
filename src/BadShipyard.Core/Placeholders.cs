using System.Numerics;

namespace BadShipyard.Core;

/// <summary>
/// Plain shapes for places that a game fills with models of its own. The editor and its pictures show them; they are never exported and do not count as triangles of the ship.
/// </summary>
public static class Placeholders
{
    private static readonly Vector3 Paint = new(0.36f, 0.72f, 0.95f);

    /// <summary>By the part they go along with; "hull" for what stands still.</summary>
    public static IReadOnlyDictionary<string, MeshData> For(Ship ship)
    {
        var parts = new PartMeshes(ship.Design.R.Look == Look.LowPoly, null);
        foreach (var prop in ship.Structure.Props.Where(p => p.Empty)) Object(parts["hull"].With(Paint, Atlas.Metal), prop);
        foreach (var part in ship.Structure.Parts.Where(p => p.Type == "ropes")) Ropes(parts[part.Id].With(Paint, Atlas.Metal));
        return parts.Build();
    }

    private static void Object(MeshBuilder b, ShipProp prop)
    {
        Vector3 s = prop.Size;
        Vector3 P(float x, float y, float z) => Vector3.Transform(new(x, y, z), prop.Place);
        switch (prop.Type)
        {
            case "shot_rack":
                b.Tube([P(0, s.Y * 0.2f, -s.Z / 2), P(0, s.Y * 0.2f, s.Z / 2)], _ => s.Y * 0.2f, 4);
                for (int i = 0; i < 6; i++)
                {
                    float r = s.Y * 0.33f, z = (i - 2.5f) / 6 * s.Z;
                    b.Tube([P(0, s.Y - 2 * r, z), P(0, s.Y - 1.6f * r, z), P(0, s.Y - r, z), P(0, s.Y - 0.4f * r, z), P(0, s.Y, z)], k => r * (k is 0 or 4 ? 0.2f : k == 2 ? 1 : 0.8f), 8);
                }
                break;
            case "match_tub":
                b.Tube([P(0, 0, 0), P(0, 0.3f, 0)], k => s.X / 2 * (k == 0 ? 1 : 0.86f), 12);
                b.Tube([P(0, 0.3f, 0), P(0.05f, s.Y, 0)], _ => 0.014f, 6);
                break;
            default:
                b.Tube([P(0, 0, 0), P(0, s.Y, 0)], _ => MathF.Min(s.X, s.Z) / 2, 4);
                break;
        }
    }

    /// <summary>Round the back of the carriage to a ring at each side of the port.</summary>
    private static void Ropes(MeshBuilder b)
    {
        float wall = BroadsideFeature.Side - BroadsideFeature.RopesAt.Z;
        Vector3[] half = [new(0.66f, 0.32f, wall), new(0.46f, 0.18f, wall * 0.66f), new(0.29f, 0.03f, wall * 0.45f), new(0.27f, 0.02f, 0.05f), new(0.2f, 0, -0.02f)];
        b.Tube([.. half, .. half.Reverse().Select(p => p with { X = -p.X })], _ => 0.018f, 6);
    }
}
