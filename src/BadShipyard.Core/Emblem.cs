using System.Numerics;

namespace BadShipyard.Core;

/// <summary>A skull over crossed bones, painted on a flag or carved on a stern.</summary>
public static class Emblem
{
    /// <param name="on">A place on the surface: right and up, with the skull about 1.4 wide and 1.9 high around the middle, and how far off the surface.</param>
    public static void Skull(MeshBuilder b, Func<Vector2, float, Vector3> on, Vector3 facing, Vector3 bone, Vector3 dark, bool close, Band band, float relief = 0.012f)
    {
        void Patch(Vector3 color, float off, params Vector2[] at) => b.With(color, band).Face([.. at.Select(p => on(p, off))], [.. at.Select(p => band.Uv(p.X * 0.2f + 0.5f, Geo.Clamp01(0.5f + p.Y * 0.3f)))], facing);
        Vector2[] Disc(float x, float y, float w, float h, int n) => [.. Enumerable.Range(0, n).Select(i => new Vector2(x + w * MathF.Cos(MathF.Tau * i / n), y + h * MathF.Sin(MathF.Tau * i / n)))];
        int round = close ? 12 : 6;
        foreach (int way in new[] { 1, -1 })
        {
            // A bone from corner to corner, in pieces that follow the surface.
            Vector2 from = new(-1.25f, -0.95f * way - 0.35f), to = new(1.25f, 0.95f * way - 0.35f), across = Vector2.Normalize(new(from.Y - to.Y, to.X - from.X)) * 0.11f;
            const int pieces = 3;
            for (int i = 0; i < pieces; i++) { Vector2 p = Vector2.Lerp(from, to, i / (float)pieces), q = Vector2.Lerp(from, to, (i + 1f) / pieces); Patch(bone * 0.92f, relief, p - across, q - across, q + across, p + across); }
            if (close) foreach (var end in new[] { from, to }) foreach (int k in new[] { 1, -1 }) Patch(bone * 0.92f, relief + 0.001f, Disc(end.X + across.X * k * 1.1f, end.Y + across.Y * k * 1.1f, 0.15f, 0.15f, 6));
        }
        Patch(bone, relief + 0.01f, Disc(0, 0.32f, 0.72f, 0.66f, round));
        Patch(bone, relief + 0.012f, new(-0.36f, -0.62f), new(0.36f, -0.62f), new(0.42f, -0.05f), new(-0.42f, -0.05f));
        if (!close) return;
        foreach (int k in new[] { 1, -1 }) Patch(dark, relief + 0.022f, Disc(0.29f * k, 0.22f, 0.19f, 0.2f, 8));
        Patch(dark, relief + 0.022f, new(-0.09f, -0.16f), new(0.09f, -0.16f), new(0, 0.05f));
        foreach (float x in new[] { -0.17f, 0, 0.17f }) Patch(dark, relief + 0.022f, new(x - 0.018f, -0.62f), new(x + 0.018f, -0.62f), new(x + 0.018f, -0.36f), new(x - 0.018f, -0.36f));
    }
}
