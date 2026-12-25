using System.Globalization;
using System.Numerics;
using System.Text;

namespace BadShipyard.Core;

/// <summary>The name of a ship, and letters made of flat strokes to put it on a board.</summary>
public static class NameBoard
{
    private static readonly string[] Names = ["Bad Idea", "Red Widow", "Black Gull", "Sea Fox", "Merry Devil", "Night Heron", "Salty Magpie", "Grim Duchess", "Storm Crow", "Rusty Mermaid", "Silver Eel", "Second Mistake"];

    /// <summary>The name of the recipe, or one by seed if that only says what kind of ship it is.</summary>
    public static string For(ShipRecipe r) =>
        r.Name.Trim() == "" || ShipPreset.All.Any(p => p.Recipe.Name.Equals(r.Name.Trim(), StringComparison.OrdinalIgnoreCase)) ? Names[Rng.For(r.Seed, "ship name").Index(Names.Length)] : r.Name.Trim();

    /// <summary>Strokes from point to point on a grid two wide and four high; a bar begins a new stroke.</summary>
    private static readonly Dictionary<char, string> Strokes = new()
    {
        ['A'] = "00 03 14 23 20|02 22", ['B'] = "00 04 14 23 12 02|12 21 10 00", ['C'] = "23 14 03 01 10 21", ['D'] = "00 04 14 23 21 10 00", ['E'] = "24 04 00 20|02 12", ['F'] = "24 04 00|02 12",
        ['G'] = "23 14 03 01 10 21 22 12", ['H'] = "00 04|20 24|02 22", ['I'] = "10 14", ['J'] = "24 21 10 01", ['K'] = "00 04|24 02 20", ['L'] = "04 00 20", ['M'] = "00 04 12 24 20", ['N'] = "00 04 20 24",
        ['O'] = "03 14 23 21 10 01 03", ['P'] = "00 04 14 23 12 02", ['Q'] = "03 14 23 21 10 01 03|11 20", ['R'] = "00 04 14 23 12 02|12 20", ['S'] = "23 14 03 12 21 10 01", ['T'] = "04 24|10 14",
        ['U'] = "04 01 10 21 24", ['V'] = "04 10 24", ['W'] = "04 00 12 20 24", ['X'] = "00 24|04 20", ['Y'] = "04 12 24|12 10", ['Z'] = "04 24 00 20",
        ['0'] = "03 14 23 21 10 01 03", ['1'] = "03 14 10", ['2'] = "03 14 23 00 20", ['3'] = "04 24 12 21 10 01", ['4'] = "14 01 21|23 20", ['5'] = "24 04 02 12 21 10 00", ['6'] = "24 02 01 10 21 12 02",
        ['7'] = "04 24 10", ['8'] = "12 03 14 23 12 01 10 21 12", ['9'] = "00 22 23 14 03 12 22", ['-'] = "02 22", ['\''] = "14 13", ['.'] = "10 11", ['&'] = "20 03 14 13 01 10 22",
    };

    /// <summary>Only what there are letters for: capitals without accents.</summary>
    public static string Plain(string text)
    {
        var plain = new StringBuilder();
        foreach (char c in text.ToUpperInvariant().Replace('Ł', 'L').Replace('Ø', 'O').Normalize(NormalizationForm.FormD))
            if (Strokes.ContainsKey(c)) plain.Append(c);
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && plain.Length > 0 && plain[^1] != ' ') plain.Append(' ');
        return plain.ToString().TrimEnd();
    }

    // In units of the grid: how wide a letter is, and the gap to the next one.
    private static float Wide(char c) => c switch { 'I' or '\'' or '.' => 0.3f, ' ' => 0.9f, _ => 2 };
    private const float Gap = 0.95f;
    /// <summary>Length of a line of text whose letters are 1 high.</summary>
    public static float Length(string plain) => (plain.Sum(c => Wide(c) + Gap) - Gap) / 4;

    /// <param name="on">A place on the board: to the right as one reads, and up, from the middle of the text.</param>
    public static void Write(MeshBuilder b, string plain, float high, Func<float, float, Vector3> on, Vector3 facing)
    {
        float unit = high / 4, x = -Length(plain) * high / 2, thick = unit * 0.32f;
        foreach (char c in plain)
        {
            if (Strokes.TryGetValue(c, out string? strokes))
                foreach (string stroke in strokes.Split('|'))
                {
                    float left = Wide(c) < 2 ? 1 - Wide(c) / 2 : 0;
                    var points = stroke.Split(' ').Select(p => new Vector2(x + (p[0] - '0' - left) * unit, (p[1] - '0' - 2) * unit)).ToArray();
                    for (int i = 0; i + 1 < points.Length; i++)
                    {
                        Vector2 way = Vector2.Normalize(points[i + 1] - points[i]), side = new Vector2(-way.Y, way.X) * thick, p = points[i] - way * thick, q = points[i + 1] + way * thick;
                        Vector3 P(Vector2 v) => on(v.X, v.Y);
                        b.Quad(P(p - side), P(q - side), P(q + side), P(p + side), facing, 0.3f, 0.4f);
                    }
                }
            x += (Wide(c) + Gap) * unit;
        }
    }
}
