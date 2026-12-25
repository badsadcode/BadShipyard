namespace BadShipyard.Core;

/// <summary>Where one mast stands and how much room its sail has.</summary>
/// <param name="Id">main, mizzen (behind the main mast) or fore (ahead of it).</param>
/// <param name="X">Off the middle where a tiller needs the room.</param>
/// <param name="Size">Height as a share of the main mast's.</param>
/// <param name="Aft">How far aft a boom may reach.</param>
/// <param name="Fore">How far forward a yard may reach.</param>
/// <param name="Longest">The longest boom, as a share of the ship.</param>
public sealed record Stick(string Id, string Label, float X, float Z, float Size, float Aft, float Fore, float Longest)
{
    public bool Main => Id == "main";

    /// <summary>The main mast of a ship with one mast.</summary>
    public static float Middle(ShipDesign d) => d.R.Rig == Rig.Square ? d.MidZ + 0.03f * d.R.Length : d.Cabin is { } c ? c.Front + 0.72f : d.MidZ + d.R.Rig switch
    {
        Rig.Lateen or Rig.Settee => d.R.SecondMast == SecondMast.None ? 0.08f : 0.13f, Rig.Junk => 0.08f, Rig.Lug => 0.16f, _ => 0.2f,
    } * d.R.Length;

    /// <summary>All masts, the main mast first.</summary>
    public static IReadOnlyList<Stick> All(ShipDesign d)
    {
        var r = d.R;
        if (r.Rig == Rig.None) return [];
        if (d.Tall is { } tall)
        {
            var (mizzen, main, fore) = tall.Masts(d);
            return [new("main", "mainmast", 0, main, 1, 0, 0, 0), new("fore", "foremast", 0, fore, 0.9f, 0, 0, 0), new("mizzen", "mizzen", 0, mizzen, 0.72f, 0, 0, 0)];
        }
        float length = r.Length, z = Middle(d), stern = -(length / 2 + 0.03f * length), bow = d.Form.StemZ(d.Form.RailAt(length * 0.45f)), spare = 0.3f + 0.012f * length;
        Stick Main(float at, float aft, float fore) => new("main", "mainmast", 0, at, 1, aft, fore, 0.68f);
        switch (r.SecondMast)
        {
            case SecondMast.Mizzen:
            {
                // In a cockpit it stands between the wheel and the door.
                float at = d.Cabin is { } c ? MathF.Min(c.CockpitAft + 1.75f, c.Aft - 1.05f) : d.MidZ - 0.25f * length;
                // Slanting yards reach far ahead of their mast, so the two sails share the room between them.
                if (r.Rig is Rig.Lateen or Rig.Settee) return [Main(z, (z + at) / 2 + 0.1f, bow), new("mizzen", "mizzen", 0, at, 0.68f, stern - 0.05f * length, (z + at) / 2 - 0.1f, 0.5f)];
                return [Main(z, at + spare, bow), new("mizzen", "mizzen", 0, at, 0.74f, stern - 0.05f * length, z - spare, 0.5f)];
            }
            case SecondMast.Jigger:
            {
                float rail = d.Form.HasTransom ? d.Form.SternZ(d.Form.RailY(0)) + d.Form.Wall + 0.25f : d.Decks.Min(k => k.Z0) + 0.15f;
                float at = d.Cabin is { } c ? (c.CockpitAft + d.Decks.Min(k => k.Z0)) / 2 : rail;
                return [Main(z, at + spare, bow), new("mizzen", "mizzen", r.Steering is Steering.Tiller or Steering.Sweep ? 0.2f + 0.012f * length : 0, at, 0.52f, at - 0.24f * length, z - spare, 0.24f)];
            }
            case SecondMast.Foremast:
            {
                if (d.Cabin is null) z = d.MidZ - 0.05f * length;
                float at = MathF.Min(z + (r.Rig == Rig.Junk ? 0.34f : 0.27f) * length, bow - 0.11f * length);
                if (r.Rig is Rig.Lateen or Rig.Settee) return [Main(z, stern, (z + at) / 2 - 0.1f), new("fore", "foremast", 0, at, 0.85f, (z + at) / 2 + 0.1f, bow, 0.5f)];
                return [Main(z, stern, at - spare), new("fore", "foremast", 0, at, r.Rig switch { Rig.Junk => 0.7f, Rig.Gaff => 0.93f, _ => 0.85f }, z + spare, bow, 0.5f)];
            }
            default: return [Main(z, stern, bow)];
        }
    }
}
