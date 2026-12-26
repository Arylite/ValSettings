using System.Text.Json.Nodes;
using ValSettings.Core.Models;

namespace ValSettings.Core.Settings;

public static class SettingsSelection
{
    public static JsonObject ApplyToCloud(JsonObject current, Snapshot source, IReadOnlyCollection<SettingDifference> selected)
    {
        var document = (JsonObject)current.DeepClone();
        foreach (var setting in selected)
        {
            if (setting.Kind == SettingKind.Game)
                CloudSettings.Set(document, setting.Id, source.Game.GetValueOrDefault(setting.Id));
            else if (setting.Kind == SettingKind.Binding)
                CloudSettings.SetBinding(document, setting.Id, source.Bindings.GetValueOrDefault(setting.Id));
        }

        var profiles = SelectedProfiles(source, selected);
        if (profiles.Count > 0)
        {
            var existing = CloudSettings.ToSnapshot(document, "").Game.GetValueOrDefault(SettingsCatalog.CrosshairProfileData);
            CloudSettings.Set(document, SettingsCatalog.CrosshairProfileData, CrosshairProfiles.Merge(existing, profiles));
        }
        return document;
    }

    public static Dictionary<string, string> VideoChanges(Snapshot source, IEnumerable<SettingDifference> selected) =>
        selected.Where(s => s.Kind == SettingKind.Video).ToDictionary(s => s.Id, s => source.Video[s.Id]);

    public static bool AreSame(JsonObject left, JsonObject right)
    {
        var (a, b) = (CloudSettings.ToSnapshot(left, ""), CloudSettings.ToSnapshot(right, ""));
        return a.Game.Count == b.Game.Count
            && a.Game.All(p => b.Game.TryGetValue(p.Key, out var other) && SnapshotComparer.SameValue(p.Value, other))
            && a.Bindings.Count == b.Bindings.Count
            && a.Bindings.All(p => b.Bindings.TryGetValue(p.Key, out var other)
                && CanonicalJson.OfUnordered(p.Value) == CanonicalJson.OfUnordered(other));
    }

    public static Snapshot Extract(Snapshot source, IReadOnlyCollection<SettingDifference> selected, string name)
    {
        var extract = new Snapshot { Name = name, IsPartial = true };
        foreach (var setting in selected)
        {
            switch (setting.Kind)
            {
                case SettingKind.Game when source.Game.TryGetValue(setting.Id, out var value):
                    extract.Game[setting.Id] = value;
                    break;
                case SettingKind.Binding when source.Bindings.TryGetValue(setting.Id, out var bindings):
                    extract.Bindings[setting.Id] = (JsonArray)bindings.DeepClone();
                    break;
                case SettingKind.Video when source.Video.TryGetValue(setting.Id, out var video):
                    extract.Video[setting.Id] = video;
                    break;
            }
        }

        var profiles = SelectedProfiles(source, selected);
        if (profiles.Count > 0)
            extract.Game[SettingsCatalog.CrosshairProfileData] = CrosshairProfiles.Merge(null, profiles);
        return extract;
    }

    private static List<CrosshairProfile> SelectedProfiles(Snapshot source, IEnumerable<SettingDifference> selected)
    {
        var names = selected.Where(s => s.Kind == SettingKind.CrosshairProfile).Select(s => s.Id).ToHashSet();
        return [.. CrosshairProfiles.Read(source.Game.GetValueOrDefault(SettingsCatalog.CrosshairProfileData))
            .Where(p => names.Contains(p.Name))];
    }
}
