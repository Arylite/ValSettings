using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ValSettings.Core.Models;

public sealed class Snapshot
{
    public const string CurrentFormat = "valsettings/1";

    private const string ShareCodePrefix = "VS1:";
    private const int MaxDecodedBytes = 4 * 1024 * 1024;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string Format { get; set; } = CurrentFormat;
    public string Name { get; set; } = "";
    public DateTimeOffset Created { get; set; } = DateTimeOffset.Now;

    /// <summary>A partial snapshot says nothing about the settings it leaves out.</summary>
    public bool IsPartial { get; set; }

    public Dictionary<string, string> Game { get; set; } = [];
    public Dictionary<string, JsonArray> Bindings { get; set; } = [];
    public Dictionary<string, string> Video { get; set; } = [];

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static Snapshot FromJson(string json)
    {
        var snapshot = JsonSerializer.Deserialize<Snapshot>(json, JsonOptions);
        if (snapshot is not { Format: CurrentFormat, Name: not null, Game: not null, Bindings: not null, Video: not null }
            || snapshot.Game.Values.Any(v => v is null)
            || snapshot.Bindings.Values.Any(v => v is null)
            || snapshot.Video.Values.Any(v => v is null))
            throw new FormatException("This is not a ValSettings file.");
        return snapshot;
    }

    public string ToShareCode()
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
            gzip.Write(Encoding.UTF8.GetBytes(ToJson()));
        return ShareCodePrefix + Convert.ToBase64String(output.ToArray());
    }

    public static Snapshot FromShareCode(string code)
    {
        code = code.Trim();
        if (!code.StartsWith(ShareCodePrefix, StringComparison.Ordinal))
            throw new FormatException($"A ValSettings code starts with {ShareCodePrefix}");

        using var input = new MemoryStream(Convert.FromBase64String(code[ShareCodePrefix.Length..]));
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = gzip.Read(buffer)) > 0)
        {
            output.Write(buffer, 0, read);
            if (output.Length > MaxDecodedBytes)
                throw new FormatException("This code is unreasonably large.");
        }
        return FromJson(Encoding.UTF8.GetString(output.ToArray()));
    }
}
