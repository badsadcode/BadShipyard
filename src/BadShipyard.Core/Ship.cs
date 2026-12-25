using System.Numerics;

namespace BadShipyard.Core;

/// <param name="Meshes">Geometry by part id. Parts without geometry at this level are missing.</param>
/// <param name="Distance">From how many metres on the next coarser level is good enough.</param>
public sealed record ShipLod(int Level, float Quality, IReadOnlyDictionary<string, MeshData> Meshes, float Distance)
{
    public int Triangles { get; } = Meshes.Values.Sum(m => m.TriangleCount);
    public int Vertices { get; } = Meshes.Values.Sum(m => m.Vertices.Length);
    /// <summary>One draw call per part, because parts have one material each and move on their own.</summary>
    public int DrawCalls => Meshes.Count;
}

/// <summary>A finished ship: parts, controls, geometry for three distances, collision and floating.</summary>
public sealed class Ship
{
    public ShipRecipe Recipe => Design.Recipe;
    public ShipDesign Design { get; }
    public ShipStructure Structure { get; }
    public IReadOnlyList<ShipLod> Lods { get; }
    public MeshData Walk { get; }
    /// <summary>The same without loose objects, whose boxes are in <see cref="PropBoxes"/>.</summary>
    public MeshData BareWalk { get; }
    public IReadOnlyDictionary<string, (Vector3 Min, Vector3 Max)> PropBoxes { get; }
    public IReadOnlyList<MeshData> Blocks { get; }
    public Hydrostatics Water { get; }
    public IReadOnlyList<string> Notes => Design.Notes;

    private Ship(ShipDesign design, ShipStructure structure, Solids solids, IReadOnlyList<ShipLod> lods)
    {
        Design = design; Structure = structure; Lods = lods;
        // A wreck is solid as it looks from afar: that has its holes, but not every splinter.
        Walk = design.IsWreck ? Solids.From(lods[2].Meshes["hull"]).ToMesh() : solids.ToMesh();
        BareWalk = design.IsWreck ? Walk : solids.Bare().ToMesh();
        PropBoxes = solids.Props;
        Blocks = design.IsWreck ? [] : Solids.ConvexHull(design);
        Water = new Hydrostatics(design);
    }

    /// <param name="interior">False leaves out the rooms, for ships nobody boards.</param>
    public static Ship Generate(ShipRecipe recipe, bool interior = true)
    {
        var design = new ShipDesign(recipe);
        var features = Feature.For(design);
        var structure = new ShipStructure();
        var solids = new Solids();
        foreach (var f in features) f.Describe(structure, solids);

        float length = design.R.Length;
        var stain = design.R.Wear > 0 ? new Stain(design.R.Wear, design.R.Seed) : null;
        var near = Fit(0, recipe.TriangleBudget, length * 2.5f);
        if (near.Triangles > recipe.TriangleBudget) design.Notes.Add($"The budget of {recipe.TriangleBudget} triangles is too small for this ship; it needs at least {near.Triangles}.");
        var middle = Fit(1, (int)(near.Triangles * 0.34f), length * 8);
        var far = Fit(2, (int)(near.Triangles * 0.1f), length * 40);
        return new Ship(design, structure, solids, [near, middle, far]);

        // The finest version within the budget. More quality never means fewer faces, so halving finds it.
        ShipLod Fit(int level, int budget, float distance)
        {
            var best = Build(1);
            if (best.Triangles <= budget) return best;
            best = Build(0);
            float low = 0, high = 1;
            for (int i = 0; i < 6 && best.Triangles <= budget; i++)
            {
                float q = (low + high) / 2;
                var next = Build(q);
                if (next.Triangles <= budget) { if (next.Triangles >= best.Triangles) best = next; low = q; } else high = q;
            }
            return best;

            ShipLod Build(float quality)
            {
                var parts = new PartMeshes(design.R.Look == Look.LowPoly, stain);
                var detail = new Detail(level, quality, design.R.Look == Look.LowPoly, interior);
                foreach (var f in features) f.Build(parts, detail);
                return new ShipLod(level, quality, parts.Build(), distance);
            }
        }
    }
}
