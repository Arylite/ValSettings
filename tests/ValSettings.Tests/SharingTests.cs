using System.Text.Json.Nodes;
using ValSettings.Core.Models;
using ValSettings.Core.Settings;
using Xunit;

namespace ValSettings.Tests;

public class SharingTests
{
    [Fact]
    public void Share_code_round_trips()
    {
        var snapshot = new Snapshot { Name = "été", Game = { ["EAresFloatSettingName::MouseSensitivity"] = "0.35" } };

        var copy = Snapshot.FromShareCode(snapshot.ToShareCode());

        Assert.Equal("été", copy.Name);
        Assert.Equal(snapshot.Game, copy.Game);
        Assert.Throws<FormatException>(() => Snapshot.FromShareCode("hello"));
    }

    [Fact]
    public void Crosshair_profiles_are_added_or_replaced_by_name()
    {
        var merged = CrosshairProfiles.Merge(
            """{"currentProfile":0,"profiles":[{"profileName":"A","v":1}]}""",
            [new("A", new JsonObject { ["profileName"] = "A", ["v"] = 2 }), new("B", new JsonObject { ["profileName"] = "B" })]);

        var profiles = CrosshairProfiles.Read(merged);

        Assert.Equal(["A", "B"], profiles.Select(p => p.Name));
        Assert.Equal(2, profiles[0].Data["v"]!.GetValue<int>());
    }
}
