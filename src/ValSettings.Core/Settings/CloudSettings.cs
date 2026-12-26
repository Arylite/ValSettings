using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ValSettings.Core.Models;

namespace ValSettings.Core.Settings;

/// <summary>Riot's <c>Ares.PlayerSettings</c> document. Unknown properties are preserved.</summary>
public static class CloudSettings
{
    private static readonly string[] Lists = ["boolSettings", "floatSettings", "intSettings", "stringSettings"];
    private static readonly (string Property, string Prefix)[] Mappings = [("actionMappings", "action"), ("axisMappings", "axis")];

    public static JsonObject Decode(JsonNode? data)
    {
        if (data is JsonObject document) return (JsonObject)document.DeepClone();

        var encoded = data?.GetValue<string>() ?? throw new FormatException("The settings are empty.");
        using var input = new MemoryStream(Convert.FromBase64String(encoded));
        using var deflate = new DeflateStream(input, CompressionMode.Decompress);
        return JsonNode.Parse(deflate) as JsonObject ?? throw new FormatException("Unexpected settings format.");
    }

    public static string Encode(JsonObject document)
    {
        using var output = new MemoryStream();
        using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
            deflate.Write(Encoding.UTF8.GetBytes(document.ToJsonString()));
        return Convert.ToBase64String(output.ToArray());
    }

    public static Snapshot ToSnapshot(JsonObject document, string name)
    {
        var snapshot = new Snapshot { Name = name };
        foreach (var entry in Lists.SelectMany(list => Objects(document, list)))
        {
            var key = entry["settingEnum"]?.GetValue<string>();
            if (key is not null && entry["value"] is { } value && !SettingsCatalog.IsIgnored(key))
                snapshot.Game[key] = ToText(value);
        }

        foreach (var (property, prefix) in Mappings)
        {
            foreach (var group in Objects(document, property).GroupBy(m => $"{prefix}:{NameOf(m)}"))
                snapshot.Bindings[group.Key] = new JsonArray([.. group.Select(m => m.DeepClone())]);
        }
        return snapshot;
    }

    /// <param name="value">Null removes the setting, which puts it back to the game's default.</param>
    public static void Set(JsonObject document, string key, string? value)
    {
        if (SettingsCatalog.IsIgnored(key)) return;

        foreach (var list in Lists)
        {
            foreach (var entry in Objects(document, list).Where(e => e["settingEnum"]?.GetValue<string>() == key).ToList())
                ((JsonArray)document[list]!).Remove(entry);
        }
        if (value is null) return;

        var (target, typedValue) = ToTypedValue(key, value);
        ArrayOf(document, target).Add((JsonNode)new JsonObject { ["settingEnum"] = key, ["value"] = typedValue });
    }

    public static void SetBinding(JsonObject document, string id, JsonArray? bindings)
    {
        var (property, prefix) = Mappings.First(m => id.StartsWith(m.Prefix + ":", StringComparison.Ordinal));
        var name = id[(prefix.Length + 1)..];
        var array = ArrayOf(document, property);

        foreach (var entry in Objects(document, property).Where(m => NameOf(m) == name).ToList())
            array.Remove(entry);

        // A shared file must not be able to rebind another action under this one.
        foreach (var binding in (bindings ?? []).OfType<JsonObject>().Where(b => NameOf(b) == name))
            array.Add(binding.DeepClone());
    }

    private static IEnumerable<JsonObject> Objects(JsonObject document, string property) =>
        (document[property] as JsonArray ?? []).OfType<JsonObject>();

    private static JsonArray ArrayOf(JsonObject document, string property)
    {
        if (document[property] is not JsonArray array)
            document[property] = array = [];
        return array;
    }

    private static string? NameOf(JsonObject mapping) => mapping["name"]?.GetValue<string>();

    private static string ToText(JsonNode value) => value.GetValueKind() switch
    {
        JsonValueKind.String => value.GetValue<string>(),
        JsonValueKind.True => bool.TrueString,
        JsonValueKind.False => bool.FalseString,
        _ => value.ToJsonString(),
    };

    private static (string List, JsonNode Value) ToTypedValue(string key, string value) => key.Split("::")[0] switch
    {
        "EAresBoolSettingName" => ("boolSettings", JsonValue.Create(bool.Parse(value))),
        "EAresFloatSettingName" => ("floatSettings", JsonValue.Create(double.Parse(value, CultureInfo.InvariantCulture))),
        "EAresIntSettingName" => ("intSettings", JsonValue.Create(int.Parse(value, CultureInfo.InvariantCulture))),
        "EAresStringSettingName" => ("stringSettings", JsonValue.Create(value)),
        _ => throw new FormatException($"Unknown setting: {key}"),
    };
}
