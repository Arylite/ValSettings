using System.Text.Json;
using System.Text.Json.Nodes;

namespace ValSettings.Core.Settings;

public sealed record CrosshairProfile(string Name, JsonObject Data);

/// <summary>Riot stores the whole profile list as JSON inside a single string setting.</summary>
public static class CrosshairProfiles
{
    /// <summary>Names are made unique, "A" then "A (2)", so that namesakes stay distinct.</summary>
    public static IReadOnlyList<CrosshairProfile> Read(string? json) => Identify(Parse(json)?["profiles"] as JsonArray);

    /// <summary>Adds the profiles, replacing those sharing a name, and keeps the selected one selected.</summary>
    public static string Merge(string? json, IEnumerable<CrosshairProfile> added)
    {
        var document = Parse(json) ?? new JsonObject { ["currentProfile"] = 0 };
        if (document["profiles"] is not JsonArray profiles)
            document["profiles"] = profiles = [];

        var existing = Identify(profiles).ToDictionary(p => p.Name, p => p.Data);
        foreach (var (name, data) in added)
        {
            if (existing.TryGetValue(name, out var old)) profiles[profiles.IndexOf(old)] = data.DeepClone();
            else profiles.Add(data.DeepClone());
        }
        return document.ToJsonString();
    }

    private static List<CrosshairProfile> Identify(JsonArray? profiles)
    {
        var seen = new Dictionary<string, int>();
        return [.. (profiles ?? []).OfType<JsonObject>().Select(data =>
        {
            var name = NameOf(data);
            var count = seen[name] = seen.GetValueOrDefault(name) + 1;
            return new CrosshairProfile(count == 1 ? name : $"{name} ({count})", data);
        })];
    }

    private static string NameOf(JsonObject profile) =>
        profile["profileName"]?.GetValue<string>() is { Length: > 0 } name ? name : "Unnamed";

    private static JsonObject? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
