using System.Buffers.Binary;
using System.Text.Json.Nodes;

namespace BadShipyard.Core.Tests;

public class ExportTests
{
    private static (JsonNode Json, byte[] Data) Open(byte[] file)
    {
        uint Word(int at) => BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at));
        Assert.Equal(0x46546C67u, Word(0)); Assert.Equal(2u, Word(4)); Assert.Equal((uint)file.Length, Word(8));
        int json = (int)Word(12), data = 20 + json;
        Assert.Equal(0, json % 4); Assert.Equal(0x4E4F534Au, Word(16)); Assert.Equal(0x004E4942u, Word(data + 4)); Assert.Equal(file.Length, data + 8 + (int)Word(data));
        return (JsonNode.Parse(file.AsSpan(20, json))!, file[(data + 8)..]);
    }

    /// <summary>The rules of the format that a broken exporter is most likely to break.</summary>
    private static JsonNode Check(byte[] file)
    {
        var (json, data) = Open(file);
        JsonArray List(string name) => json[name] as JsonArray ?? [];
        var (views, accessors, nodes) = (List("bufferViews"), List("accessors"), List("nodes"));
        Assert.Equal(data.Length, (int)json["buffers"]![0]!["byteLength"]!);
        foreach (var v in views) { Assert.Equal(0, (int)v!["byteOffset"]! % 4); Assert.True((int)v["byteOffset"]! + (int)v["byteLength"]! <= data.Length); }
        ReadOnlySpan<byte> Bytes(int accessor)
        {
            var a = accessors[accessor]!;
            var v = views[(int)a["bufferView"]!]!;
            int size = (int)a["componentType"]! switch { 5121 => 1, 5123 => 2, _ => 4 } * (string)a["type"]! switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, _ => 4 };
            Assert.Equal((int)v["byteLength"]!, (int)a["count"]! * size);
            return data.AsSpan((int)v["byteOffset"]!, (int)v["byteLength"]!);
        }
        for (int i = 0; i < accessors.Count; i++)
        {
            var bytes = Bytes(i);
            if ((int)accessors[i]!["componentType"]! == 5126) for (int k = 0; k < bytes.Length; k += 4) Assert.True(float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(bytes[k..])));
        }
        foreach (var mesh in List("meshes"))
            foreach (var p in (JsonArray)mesh!["primitives"]!)
            {
                int position = (int)p!["attributes"]!["POSITION"]!, count = (int)accessors[position]!["count"]!, index = (int)p["indices"]!;
                Assert.NotNull(accessors[position]!["min"]);
                Assert.All((JsonObject)p["attributes"]!, a => Assert.Equal(count, (int)accessors[(int)a.Value!]!["count"]!));
                var bytes = Bytes(index);
                Assert.Equal(0, (int)accessors[index]!["count"]! % 3);
                int wide = (int)accessors[index]!["componentType"]! == 5123 ? 2 : 4;
                for (int k = 0; k < bytes.Length; k += wide) Assert.True((wide == 2 ? BinaryPrimitives.ReadUInt16LittleEndian(bytes[k..]) : BinaryPrimitives.ReadInt32LittleEndian(bytes[k..])) < count);
                foreach (var target in p["targets"] as JsonArray ?? []) Assert.All((JsonObject)target!, a => Assert.Equal(count, (int)accessors[(int)a.Value!]!["count"]!));
            }
        // A tree: everyone has one parent, or is a root.
        var parents = new int[nodes.Count];
        foreach (var n in nodes) foreach (var c in n!["children"] as JsonArray ?? []) parents[(int)c!]++;
        foreach (var r in (JsonArray)json["scenes"]![0]!["nodes"]!) parents[(int)r!]++;
        Assert.All(parents, p => Assert.Equal(1, p));
        Assert.Equal(nodes.Count, nodes.Select(n => (string)n!["name"]!).Distinct().Count());
        foreach (var animation in List("animations"))
            foreach (var c in (JsonArray)animation!["channels"]!)
            {
                var s = animation["samplers"]![(int)c!["sampler"]!]!;
                Assert.Equal((int)accessors[(int)s["input"]!]!["count"]!, (int)accessors[(int)s["output"]!]!["count"]!);
                Assert.NotNull(accessors[(int)s["input"]!]!["max"]);
                if ((string)c["target"]!["path"]! == "weights") Assert.NotNull(nodes[(int)c["target"]!["node"]!]!["mesh"]);
            }
        return json;
    }

    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void Files_follow_the_format(string preset)
    {
        foreach (var options in new[] { new ExportOptions { GodotCollision = true }, ExportOptions.For(ExportPreset.Decorative), new ExportOptions { SharedTexture = true, Animations = false } })
            foreach (var look in Enum.GetValues<Look>())
                foreach (var (name, data) in Exporter.Files(ShipPreset.Get(preset).Recipe with { Look = look }, options))
                    if (name.EndsWith(".glb", StringComparison.Ordinal)) Check(data); else if (name.EndsWith(".json", StringComparison.Ordinal)) Assert.NotNull(JsonNode.Parse(data));
    }

    [Theory, MemberData(nameof(Ships.Presets), MemberType = typeof(Ships))]
    public void Names_in_the_json_exist_in_the_model(string preset)
    {
        var files = Exporter.Files(ShipPreset.Get(preset).Recipe, new()).ToDictionary(f => f.Name, f => f.Data);
        var about = JsonNode.Parse(files.Single(f => f.Key.EndsWith(".ship.json", StringComparison.Ordinal)).Value)!;
        var model = Check(files[(string)about["model"]!]);
        var nodes = ((JsonArray)model["nodes"]!).Select(n => (string)n!["name"]!).ToHashSet();
        var clips = (model["animations"] as JsonArray ?? []).Select(n => (string)n!["name"]!).ToHashSet();
        foreach (var p in (JsonArray)about["parts"]!) { Assert.Contains((string)p!["id"]!, nodes); if (p["use"] is not null) Assert.Contains("use_" + (string)p["id"]!, nodes); }
        foreach (var c in (JsonArray)about["controls"]!) { Assert.Contains((string)c!["part"]!, nodes); Assert.Contains((string)c["usedAt"]!, nodes); Assert.Contains((string)c["animation"]!, clips); }
        foreach (var l in (JsonArray)about["levels"]!) Assert.Contains((string)l!["model"]!, files.Keys);
        Assert.Contains((string)about["collision"]!["model"]!, files.Keys);
        // The recipe inside the file gives the same ship again.
        Assert.Equal(ShipPreset.Get(preset).Recipe, ShipRecipe.FromJson(about["recipe"]!.ToJsonString()));
    }

    [Fact]
    public void Decorative_ships_are_a_few_draw_calls()
    {
        var model = Check(Exporter.Files(ShipPreset.Get("longship").Recipe, ExportOptions.For(ExportPreset.Decorative))[0].Data);
        Assert.True(((JsonArray)model["meshes"]!).Count <= 2);
        Assert.Null(model["animations"]);
    }
}
