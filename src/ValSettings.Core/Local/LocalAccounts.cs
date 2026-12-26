using System.Text.Json;
using System.Text.Json.Nodes;
using ValSettings.Core.Models;
using ValSettings.Core.Settings;

namespace ValSettings.Core.Local;

public sealed record LocalAccount(string Folder, string Puuid, DateTime LastUsed)
{
    public string Region => Folder.Length > 37 ? Folder[37..] : "";
}

/// <summary>The copies Valorant keeps on this PC, one folder per account that played on it.</summary>
public sealed class LocalAccounts(string? root = null)
{
    private static readonly string[] SettingPrefixes =
        ["EAresBoolSettingName::", "EAresFloatSettingName::", "EAresIntSettingName::", "EAresStringSettingName::"];

    // Monitor identifiers, window positions and benchmarks are deliberately absent.
    private static readonly HashSet<string> VideoKeys =
    [
        "bShouldLetterbox", "bLastConfirmedShouldLetterbox", "bUseVSync", "bUseDynamicResolution",
        "ResolutionSizeX", "ResolutionSizeY", "LastUserConfirmedResolutionSizeX", "LastUserConfirmedResolutionSizeY",
        "LastConfirmedFullscreenMode", "PreferredFullscreenMode", "FullscreenMode", "FrameRateLimit",
        "bUseHDRDisplayOutput", "HDRDisplayOutputNits",
    ];

    private readonly string _root = root ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VALORANT", "Saved", "Config");

    public IReadOnlyList<LocalAccount> List()
    {
        if (!Directory.Exists(_root)) return [];

        return [.. Directory.GetDirectories(_root)
            .Select(path => Path.GetFileName(path))
            .Where(folder => folder.Length > 36 && Guid.TryParse(folder[..36], out _))
            .Select(folder => new LocalAccount(folder, folder[..36], LastWrite(folder)))
            .OrderByDescending(account => account.LastUsed)];
    }

    public Snapshot Read(LocalAccount account, string name)
    {
        // The local copy can lag behind or omit settings, so what it lacks is unknown rather than default.
        var snapshot = new Snapshot { Name = name, IsPartial = true, Video = ReadVideo(account.Folder) };

        if (File.Exists(RiotSettingsPath(account.Folder)))
        {
            foreach (var (_, key, value) in IniFile.Read(File.ReadAllText(RiotSettingsPath(account.Folder))))
            {
                if (SettingPrefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal)) && !SettingsCatalog.IsIgnored(key))
                    snapshot.Game[key] = IniFile.Unquote(value);
            }
        }

        if (File.Exists(BindingsPath(account.Folder)))
            snapshot.Bindings = ReadBindings(File.ReadAllText(BindingsPath(account.Folder)));
        return snapshot;
    }

    public Dictionary<string, string> ReadVideo(string folder)
    {
        if (!File.Exists(VideoPath(folder))) return [];

        return IniFile.Read(File.ReadAllText(VideoPath(folder)))
            .Where(e => IsVideoSetting(e.Section, e.Key))
            .GroupBy(e => $"{e.Section}|{e.Key}")
            .ToDictionary(g => g.Key, g => g.Last().Value);
    }

    public string? ReadVideoFile(string folder) => File.Exists(VideoPath(folder)) ? File.ReadAllText(VideoPath(folder)) : null;

    public void WriteVideo(string folder, IReadOnlyDictionary<string, string> changes)
    {
        EnsureVideoWritable(folder);
        // Changes come from untrusted files: nothing may break out of its line or name another setting.
        var allowed = changes
            .Where(c => !c.Key.Any(char.IsControl) && !c.Value.Any(char.IsControl) && !c.Key.Contains('=')
                && c.Key.Split('|', 2) is [var section, var key] && IsVideoSetting(section, key))
            .ToDictionary();
        ReplaceVideoFile(folder, IniFile.Apply(ReadVideoFile(folder)!, allowed));
    }

    public void EnsureVideoWritable(string folder)
    {
        var file = new FileInfo(VideoPath(folder));
        if (!file.Exists)
            throw new FileNotFoundException("This account has no video settings yet: launch Valorant with it once.");
        if (file.IsReadOnly)
            throw new UnauthorizedAccessException("GameUserSettings.ini is read-only. Clear that attribute first.");
    }

    public void ReplaceVideoFile(string folder, string content)
    {
        var temporary = VideoPath(folder) + ".tmp";
        File.WriteAllText(temporary, content);
        File.Move(temporary, VideoPath(folder), overwrite: true);
    }

    public string VideoPath(string folder) => Path.Combine(_root, folder, "WindowsClient", "GameUserSettings.ini");
    private string RiotSettingsPath(string folder) => Path.Combine(_root, folder, "Windows", "RiotUserSettings.ini");
    private string BindingsPath(string folder) => Path.Combine(_root, folder, "WindowsClient", "BackupKeybinds.json");

    private DateTime LastWrite(string folder) =>
        new[] { RiotSettingsPath(folder), VideoPath(folder), BindingsPath(folder) }
            .Where(File.Exists).Select(File.GetLastWriteTime).DefaultIfEmpty().Max();

    private static bool IsVideoSetting(string section, string key) =>
        section == "ScalabilityGroups" && key.StartsWith("sg.", StringComparison.Ordinal)
        || section.EndsWith("ShooterGameUserSettings", StringComparison.Ordinal) && VideoKeys.Contains(key);

    private static Dictionary<string, JsonArray> ReadBindings(string json)
    {
        try
        {
            return JsonNode.Parse(json.TrimEnd('\0')) is JsonObject document
                ? CloudSettings.ToSnapshot(document, "").Bindings
                : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
