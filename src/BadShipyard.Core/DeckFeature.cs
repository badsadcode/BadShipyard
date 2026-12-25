using System.Numerics;

namespace BadShipyard.Core;

/// <summary>Floors, the steps between them, and the benches of open boats.</summary>
public sealed class DeckFeature(ShipDesign design) : Feature(design)
{
    /// <summary>Benches from stern to bow: place along the ship and height of the seat.</summary>
    public static IReadOnlyList<(float Z, float Y)> Thwarts(ShipDesign d)
    {
        if (d.Cabin is not null || d.R.Thwarts == 0) return [];
        var floor = d.Decks[0];
        float y = floor.Height(0) + 0.27f, aft = floor.Z0 + 0.09f * d.R.Length, fore = floor.Z1 - 0.13f * d.R.Length;
        // A long trunk is filled up to its ends.
        if (d.R.Hull == HullKind.Dugout) (aft, fore) = (floor.Z0 + MathF.Min(0.09f * d.R.Length, 0.7f), floor.Z1 - MathF.Min(0.13f * d.R.Length, 0.9f));
        // More than six only where knees have room between them.
        int n = Math.Min(d.R.Thwarts, Math.Max(6, (int)((fore - aft) / 0.7f) + 1));
        while (n > 1 && (fore - aft) / (n - 1) < 0.4f) n--;
        return [.. Enumerable.Range(0, n).Select(i => (n == 1 ? d.MidZ : Geo.Lerp(aft, fore, i / (n - 1f)), y))];
    }

    private const float BenchHalf = 0.13f, BenchThick = 0.04f;

    /// <summary>Half the length of a bench: its lower corner at the narrow end still has to stay inside the planking.</summary>
    private float BenchWidth(float z, float y) => MathF.Min(Form.Inside(z - BenchHalf, y - BenchThick), Form.Inside(z + BenchHalf, y - BenchThick));

    private IEnumerable<(float Z, float Y0, float Y1, float Facing)> Steps()
    {
        var main = D.Decks[0];
        if (D.Closed) yield break;
        foreach (var other in D.Decks.Skip(1)) yield return (other.Id == "foredeck" ? main.Z1 : main.Z0, main.Height(0), other.Height(0), other.Id == "foredeck" ? -1 : 1);
    }

    private Cell[] StepCells(float z, float y0, float y1) =>
        [new Cell(y0 - 0.03f, y1, -Form.Inside(z, y0) - Form.Wall * 0.5f, Form.Inside(z, y0) + Form.Wall * 0.5f, -Form.Inside(z, y1) - Form.Wall * 0.5f, Form.Inside(z, y1) + Form.Wall * 0.5f)];

    public override void Describe(ShipStructure ship, Solids solids)
    {
        foreach (var deck in D.Decks) solids.Cells(deck.Cells(deck.Id == "deck" ? 14 : deck.Id == "gundeck" ? 12 : Form.Corner > 0 && R.Layout == Layout.Open ? 20 : 8), deck.Holes, (z, x) => new(x, deck.Height(z), z), Vector3.UnitY);
        foreach (var (z, y0, y1, facing) in Steps()) solids.Cells(StepCells(z, y0, y1), [], (y, x) => new(x, y, z), new(0, 0, facing));
        var benches = Thwarts(D);
        for (int i = 0; i < benches.Count; i++)
        {
            var (z, y) = benches[i];
            float half = BenchWidth(z, y);
            solids.Box(new(-half, y - BenchThick, z - BenchHalf), new(half, y, z + BenchHalf));
            float beside = z + (i == 0 ? 0.42f : -0.42f), floor = D.FloorAt(beside);
            ship.Add($"seat_{i + 1}", "seat", $"Bench {i + 1}", new Vector3(0, y, z), use: new Interaction(new(0, floor, beside), new(0, y, z), "Sit"));
        }
        // Where to come aboard, and where people from the sea climb in.
        for (int side = 1; side >= -1; side -= 2)
        {
            float z = D.Cabin is { } c ? (c.Aft + c.Front) / 2 : BoardingZ(benches), y = D.FloorAt(z), x = side * (Form.Inside(z, y) - 0.35f);
            var stand = new Vector3(D.Cabin is { } cabin ? side * (cabin.Half + 0.29f) : D.R.Length < 9 ? 0 : x, y, z);
            string name = side > 0 ? "port" : "starboard";
            ship.Add($"boarding_{name}", "boarding", side > 0 ? "Port side" : "Starboard side", new Vector3(side * Form.HalfBreadth(z, Form.RailAt(z)), Form.RailAt(z), z), use: new Interaction(stand, new(side * Form.HalfBreadth(z, 0), 0, z), "Board"));
        }
    }

