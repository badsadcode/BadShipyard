using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Someone on board: walks on the collision mesh, is stopped by closed doors and finds the things within reach.</summary>
public sealed class Passenger
{
    private const float EyeHeight = 1.65f, Clearance = 0.12f;
    private readonly Ship _ship;
    private readonly Walker _walker;

    public Vector3 Feet { get; private set; }
    /// <summary>The seat or bed this person is on.</summary>
    public ShipPart? Seat { get; private set; }

    public Passenger(Ship ship, Vector3? start = null)
    {
        _ship = ship;
        _walker = new Walker(ship.Walk);
        Feet = start is { } s && _walker.Ground(s.X, s.Z, s.Y) is { } y && _walker.Fits(s with { Y = y }) ? s with { Y = y } : ship.Structure["boarding_port"].Use!.Stand;
    }

    public Vector3 Eye => Seat is { } seat ? seat.Position + new Vector3(0, seat.Type == "seat" ? 0.78f : 0.55f, 0) : Feet + new Vector3(0, EyeHeight, 0);

    public void Move(Vector2 by, Pose pose)
    {
        if (by == Vector2.Zero) return;
        Seat = null;
        int steps = Math.Max(1, (int)MathF.Ceiling(by.Length() / 0.06f));
        for (int i = 0; i < steps; i++)
        {
            var next = _walker.Move(Feet, by / steps);
            // Whoever already stands in a door may leave it either way.
            if (InDoor(next, pose) && !InDoor(Feet, pose)) return;
            Feet = next;
        }
    }

    public void Sit(ShipPart part) => Seat = Seat?.Id == part.Id ? null : part;

    private bool InDoor(Vector3 feet, Pose pose)
    {
        foreach (var part in _ship.Structure.Parts)
        {
            if (part.Box is not { } box || part.Type is not ("door" or "hatch") || !Matrix4x4.Invert(pose[part.Id], out var local)) continue;
            foreach (float level in new[] { 0.4f, 1.0f, 1.65f })
            {
                var p = Vector3.Transform(feet + new Vector3(0, level, 0), local);
                if (Vector3.Clamp(p, box.Min - new Vector3(Clearance), box.Max + new Vector3(Clearance)) == p) return true;
            }
        }
        return false;
    }

    /// <summary>What this person can use from here, looking in a direction: the thing closest to the middle of the view.</summary>
    public ShipPart? Within(Vector3 ahead)
    {
        if (Seat is not null) return Seat;
        ShipPart? best = null;
        float most = 0.35f;
        foreach (var part in _ship.Structure.Parts)
        {
            if (part.Use is not { } use || part.Type == "boarding") continue;
            if (MathF.Abs(use.Stand.Y - Feet.Y) > 0.9f) continue;
            float away = MathF.Min(Vector3.Distance(use.Stand, Feet), Vector3.Distance(use.Look, Eye) - 0.5f);
            if (away > 0.9f) continue;
            float score = Vector3.Dot(Geo.Safe(use.Look - Eye, ahead), ahead) - away * 0.25f;
            if (score > most) (best, most) = (part, score);
        }
        return best;
    }

    /// <summary>The controls worked at a part: its own, or those that are used there.</summary>
    public static IReadOnlyList<Control> ControlsAt(ShipStructure ship, string part) => [.. ship.Controls.Where(c => (c.UsedAt ?? c.Part) == part || c.Loop && c.Tracks.Any(t => t.Part == part)).Where(c => c.Kind != "fill")];
}
