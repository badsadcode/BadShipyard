using System.Numerics;

namespace BadShipyard.Core;

/// <summary>A standing capstan that a crew walks around, with a place at every bar. It weighs the anchor instead of a windlass.</summary>
public sealed class CapstanFeature(ShipDesign design) : Feature(design)
{
    /// <summary>Where the hands are: height above the deck and distance from the middle.</summary>
    public const float Hands = 1.02f, Walk = 1.05f;
    /// <summary>Rope comes in by one round of the drum with every turn.</summary>
    public const float Drum = 0.17f;
    private const float Reach = 1.28f;
    /// <summary>Half the width of the circle that has to stay free.</summary>
    internal const float Room = Walk + ShipDesign.PersonRadius + 0.04f;
    private const int Bars = 6;

    /// <summary>On a big ship it stands on the forecastle, out of the way of masts and hatches.</summary>
    private static DeckArea Floor(ShipDesign d) => d.Tall is null ? d.Decks[0] : d.Decks.First(k => k.Id == "forecastle");

    /// <summary>Its foot on the deck, or null if nobody could walk around it.</summary>
    public static Vector3? Place(ShipDesign d)
    {
        if (!d.R.Capstan || d.IsWreck || d.R.Layout is Layout.Covered or Layout.Open || d.Cabin is null && d.R.OarPairs > 0) return null;
        var deck = Floor(d);
        var masts = Stick.All(d);
        Vector3? best = null;
        float most = 0;
        // Ahead of the middle of the ship, towards the anchor.
        var (from, to) = d.Tall is not null ? (deck.Z0, deck.Z1) : (MathF.Max(deck.Z0, -0.1f * d.R.Length), deck.Z1);
        for (float z = from + Room; z < to - Room; z += 0.1f)
        {
            float y = deck.Height(z), side = float.MaxValue;
            for (float at = -Room; at <= Room + 0.01f; at += Room / 4) side = MathF.Min(side, MathF.Min(deck.Half(z + at), d.Form.Inside(z + at, deck.Height(z + at))) - MathF.Sqrt(MathF.Max(0, Room * Room - at * at)));
            float mast = masts.Count == 0 ? 9 : masts.Min(m => MathF.Abs(m.Z - z)) - Room - 0.02f - 0.0085f * d.R.Length;
            bool open = deck.Openings.All(o => z + Room < o.MinZ || z - Room > o.MaxZ);
            // The bars are level, so the deck has to be nearly so.
            if (side < 0 || mast < 0 || !open || MathF.Abs(deck.Height(z + Walk) - deck.Height(z - Walk)) > 0.36f) continue;
            float good = MathF.Min(MathF.Min(side, mast), 0.6f) + 1 + z / d.R.Length;
            if (good > most) (best, most) = (new(0, y, z), good);
        }
        return best;
    }

    public override void Describe(ShipStructure ship, Solids solids)
    {
        if (Place(D) is not { } at)
        {
            D.Notes.Add("No capstan: a crew needs a free, level circle of 2.7 metres on a deck without benches or rowers.");
            return;
        }
        solids.Box(at - new Vector3(0.22f, 0.02f, 0.22f), at + new Vector3(0.22f, 1.12f, 0.22f));
        solids.Reserve(at - new Vector3(Room, 0, Room), at + new Vector3(Room, 1.8f, Room));
        ship.Add("capstan", "capstan", "Capstan", at, use: Pushing(at, 0, "Weigh anchor"), box: (new(-0.24f, 0, -0.24f), new(0.24f, 1.12f, 0.24f)));
        for (int i = 0; i < Bars; i++)
        {
            var use = Pushing(at, i, "Push");
            ship.Add($"capstan_bar_{i + 1}", "station", $"Bar {i + 1}", use.Stand - at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(use.Facing.X, use.Facing.Z)), "capstan", use: use);
        }
        if (!R.Anchor) ship.Turns("capstan_turn", "capstan", "Turn capstan", Vector3.UnitY, 0, 360, 0, 16);
    }

    /// <summary>Seen from above the crew goes anticlockwise, with the capstan on their left.</summary>
    private Interaction Pushing(Vector3 at, int bar, string verb)
    {
        // The first one is aft of the middle.
        float a = MathF.PI + MathF.Tau * bar / Bars;
        Vector3 stand = at + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * Walk, ahead = new(MathF.Cos(a), 0, -MathF.Sin(a));
        stand.Y = Floor(D).Height(stand.Z);
        return new Interaction(stand, stand + ahead * 0.4f + new Vector3(0, Hands, 0), verb);
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        if (Place(D) is not { } at) return;
        var b = parts["capstan"];
        int round = detail.Level == 0 ? detail.Between(8, 14) : detail.Level == 1 ? 6 : 4;
        if (detail.Level < 2) parts.Hull.With(Colors.Trim, Atlas.Timber).Tube([at - new Vector3(0, 0.06f, 0), at + new Vector3(0, 0.05f, 0)], _ => 0.34f, round, false);
        b.With(Colors.Spar, Atlas.Timber).Tube([new(0, 0.05f, 0), new(0, 0.14f, 0), new(0, 0.42f, 0), new(0, 0.86f, 0)], k => k switch { 0 or 1 => 0.25f, 2 => 0.16f, _ => 0.2f }, round, false);
        // The head, with the bars through it.
        b.With(Colors.Trim, Atlas.Timber).Tube([new(0, 0.86f, 0), new(0, 0.93f, 0), new(0, 1.09f, 0), new(0, 1.12f, 0)], k => k == 3 ? 0.22f : 0.26f, round);
        for (int i = 0; i < Bars; i++)
        {
            float a = MathF.PI + MathF.Tau * i / Bars;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a)), up = new(0, Hands, 0);
            float thick = detail.Level == 2 ? 0.075f : 0.06f;
            b.With(Colors.Spar * 0.92f, Atlas.Timber).Beam(up + way * 0.2f, up + way * Reach, thick, thick, Vector3.UnitY, detail.Close);
            if (!detail.Close || detail.Quality < 0.2f) continue;
            // Ribs that keep the rope from slipping.
            var rib = new Vector3(MathF.Sin(a + 0.52f), 0, MathF.Cos(a + 0.52f));
            b.With(Colors.Trim, Atlas.Timber).Beam(rib * 0.235f + new Vector3(0, 0.14f, 0), rib * 0.165f + new Vector3(0, 0.44f, 0), 0.06f, 0.05f, rib, false);
            b.Beam(rib * 0.165f + new Vector3(0, 0.44f, 0), rib * 0.2f + new Vector3(0, 0.86f, 0), 0.06f, 0.05f, rib, false);
        }
        if (!detail.Close) return;
        b.With(Iron, Atlas.Metal).Tube([new(0, 0.95f, 0), new(0, 0.975f, 0)], _ => 0.268f, round, false, false);
        for (int k = 0; k < 3; k++)
        {
            float y = 0.36f + k * 0.05f;
            int n = Math.Max(8, round);
            b.With(Palette.Hemp * (1 - k * 0.04f), Atlas.Rope).Tube([.. Enumerable.Range(0, n + 1).Select(s => new Vector3(MathF.Cos(MathF.Tau * s / n) * 0.2f, y, MathF.Sin(MathF.Tau * s / n) * 0.2f))], _ => 0.026f, 4, false, false);
        }
    }
}