    // Between two benches rather than on one.
    private float BoardingZ(IReadOnlyList<(float Z, float Y)> benches)
    {
        // Between the rowers and the gun.
        if (R is { Guns: > 0, OarPairs: > 0 } && benches.Count == 0) return D.Decks[0].Z1 - OarFeature.GunRoom + 0.6f;
        if (benches.Count < 2) return D.MidZ + 0.5f;
        int k = Enumerable.Range(0, benches.Count - 1).MinBy(i => MathF.Abs((benches[i].Z + benches[i + 1].Z) / 2 - D.MidZ));
        return (benches[k].Z + benches[k + 1].Z) / 2;
    }

    public override void Build(PartMeshes parts, Detail detail)
    {
        var b = parts.Hull;
        // A raft lays its own floor.
        if (R.Hull != HullKind.Raft) foreach (var deck in D.Decks)
        {
            // Rooms below are only worth having close up; from further away dark panes hide them.
            if (deck.Below && !detail.Rooms) continue;
            int count = detail.Level switch { 0 => detail.Between(6, 16), 1 => 6, _ => 4 };
            b.With(deck.Below ? Colors.Deck * 0.86f : Colors.Deck, Atlas.Boards);
            // The coarse skin of a shallow round hull cuts its corners, so the floor stays clear of them.
            float narrow = detail.Level > 1 && R.Draft < 0.3f && !R.Clinker && Form.Corner == 0 ? 0.85f : 1;
            // The skin runs straight from station to station and from plank to plank, so on a wide curve the floor of a level deck would stick out between them.
            var skin = detail.Level > 0 && R.Layout == Layout.Flat && Form.Corner == 0 ? HullFeature.Stations(Form, detail.Stations(R.Length)).Select(t => new HullFeature(D).SkinAt(t, deck.Height(0), detail)).ToArray() : [];
            float Within(float z)
            {
                int k = Array.FindIndex(skin, p => p.Z >= z);
                return k <= 0 ? float.MaxValue : Geo.Lerp(skin[k - 1].X, skin[k].X, (z - skin[k - 1].Z) / MathF.Max(1e-4f, skin[k].Z - skin[k - 1].Z)) - 0.02f * R.Beam;
            }
            b.Boarded(deck.Cells(count), deck.Holes, (z, x) => new(MathF.CopySign(MathF.Min(MathF.Abs(x) * narrow, MathF.Max(0, Within(z))), x), deck.Height(z), z), Vector3.UnitY, detail.Level < 2 ? 0.15f : 0.6f);
        }
        foreach (var (z, y0, y1, facing) in Steps())
        {
            b.With(Colors.Inside * 0.85f, Atlas.Boards);
            b.Boarded(StepCells(z, y0, y1), [], (y, x) => new(x, y, z), new(0, 0, facing));
        }
        if (detail.Level > 1) return;
        foreach (var (z, y) in Thwarts(D))
        {
            float half = BenchWidth(z, y) + Form.Wall * 0.4f;
            b.With(Colors.Decorated ? Colors.Inside : Vector3.Lerp(Colors.Inside, Colors.Trim, 0.35f), Atlas.Timber);
            b.Box(new(-half, y - BenchThick, z - BenchHalf), new(half, y, z + BenchHalf));
        }
    }
}
