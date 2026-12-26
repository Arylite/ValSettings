namespace ValSettings.App.ViewModels;

public sealed class CategoryViewModel(string name, IReadOnlyList<SettingViewModel> settings, Func<bool> includeResets) : ObservableObject
{
    private bool _isExpanded;

    public string Name { get; } = name;
    public IReadOnlyList<SettingViewModel> Settings { get; } = settings;
    public string Count => $"{Settings.Count(s => s.IsSelected)}/{Settings.Count}";

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public bool? IsSelected
    {
        get => Settings.All(s => s.IsSelected) ? true : Settings.Any(s => s.IsSelected) ? null : false;
        set
        {
            foreach (var setting in Settings)
                setting.IsSelected = value == true && (includeResets() || !setting.Difference.ResetsToDefault);
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsSelected));
        OnPropertyChanged(nameof(Count));
    }
}
