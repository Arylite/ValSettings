using System.Text.Json.Nodes;
using ValSettings.Core.Models;
using ValSettings.Core.Settings;
using Xunit;

namespace ValSettings.Tests;

public class CloudSettingsTests
{
    private const string Sensitivity = "EAresFloatSettingName::MouseSensitivity";
    private const string Blood = "EAresBoolSettingName::ShowBlood";

    private static JsonObject Document() => (JsonObject)JsonNode.Parse("""
        {"floatSettings":[{"settingEnum":"EAresFloatSettingName::MouseSensitivity","value":0.5}],
         "boolSettings":[{"settingEnum":"EAresBoolSettingName::ShowBlood","value":false},
                         {"settingEnum":"EAresBoolSettingName::HasSeenTutorial","value":true}],
         "actionMappings":[{"name":"Jump","key":"SpaceBar"},{"name":"Crouch","key":"LeftControl"}],
         "somethingNew":{"kept":1},"roamingSetttingsVersion":17}
        """)!;

    [Fact]
    public void Encoding_round_trips() =>
        Assert.True(JsonNode.DeepEquals(Document(), CloudSettings.Decode(JsonValue.Create(CloudSettings.Encode(Document())))));

    [Fact]
    public void Only_selected_settings_change()
    {
        var source = new Snapshot
        {
            Game = { [Sensitivity] = "0.35" },
            Bindings = { ["action:Jump"] = [JsonNode.Parse("""{"name":"Jump","key":"V"}""")] },
        };
        var selected = SnapshotComparer.Compare(source, CloudSettings.ToSnapshot(Document(), ""))
            .Where(d => d.Id is Sensitivity or "action:Jump").ToList();

        var result = SettingsSelection.ApplyToCloud(Document(), source, selected);

        var after = CloudSettings.ToSnapshot(result, "");
        Assert.Equal("0.35", after.Game[Sensitivity]);
        Assert.Equal("False", after.Game[Blood]);
        Assert.Equal("V", after.Bindings["action:Jump"][0]!["key"]!.GetValue<string>());
        Assert.Equal("LeftControl", after.Bindings["action:Crouch"][0]!["key"]!.GetValue<string>());
        Assert.NotNull(result["somethingNew"]);
        Assert.Equal(2, result["boolSettings"]!.AsArray().Count);
    }

    [Fact]
    public void A_setting_missing_from_a_full_source_goes_back_to_default()
    {
        var blood = SnapshotComparer.Compare(new Snapshot(), CloudSettings.ToSnapshot(Document(), "")).Single(d => d.Id == Blood);

        Assert.True(blood.ResetsToDefault);
        var result = SettingsSelection.ApplyToCloud(Document(), new Snapshot(), [blood]);
        Assert.DoesNotContain(Blood, CloudSettings.ToSnapshot(result, "").Game.Keys);
    }

    [Fact]
    public void A_partial_source_leaves_the_rest_alone() =>
        Assert.Empty(SnapshotComparer.Compare(new Snapshot { IsPartial = true }, CloudSettings.ToSnapshot(Document(), "")));

    [Fact]
    public void Property_order_and_float_precision_are_not_differences()
    {
        var left = JsonNode.Parse("""{"key":"V","opacity":0.80000001192092896}""");
        var right = JsonNode.Parse("""{"opacity":0.8,"key":"V"}""");

        Assert.Equal(CanonicalJson.Of(left), CanonicalJson.Of(right));
    }

    [Fact]
    public void History_and_consent_are_never_read() =>
        Assert.DoesNotContain(CloudSettings.ToSnapshot(Document(), "").Game.Keys, k => k.Contains("HasSeen"));
}
