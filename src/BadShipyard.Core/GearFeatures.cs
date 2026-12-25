using System.Numerics;

namespace BadShipyard.Core;

/// <summary>An anchor at the bow, its rope, and a windlass on ships with a foredeck.</summary>
public sealed class AnchorFeature(ShipDesign design) : Feature(design)
{
    private float Size => Math.Clamp(0.2f + 0.038f * R.Length, 0.32f, 0.85f);
    private float Z => Form.StemZ(R.Freeboard) - 0.10f * R.Length - 0.12f;
    private Vector3 Block { get { float rail = D.TopAt(Z); return new(-Form.HalfBreadth(Z, rail) - 0.06f - Size * 0.2f, rail + 0.02f, Z); } }

    private Vector3? Capstan => CapstanFeature.Place(D);
    private Vector3? Windlass
    {
        get
        {
            if (D.Cabin is not { } c || Capstan is not null) return null;
            float mast = R.Rig is Rig.None or Rig.Square ? c.Front + 0.72f : Stick.All(D).Max(s => s.Z);
            // With room to stand between the two.
            float z = MathF.Max(Geo.Lerp(mast + 0.3f, Form.StemZ(D.DeckY(c.Fore)), 0.42f), mast + 0.0085f * R.Length + 0.9f);
            return new Vector3(0, D.DeckY(z) + 0.36f, z);
        }
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        var block = Block;
        float drop = MathF.Round(4 + R.Draft * 4), slack = 0.06f, floor = D.FloorAt(Z), x = -MathF.Max(0, Form.Inside(Z, floor) - 0.4f);
        var reach = new Vector3(x, floor, Z);
        // On open boats the bow is too narrow to stand in, so one leans over from the end of the floor.
        if (!D.Closed) { float z = MathF.Min(Z, D.Decks.Max(d => d.Z1) - 0.35f); reach = new(0, D.FloorAt(z), z); }
        ship.Add("anchor", "anchor", "Anchor", block - new Vector3(0, slack, 0), use: Windlass is null && Capstan is null ? new Interaction(reach, block, "Drop anchor") : null, box: (new(-Size * 0.35f, -Size * 1.2f, -Size * 0.5f), new(Size * 0.35f, 0, Size * 0.5f)));
        ship.Add("anchor_line", "rope", "Anchor line", block);
        var line = new Track("anchor_line", TrackPath.Scale, [0, 1], [new(1, slack, 1, 0), new(1, drop + slack, 1, 0)]);
        if (Windlass is { } at)
        {
            solids.Box(at - new Vector3(0.5f, 0.36f, 0.15f), at + new Vector3(0.5f, 0.14f, 0.15f));
            ship.Add("windlass", "capstan", "Windlass", at, use: new Interaction(new(0, D.DeckY(at.Z - 0.55f), at.Z - 0.55f), at, "Drop anchor"), box: (new(-0.5f, -0.3f, -0.3f), new(0.5f, 0.3f, 0.3f)));
            ship.Slides("anchor_drop", "anchor", "Anchor", -Vector3.UnitY, 0, drop, 0, 4, line, ship.Turning("windlass", Vector3.UnitX, 0, 1080, 0));
            ship.UsedAt("windlass");
        }
        else if (Capstan is not null)
        {
            // Pushed forwards the capstan heaves in; letting go turns it back.
            ship.Slides("anchor_drop", "anchor", "Anchor", -Vector3.UnitY, 0, drop, 0, 12, line, ship.Turning("capstan", -Vector3.UnitY, 0, drop / (MathF.Tau * CapstanFeature.Drum) * 360, 0));
            ship.UsedAt("capstan");
        }
        else ship.Slides("anchor_drop", "anchor", "Anchor", -Vector3.UnitY, 0, drop, 0, 3, line);
        // The line is stretched from a one-metre piece, so its resting shape is short.
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        if (detail.Level > 1) return;
        var b = parts["anchor"];
        float s = Size, r = s * 0.045f;
        b.With(Iron, Atlas.Metal);
        int sides = detail.Close ? 5 : 3;
        b.Tube([new(0, 0, 0), new(0, -s, 0)], _ => r, sides);
        // Arms along the hull, with flukes; the stock lies across.
        int bend = detail.Close ? 3 : 1;
        foreach (int side in new[] { -1, 1 })
        {
            b.Tube([.. Enumerable.Range(0, bend + 1).Select(i => { float a = i / (float)bend * 1.15f; return new Vector3(0, -s * 1.02f + s * 0.42f * (1 - MathF.Cos(a)), side * s * 0.42f * MathF.Sin(a) * 1.08f); })], k => r * (1.15f - 0.35f * k / bend), sides);
            if (detail.Close) b.Loft([[new(-s * 0.09f, -s * 0.86f, side * s * 0.38f), new(s * 0.09f, -s * 0.86f, side * s * 0.38f), new(s * 0.09f, -s * 0.84f, side * s * 0.34f), new(-s * 0.09f, -s * 0.84f, side * s * 0.34f)], [new(-0.004f, -s * 0.63f, side * s * 0.45f), new(0.004f, -s * 0.63f, side * s * 0.45f), new(0.004f, -s * 0.63f, side * s * 0.44f), new(-0.004f, -s * 0.63f, side * s * 0.44f)]]);
        }
        b.With(Colors.Trim, Atlas.Timber).Beam(new(-s * 0.02f, -s * 0.14f, -s * 0.38f), new(-s * 0.02f, -s * 0.14f, s * 0.38f), s * 0.09f, s * 0.09f, Vector3.UnitY);
        parts["anchor_line"].With(Palette.Hemp, Atlas.Rope).Tube([new(0, 0, 0), new(0, -1, 0)], _ => 0.012f + R.Length * 0.0006f, 3, false, false);

        var block = Block;
        float inboard = Form.HalfBreadth(Z, block.Y) - Form.Wall - 0.1f;
        parts.Hull.With(Colors.Trim, Atlas.Timber).Beam(new(block.X - 0.05f, block.Y + 0.055f, Z), new(-MathF.Max(0, inboard), block.Y + 0.055f, Z), 0.03f + Size * 0.12f, 0.025f + Size * 0.08f, Vector3.UnitY);
        if (Windlass is not { } at) return;
        var w = parts["windlass"];
        w.With(Colors.Spar, Atlas.Timber).Tube([new(-0.42f, 0, 0), new(0.42f, 0, 0)], _ => 0.1f, Math.Max(5, detail.Round));
        if (!detail.Close) return;
        foreach (float x in new[] { -0.28f, 0.28f }) w.Beam(new(x, -0.27f, 0), new(x, 0.27f, 0), 0.035f, 0.035f, Vector3.UnitZ);
        foreach (float x in new[] { -0.28f, 0.28f }) w.Beam(new(x, 0, -0.27f), new(x, 0, 0.27f), 0.035f, 0.035f, Vector3.UnitY);
        w.With(Palette.Hemp, Atlas.Rope).Tube([new(-0.13f, 0, 0), new(0.13f, 0, 0)], _ => 0.13f, detail.Round);
        parts.Hull.With(Colors.Trim, Atlas.Timber);
        foreach (int side in new[] { -1, 1 }) parts.Hull.Box(new(side * 0.44f - 0.04f, D.DeckY(at.Z) - 0.02f, at.Z - 0.11f), new(side * 0.44f + 0.04f, at.Y + 0.13f, at.Z + 0.11f), false);
    }
}

