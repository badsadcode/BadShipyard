using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Furniture that rooms of all ships share.</summary>
public abstract class RoomFeature(ShipDesign design) : Feature(design)
{
    /// <summary>A chest with its front towards the stern. The lid is a part of its own, with its hinge at the upper edge behind.</summary>
    protected void ChestBox(PartMeshes parts, string prop, string lidPart, Vector3 min, Vector3 max)
    {
        var b = parts.Hull;
        var wood = Vector3.Lerp(Colors.Trim, Colors.Accent, 0.25f);
        b.Begin(prop).With(wood, Atlas.Timber).Box(min, max, false);
        // Dark inside, seen when the lid is open.
        b.With(new Vector3(0.12f, 0.09f, 0.07f), Atlas.Plain).Quad(new(min.X + 0.03f, max.Y + 0.002f, min.Z + 0.03f), new(max.X - 0.03f, max.Y + 0.002f, min.Z + 0.03f),
            new(max.X - 0.03f, max.Y + 0.002f, max.Z - 0.03f), new(min.X + 0.03f, max.Y + 0.002f, max.Z - 0.03f), Vector3.UnitY);
        b.End();
        var lid = parts[lidPart];
        lid.With(wood * 1.05f, Atlas.Timber).Loft([Curve(-0.375f), Curve(0.375f)]);
        lid.With(Iron, Atlas.Metal).Box(new(-0.04f, -0.05f, -0.425f), new(0.04f, 0.05f, -0.405f));

        static Vector3[] Curve(float x) => [new(x, 0, 0.005f), new(x, 0.09f, -0.03f), new(x, 0.13f, -0.2f), new(x, 0.09f, -0.38f), new(x, 0, -0.41f)];
    }

    /// <summary>A large lantern under a ceiling, as a part and as an object of its own.</summary>
    protected void Hanging(ShipStructure ship, string id, string label, Vector3 at, float floor)
    {
        const float size = 1.3f;
        ship.Add(id, "lantern", label, at, use: new Interaction(new(at.X, floor, at.Z - 0.35f), at - new Vector3(0, 0.2f, 0), "Light"));
        ship.BelongsTo("prop_" + id);
        ship.AddProp("prop_" + id, "lantern", label, at, Quaternion.Identity, new(0.2f * size, 0.31f * size, 0.2f * size), Mount.Ceiling, Rng.For(R.Seed, "prop_" + id).Next(), ["metal", "light"], null, new PropUse("light", new(0, -0.195f * size, 0)));
    }

    /// <summary>Hangs from its pivot, or stands on a post of the given height below it.</summary>
    protected void Lantern(MeshBuilder b, Detail detail, float post, float size = 1)
    {
        int sides = Math.Max(4, Math.Min(6, detail.Round));
        const float r = 0.075f;
        b.Transform = Matrix4x4.CreateScale(size);
        b.With(new Vector3(1, 0.86f, 0.52f), Atlas.Plain).Tube([new(0, -0.27f, 0), new(0, -0.12f, 0)], _ => r * 0.9f, sides, false, false);
        b.With(Iron, Atlas.Metal).Tube([new(0, -0.31f, 0), new(0, -0.27f, 0)], _ => r * 1.15f, sides);
        b.Tube([new(0, -0.12f, 0), new(0, -0.04f, 0)], k => k == 0 ? r * 1.35f : r * 0.3f, sides);
        b.Tube([new(0, -0.04f, 0), new(0, 0, 0)], _ => 0.012f, 3, false, false);
        if (post > 0) b.Tube([new(0, -post - 0.1f, 0), new(0, -0.31f, 0)], _ => 0.022f, 4, false, false);
        b.Transform = Matrix4x4.Identity;
    }
}
