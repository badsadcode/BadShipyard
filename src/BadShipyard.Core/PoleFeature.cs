using System.Numerics;

namespace BadShipyard.Core;

/// <summary>A long pole to push the boat along where one can reach the ground. It stands beside the stern, its foot on the bottom.</summary>
public sealed class PoleFeature(ShipDesign design) : Feature(design)
{
    /// <summary>How deep the water is that the pole was cut for.</summary>
    private const float Water = 1.4f;
    private const float Above = 0.75f;

    private (Vector3 Hand, Vector3 Foot, Vector3 Stand) Place()
    {
        var stern = D.Decks.MinBy(d => d.Z0)!;
        float z = MathF.Min(stern.Z0 + 0.55f, (stern.Z0 + stern.Z1) / 2), floor = stern.Height(z), rail = Form.RailAt(z), side = Form.HalfBreadth(z, rail);
        float x = MathF.Max(0, Form.Inside(z, floor) - 0.45f);
        // From the hands past the outer edge of the rail to the ground.
        Vector3 edge = new(-side - 0.06f, rail, z), hand = new(-MathF.Max(0.1f, MathF.Min(side - 0.02f, x + 0.42f)), floor + 1.25f, z), down = Vector3.Normalize(edge - hand);
        return (hand, hand + down * ((hand.Y + Water) / -down.Y), new(-x, floor, z));
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        var (hand, foot, stand) = Place();
        ship.Add("pole", "pole", "Pole", hand, Turn(hand - foot), use: new Interaction(stand, hand, "Push"));
        // The boat glides on while the foot stays where it is; then the pole comes up and goes down again further ahead.
        (Vector3 Hand, Quaternion Turn) At(float t)
        {
            float back = t < 0.6f ? Geo.Smooth(t / 0.6f) : 1 - Geo.Smooth((t - 0.6f) / 0.4f), up = t < 0.6f ? 0 : MathF.Sin((t - 0.6f) / 0.4f * MathF.PI);
            Vector3 f = foot + new Vector3(0, up * Water * 0.8f, -1.3f * back), h = hand + new Vector3(0, up * 0.3f, -0.35f * back);
            // The hands climb down the pole as it leans.
            return (f + Vector3.Normalize(h - f) * Vector3.Distance(hand, foot), Turn(h - f));
        }
        const int steps = 20;
        ship.Controls.Add(new Control("pole", "pole", "Pole", "cycle", Vector3.UnitY, 0, 1, 0, "strokes", 3.4f, true,
        [
            ShipStructure.Sampled("pole", TrackPath.Position, steps, t => new Vector4(At(t).Hand, 0)),
            ShipStructure.Sampled("pole", TrackPath.Rotation, steps, t => { var q = At(t).Turn; return new Vector4(q.X, q.Y, q.Z, q.W); }),
        ]));
    }

    private static Quaternion Turn(Vector3 up) => Geo.Upright(up);

    public override void Build(PartMeshes parts, Detail detail)
    {
        var (hand, foot, _) = Place();
        float low = -Vector3.Distance(hand, foot);
        const float r = 0.022f;
        var b = parts["pole"].With(Colors.Spar, Atlas.Timber);
        b.Tube([new(0, low, 0), new(0, Above, 0)], k => k == 0 ? r * 1.15f : r * 0.85f, detail.Level == 0 ? Math.Clamp(detail.Round, 4, 7) : 3);
        if (detail.Close) b.With(Iron, Atlas.Metal).Tube([new(0, low - 0.01f, 0), new(0, low + 0.14f, 0)], _ => r * 1.35f, 5);
    }
}
