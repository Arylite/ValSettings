using ValSettings.Core.Local;
using Xunit;

namespace ValSettings.Tests;

public class LocalSettingsTests
{
    [Fact]
    public void Ini_changes_keep_everything_else()
    {
        const string ini = "[A]\r\nkeep=1\r\nmode=1\r\n\r\n[B]\r\nother=2\r\n";

        var result = IniFile.Apply(ini, new Dictionary<string, string> { ["A|mode"] = "0", ["B|added"] = "3" });

        Assert.Equal("[A]\r\nkeep=1\r\nmode=0\r\n\r\n[B]\r\nadded=3\r\nother=2\r\n", result);
    }

    [Fact]
    public void Writing_video_ignores_anything_else()
    {
        const string section = "/Script/ShooterGame.ShooterGameUserSettings";
        var root = Directory.CreateTempSubdirectory().FullName;
        var accounts = new LocalAccounts(root);
        var folder = $"{Guid.NewGuid()}-eu";
        Directory.CreateDirectory(Path.GetDirectoryName(accounts.VideoPath(folder))!);
        File.WriteAllText(accounts.VideoPath(folder), $"[{section}]\nbUseVSync=True\n");

        accounts.WriteVideo(folder, new Dictionary<string, string>
        {
            [$"{section}|bUseVSync"] = "False",
            [$"{section}|DefaultMonitorIndex"] = "9",
            ["Other|key"] = "1",
        });

        Assert.Equal($"[{section}]\nbUseVSync=False\n", File.ReadAllText(accounts.VideoPath(folder)));
        Directory.Delete(root, recursive: true);
    }
}
