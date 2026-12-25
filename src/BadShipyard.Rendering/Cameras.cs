using System.Numerics;
using BadShipyard.Core;

namespace BadShipyard.Rendering;

/// <summary>Ready-made viewpoints, for the app's buttons and the command line's pictures.</summary>
public static class Cameras
{
    public static readonly string[] Outside = ["quarter", "side", "bow", "stern", "top"];
    /// <summary>Standing on board, at eye height.</summary>
    public static readonly string[] OnBoard = ["deck", "helm", "cabin", "stairs", "forecastle", "gundeck", "hold"];
    /// <summary>The views that show something of their own on this ship.</summary>
    public static IEnumerable<string> For(ShipDesign d) => d.IsWreck ? Outside : [.. Outside, .. d.Tall is not null ? OnBoard.Where(v => v != "stairs") : OnBoard.Take(d.Cabin is null ? 2 : 4)];

    public static (Vector3 Centre, float Radius) Frame(Ship ship)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        var pose = new Pose(ship.Structure);
        foreach (var (id, mesh) in ship.Lods[0].Meshes)
        {
            var (a, b) = mesh.Bounds;
            for (int i = 0; i < 8; i++) { var p = Vector3.Transform(new Vector3((i & 1) == 0 ? a.X : b.X, (i & 2) == 0 ? a.Y : b.Y, (i & 4) == 0 ? a.Z : b.Z), pose[id]); (min, max) = (Vector3.Min(min, p), Vector3.Max(max, p)); }
        }
        min.Y = MathF.Max(min.Y, -0.3f);
        return ((min + max) / 2, Vector3.Distance(min, max) / 2);
    }

    public static (Vector3 Eye, Vector3 Target) Get(Ship ship, string name)
    {
        var (centre, radius) = Frame(ship);
        float far = radius / MathF.Sin(View.FieldOfView / 2) * 0.74f;
        Vector3 Out(float x, float y, float z) => Vector3.Normalize(new Vector3(x, y, z)) * far;
        const float eyes = 1.62f;
        var c = ship.Design.Cabin;
        var decks = ship.Design.Decks;
        switch (name)
        {
            case "quarter": return (centre + Out(0.8f, 0.32f, 0.72f), centre);
            case "side": return (centre + Out(1, 0.1f, 0.001f), centre);
            case "bow": return (centre + Out(0.35f, 0.18f, 1), centre);
            case "stern": return (centre + Out(-0.62f, 0.34f, -0.9f), centre);
            case "top": return (centre + Out(0, 1, -0.02f), centre);
            case "deck" or "helm" or "cabin" or "stairs" or "forecastle" or "gundeck" or "hold" when ship.Design.Tall is { } t: return Aboard(t);
            case "deck":
                float at = c is null ? decks[0].Z0 + 0.5f : c.Front + 1.6f, floor = c is null ? decks[0].Height(0) : ship.Design.DeckY(at);
                return c is null ? (new(0.05f, floor + eyes, at), new(0, floor + 1.0f, decks[0].Z1)) : (new(-1.0f, floor + eyes, at), new(0.2f, floor + 0.7f, c.Aft));
            case "helm" when c is not null: return (new(0, c.CockpitSole + eyes, c.CockpitAft + 0.25f), new(0, c.CockpitSole + 1.35f, c.Front));
            case "helm": return (new(0.3f, decks[0].Height(0) + eyes, decks[0].Z1 - 0.5f), new(0, decks[0].Height(0) + 0.9f, decks[0].Z0));
            case "cabin" when c is not null: return (new(0.1f, c.Sole + eyes, c.StairEnd + 0.15f), new(0, c.Sole + 1.0f, c.Fore));
            case "stairs" when c is not null: return (new(-0.15f, c.Sole + eyes, c.Front - 0.35f), new(0.05f, c.Sole + 1.1f, c.Aft));
            case "cabin" or "stairs" or "forecastle" or "gundeck" or "hold": goto case "deck";
            default: throw new ArgumentException($"There is no view '{name}'. Available: {string.Join(", ", Outside.Concat(OnBoard))}.");
        }

        (Vector3, Vector3) Aboard(TallPlan t)
        {
            var d = ship.Design;
            Vector3 At(float x, float y, float z) => new(x, d.DeckY(z) + y, z);
            return name switch
            {
                "deck" => (At(1.3f, eyes, t.Fore - 1.2f), At(0, 1.3f, t.Aft)),
                "helm" => (At(0.75f, t.Rise + eyes + 0.1f, t.Aft - 3.2f), At(0, t.Rise + 0.6f, t.Fore)),
                "cabin" => (At(-1.1f, eyes, t.Aft - 0.6f), At(0.35f, 1, t.Aft - 6)),
                "forecastle" => (At(1.1f, eyes, t.Fore + 0.3f), At(-0.4f, 0.7f, t.Fore + 6)),
                "gundeck" => (At(1.7f, eyes - t.Rise, t.Hatch.MaxZ + 7.5f), At(-0.6f, 0.9f - t.Rise, t.Hatch.MinZ - 4)),
                _ => (new(0.2f, t.HoldY + eyes, t.Hold.Z1 - 0.6f), new(-0.2f, t.HoldY + 0.9f, t.Hold.Z0)),
            };
        }
    }
}
