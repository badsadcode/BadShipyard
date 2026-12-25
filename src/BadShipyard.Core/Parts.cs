using System.Numerics;

namespace BadShipyard.Core;

public enum Surface { Solid, Cloth }

/// <summary>Where a person stands to use something, and what they look at. In ship coordinates.</summary>
public sealed record Interaction(Vector3 Stand, Vector3 Look, string Verb)
{
    /// <summary>Values that controls need to have first, for a gun that is turned inboard to be loaded.</summary>
    public IReadOnlyDictionary<string, float>? When { get; init; }
    public Vector3 Facing => Geo.Safe((Look - Stand) with { Y = 0 }, Vector3.UnitZ);
}

/// <summary>
/// One node of the exported ship. Parts that move have their pivot where they turn; the rest pose has every control at its rest value.
/// A part without geometry is a place: a bed, a cleat, a seat.
/// </summary>
/// <param name="Position">Relative to the parent part.</param>
/// <param name="Box">A box around a moving part for collision, in its own coordinates.</param>
public sealed record ShipPart(string Id, string Type, string Label, string? Parent, Vector3 Position, Quaternion Rotation, Surface Surface = Surface.Solid, Interaction? Use = null, (Vector3 Min, Vector3 Max)? Box = null)
{
    /// <summary>The loose object this part belongs to. If that is replaced, this part goes with it.</summary>
    public string? Prop { get; init; }
    public Climb? Climb { get; init; }
    /// <summary>For cannons: on a wheeled carriage behind a port, and not on a slide. The crew works differently at it.</summary>
    public bool Wheeled { get; init; }
}

/// <summary>Steps along a part's own +Y.</summary>
/// <param name="First">Metres from the part's origin to the first one.</param>
/// <param name="Steps">How many are wide enough for two feet.</param>
public sealed record Climb(float First, float Every, int Steps);

public enum Mount { Floor, Wall, Ceiling, Surface }

/// <summary>A way to use an object, in its own coordinates.</summary>
/// <param name="Facing">Null where it makes no difference, as for a light.</param>
public sealed record PropUse(string Kind, Vector3 At, Vector3? Facing = null);

/// <summary>
/// A loose object that a game may swap for a better one. Its origin is the middle of its base, or where it touches wall or ceiling;
/// its front looks along +Z.
/// </summary>
/// <param name="Type">What it is, not which style.</param>
/// <param name="Size">The room it may fill, along its own axes.</param>
/// <param name="On">The object or built-in part it stands on.</param>
public sealed record ShipProp(string Id, string Type, string Label, Vector3 Position, Quaternion Rotation, Vector3 Size, Mount Mount, int Seed, IReadOnlyList<string> Tags, string? On, IReadOnlyList<PropUse> Uses)
{
    /// <summary>Only the place for an object, which the game brings along. The ship has no model for it.</summary>
    public bool Empty { get; init; }
    public Matrix4x4 Place => Matrix4x4.CreateFromQuaternion(Rotation) * Matrix4x4.CreateTranslation(Position);
}

public enum TrackPath { Position, Rotation, Scale, Fill }

/// <summary>How one part follows a control. Times run from 0 (the control's minimum) to 1 (its maximum).</summary>
public sealed record Track(string Part, TrackPath Path, float[] Times, Vector4[] Values)
{
    public Vector4 At(float time)
    {
        int k = 1;
        while (k < Times.Length - 1 && Times[k] < time) k++;
        float t = Geo.Clamp01((time - Times[k - 1]) / (Times[k] - Times[k - 1]));
        if (Path != TrackPath.Rotation) return Vector4.Lerp(Values[k - 1], Values[k], t);
        var q = Quaternion.Slerp(ToQuaternion(Values[k - 1]), ToQuaternion(Values[k]), t);
        return new Vector4(q.X, q.Y, q.Z, q.W);
    }

    public static Quaternion ToQuaternion(Vector4 v) => new(v.X, v.Y, v.Z, v.W);
}

/// <summary>Something a game can move with one number: a door, the helm, the height of a sail.</summary>
/// <param name="Part">The part that moves; <paramref name="Tracks"/> may move others along with it.</param>
/// <param name="Axis">Of the turn or slide, in the part's own coordinates.</param>
/// <param name="Rest">The value in the exported pose.</param>
/// <param name="Seconds">A pleasant time from one end to the other, or for one round of a loop.</param>
public sealed record Control(string Id, string Part, string Label, string Kind, Vector3 Axis, float Min, float Max, float Rest, string Unit, float Seconds, bool Loop, IReadOnlyList<Track> Tracks)
{
    public float RestTime => (Rest - Min) / (Max - Min);
    /// <summary>The part a player goes to for this, if it is another one: the tiller for the rudder, the windlass for the anchor.</summary>
    public string? UsedAt { get; init; }
}

/// <summary>Parts and controls, collected by the features while they describe themselves.</summary>
public sealed class ShipStructure
{
    public List<ShipPart> Parts { get; } = [];
    public List<Control> Controls { get; } = [];
    public List<ShipProp> Props { get; } = [];

    public ShipPart this[string id] => Parts.First(p => p.Id == id);

