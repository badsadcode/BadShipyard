using System.Numerics;

namespace BadShipyard.Core;

/// <summary>A rope from shore to shore that runs over two pulleys on the starboard side. Whoever pulls on it moves the ferry.</summary>
public sealed class CableFeature(ShipDesign design) : Feature(design)
{
    /// <summary>How far the rope goes on past the ship. A game lengthens it to the shore, or hides it and draws its own between the two marks.</summary>
    private const float Beyond = 2.5f;
    private const float Wheel = 0.17f, Rope = 0.02f;

    private float Reach => R.Length * 0.32f;
    private float Along(int end) => D.MidZ + end * Reach;
    private float Side => -MathF.Max(Form.HalfBreadth(Along(1), Form.RailAt(Along(1))), Form.HalfBreadth(Along(-1), Form.RailAt(Along(-1)))) - 0.13f;
    private float High => MathF.Max(Form.RailAt(D.MidZ), D.FloorAt(D.MidZ) + 0.75f) + 0.32f;
    private static string Name(int end) => end > 0 ? "bow" : "stern";
    /// <summary>The rope lies in the groove on top of the wheels.</summary>
    private Vector3 Hub(int end) => new(Side, High - Wheel, Along(end));

    public override void Describe(ShipStructure ship, Solids solids)
    {
        float x = -(Form.Inside(D.MidZ, D.FloorAt(D.MidZ)) - 0.4f);
        ship.Add("cable", "cable", "Cable", new(Side, High, 0), use: new Interaction(new(x, D.FloorAt(D.MidZ), D.MidZ), new(Side, High, D.MidZ), "Pull"));
        var tracks = new List<Track>();
        foreach (int end in new[] { 1, -1 })
        {
            ship.Add($"pulley_{Name(end)}", "pulley", $"Pulley, {Name(end)}", Hub(end));
            ship.Add($"cable_{Name(end)}", "cable-end", $"Cable to the {(end > 0 ? "far" : "near")} shore", new(0, 0, end * (R.Length / 2 + Beyond)), parent: "cable");
            tracks.Add(ship.Turning($"pulley_{Name(end)}", Vector3.UnitX, 0, 360, 0));
        }
        // One round of a pulley moves the ferry ahead by its circumference.
        ship.Controls.Add(new Control("haul", "pulley_bow", "Haul", "cycle", Vector3.UnitX, 0, 1, 0, "turns", 1.6f, true, tracks) { UsedAt = "cable" });
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        float end = R.Length / 2 + Beyond;
        parts["cable"].With(Palette.Hemp * 0.9f, Atlas.Rope).Tube([new(0, Rope, -end), new(0, Rope, end)], _ => Rope, detail.Close ? 5 : 3, detail.Close, detail.Close);
        foreach (int which in new[] { 1, -1 })
        {
            var hub = Hub(which);
            float rail = Form.RailAt(hub.Z), side = Form.HalfBreadth(hub.Z, rail);
            int around = detail.Level switch { 0 => detail.Between(8, 16), 1 => 7, _ => 5 };
            var w = parts[$"pulley_{Name(which)}"].With(Iron * 0.9f, Atlas.Metal);
            if (detail.Close) w.Tube([new(-0.045f, 0, 0), new(-0.03f, 0, 0), new(0, 0, 0), new(0.03f, 0, 0), new(0.045f, 0, 0)], k => k switch { 0 or 4 => Wheel + 0.028f, 1 or 3 => Wheel + 0.02f, _ => Wheel }, around);
            else w.Tube([new(-0.04f, 0, 0), new(0.04f, 0, 0)], _ => Wheel + 0.01f, around);
            if (detail.Close) w.With(Colors.Accent, Atlas.Paint).Box(new(-0.05f, -0.02f, -Wheel * 0.8f), new(0.05f, 0.02f, Wheel * 0.8f));
            if (detail.Level > 1) continue;
            // A post on the rail with an arm that carries the axle.
            var b = parts.Hull.With(Colors.Trim, Atlas.Timber);
            b.Box(new(-side - 0.02f, rail - 0.35f, hub.Z - 0.07f), new(-side + 0.12f, High + 0.2f, hub.Z + 0.07f));
            if (!detail.Close) continue;
            b.With(Iron, Atlas.Metal).Tube([hub + new Vector3(-0.08f, 0, 0), new(-side + 0.02f, hub.Y, hub.Z)], _ => 0.024f, 5);
            // A guard keeps the rope from jumping out.
            b.Beam(new(-side, High + 0.1f, hub.Z), new(Side - 0.08f, High + 0.1f, hub.Z), 0.05f, 0.03f, Vector3.UnitY);
            b.Beam(new(Side - 0.08f, High + 0.1f, hub.Z), new(Side - 0.08f, hub.Y - 0.05f, hub.Z), 0.05f, 0.02f, Vector3.UnitX);
        }
    }
}

/// <summary>Loops of rope along both sides, low enough to be reached from the water.</summary>
public sealed class LifelineFeature(ShipDesign design) : Feature(design)
{
    public override void Build(PartMeshes parts, Detail detail)
    {
        if (detail.Level > 1) return;
        float aft = -R.Length * 0.38f, fore = R.Length * 0.38f, dip = MathF.Min(0.3f, R.Freeboard * 0.4f);
        int loops = Math.Max(2, Geo.Round((fore - aft) / 0.95f)), steps = detail.Close ? detail.Between(3, 7) : 3;
        foreach (int side in new[] { 1, -1 })
        {
            Vector3 On(float z, float down)
            {
                float y = Form.RailAt(z) - 0.13f - down;
                return new(side * (Form.HalfBreadth(z, y) + (R.Clinker ? 0.045f : 0.025f)), y, z);
            }
            var path = new List<Vector3>();
            for (int i = 0; i < loops; i++)
                for (int k = i == 0 ? 0 : 1; k <= steps; k++) { float s = k / (float)steps; path.Add(On(Geo.Lerp(aft, fore, (i + s) / loops), dip * (1 - MathF.Pow(2 * s - 1, 2)))); }
            parts.Hull.With(new Vector3(0.93f, 0.89f, 0.79f), Atlas.Rope).Tube(path, _ => 0.013f, 3, false, false);
            if (!detail.Close) continue;
            for (int i = 0; i <= loops; i++) { var at = On(Geo.Lerp(aft, fore, i / (float)loops), 0); parts.Hull.With(Iron, Atlas.Metal).Box(at - new Vector3(0.018f), at + new Vector3(0.018f)); }
        }
    }
}
