using System.Numerics;

namespace BadShipyard.Core;

/// <summary>One mesh under construction per part.</summary>
public sealed class PartMeshes(bool plain, Stain? stain = null)
{
    private readonly Dictionary<string, MeshBuilder> _parts = [];
    public MeshBuilder this[string part] => _parts.TryGetValue(part, out var b) ? b : _parts[part] = new MeshBuilder(plain, stain);
    public MeshBuilder Hull => this["hull"];
    public Dictionary<string, MeshData> Build() => _parts.Where(p => p.Value.TriangleCount > 0).ToDictionary(p => p.Key, p => p.Value.Build());
}

/// <summary>
/// Something a ship can have. A feature first describes its parts, controls and collision, once, and then builds geometry
/// for any level of detail. New ship families add features; the rest of the program does not need to know them.
/// </summary>
public abstract class Feature(ShipDesign design)
{
    protected ShipDesign D { get; } = design;
    protected ShipRecipe R => D.R;
    protected HullForm Form => D.Form;
    protected Palette Colors => D.Colors;
    protected Vector3 Iron => Vector3.Lerp(Palette.Iron, Stain.Rust, R.Wear * 0.85f);

    public virtual void Describe(ShipStructure ship, Solids solids) { }
    public abstract void Build(PartMeshes parts, Detail detail);

    public static IReadOnlyList<Feature> For(ShipDesign d)
    {
        bool raft = d.R.Hull == HullKind.Raft;
        if (d.IsWreck) return [raft ? new RaftFeature(d) : new WreckFeature(d)];
        var list = new List<Feature> { raft ? new RaftFeature(d) : new HullFeature(d), new DeckFeature(d) };
        if (d.R.Cover is Cover.Bark or Cover.Hide or Cover.Reeds) list.Add(new CoverFeature(d));
        if (d.R.Layout == Layout.Covered) list.Add(new SkinDeckFeature(d));
        if (d.Cabin is not null) list.Add(new CabinFeature(d));
        if (d.Tall is not null) list.AddRange([new CastleFeature(d), new BelowFeature(d), new QuartersFeature(d), new GunportFeature(d), new BroadsideFeature(d)]);
        list.AddRange(RigFeature.All(d));
        if (d.R.Steering == Steering.SteeringOar) list.Add(new SteeringOarFeature(d));
        else if (d.R.Steering == Steering.Sweep) list.Add(new SweepFeature(d));
        else if (d.R.Steering == Steering.Pole) list.Add(new PoleFeature(d));
        else if (d.R.Steering != Steering.None) list.Add(new RudderFeature(d));
        if (d.Cabin is null && d.R.Layout != Layout.Covered && (d.R.OarPairs > 0 || d.R.Shields)) list.Add(new OarFeature(d));
        if (d.Tall is not null) list.Add(new BeakheadFeature(d));
        else if (!d.Form.HasTransom || d.R.Figurehead != Figurehead.None) list.Add(new StemheadFeature(d));
        if (d.R.Capstan) list.Add(new CapstanFeature(d));
        if (d.R.Anchor) list.Add(new AnchorFeature(d));
        list.Add(new MooringFeature(d));
        if (d.R.Ramps) list.Add(new RampFeature(d));
        if (d.R.Cable) list.Add(new CableFeature(d));
        if (d.R.Lifelines) list.Add(new LifelineFeature(d));
        if (d.Cabin is null && d.R.Awning) list.Add(new AwningFeature(d));
        if (d.R.Guns > 0 && !raft && d.R.Layout != Layout.Covered) list.Add(new CannonFeature(d));
        // Last of the things on deck: it looks for room between them.
        if (d.Cabin is null && d.R.Load != Load.None) list.Add(new LoadFeature(d));
        list.Add(new ClimbFeature(d));
        if (d.R.Wear > 0) list.Add(new WearFeature(d));
        return list;
    }
}
