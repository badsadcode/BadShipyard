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
    [InlineData("raft", "steer scull")]
    [InlineData("canoe", "row_port row_starboard")]
    [InlineData("gondola", "steer scull")]
    [InlineData("fishing-boat", "steer sail_raise sail_swing jib_raise anchor_drop")]
    [InlineData("ferry", "ramp_bow ramp_stern row_port row_starboard")]
    [InlineData("barge", "steer anchor_drop")]
    public void Ships_have_the_moving_parts_they_need(string preset, string controls) =>
        Assert.Superset(controls.Split(' ').ToHashSet(), Ships.Of(preset).Structure.Controls.Select(c => c.Id).ToHashSet());

    [Fact]
    public void Turning_the_helm_to_starboard_turns_the_rudder_blade_to_starboard()
    {
        foreach (string preset in new[] { "sailing-dinghy", "longship", "sloop", "raft", "gondola", "fishing-boat", "barge" })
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

    [Theory, InlineData("ramp_bow", 1), InlineData("ramp_stern", -1)]
    public void Ramps_close_the_ends_and_fold_down_to_the_shore(string id, int sign)
    {
        var s = Ships.Of("ferry").Structure;
        var tip = new Vector3(0, s[id].Box!.Value.Max.Y, 0);
        Vector3 up = Vector3.Transform(tip, new Pose(s)[id]), down = Vector3.Transform(tip, new Pose(s, new Dictionary<string, float> { [id] = 1 })[id]);
        Assert.True(up.Y > s[id].Position.Y + 0.8f, $"up {up}");
        Assert.True((down.Z - s[id].Position.Z) * sign > 1 && down.Y < s[id].Position.Y, $"down {down}");
    }

    [Fact]
    public void Paddles_and_sweeps_reach_the_water()
    {
        foreach (var (preset, part, control) in new[] { ("canoe", "row_port", "row_port"), ("raft", "sweep", "scull"), ("gondola", "sweep", "scull") })
        {
            var ship = Ships.Of(preset);
            var s = ship.Structure;
            var oar = s.Parts.First(p => p.Type == "oar" && (part == "sweep" || s.Controls.First(c => c.Id == control).Tracks.Any(t => t.Part == p.Id)));
            var corners = ship.Lods[0].Meshes[oar.Id].Triangles().SelectMany(t => new[] { t.Item1, t.Item2, t.Item3 }).ToList();
            float lowest = Enumerable.Range(0, 24).Min(i =>
            {
                var at = new Pose(s, new Dictionary<string, float> { [control] = i / 24f })[oar.Id];
                return corners.Min(p => Vector3.Transform(p, at).Y);
            });
            Assert.True(lowest < -0.1f, $"{preset}: {lowest}");
        }
    }
}
