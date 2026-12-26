using System.Text.Json;
using ValSettings.Core.Models;

namespace ValSettings.Core.Storage;

public sealed class SettingsStore
{
    private readonly string _profiles;
    private readonly string _backups;
    private readonly string _names;
    private readonly string _nicknames;

    public SettingsStore(string? root = null)
    {
        root ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ValSettings");
        _profiles = Directory.CreateDirectory(Path.Combine(root, "profiles")).FullName;
        _backups = Directory.CreateDirectory(Path.Combine(root, "backups")).FullName;
        _names = Path.Combine(root, "names.json");
        _nicknames = Path.Combine(root, "nicknames.json");
    }

    /// <summary>Riot IDs by PUUID, overridden by the nicknames the user chose.</summary>
    public Dictionary<string, string> LoadNames()
    {
        var names = LoadMap(_names);
        foreach (var (puuid, nickname) in LoadMap(_nicknames))
            names[puuid] = nickname;
        return names;
    }

    public void SaveRiotIds(IReadOnlyDictionary<string, string> riotIds) => SaveMap(_names, riotIds);

    public void SaveNickname(string puuid, string nickname) =>
        SaveMap(_nicknames, new Dictionary<string, string> { [puuid] = nickname });

    private static Dictionary<string, string> LoadMap(string path) =>
        File.Exists(path) ? TryDeserialize<Dictionary<string, string>>(path) ?? [] : [];

    private static void SaveMap(string path, IReadOnlyDictionary<string, string> entries)
    {
        var map = LoadMap(path);
        foreach (var (key, value) in entries)
            map[key] = value;
        File.WriteAllText(path, JsonSerializer.Serialize(map, Snapshot.JsonOptions));
    }

    public IReadOnlyList<Snapshot> LoadProfiles()
    {
        var profiles = new List<Snapshot>();
        foreach (var path in Directory.GetFiles(_profiles, "*.valsettings").OrderByDescending(File.GetLastWriteTime))
        {
            try
            {
                profiles.Add(Snapshot.FromJson(File.ReadAllText(path)));
            }
            catch (Exception e) when (e is JsonException or FormatException)
            {
            }
        }
        return profiles;
    }

    public void SaveProfile(Snapshot snapshot)
    {
        var fileName = string.Concat(snapshot.Name.Split(Path.GetInvalidFileNameChars())).Trim();
        if (fileName.Length == 0) fileName = "profile";
        if (fileName.Length > 60) fileName = fileName[..60];

        var path = Path.Combine(_profiles, $"{fileName}.valsettings");
        for (var i = 2; File.Exists(path); i++)
            path = Path.Combine(_profiles, $"{fileName} ({i}).valsettings");
        File.WriteAllText(path, snapshot.ToJson());
    }

    public void SaveBackup(Backup backup) => File.WriteAllText(
        Path.Combine(_backups, $"{backup.Created:yyyyMMdd-HHmmss-fff}.json"),
        JsonSerializer.Serialize(backup, Snapshot.JsonOptions));

    public IReadOnlyList<Backup> LoadBackups() =>
        [.. Directory.GetFiles(_backups, "*.json").OrderDescending().Select(TryDeserialize<Backup>).OfType<Backup>()];

    private static T? TryDeserialize<T>(string path) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Snapshot.JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
