using System.Numerics;

namespace BadShipyard.Core;

/// <summary>
/// One long oar that steers and pushes: over a flat stern or a raft's end on a forked post, or on the starboard quarter of a pointed boat,
/// where a gondolier stands behind it.
/// </summary>
public sealed class SweepFeature(ShipDesign design) : Feature(design)
{
    private const float Turned = 35;
    private bool Astern => Form.HasTransom;
    private DeckArea Stern => D.Decks.MinBy(d => d.Z0)!;

    private Vector3 Pivot
    {
        get
        {
            float floor = Stern.Height(Stern.Z0);
            if (Astern) { float rail = D.EndTop(0); return new(0, MathF.Max(rail + 0.14f, floor + 0.8f), Form.SternZ(rail) + (R.Hull == HullKind.Raft ? 0.3f : Form.Wall * 0.5f)); }
            float z = Stern.Z0 + 0.62f, side = Form.RailAt(z);
            return new(-Form.HalfBreadth(z, side) + Form.Wall * 0.5f, MathF.Max(side + 0.3f, floor + 0.7f), z);
        }
    }

    /// <summary>Metres outboard and inboard, and degrees down.</summary>
    private (float Out, float In, float Down) Oar(Vector3 pivot)
    {
        float deep = pivot.Y + 0.35f, reach = Math.Clamp(deep / MathF.Sin(Geo.Radians(Astern ? 24 : 27)), 1.7f, 6);
        return (reach, Math.Clamp(reach * 0.42f, 0.9f, 1.7f), MathF.Asin(MathF.Min(0.95f, deep / reach)) * 180 / MathF.PI);
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        var p = Pivot;
        var (reach, inboard, down) = Oar(p);
        Quaternion Held(float t)
        {
            float a = MathF.Tau * t;
            return Geo.Turn(Vector3.UnitY, 13 * MathF.Sin(a)) * Geo.Turn(Vector3.UnitX, -down) * Geo.Turn(Vector3.UnitZ, 24 * MathF.Cos(a));
        }
        ship.Add("rudder", "rudder", "Swivel", p);
        // Beside the grip, where there is floor.
        float z = Math.Clamp(p.Z + inboard * 0.8f, Stern.Z0 + 0.3f, Stern.Z1 - 0.3f), floor = D.FloorAt(z), x = Astern ? MathF.Min(0.4f, MathF.Max(0, Form.Inside(z, floor) - 0.3f)) : 0;
        ship.Add("sweep", "oar", "Sweep oar", Vector3.Zero, Held(0), "rudder", use: new Interaction(new(x, floor, z), p, "Steer"), box: (new(-0.12f, -0.12f, -reach), new(0.12f, 0.12f, inboard)));
        ship.Turns("steer", "rudder", "Sweep oar", Vector3.UnitY, -Turned, Turned, 0, 1.8f);
        ship.UsedAt("sweep");
        ship.Controls.Add(new Control("scull", "sweep", "Scull", "cycle", Vector3.UnitY, 0, 1, 0, "strokes", 1.8f, true, [ShipStructure.Sampled("sweep", TrackPath.Rotation, 12, t => { var q = Held(t); return new Vector4(q.X, q.Y, q.Z, q.W); })]));
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        var p = Pivot;
        var (reach, inboard, _) = Oar(p);
        float r = 0.018f + reach * 0.0042f, blade = reach * 0.3f, wide = 0.055f + reach * 0.016f;
        var b = parts["sweep"];
        b.With(Colors.Spar, Atlas.Timber);
        if (detail.Level < 2)
        {
            b.Tube([new(0, 0, inboard), new(0, 0, inboard - 0.35f), new(0, 0, inboard - 0.4f), new(0, 0, -reach + blade)], k => k < 2 ? r * 0.65f : k == 2 ? r : r * 0.85f, detail.Close ? Math.Clamp(detail.Round, 5, 7) : 3);
            Vector3[] Ring(float z, float half, float thick) => [new(-half, -thick, z), new(half, -thick, z), new(half, thick, z), new(-half, thick, z)];
            b.With(Colors.Spar * 0.9f, Atlas.Timber).Loft([Ring(-reach + blade + 0.05f, r * 0.8f, r * 0.8f), Ring(-reach + blade * 0.6f, wide, 0.014f), Ring(-reach, wide * 1.1f, 0.008f)]);
        }
        else b.Beam(new(0, 0, inboard), new(0, 0, -reach), r * 2.4f, r * 1.8f, Vector3.UnitY, false);

        // The post and its fork stand on the hull.
        if (detail.Level > 1) return;
        float foot = Astern ? D.EndTop(0) - 0.05f : Form.RailAt(p.Z) - 0.05f, thick2 = 0.03f + R.Length * 0.002f, gap = r + 0.012f;
        parts.Hull.With(Astern ? Colors.Trim : Colors.Spar, Atlas.Timber).Box(new(p.X - thick2, foot, p.Z - thick2), new(p.X + thick2, p.Y - r - 0.005f, p.Z + thick2), false);
        if (detail.Close)
            foreach (int side in new[] { -1, 1 }) parts.Hull.Beam(new(p.X + side * gap * 0.7f, p.Y - r - 0.04f, p.Z), new(p.X + side * (gap + 0.02f), p.Y + r + 0.05f, p.Z), 0.03f, thick2 * 1.5f, Vector3.UnitZ);
    }
}
