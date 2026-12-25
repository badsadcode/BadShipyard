namespace BadShipyard.Core.Tests;

public class FloatingTests
{
    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Buoyancy_points_carry_the_ship_level_at_its_waterline(string preset, ulong seed)
    {
        var w = Ships.Of(preset, seed).Water;
        float lift = w.Points.Sum(p => p.RestVolume) * Hydrostatics.WaterDensity;
        Assert.InRange(lift / w.Mass, 0.98f, 1.02f);
        var centre = w.Points.Aggregate(Vector3.Zero, (sum, p) => sum + p.Position * p.RestVolume) / w.Points.Sum(p => p.RestVolume);
        Assert.True(MathF.Abs(centre.X - w.CentreOfGravity.X) < 0.01f && MathF.Abs(centre.Z - w.CentreOfGravity.Z) < 0.05f, $"{centre} under {w.CentreOfGravity}");
        Assert.True(w.Stability > 0.2f, $"metacentric height {w.Stability}");
        Assert.True(w.Inertia is { X: > 0, Y: > 0, Z: > 0 });
    }

    /// <summary>A plain simulation, as a game would do it: pushed down and heeled over, the ship comes back up.</summary>
    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void A_pushed_ship_comes_back_to_its_waterline(string preset)
    {
        var w = Ships.Of(preset).Water;
        float y = -0.15f, speed = 0, roll = 0.2f, spin = 0;
        const float dt = 1 / 120f, g = 9.81f;
        for (int i = 0; i < 120 * 40; i++)
        {
            float force = -w.Mass * g, torque = 0;
            foreach (var p in w.Points)
            {
                var arm = Vector3.Transform(p.Position - w.CentreOfGravity, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll));
                float push = Hydrostatics.WaterDensity * g * p.Area * Math.Clamp(-(arm.Y + w.CentreOfGravity.Y + y), 0, p.Height);
                force += push;
                torque += arm.X * push;
            }
            speed += (force / w.Mass - speed * 1.5f) * dt;
            spin += (torque / w.Inertia.Z - spin * 1.0f) * dt;
            y += speed * dt; roll += spin * dt;
        }
        Assert.Equal(0, y, 0.03f);
        Assert.Equal(0, roll, 0.02f);
    }
}
