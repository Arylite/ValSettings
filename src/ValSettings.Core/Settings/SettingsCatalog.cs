using System.Text.RegularExpressions;

namespace ValSettings.Core.Settings;

public static partial class SettingsCatalog
{
    public const string CrosshairProfiles = "Crosshair profiles";
    public const string Crosshair = "Crosshair";
    public const string Mouse = "Mouse and aim";
    public const string Bindings = "Key bindings";
    public const string Video = "Video (this PC)";
    public const string Performance = "In-game graphics and performance";
    public const string Audio = "Audio and voice";
    public const string Minimap = "Minimap";
    public const string Interface = "Interface";
    public const string Gameplay = "Gameplay";
    public const string Gamepad = "Controller";

    public const string CrosshairProfileData = "EAresStringSettingName::SavedCrosshairProfileData";

    public static readonly IReadOnlyList<string> Categories =
        [CrosshairProfiles, Crosshair, Mouse, Bindings, Video, Performance, Audio, Minimap, Interface, Gameplay, Gamepad];

    // History, consent and hardware identifiers are never read, shared or written.
    private static readonly string[] IgnoredFragments =
        ["HasSeen", "HasAccepted", "HasEver", "HasShown", "LastSeen", "LastAccepted", "ContextAware",
         "VoiceDevice", "PreferredGamePods", "ShootingRange", "RoamingSettings"];

    private static readonly Dictionary<string, string> Labels = new()
    {
        ["MouseSensitivity"] = "Mouse sensitivity",
        ["MouseSensitivityADS"] = "Aim down sights sensitivity",
        ["LimitFramerateAlways"] = "Always limit FPS",
        ["MaxFramerateAlways"] = "Max FPS (always)",
        ["bUseVSync"] = "V-Sync",
        ["FrameRateLimit"] = "Frame rate limit",
        ["ResolutionSizeX"] = "Resolution width",
        ["ResolutionSizeY"] = "Resolution height",
        ["FullscreenMode"] = "Display mode",
    };

    public static bool IsIgnored(string key) =>
        IgnoredFragments.Any(fragment => key.Contains(fragment, StringComparison.OrdinalIgnoreCase));

    public static string CategoryOf(string key)
    {
        var name = ShortName(key);
        bool Has(params string[] words) => words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));

        if (Has("Crosshair")) return Crosshair;
        if (Has("Gamepad")) return Gamepad;
        if (Has("Sensitivity", "ADS", "Scope", "Zoom", "RawInput")) return Mouse;
        if (Has("Volume", "Voice", "Mic", "HRTF", "Speaker", "PushToTalk", "Music", "Audio")) return Audio;
        if (Has("Minimap")) return Minimap;
        if (Has("PlayerPerf", "Blood", "Corpses", "ColorBlind", "Spectat", "Portrait", "Widgets", "Keybinds")) return Interface;
        if (Has("Framerate", "Quality", "AntiAliasing", "Anisotropic", "Vignette", "Sharpen", "Distortion",
                "Shadows", "Instability", "Fresnel", "Multithread", "Reflex", "Sync")) return Performance;
        return Gameplay;
    }

    public static string LabelOf(string key)
    {
        var name = ShortName(key);
        if (Labels.TryGetValue(name, out var label)) return label;
        if (name.StartsWith("sg.", StringComparison.Ordinal)) name = name[3..];
        return WordBoundary().Replace(name, " ");
    }

    private static string ShortName(string key)
    {
        var separator = key.IndexOf("::", StringComparison.Ordinal);
        return separator < 0 ? key : key[(separator + 2)..];
    }

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex WordBoundary();
}