/// <summary>Cleats to tie the ship up at.</summary>
public sealed class MooringFeature(ShipDesign design) : Feature(design)
{
    private IEnumerable<(string Id, string Label, Vector3 At)> Cleats()
    {
        foreach (var (place, t) in new[] { ("bow", 0.85f), ("middle", 0.5f), ("stern", Form.HasTransom ? 0.05f : 0.16f) })
        {
            if (place == "middle" && R.Length < 10) continue;
            var p = Form.Point(t, 1);
            if (R.Hull == HullKind.Raft) p.X -= D.Logs.Apart / 2 - Form.Wall / 2;
            // On a big ship the side is raised there.
            if (D.Tall is not null) { p.Y = D.TopAt(p.Z); p.X = Form.HalfBreadth(p.Z, p.Y); }
            foreach (int side in new[] { 1, -1 }) yield return ($"mooring_{place}_{(side > 0 ? "port" : "starboard")}", $"{(R.Cover == Cover.Planks ? "Cleat" : "Place for a rope")}, {place}, {(side > 0 ? "port" : "starboard")}", new((p.X - Form.Wall / 2) * side, p.Y + 0.03f, p.Z));
        }
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        foreach (var (id, label, at) in Cleats())
        {
            // Stand on the nearest piece of floor.
            float aft = D.Decks.Min(d => d.Z0), fore = D.Decks.Max(d => d.Z1), spare = MathF.Min(0.35f, (fore - aft) / 2), z = Math.Clamp(at.Z, aft + spare, fore - spare), floor = D.FloorAt(z);
            float x = MathF.Sign(at.X) * MathF.Max(0, Form.Inside(z, floor) - 0.35f);
            if (!D.Closed && R.Length < 9) x = 0;
            ship.Add(id, "mooring", label, at, use: new Interaction(new(x, floor, z), at, "Tie up"));
        }
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        // A canoe is tied up around its seats, and iron would tear thin skins.
        if (!detail.Close || detail.Quality < 0.1f || R.Hull == HullKind.Dugout || R.Cover != Cover.Planks) return;
        float s = Math.Clamp(0.035f + R.Length * 0.007f, 0.05f, 0.18f);
        parts.Hull.With(Iron, Atlas.Metal);
        foreach (var (_, _, at) in Cleats())
        {
            parts.Hull.Box(at + new Vector3(-0.014f, -0.01f, -s * 0.35f), at + new Vector3(0.014f, s * 0.3f, s * 0.35f), false, false);
            parts.Hull.Box(at + new Vector3(-0.017f, s * 0.28f, -s), at + new Vector3(0.017f, s * 0.48f, s));
        }
    }
}
