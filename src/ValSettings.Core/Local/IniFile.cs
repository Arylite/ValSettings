namespace ValSettings.Core.Local;

public static class IniFile
{
    public static IEnumerable<(string Section, string Key, string Value)> Read(string text)
    {
        var section = "";
        foreach (var line in text.Split('\n').Select(l => l.Trim()))
        {
            if (line is ['[', .., ']']) section = line[1..^1];
            else if (line.IndexOf('=') is var separator and > 0) yield return (section, line[..separator], line[(separator + 1)..]);
        }
    }

    public static string Unquote(string value) => value is ['"', .., '"']
        ? value[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\")
        : value;

    /// <summary>Changes are keyed by <c>Section|Key</c>. Every other line is left as it was.</summary>
    public static string Apply(string text, IReadOnlyDictionary<string, string> changes)
    {
        var newline = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = text.Split(newline).ToList();
        var missing = new Dictionary<string, string>(changes);
        var section = "";

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Trim();
            if (line is ['[', .., ']']) section = line[1..^1];
            else if (line.IndexOf('=') is var separator and > 0 && changes.TryGetValue($"{section}|{line[..separator]}", out var value))
            {
                lines[i] = $"{line[..separator]}={value}";
                missing.Remove($"{section}|{line[..separator]}");
            }
        }

        foreach (var (id, value) in missing)
        {
            var parts = id.Split('|', 2);
            var header = lines.FindIndex(l => l.Trim() == $"[{parts[0]}]");
            if (header < 0)
            {
                lines.Add($"[{parts[0]}]");
                header = lines.Count - 1;
            }
            lines.Insert(header + 1, $"{parts[1]}={value}");
        }
        return string.Join(newline, lines);
    }
}
