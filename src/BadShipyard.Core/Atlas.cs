using System.Numerics;

namespace BadShipyard.Core;

/// <summary>A strip of the texture. It repeats along U; across V it does not, so faces are cut to fit.</summary>
/// <param name="Length">Metres along U for one repeat.</param>
/// <param name="Boards">Boards lying side by side in the strip.</param>
public sealed record Band(string Name, int Top, int Height, float Length, int Boards)
{
    /// <param name="along">Metres.</param>
    /// <param name="across">0 to 1 over the strip.</param>
    public Vector2 Uv(float along, float across) => new(along / Length, (Top + 0.5f + Geo.Clamp01(across) * (Height - 1)) / Atlas.Size);
}

/// <summary>
/// The one texture that every ship shares. It holds only light and dark: seams, grain, weave. Colours come from the vertices,
/// so a harbour full of different ships needs one material.
/// </summary>
public static class Atlas
{
    public const int Size = 1024;
    private const int Pad = 8;

    public static readonly Band Boards = new("boards", 8, 240, 4, 8);
    public static readonly Band Strakes = new("strakes", 264, 208, 4, 4);
    public static readonly Band Timber = new("timber", 488, 128, 3, 1);
    public static readonly Band Cloth = new("cloth", 632, 160, 3, 1);
    public static readonly Band Rope = new("rope", 808, 32, 0.5f, 1);
    public static readonly Band Metal = new("metal", 856, 48, 1, 1);
    public static readonly Band Paint = new("paint", 920, 48, 3, 1);
    public static readonly Band Plain = new("plain", 984, 24, 1, 1);
    public static readonly Band[] Bands = [Boards, Strakes, Timber, Cloth, Rope, Metal, Paint, Plain];

    private static readonly Lazy<(Image Color, Image Normal)> Painted = new(Paint_);
    public static Image Color => Painted.Value.Color;
    public static Image Normal => Painted.Value.Normal;

    private static (Image, Image) Paint_()
    {
        var light = new float[Size * Size];
        var height = new float[Size * Size];
        Array.Fill(light, 1);
        foreach (var band in Bands)
            Parallel.For(band.Top - Pad, Math.Min(Size, band.Top + band.Height + Pad), y =>
            {
                // The padding repeats the outermost row, so that small mip levels do not mix neighbours.
                int row = Math.Clamp(y - band.Top, 0, band.Height - 1);
                for (int x = 0; x < Size; x++) (light[y * Size + x], height[y * Size + x]) = Shade(band, x, row);
            });
        var color = new Image(Size, Size);
        var normal = new Image(Size, Size);
        Parallel.For(0, Size, y =>
        {
            for (int x = 0; x < Size; x++)
            {
                float l = light[y * Size + x];
                // Dark parts lean to brown, which keeps seams from looking like pencil lines.
                color.Set(x, y, new Vector3(l, MathF.Pow(l, 1.12f), MathF.Pow(l, 1.25f)));
                float Height(int px, int py) => height[Math.Clamp(py, 0, Size - 1) * Size + (px + Size) % Size];
                var n = Vector3.Normalize(new Vector3(Height(x - 1, y) - Height(x + 1, y), Height(x, y + 1) - Height(x, y - 1), 0.55f));
                normal.Set(x, y, n * 0.5f + new Vector3(0.5f));
            }
        });
        return (color, normal);
    }

    /// <returns>Brightness and height, both 0 to 1.</returns>
    private static (float Light, float Height) Shade(Band band, int x, int row)
    {
        float u = x / (float)Size;
        switch (band.Name)
        {
            case "boards" or "strakes":
            {
                int tall = band.Height / band.Boards, board = Math.Min(row / tall, band.Boards - 1), y = row - board * tall;
                ulong key = Rng.Mix((ulong)(band.Top * 31 + board));
                float edge = MathF.Min(y, tall - 1 - y);
                // Every board has a joint somewhere, fastened on both sides.
                float joint = ((board * 0.382f + 0.13f) % 1) * Size, off = MathF.Abs(x - joint);
                off = MathF.Min(off, Size - off);
                bool second = x < joint;
                float grain = Grain(u, y, key + (second ? 77UL : 0));
                float l = 0.90f + (key % 100 / 100f - 0.5f) * 0.10f + (second ? 0.03f : 0) - grain * 0.17f;
                float h = 0.7f - grain * 0.18f;
                float seam = Geo.Smooth(1 - edge / 2.4f) * 0.75f + Geo.Smooth(1 - off / 1.8f) * 0.65f;
                l *= 1 - Geo.Clamp01(seam) * 0.62f;
                h -= Geo.Clamp01(seam) * 0.7f;
                float nailY = MathF.Min(MathF.Abs(y - tall * 0.25f), MathF.Abs(y - tall * 0.75f)), nail = MathF.Sqrt((off - 9) * (off - 9) + nailY * nailY);
                float rib = MathF.Abs((x + 128) % 256 - 128);
                nail = MathF.Min(nail, MathF.Sqrt(rib * rib + nailY * nailY));
                if (nail < 2.4f) { l *= 0.62f; h -= 0.15f; }
                return (l, h);
            }
            case "timber":
            {
                float grain = Grain(u, row * 0.8f, 4242);
                return (0.93f - grain * 0.2f, 0.7f - grain * 0.22f);
            }
            case "cloth":
            {
                float weave = ((x / 2 + row / 2) & 1) * 0.025f, fold = Noise.Value(u * 6, row / 60f, 99, 6) * 0.05f + Noise.Value(u * 50, row / 7f, 98, 50) * 0.02f;
                float edge = MathF.Min(row, band.Height - 1 - row);
                bool stitch = edge is > 6 and < 8.5f && x % 12 < 8;
                float l = 0.97f - weave - fold - (edge < 5 ? 0.10f : 0) - (stitch ? 0.16f : 0);
                return (l, 0.5f + weave * 2 + (edge < 5 ? 0.2f : 0));
            }
            case "rope":
            {
                float twist = MathF.Sin((u * 8 + row / 32f) * MathF.Tau) * 0.5f + 0.5f;
                return (0.68f + twist * 0.3f, twist * 0.5f);
            }
            case "metal":
            {
                float dent = Noise.Value(u * 60, row / 12f, 7, 60);
                return (0.80f + dent * 0.18f, dent * 0.25f);
            }
            case "paint":
            {
                float brush = Noise.Value(u * 24, row / 2.2f, 55, 24);
                return (0.95f - brush * 0.08f, brush * 0.12f);
            }
            default: return (1, 0.5f);
        }
    }

    private static float Grain(float u, float y, ulong key)
    {
        float wander = Noise.Value(u * 10, y / 14f, key, 10) * 5;
        float fine = Noise.Value(u * 30, (y + wander) * 0.75f, key + 1, 30), broad = Noise.Value(u * 14, (y + wander) * 0.22f, key + 2, 14);
        return fine * 0.55f + broad * 0.45f;
    }
}
