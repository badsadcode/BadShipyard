using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Steps in the shrouds as something to climb, for a game that lets people up. Only places; the ropes belong to the rig.</summary>
public sealed class ClimbFeature(ShipDesign design) : Feature(design)
{
    // Two feet beside each other need this much.
    private const float Narrowest = 0.3f;

    public override void Describe(ShipStructure ship, Solids solids)
    {
        foreach (var rig in RigFeature.All(D))
            foreach (int side in new[] { 1, -1 })
            {
                if (rig.Steps(side) is not { } s) continue;
                Vector3 foot = s.Feet[s.Feet.Length / 2], up = Vector3.Normalize(s.Top - foot);
                int steps = s.Heights.TakeWhile(y => Vector3.Distance(At(s.Feet[0], y), At(s.Feet[^1], y)) >= Narrowest).Count();
                if (steps < 3) continue;
                Vector3 At(Vector3 from, float y) => Vector3.Lerp(from, s.Top, (y - from.Y) / (s.Top.Y - from.Y));
                // +Y along the rope, and the climber outside of it, looking inboard.
                Vector3 port = Vector3.Normalize(Vector3.Cross(up, new Vector3(-side, 0, 0))), look = Vector3.Cross(port, up);
                var turn = Quaternion.CreateFromRotationMatrix(new Matrix4x4(port.X, port.Y, port.Z, 0, up.X, up.Y, up.Z, 0, look.X, look.Y, look.Z, 0, 0, 0, 0, 1));
                string mast = rig.Pole.Id, name = (mast == "main" ? "shrouds" : $"shrouds_{mast}") + (side > 0 ? "_port" : "_starboard");
                var part = ship.Add(name, "shrouds", $"Shrouds of the {rig.Pole.Label}, {(side > 0 ? "port" : "starboard")}", foot, turn, use: Below(foot, side, solids));
                ship.Parts[^1] = part with { Climb = new Climb((s.Heights[0] - foot.Y) / up.Y, RigFeature.StepEvery / up.Y, steps) };
            }
    }

    /// <summary>On deck by the rail, as close as chests and cargo allow.</summary>
    private Interaction? Below(Vector3 foot, int side, Solids solids)
    {
        for (int i = 0; i < 9; i++)
        {
            float z = foot.Z + (i + 1) / 2 * (i % 2 == 0 ? -0.15f : 0.15f), floor = D.FloorAt(z), room = ShipDesign.PersonRadius + 0.03f;
            float x = MathF.Min(MathF.Min(Form.Inside(z - room, floor), Form.Inside(z + room, floor)), Form.Inside(z, floor + 0.4f)) - room;
            if (x < room || solids.Occupied(new(side * x - room, floor + 0.06f, z - room), new(side * x + room, floor + 1.7f, z + room))) continue;
            return new Interaction(new(side * x, floor, z), foot + new Vector3(0, 0.6f, 0), "Climb");
        }
        return null;
    }

    public override void Build(PartMeshes parts, Detail detail) { }
}
