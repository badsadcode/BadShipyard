using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;

namespace BadShipyard.Core;

/// <summary>Builds one binary glTF 2.0 file. Core features only, no extensions.</summary>
public sealed class GlbBuilder
{
    private readonly MemoryStream _data = new();
    private readonly JsonArray _views = [], _accessors = [], _meshes = [], _nodes = [], _materials = [], _textures = [], _images = [], _roots = [], _animations = [];
    private readonly Dictionary<float[], int> _times = new(ReferenceEqualityComparer.Instance);
    private bool _sampler;

    public int Texture(string name, Func<byte[]> png, string? file)
    {
        _sampler = true;
        _images.Add(file is not null ? new JsonObject { ["uri"] = file } : new JsonObject { ["name"] = name, ["mimeType"] = "image/png", ["bufferView"] = View(png(), null) });
        _textures.Add(new JsonObject { ["sampler"] = 0, ["source"] = _images.Count - 1 });
        return _textures.Count - 1;
    }

    public int Material(string name, int? color, int? normal, bool twoSided, float roughness)
    {
        var surface = new JsonObject { ["metallicFactor"] = 0, ["roughnessFactor"] = Round(roughness) };
        if (color is { } c) surface["baseColorTexture"] = new JsonObject { ["index"] = c };
        var material = new JsonObject { ["name"] = name, ["pbrMetallicRoughness"] = surface };
        if (normal is { } n) material["normalTexture"] = new JsonObject { ["index"] = n };
        if (twoSided) material["doubleSided"] = true;
        _materials.Add(material);
        return _materials.Count - 1;
    }

    public int Mesh(string name, MeshData mesh, int? material, string morphName = "")
    {
        int count = mesh.Vertices.Length;
        var attributes = new JsonObject { ["POSITION"] = Positions([.. mesh.Vertices.Select(v => v.Position)]) };
        if (material is not null)
        {
            attributes["NORMAL"] = Accessor<Vector3>([.. mesh.Vertices.Select(v => v.Normal)], 5126, count, "VEC3", 34962);
            attributes["TEXCOORD_0"] = Accessor<Vector2>([.. mesh.Vertices.Select(v => v.Uv)], 5126, count, "VEC2", 34962);
            int color = Accessor<uint>([.. mesh.Vertices.Select(v => v.Color)], 5121, count, "VEC4", 34962);
            _accessors[color]!["normalized"] = true;
            attributes["COLOR_0"] = color;
        }
        int indices = count <= ushort.MaxValue ? Accessor<ushort>([.. mesh.Indices.Select(i => (ushort)i)], 5123, mesh.Indices.Length, "SCALAR", 34963) : Accessor<int>(mesh.Indices, 5125, mesh.Indices.Length, "SCALAR", 34963);
        var primitive = new JsonObject { ["attributes"] = attributes, ["indices"] = indices };
        if (material is { } m) primitive["material"] = m;
        var entry = new JsonObject { ["name"] = name, ["primitives"] = new JsonArray(primitive) };
        if (mesh.Morph is { } morph)
        {
            primitive["targets"] = new JsonArray(new JsonObject { ["POSITION"] = Positions([.. morph.Select(d => d.Position)]), ["NORMAL"] = Accessor<Vector3>([.. morph.Select(d => d.Normal)], 5126, count, "VEC3", 34962) });
            entry["weights"] = new JsonArray(0);
            entry["extras"] = new JsonObject { ["targetNames"] = new JsonArray(morphName) };
        }
        _meshes.Add(entry);
        return _meshes.Count - 1;
    }

    public int Node(string name, int? parent = null, int? mesh = null, Vector3? position = null, Quaternion? rotation = null, Vector3? scale = null, JsonObject? extras = null)
    {
        var node = new JsonObject { ["name"] = name };
        if (mesh is { } m) node["mesh"] = m;
        if (position is { } p && p != Vector3.Zero) node["translation"] = Numbers(p);
        if (rotation is { } q && q != Quaternion.Identity) node["rotation"] = new JsonArray(q.X, q.Y, q.Z, q.W);
        if (scale is { } s && s != Vector3.One) node["scale"] = Numbers(s);
        if (extras is not null) node["extras"] = extras;
        _nodes.Add(node);
        int id = _nodes.Count - 1;
        if (parent is { } above)
        {
            if (_nodes[above]!["children"] is not JsonArray children) _nodes[above]!["children"] = children = [];
            children.Add(id);
        }
        else _roots.Add(id);
        return id;
    }