    public ShipPart Add(string id, string type, string label, Vector3 position, Quaternion? rotation = null, string? parent = null, Surface surface = Surface.Solid, Interaction? use = null, (Vector3, Vector3)? box = null)
    {
        var part = new ShipPart(id, type, label, parent, position, rotation ?? Quaternion.Identity, surface, use, box);
        Parts.Add(part);
        return part;
    }

    /// <param name="seed">Lets two objects of a kind differ, but stay the same every time.</param>
    public ShipProp AddProp(string id, string type, string label, Vector3 position, Quaternion rotation, Vector3 size, Mount mount, ulong seed, string[] tags, string? on = null, params PropUse[] uses)
    {
        // Small enough for programs that read every number as a double.
        var prop = new ShipProp(id, type, label, position, rotation, size, mount, (int)(seed & int.MaxValue), tags, on, uses);
        Props.Add(prop);
        return prop;
    }

    /// <summary>Says that the last part belongs to a loose object.</summary>
    public void BelongsTo(string prop) => Parts[^1] = Parts[^1] with { Prop = prop };

    /// <summary>A control that turns a part around one of its own axes, by degrees.</summary>
    public void Turns(string id, string part, string label, Vector3 axis, float min, float max, float rest, float seconds, params Track[] also) =>
        Controls.Add(new Control(id, part, label, "turn", axis, min, max, rest, "degrees", seconds, false, [Turning(part, axis, min, max, rest), .. also]));

    /// <summary>A control that shifts a part along an axis of its parent, in metres.</summary>
    public void Slides(string id, string part, string label, Vector3 axis, float min, float max, float rest, float seconds, params Track[] also) =>
        Controls.Add(new Control(id, part, label, "slide", axis, min, max, rest, "metres", seconds, false, [Sliding(part, axis, min, max, rest), .. also]));

    /// <summary>Says that the last control is used at another part than the one it moves.</summary>
    public void UsedAt(string part) => Controls[^1] = Controls[^1] with { UsedAt = part };

    public Track Turning(string part, Vector3 axis, float min, float max, float rest)
    {
        // Keys at most 90 degrees apart, because engines take the short way round between two rotations.
        int steps = Math.Max(2, (int)MathF.Ceiling((max - min) / 90));
        bool far = max - min > 170;
        var home = this[part].Rotation;
        return Sampled(part, TrackPath.Rotation, steps, t =>
        {
            var q = home * Geo.Turn(axis, Geo.Lerp(min, max, t) - rest);
            // Godot leaves out keys on a steady turn, also so many that the short way is then the wrong one.
            // The same rotation with the opposite sign at every other key keeps it from that.
            if (far && Geo.Round(t * steps) % 2 == 1) q = -q;
            return new Vector4(q.X, q.Y, q.Z, q.W);
        });
    }

    public Track Sliding(string part, Vector3 axis, float min, float max, float rest)
    {
        var home = this[part].Position;
        return new Track(part, TrackPath.Position, [0, 1], [new Vector4(home + axis * (min - rest), 0), new Vector4(home + axis * (max - rest), 0)]);
    }

    public static Track Sampled(string part, TrackPath path, int steps, Func<float, Vector4> value) =>
        new(part, path, [.. Enumerable.Range(0, steps + 1).Select(i => i / (float)steps)], [.. Enumerable.Range(0, steps + 1).Select(i => value(i / (float)steps))]);
}

/// <summary>Where every part is for given values of the controls.</summary>
public sealed class Pose
{
    private readonly Dictionary<string, (Vector3 Position, Quaternion Rotation, Vector3 Scale, float Fill)> _local = [];
    private readonly Dictionary<string, Matrix4x4> _world = [];

    /// <param name="time">For each control a time from 0 to 1; controls left out stay at their rest value.</param>
    public Pose(ShipStructure ship, IReadOnlyDictionary<string, float>? time = null)
    {
        foreach (var p in ship.Parts) _local[p.Id] = (p.Position, p.Rotation, Vector3.One, 0);
        foreach (var c in ship.Controls)
        {
            float t = time is not null && time.TryGetValue(c.Id, out float given) ? given : c.RestTime;
            foreach (var track in c.Tracks)
            {
                var v = track.At(t);
                var now = _local[track.Part];
                _local[track.Part] = track.Path switch
                {
                    TrackPath.Position => now with { Position = new(v.X, v.Y, v.Z) },
                    TrackPath.Rotation => now with { Rotation = Track.ToQuaternion(v) },
                    TrackPath.Scale => now with { Scale = new(v.X, v.Y, v.Z) },
                    _ => now with { Fill = v.X },
                };
            }
        }
        // Parents are always added before their children.
        foreach (var p in ship.Parts)
        {
            var (position, rotation, scale, _) = _local[p.Id];
            var matrix = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(position);
            _world[p.Id] = p.Parent is null ? matrix : matrix * _world[p.Parent];
        }
    }

    public Matrix4x4 this[string part] => _world[part];
    public (Vector3 Position, Quaternion Rotation, Vector3 Scale, float Fill) Local(string part) => _local[part];
    /// <summary>0 as built, 1 filled from the other side.</summary>
    public float Fill(string part) => _local[part].Fill;
}
