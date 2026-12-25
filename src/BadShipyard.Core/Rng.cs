namespace BadShipyard.Core;

/// <summary>SplitMix64. Every feature forks its own stream, so a change to one does not reshuffle the others.</summary>
public sealed class Rng(ulong seed)
{
    private ulong _state = seed;

    public static Rng For(ulong seed, string topic)
    {
        ulong hash = 14695981039346656037UL;
        foreach (char c in topic) hash = (hash ^ c) * 1099511628211UL;
        return new Rng(Mix(seed ^ hash));
    }

    public ulong Next() => Mix(_state += 0x9E3779B97F4A7C15UL);
    public float Value() => (Next() >> 40) / (float)(1 << 24);
    public float Range(float min, float max) => min + (max - min) * Value();
    public float Signed() => Value() * 2 - 1;
    public bool Chance(float probability) => Value() < probability;
    public int Index(int count) => (int)(Next() % (ulong)count);

    internal static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}

public static class Noise
{
    /// <summary>Smooth value noise from 0 to 1, one feature per unit. A positive <paramref name="period"/> makes it repeat along x.</summary>
    public static float Value(float x, float y, ulong seed, int period = 0)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float fx = Fade(x - xi), fy = Fade(y - yi);
        return Geo.Lerp(Geo.Lerp(At(xi, yi), At(xi + 1, yi), fx), Geo.Lerp(At(xi, yi + 1), At(xi + 1, yi + 1), fx), fy);

        float At(int cx, int cy)
        {
            if (period > 0) cx = ((cx % period) + period) % period;
            return (Rng.Mix(seed ^ (ulong)(uint)cx * 0xD6E8FEB86659FD93UL ^ (ulong)(uint)cy * 0xA0761D6478BD642FUL) >> 40) / (float)(1 << 24);
        }
    }

    private static float Fade(float t) => t * t * (3 - 2 * t);
}