    /// <summary>One clip per control. <paramref name="seconds"/> stretches the control's 0 to 1.</summary>
    public void Animation(string name, float seconds, IEnumerable<(int Node, Track Track)> tracks)
    {
        JsonArray samplers = [], channels = [];
        foreach (var (node, track) in tracks)
        {
            if (!_times.TryGetValue(track.Times, out int input))
            {
                input = _times[track.Times] = Accessor<float>([.. track.Times.Select(t => t * seconds)], 5126, track.Times.Length, "SCALAR", null);
                _accessors[input]!["min"] = new JsonArray(track.Times[0] * seconds);
                _accessors[input]!["max"] = new JsonArray(track.Times[^1] * seconds);
            }
            var (path, type) = track.Path switch { TrackPath.Position => ("translation", "VEC3"), TrackPath.Rotation => ("rotation", "VEC4"), TrackPath.Scale => ("scale", "VEC3"), _ => ("weights", "SCALAR") };
            float[] values = [.. track.Values.SelectMany(v => type switch { "VEC4" => new[] { v.X, v.Y, v.Z, v.W }, "VEC3" => [v.X, v.Y, v.Z], _ => [v.X] })];
            samplers.Add(new JsonObject { ["input"] = input, ["output"] = Accessor(values, 5126, track.Values.Length, type, null), ["interpolation"] = "LINEAR" });
            channels.Add(new JsonObject { ["sampler"] = samplers.Count - 1, ["target"] = new JsonObject { ["node"] = node, ["path"] = path } });
        }
        _animations.Add(new JsonObject { ["name"] = name, ["samplers"] = samplers, ["channels"] = channels });
    }

    public byte[] Build()
    {
        Pad(_data, 0);
        var root = new JsonObject { ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "BadShipyard" }, ["scene"] = 0, ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = _roots }) };
        foreach (var (key, list) in new[] { ("nodes", _nodes), ("meshes", _meshes), ("materials", _materials), ("textures", _textures), ("images", _images), ("animations", _animations), ("accessors", _accessors), ("bufferViews", _views) })
            if (list.Count > 0) root[key] = list;
        if (_sampler) root["samplers"] = new JsonArray(new JsonObject { ["magFilter"] = 9729, ["minFilter"] = 9987, ["wrapS"] = 10497, ["wrapT"] = 10497 });
        root["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = _data.Length });
        using var json = new MemoryStream();
        json.Write(Encoding.UTF8.GetBytes(root.ToJsonString()));
        Pad(json, (byte)' ');
        using var file = new MemoryStream();
        Word(0x46546C67); Word(2); Word((uint)(12 + 8 + json.Length + 8 + _data.Length));
        Word((uint)json.Length); Word(0x4E4F534A); json.WriteTo(file);
        Word((uint)_data.Length); Word(0x004E4942); _data.WriteTo(file);
        return file.ToArray();

        void Word(uint v)
        {
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, v);
            file.Write(bytes);
        }
    }

    public static float Round(float v) => MathF.Round(v, 4) + 0f;
    private static JsonArray Numbers(Vector3 v) => new(v.X, v.Y, v.Z);

    private int Positions(Vector3[] points)
    {
        int id = Accessor(points, 5126, points.Length, "VEC3", 34962);
        _accessors[id]!["min"] = Numbers(points.Aggregate(Vector3.Min));
        _accessors[id]!["max"] = Numbers(points.Aggregate(Vector3.Max));
        return id;
    }

    private int Accessor<T>(T[] values, int component, int count, string type, int? target) where T : unmanaged
    {
        _accessors.Add(new JsonObject { ["bufferView"] = View(MemoryMarshal.AsBytes<T>(values).ToArray(), target), ["componentType"] = component, ["count"] = count, ["type"] = type });
        return _accessors.Count - 1;
    }

    private int View(byte[] bytes, int? target)
    {
        Pad(_data, 0);
        var view = new JsonObject { ["buffer"] = 0, ["byteOffset"] = _data.Length, ["byteLength"] = bytes.Length };
        if (target is { } t) view["target"] = t;
        _data.Write(bytes);
        _views.Add(view);
        return _views.Count - 1;
    }

    private static void Pad(MemoryStream stream, byte with) { while (stream.Length % 4 != 0) stream.WriteByte(with); }
}
