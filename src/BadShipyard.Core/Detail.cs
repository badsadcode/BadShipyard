namespace BadShipyard.Core;

/// <summary>How finely things are built. The level decides what exists at all, the quality how many faces it gets within that level.</summary>
/// <param name="Level">0 is close enough to board, 1 a ship nearby, 2 a ship on the horizon.</param>
/// <param name="Quality">0 to 1, found by the triangle budget.</param>
public sealed record Detail(int Level, float Quality, bool Plain, bool Interior = true)
{
    public bool Close => Level == 0;
    /// <summary>Rooms are left out from further away; dark panes close the openings.</summary>
    public bool Rooms => Close && Interior;
    public int Between(int low, int high) => Geo.Round(Geo.Lerp(low, high, Quality));
    public int Stations(float length) => Math.Max(4, Geo.Round((Level switch { 0 => Geo.Lerp(9, 40, Quality), 1 => Geo.Lerp(7, 16, Quality), _ => Geo.Lerp(5, 9, Quality) }) * Math.Clamp(0.6f + length / 40, 0.65f, 1.15f)));
    public int Rope => Level == 0 ? Between(3, 5) : 3;
    public int Round => Level == 0 ? Between(5, 12) : Level == 1 ? Between(4, 6) : 3;
}
