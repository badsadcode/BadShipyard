using System.Numerics;

namespace BadShipyard.Core;

/// <summary>A rudder behind a flat stern, moved by a tiller or by a wheel. Positive angles steer to starboard.</summary>
public sealed class RudderFeature(ShipDesign design) : Feature(design)
{
    private const float MaxAngle = 35, MaxWheel = 360;

    private Vector3 Foot { get { float y = -R.Draft - R.Keel + 0.02f; return new(0, y, Form.SternZ(y) - 0.012f); } }
    private Vector3 Head { get { float y = Form.RailY(0) + 0.1f; return new(0, y, Form.SternZ(y) - 0.012f); } }
    private float Tall => Vector3.Distance(Foot, Head);
    private float TillerLength => Math.Clamp(0.14f * R.Length, 0.6f, 1.5f);
    private float Chord => 0.05f * R.Length + 0.1f;

    private Vector3 Hub { get { var c = D.Cabin!; return new(0, c.CockpitSole + 0.92f, c.CockpitAft + 0.85f); } }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        ship.Add("rudder", "rudder", "Rudder", Foot, Geo.Upright(Head - Foot), box: (new(-0.03f, 0, -Chord), new(0.03f, Tall, 0)));
        if (R.Steering == Steering.Wheel)
        {
            var hub = Hub;
            float floor = D.Cabin!.CockpitSole;
            solids.Box(new(-0.11f, floor, hub.Z + 0.06f), new(0.11f, hub.Y + 0.05f, hub.Z + 0.26f));
            ship.Add("helm", "helm", "Helm", hub, use: new Interaction(new(0, floor, D.Cabin.CockpitAft + 0.33f), hub, "Steer"), box: (new(-0.55f, -0.55f, -0.05f), new(0.55f, 0.55f, 0.05f)));
            ship.Turns("steer", "helm", "Helm", Vector3.UnitZ, -MaxWheel, MaxWheel, 0, 3.2f, ship.Turning("rudder", Vector3.UnitY, -MaxAngle, MaxAngle, 0));
            return;
        }
        float seat = MathF.Max(Head.Z + TillerLength + 0.25f, D.Decks.Min(d => d.Z0) + 0.3f);
        var at = Vector3.Transform(new Vector3(0, Tall - 0.03f, 0), Matrix4x4.CreateFromQuaternion(ship["rudder"].Rotation) * Matrix4x4.CreateTranslation(Foot));
        ship.Add("tiller", "tiller", "Tiller", new Vector3(0, Tall - 0.03f, 0), Quaternion.Inverse(ship["rudder"].Rotation), "rudder", use: new Interaction(new(D.Cabin is null ? 0 : 0.2f, FloorNear(seat), seat), at + new Vector3(0, 0, TillerLength), "Steer"));
        ship.Turns("steer", "rudder", "Tiller", Vector3.UnitY, -MaxAngle, MaxAngle, 0, 1.6f);
        ship.UsedAt("tiller");
    }

    private float FloorNear(float z) => D.Cabin is { } c && z > c.CockpitAft ? c.CockpitSole : D.FloorAt(z);

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts["rudder"];
        float tall = Tall, c = Chord, thick = Math.Clamp(0.02f + R.Length * 0.004f, 0.03f, 0.08f), water = -Foot.Y;
        Vector2[] outline = detail.Level < 2
            ? [new(0, 0), new(-c * 0.85f, 0.02f), new(-c, water * 0.35f), new(-c * 0.92f, water * 0.8f), new(-c * 0.45f, water + 0.18f), new(-c * 0.3f, tall), new(0, tall)]
            : [new(0, 0), new(-c, water * 0.3f), new(-c * 0.35f, tall), new(0, tall)];
        b.With(Vector3.Lerp(Colors.Trim, Colors.Below, 0.35f), Atlas.Timber).Plate(outline, thick);
        if (detail.Close)
            foreach (float at in new[] { 0.12f, 0.45f, 0.8f }) b.With(Iron, Atlas.Metal).Box(new(-thick * 0.62f, tall * at, -c * 0.5f * (1 - at * 0.5f)), new(thick * 0.62f, tall * at + 0.04f, 0.015f));
        if (R.Steering == Steering.Wheel) { Wheel(parts, detail); return; }
        float length = TillerLength, r = 0.014f + R.Length * 0.0013f;
        parts["tiller"].With(Colors.Spar, Atlas.Timber).Tube([new(0, 0, -c * 0.32f), new(0, 0.05f, length * 0.5f), new(0, 0.13f, length)], k => r * (1.3f - 0.3f * k), Math.Max(4, detail.Round));
    }

    private void Wheel(PartMeshes parts, Detail detail)
    {
        const float rim = 0.4f;
        var hub = Hub;
        float floor = D.Cabin!.CockpitSole;
        var post = parts.Hull;
        post.With(Colors.Trim, Atlas.Timber).Box(new(-0.09f, floor, hub.Z + 0.08f), new(0.09f, hub.Y - 0.06f, hub.Z + 0.24f), false);
        post.Box(new(-0.12f, hub.Y - 0.06f, hub.Z + 0.045f), new(0.12f, hub.Y + 0.06f, hub.Z + 0.27f));
        if (detail.Level > 1) return;
        var b = parts["helm"];
        int around = detail.Close ? detail.Between(8, 16) : 8, spokes = detail.Close ? 8 : 6;
        var rings = Enumerable.Range(0, around + 1).Select(i =>
        {
            float a = MathF.Tau * i / around;
            Vector3 P(float r, float z) => new(MathF.Cos(a) * r, MathF.Sin(a) * r, z);
            return new[] { P(rim - 0.03f, -0.02f), P(rim + 0.03f, -0.02f), P(rim + 0.03f, 0.02f), P(rim - 0.03f, 0.02f) };
        }).ToList();
        b.With(Colors.Trim, Atlas.Timber).Loft(rings, null, false, false);
        for (int i = 0; i < spokes; i++)
        {
            float a = MathF.Tau * (i + 0.5f) / spokes;
            var ray = new Vector3(MathF.Cos(a), MathF.Sin(a), 0);
            b.With(Colors.Spar, Atlas.Timber).Tube([ray * 0.03f, ray * rim, ray * (rim + 0.04f), ray * (rim + 0.15f)], k => k < 2 ? 0.013f : 0.019f, detail.Close ? 4 : 3, false);
        }
        b.With(Palette.Brass, Atlas.Metal).Tube([new(0, 0, -0.045f), new(0, 0, 0.09f)], _ => 0.055f, detail.Round);
    }
}

