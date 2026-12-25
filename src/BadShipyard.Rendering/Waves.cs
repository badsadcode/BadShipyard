using System.Numerics;
using BadShipyard.Core;

namespace BadShipyard.Rendering;

/// <summary>A few long waves. The same sum moves the water in the shader and the ship on it.</summary>
public static class Waves
{
    /// <summary>Direction x, direction z, length and height at full strength, in metres.</summary>
    public static readonly Vector4[] Trains = [new(0.80f, 0.60f, 19, 0.34f), new(0.98f, -0.20f, 11, 0.17f), new(0.30f, 0.954f, 7.3f, 0.09f), new(-0.55f, 0.835f, 4.6f, 0.05f)];

    public static float Height(float x, float z, float time, float strength)
    {
        float sum = 0;
        foreach (var w in Trains)
        {
            float k = MathF.Tau / w.Z;
            sum += w.W * MathF.Sin(k * (w.X * x + w.Y * z) - MathF.Sqrt(9.81f * k) * time);
        }
        return sum * strength;
    }

    /// <summary>Where a ship lies on the waves, from the height of the water at its buoyancy points.</summary>
    public static Matrix4x4 Ride(Ship ship, float time, float strength)
    {
        if (strength <= 0 || ship.Design.IsWreck) return Matrix4x4.Identity;
        float heave = 0, weight = 0, pitch = 0, roll = 0, longways = 0, sideways = 0;
        var centre = ship.Water.CentreOfBuoyancy;
        foreach (var p in ship.Water.Points)
        {
            float h = Height(p.Position.X, p.Position.Z, time, strength), dz = p.Position.Z - centre.Z;
            heave += h * p.Area; weight += p.Area;
            pitch += h * dz * p.Area; longways += dz * dz * p.Area;
            roll += h * p.Position.X * p.Area; sideways += p.Position.X * p.Position.X * p.Area;
        }
        // Slopes of the plane that fits the water best.
        return Matrix4x4.CreateRotationX(-MathF.Atan(pitch / longways) * 0.9f) * Matrix4x4.CreateRotationZ(MathF.Atan(roll / sideways) * 0.8f) * Matrix4x4.CreateTranslation(0, heave / weight, 0);
    }
}
