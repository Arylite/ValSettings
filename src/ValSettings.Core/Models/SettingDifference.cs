namespace ValSettings.Core.Models;

public enum SettingKind { Game, Binding, Video, CrosshairProfile }

public sealed record SettingDifference(
    SettingKind Kind, string Id, string Category, string Label, string? Source, string? Target, bool Differs)
{
    public bool ResetsToDefault => Source is null;
}
