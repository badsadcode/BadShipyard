using System.Globalization;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using BadShipyard.Core;
using Rect = Avalonia.Rect;

namespace BadShipyard.App;

/// <summary>Draws what a game reads from the exported files over the picture: places to use things, floating, collision.</summary>
public sealed class Overlay : Avalonia.Controls.Control
{
    private static readonly IBrush Yellow = Brush.Parse("#F2C14E"), Blue = Brush.Parse("#6FC3F0"), White = Brush.Parse("#F4F1E8"), Back = Brush.Parse("#C014181C");
    private static readonly IPen UsePen = new Pen(Yellow, 1.5), Thin = new Pen(Brush.Parse("#80F2C14E"), 1), BluePen = new Pen(Blue, 1.5), Solid = new Pen(Brush.Parse("#A0FF7F6E"), 1), WhitePen = new Pen(White, 1.5);
    private static readonly Typeface Face = new("fonts:Inter#Inter");

    public ShipViewport? Viewport { get; set; }
    public bool Places { get; set; }
    public bool Floating { get; set; }
    public bool Collision { get; set; }

    public Overlay() { IsHitTestVisible = false; ClipToBounds = true; }

    public override void Render(DrawingContext g)
    {
        if (Viewport is not { Ship: { } ship } view) return;
        if (Collision) foreach (var (a, b, c) in ship.Walk.Triangles()) { Line(g, view, Solid, a, b); Line(g, view, Solid, b, c); Line(g, view, Solid, c, a); }
        if (Floating && !ship.Design.IsWreck) DrawFloating(g, view, ship);
        if (Places) DrawPlaces(g, view, ship);
    }

    private static void Line(DrawingContext g, ShipViewport view, IPen pen, Vector3 a, Vector3 b)
    {
        if (view.Project(a) is { } p && view.Project(b) is { } q) g.DrawLine(pen, p, q);
    }

    private static void DrawFloating(DrawingContext g, ShipViewport view, Ship ship)
    {
        var form = ship.Design.Form;
        float length = ship.Design.R.Length;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3? last = null;
            for (int i = 0; i <= 60; i++)
            {
                float z = Geo.Lerp(-length / 2, length / 2, i / 60f), half = form.HalfBreadth(z, 0);
                Vector3? now = half > 0 ? new(side * half, 0, z) : null;
                if (last is { } a && now is { } b) Line(g, view, BluePen, a, b);
                last = now;
            }
        }
        foreach (var p in ship.Water.Points)
        {
            Line(g, view, BluePen, p.Position, p.Position with { Y = 0 });
            if (view.Project(p.Position) is { } at) g.DrawEllipse(Blue, null, at, 4, 4);
        }
        var taken = new List<Rect>();
        Mark(ship.Water.CentreOfGravity, $"Weight {ship.Water.Mass / 1000:F1} t");
        Mark(ship.Water.CentreOfBuoyancy, "Lift");

        void Mark(Vector3 point, string text)
        {
            if (view.Project(point) is not { } at) return;
            g.DrawEllipse(null, WhitePen, at, 7, 7);
            g.DrawLine(WhitePen, at - new Point(10, 0), at + new Point(10, 0));
            g.DrawLine(WhitePen, at - new Point(0, 10), at + new Point(0, 10));
            Label(g, taken, at, text, White);
        }
    }

    private static void DrawPlaces(DrawingContext g, ShipViewport view, Ship ship)
    {
        var labels = new List<(Point At, string Text, double Far)>();
        foreach (var part in ship.Structure.Parts)
        {
            if (part.Use is not { } use) continue;
            if (view.Project(use.Look) is not { } at) continue;
            if (view.Project(use.Stand) is { } feet)
            {
                g.DrawLine(Thin, feet, at);
                // Two footprints' worth of a circle on the floor.
                var ring = new StreamGeometry();
                using (var pen = ring.Open())
                    for (int i = 0; i <= 12; i++)
                    {
                        float a = MathF.Tau * i / 12;
                        if (view.Project(use.Stand + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 0.2f) is not { } p) continue;
                        if (i == 0) pen.BeginFigure(p, false); else pen.LineTo(p);
                    }
                g.DrawGeometry(null, Thin, ring);
            }
            g.DrawEllipse(Yellow, null, at, 4, 4);
            labels.Add((at, $"{use.Verb} · {part.Label}", part.Type is "seat" or "oar" or "mooring" ? 1 : 0));
        }
        var taken = new List<Rect>();
        foreach (var (at, text, _) in labels.OrderBy(l => l.Far)) Label(g, taken, at, text, Yellow);
    }

    /// <summary>Text beside a point, left out where it would cover another.</summary>
    private static void Label(DrawingContext g, List<Rect> taken, Point at, string text, IBrush brush)
    {
        var words = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 11.5, brush);
        foreach (var by in new[] { new Point(10, -words.Height / 2), new Point(-10 - words.Width, -words.Height / 2), new Point(-words.Width / 2, -words.Height - 9), new Point(-words.Width / 2, 9) })
        {
            var box = new Rect(at + by, new Size(words.Width, words.Height)).Inflate(new Thickness(5, 2));
            if (taken.Any(box.Intersects)) continue;
            taken.Add(box);
            g.DrawRectangle(Back, null, box, 4, 4);
            g.DrawText(words, at + by);
            return;
        }
    }
}
