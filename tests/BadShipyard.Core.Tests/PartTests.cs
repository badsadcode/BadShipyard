namespace BadShipyard.Core.Tests;

public class PartTests
{
    [Theory, MemberData(nameof(Ships.PresetsAndSeeds), MemberType = typeof(Ships))]
    public void Controls_are_sound_and_start_from_the_exported_pose(string preset, ulong seed)
    {
        var s = Ships.Of(preset, seed).Structure;
        Assert.Equal(s.Parts.Count, s.Parts.Select(p => p.Id).Distinct().Count());
        Assert.Equal(s.Controls.Count, s.Controls.Select(c => c.Id).Distinct().Count());
        // Two controls on the same property would fight in the exported animations.
        var tracks = s.Controls.SelectMany(c => c.Tracks).Select(t => (t.Part, t.Path)).ToList();
        Assert.Equal(tracks.Count, tracks.Distinct().Count());
        var rest = new Pose(s);
        foreach (var part in s.Parts)
        {
            var (position, rotation, _, _) = rest.Local(part.Id);
            Assert.True(Vector3.Distance(position, part.Position) < 1e-3f, part.Id);
            // Oars start their stroke in the rest pose, everything else rests where it was placed.
            if (part.Type != "oar") Assert.True(MathF.Abs(Quaternion.Dot(rotation, part.Rotation)) > 0.9999f, part.Id);
        }
        foreach (var c in s.Controls)
        {
            Assert.InRange(c.Rest, c.Min, c.Max);
            Assert.Contains(s.Parts, p => p.Id == (c.UsedAt ?? c.Part));
            foreach (var t in c.Tracks) { Assert.Equal(0, t.Times[0]); Assert.Equal(1, t.Times[^1], 1e-5f); Assert.Equal(t.Times.Length, t.Values.Length); }
        }
    }

    [Theory]
    [InlineData("rowboat", "row_port row_starboard anchor_drop")]
    [InlineData("sailing-dinghy", "steer sail_raise sail_swing jib_raise anchor_drop")]
    [InlineData("longship", "steer sail_raise sail_swing row_port row_starboard anchor_drop")]
    [InlineData("sloop", "steer sail_raise sail_swing jib_raise door hatch chest anchor_drop")]
    public void Ships_have_the_moving_parts_they_need(string preset, string controls) =>
        Assert.Superset(controls.Split(' ').ToHashSet(), Ships.Of(preset).Structure.Controls.Select(c => c.Id).ToHashSet());

    [Fact]
    public void Turning_the_helm_to_starboard_turns_the_rudder_blade_to_starboard()
    {
        foreach (string preset in new[] { "sailing-dinghy", "longship", "sloop" })
        {
            var s = Ships.Of(preset).Structure;
            var pose = new Pose(s, new Dictionary<string, float> { ["steer"] = 1 });
            // The blade trails aft of the hinge; to turn to starboard (-X) its end has to go there.
            var tail = Vector3.TransformNormal(-Vector3.UnitZ, pose["rudder"]);
            Assert.True(tail.X < -0.2f, $"{preset}: {tail}");
        }
    }

    [Fact]
    public void An_open_door_leaves_the_doorway()
    {
        var s = Ships.Of("sloop").Structure;
        var (min, max) = s["cabin_door"].Box!.Value;
        var middle = (min + max) / 2;
        var way = Vector3.Transform(middle, new Pose(s, new Dictionary<string, float> { ["door"] = 1 })["cabin_door"]) - Vector3.Transform(middle, new Pose(s)["cabin_door"]);
        Assert.True(way.Z < -0.25f, $"The door opens into the cockpit, not {way}");
    }
}
