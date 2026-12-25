using System.Globalization;
using System.Numerics;

namespace BadShipyard.Core;

/// <summary>
/// Small helpers. Everywhere: metres, right-handed, +Y up, the bow towards +Z, so port is +X and starboard -X.
/// Y = 0 is the waterline the ship was designed for.
/// </summary>
public static class Geo
{
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static float Clamp01(float v) => Math.Clamp(v, 0, 1);
    public static float Smooth(float t) { t = Clamp01(t); return t * t * (3 - 2 * t); }
    public static float Radians(float degrees) => degrees * MathF.PI / 180;
    public static int Round(float v) => (int)MathF.Round(v);
    public static Vector3 Mirror(Vector3 v) => v with { X = -v.X };
    public static Vector3 Safe(Vector3 v, Vector3 fallback) => v.LengthSquared() > 1e-14f ? Vector3.Normalize(v) : fallback;
    public static Quaternion Turn(Vector3 axis, float degrees) => Quaternion.CreateFromAxisAngle(axis, Radians(degrees));

    /// <summary>The rotation that takes +Y to <paramref name="up"/> without more twist than needed.</summary>
    public static Quaternion Upright(Vector3 up)
    {
        up = Vector3.Normalize(up);
        var axis = Vector3.Cross(Vector3.UnitY, up);
        float w = 1 + up.Y;
        return w < 1e-5f ? Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI) : Quaternion.Normalize(new Quaternion(axis, w));
    }

    /// <summary>The first value in [low, high] for which <paramref name="reached"/> holds, given that it stays true from there on.</summary>
    public static float Bisect(float low, float high, Func<float, bool> reached)
    {
        for (int i = 0; i < 26; i++)
        {
            float middle = (low + high) / 2;
            if (reached(middle)) high = middle; else low = middle;
        }
        return high;
    }

    /// <summary>"#rrggbb" to 0..1 sRGB.</summary>
    public static Vector3 Color(string hex)
    {
        if (hex.Length != 7 || hex[0] != '#' || !uint.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v))
            throw new FormatException($"'{hex}' is not a colour like #a08a58.");
        return new Vector3(v >> 16, v >> 8 & 255, v & 255) / 255;
    }
}

/// <summary>An area seen from above.</summary>
public readonly record struct Rect(float MinX, float MinZ, float MaxX, float MaxZ)
{
    public static Rect Wide(float half, float z0, float z1) => new(-half, z0, half, z1);
    public float Width => MaxX - MinX;
    public float Length => MaxZ - MinZ;
    public bool Contains(float x, float z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
}
