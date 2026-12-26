using ValSettings.Core.Models;

namespace ValSettings.App.ViewModels;

public sealed class SettingViewModel(SettingDifference difference, Action selectionChanged) : ObservableObject
{
    private bool _isSelected;

    public SettingDifference Difference { get; } = difference;

    public string Label => Difference.Label;
    public string Id => Difference.Id;

    public string Previous => IsCrosshairProfile ? "" : $"{Format(Difference.Target)} → ";

    public string Next => !IsCrosshairProfile ? Format(Difference.Source)
        : Difference.Target is null ? "New"
        : Difference.Differs ? "Replace" : "Same";

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value)) selectionChanged();
        }
    }

    private bool IsCrosshairProfile => Difference.Kind == SettingKind.CrosshairProfile;

    private bool IsDisplayMode => Id.EndsWith("FullscreenMode", StringComparison.Ordinal);

    private string Format(string? value) => value switch
    {
        null => "default",
        "0" when IsDisplayMode => "Fullscreen",
        "1" when IsDisplayMode => "Windowed fullscreen",
        "2" when IsDisplayMode => "Windowed",
        "True" => "On",
        "False" => "Off",
        _ => value,
    };
}
