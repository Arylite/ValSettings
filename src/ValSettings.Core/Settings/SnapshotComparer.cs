using System.Globalization;
using System.Text.Json.Nodes;
using ValSettings.Core.Models;

namespace ValSettings.Core.Settings;

public static class SnapshotComparer
{
    public static IReadOnlyList<SettingDifference> Compare(Snapshot source, Snapshot target) =>
        [.. CompareGame(source, target)
            .Concat(CompareBindings(source, target))
            .Concat(CompareVideo(source, target))
            .Concat(CompareCrosshairProfiles(source, target))
            .OrderBy(d => SettingsCatalog.Categories.ToList().IndexOf(d.Category))
            .ThenBy(d => d.Label)];

    private static IEnumerable<SettingDifference> CompareGame(Snapshot source, Snapshot target)
    {
        var keys = source.IsPartial ? source.Game.Keys : source.Game.Keys.Union(target.Game.Keys);
        foreach (var key in keys)
        {
            if (key == SettingsCatalog.CrosshairProfileData || SettingsCatalog.IsIgnored(key)) continue;

            var (a, b) = (source.Game.GetValueOrDefault(key), target.Game.GetValueOrDefault(key));
            yield return new(SettingKind.Game, key, SettingsCatalog.CategoryOf(key), SettingsCatalog.LabelOf(key), a, b, !SameValue(a, b));
        }
    }

    private static IEnumerable<SettingDifference> CompareBindings(Snapshot source, Snapshot target)
    {
        // A source without any binding comes from an account whose bindings are unknown, not all default.
        if (source.Bindings.Count == 0) yield break;

        var ids = source.IsPartial ? source.Bindings.Keys : source.Bindings.Keys.Union(target.Bindings.Keys);
        foreach (var id in ids)
        {
            var (a, b) = (source.Bindings.GetValueOrDefault(id), target.Bindings.GetValueOrDefault(id));
            var label = SettingsCatalog.LabelOf(id[(id.IndexOf(':') + 1)..].Replace('_', ' '));
            yield return new(SettingKind.Binding, id, SettingsCatalog.Bindings, label, Describe(a), Describe(b), CanonicalJson.OfUnordered(a) != CanonicalJson.OfUnordered(b));
        }
    }

    private static IEnumerable<SettingDifference> CompareVideo(Snapshot source, Snapshot target)
    {
        foreach (var (key, value) in source.Video)
        {
            var current = target.Video.GetValueOrDefault(key);
            var label = SettingsCatalog.LabelOf(key[(key.IndexOf('|') + 1)..]);
            yield return new(SettingKind.Video, key, SettingsCatalog.Video, label, value, current, !SameValue(value, current));
        }
    }

    private static IEnumerable<SettingDifference> CompareCrosshairProfiles(Snapshot source, Snapshot target)
    {
        var existing = CrosshairProfiles.Read(target.Game.GetValueOrDefault(SettingsCatalog.CrosshairProfileData));
        foreach (var (name, data) in CrosshairProfiles.Read(source.Game.GetValueOrDefault(SettingsCatalog.CrosshairProfileData)))
        {
            var match = existing.FirstOrDefault(p => p.Name == name);
            var differs = match is null || CanonicalJson.Of(match.Data) != CanonicalJson.Of(data);
            var state = match is null ? null : differs ? "Different" : "Identical";
            yield return new(SettingKind.CrosshairProfile, name, SettingsCatalog.CrosshairProfiles, name, "Included", state, differs);
        }
    }

    internal static bool SameValue(string? a, string? b)
    {
        if (double.TryParse(a, CultureInfo.InvariantCulture, out var x) && double.TryParse(b, CultureInfo.InvariantCulture, out var y))
            return Math.Abs(x - y) < 0.00001;
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static string? Describe(JsonArray? bindings) => bindings is null
        ? null
        : string.Join(", ", bindings.OfType<JsonObject>().Select(b => b["key"]?.ToString()).Where(k => !string.IsNullOrEmpty(k)).Distinct());
}