/// <summary>The oar on the starboard quarter that Norse ships steer with. It turns around its own shaft.</summary>
public sealed class SteeringOarFeature(ShipDesign design) : Feature(design)
{
    private float Z => D.Decks[0].Z0 + 0.35f;
    private Vector3 Pivot { get { float rail = Form.RailAt(Z); return new(-Form.HalfBreadth(Z, rail) - 0.09f, rail + 0.02f, Z); } }
    private float Depth => Pivot.Y + R.Draft + R.Keel + 0.25f;

    public override void Describe(ShipStructure ship, Solids solids)
    {
        var p = Pivot;
        // Raked aft, so the blade trails.
        ship.Add("rudder", "rudder", "Steering oar", p, Geo.Upright(new(0, 1, 0.14f)), box: (new(-0.05f, -Depth, -0.3f), new(0.05f, 0.4f, 0.15f)));
        float floor = D.FloorAt(Z + 0.15f), x = -MathF.Max(0.1f, Form.Inside(Z, floor) - 0.55f);
        ship.Add("tiller", "tiller", "Tiller", new Vector3(0, 0.36f, 0), Quaternion.Identity, "rudder", use: new Interaction(new(x, floor, Z + 0.15f), p + new Vector3(0.6f, 0.36f, 0), "Steer"));
        ship.Turns("steer", "rudder", "Steering oar", Vector3.UnitY, -40, 40, 0, 1.8f);
        ship.UsedAt("tiller");
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts["rudder"];
        float depth = Depth, blade = depth * 0.58f, wide = 0.2f + R.Length * 0.011f, r = 0.035f + R.Length * 0.0016f;
        b.With(Colors.Spar, Atlas.Timber).Tube([new(0, 0.44f, 0), new(0, -depth * 0.5f, 0), new(0, -depth * 0.85f, 0)], k => k == 2 ? r * 0.6f : r, Math.Max(4, detail.Round));
        b.With(Vector3.Lerp(Colors.Spar, Colors.Trim, 0.4f), Atlas.Timber).Plate([new(wide * 0.22f, -depth + blade * 0.9f), new(wide * 0.38f, -depth + blade * 0.4f), new(wide * 0.3f, -depth), new(-wide * 0.75f, -depth + blade * 0.06f), new(-wide * 0.85f, -depth + blade * 0.45f), new(-wide * 0.25f, -depth + blade)], 0.05f);
        if (detail.Level < 2) parts["tiller"].With(Colors.Trim, Atlas.Timber).Tube([new(-0.09f, 0, 0), new(0.55f, 0.02f, 0), new(1.05f, 0.09f, 0)], k => 0.032f - k * 0.005f, Math.Max(4, detail.Round));
        var p = Pivot;
        if (detail.Close) parts.Hull.With(Colors.Trim, Atlas.Timber).Box(new(p.X + r * 0.8f, p.Y - 0.32f, p.Z - 0.14f), new(p.X + 0.2f, p.Y + 0.04f, p.Z + 0.14f));
    }
}
