using System.Text.Json.Nodes;
using ValSettings.Core.Local;
using ValSettings.Core.Models;
using ValSettings.Core.Settings;
using ValSettings.Core.Storage;
using Xunit;

namespace ValSettings.Tests;

public sealed class SafetyTests : IDisposable
{
    private const string Section = "/Script/ShooterGame.ShooterGameUserSettings";
    private readonly string _root = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Imported_video_settings_cannot_inject_lines()
    {
        var accounts = new LocalAccounts(_root);
        var folder = $"{Guid.NewGuid()}-eu";
        Directory.CreateDirectory(Path.GetDirectoryName(accounts.VideoPath(folder))!);
        File.WriteAllText(accounts.VideoPath(folder), "[ScalabilityGroups]\n");

        accounts.WriteVideo(folder, new Dictionary<string, string>
        {
            ["ScalabilityGroups|sg.a=1\n[Other]\nkey"] = "x",
            [$"Other]\n[{Section}|bUseVSync"] = "False",
            ["ScalabilityGroups|sg.b"] = "1\nkey=2",
        });

        Assert.Equal("[ScalabilityGroups]\n", File.ReadAllText(accounts.VideoPath(folder)));
    }

    [Fact]
    public void A_local_copy_never_resets_what_it_lacks()
    {
        var accounts = new LocalAccounts(_root);
        var folder = $"{Guid.NewGuid()}-eu";
        Directory.CreateDirectory(Path.Combine(_root, folder));

        Assert.True(accounts.Read(accounts.List().Single(), "local").IsPartial);
    }

    [Theory]
    [InlineData("""{"format":"valsettings/1","name":null}""")]
    [InlineData("""{"format":"valsettings/1","video":{"ScalabilityGroups|sg.x":null}}""")]
    [InlineData("""{"format":"other/1"}""")]
    public void Malformed_files_are_rejected(string json) =>
        Assert.Throws<FormatException>(() => Snapshot.FromJson(json));

    [Fact]
    public void A_shared_binding_cannot_rebind_another_action()
    {
        var document = (JsonObject)JsonNode.Parse("""{"actionMappings":[{"name":"Crouch","key":"C"}]}""")!;

        CloudSettings.SetBinding(document, "action:Jump", [JsonNode.Parse("""{"name":"Crouch","key":"V"}""")]);

        Assert.Equal("""[{"name":"Crouch","key":"C"}]""", document["actionMappings"]!.ToJsonString());
    }

    [Fact]
    public void Extracting_keeps_only_the_selection_and_marks_it_partial()
    {
        var source = new Snapshot { Game = { ["EAresBoolSettingName::ShowBlood"] = "True", ["EAresBoolSettingName::ShowCorpses"] = "True" } };
        var selected = SnapshotComparer.Compare(source, new Snapshot()).Where(d => d.Id.EndsWith("ShowBlood")).ToList();

        var extract = SettingsSelection.Extract(source, selected, "x");

        Assert.True(extract.IsPartial);
        Assert.Equal(["EAresBoolSettingName::ShowBlood"], extract.Game.Keys);
    }

    [Fact]
    public void Namesake_crosshair_profiles_stay_distinct()
    {
        const string json = """{"profiles":[{"profileName":"X","v":1},{"profileName":"X","v":2}]}""";

        var profiles = CrosshairProfiles.Read(json);
        var merged = CrosshairProfiles.Read(CrosshairProfiles.Merge(json, profiles));

        Assert.Equal(["X", "X (2)"], merged.Select(p => p.Name));
        Assert.Equal([1, 2], merged.Select(p => p.Data["v"]!.GetValue<int>()));
    }

    [Fact]
    public void Profiles_never_overwrite_each_other_and_nicknames_win()
    {
        var store = new SettingsStore(_root);
        store.SaveProfile(new Snapshot { Name = "a/b" });
        store.SaveProfile(new Snapshot { Name = "a/b" });
        store.SaveRiotIds(new Dictionary<string, string> { ["id"] = "Player#1" });
        store.SaveNickname("id", "Main");

        Assert.Equal(2, store.LoadProfiles().Count);
        Assert.Equal("Main", store.LoadNames()["id"]);
    }
}
