using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ValSettings.Core.Settings;

/// <summary>Valorant's files and services order properties and write floats differently.</summary>
public static class CanonicalJson
{
    public static string Of(JsonNode? node) => node switch
    {
        null => "null",
        JsonObject o => "{" + string.Join(',', o.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}:{Of(p.Value)}")) + "}",
        JsonArray a => "[" + string.Join(',', a.Select(Of)) + "]",
        _ when node.GetValueKind() == JsonValueKind.Number =>
            Math.Round(double.Parse(node.ToJsonString(), CultureInfo.InvariantCulture), 5).ToString(CultureInfo.InvariantCulture),
        _ => node.ToJsonString(),
    };

    public static string OfUnordered(JsonArray? array) =>
        array is null ? "" : string.Join(';', array.Select(Of).Order(StringComparer.Ordinal));
}
