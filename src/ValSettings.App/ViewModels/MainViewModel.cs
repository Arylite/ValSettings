using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using ValSettings.App.Services;
using ValSettings.Core.Local;
using ValSettings.Core.Models;
using ValSettings.Core.Riot;
using ValSettings.Core.Settings;
using ValSettings.Core.Storage;

namespace ValSettings.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly LocalAccounts _accounts = new();
    private readonly SettingsStore _store = new();
    private readonly IDialogService _dialogs;

    private List<SettingViewModel> _settings = [];
    private Snapshot? _source;
    private AccountOption? _selectedSource;
    private AccountOption? _selectedTarget;
    private bool _reloading;
    private bool _isLoading = true;
    private string _busyText = "";
    private bool _onlyDifferences = true;
    private string _status = "";
    private string _notice = "";

    public MainViewModel(IDialogService dialogs)
    {
        _dialogs = dialogs;
        RefreshCommand = new(ReloadAsync);
        RenameCommand = new(RenameAsync, () => SelectedSource is { Account: not null, IsOnline: false });
        SaveProfileCommand = new(SaveProfileAsync, () => _source is not null);
        ExportCommand = new(Export, () => _source is not null);
        ImportCommand = new(ImportAsync);
        CopyCodeCommand = new(CopyCode, () => _source is not null);
        PasteCodeCommand = new(() => AddProfileAsync(Snapshot.FromShareCode(_dialogs.ReadClipboard())));
        SelectDifferencesCommand = new(SelectDifferences);
        ClearSelectionCommand = new(() => _settings.ForEach(s => s.IsSelected = false));
        ApplyCommand = new(ApplyAsync, () => Writable().Any());
        RestoreCommand = new(RestoreAsync);
        SwapCommand = new(Swap, () => SelectedSource is not null && Targets.Contains(SelectedSource));
    }

    public ObservableCollection<AccountOption> Sources { get; } = [];
    public ObservableCollection<AccountOption> Targets { get; } = [];
    public ObservableCollection<CategoryViewModel> Categories { get; } = [];

    public RelayCommand RefreshCommand { get; }
    public RelayCommand RenameCommand { get; }
    public RelayCommand SaveProfileCommand { get; }
    public RelayCommand ExportCommand { get; }
    public RelayCommand ImportCommand { get; }
    public RelayCommand CopyCodeCommand { get; }
    public RelayCommand PasteCodeCommand { get; }
    public RelayCommand SelectDifferencesCommand { get; }
    public RelayCommand ClearSelectionCommand { get; }
    public RelayCommand ApplyCommand { get; }
    public RelayCommand RestoreCommand { get; }
    public RelayCommand SwapCommand { get; }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (!SetProperty(ref _isLoading, value)) return;
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    public bool IsReady => !IsLoading;

    public string BusyText
    {
        get => _busyText;
        private set => SetProperty(ref _busyText, value);
    }
    public bool IsEmpty => IsReady && Categories.Count == 0;

    public AccountOption? SelectedSource
    {
        get => _selectedSource;
        set
        {
            if (SetProperty(ref _selectedSource, value) && !_reloading) Compare();
        }
    }

    public AccountOption? SelectedTarget
    {
        get => _selectedTarget;
        set
        {
            if (SetProperty(ref _selectedTarget, value) && !_reloading) Compare();
        }
    }

    public bool OnlyDifferences
    {
        get => _onlyDifferences;
        set
        {
            if (SetProperty(ref _onlyDifferences, value)) Filter();
        }
    }

    public bool IncludeResets { get; set; }

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public string Notice
    {
        get => _notice;
        private set => SetProperty(ref _notice, value);
    }

    public string ApplyLabel => $"Apply ({Writable().Count()})";

    public async Task ReloadAsync()
    {
        await RunBusyAsync("Loading your accounts…", LoadAccountsAsync);
    }

    private async Task RunBusyAsync(string text, Func<Task> work)
    {
        var (wasLoading, previous) = (IsLoading && BusyText.Length > 0, BusyText);
        (IsLoading, BusyText) = (true, text);
        try
        {
            await work();
        }
        finally
        {
            _reloading = false;
            (IsLoading, BusyText) = (wasLoading, previous);
        }
    }

    private async Task LoadAccountsAsync()
    {
        Status = "Looking for the Riot Client…";
        var (riot, online, problem) = await ConnectAsync();
        var local = _accounts.List();
        if (riot is not null) await ResolveNamesAsync(riot, local);
        var names = _store.LoadNames();

        var (previousSource, previousTarget) = (SelectedSource, SelectedTarget);
        _reloading = true;
        Sources.Clear();
        Targets.Clear();

        if (riot is not null && online is not null)
        {
            var own = local.FirstOrDefault(a => a.Puuid == riot.Puuid);
            online.Name = riot.RiotId;
            online.Video = own is null ? [] : _accounts.ReadVideo(own.Folder);
            Targets.Add(new(riot.RiotId, "Signed in", () => online,
                own ?? new LocalAccount("", riot.Puuid, DateTime.Now), IsOnline: true));
        }

        // The signed-in account is already listed, and its online settings are newer than its local copy.
        foreach (var account in local.Where(a => online is null || a.Puuid != riot!.Puuid))
        {
            var name = names.GetValueOrDefault(account.Puuid) ?? $"Account {account.Puuid[..8]}";
            var detail = $"{account.Region.ToUpperInvariant()} · {account.LastUsed:d}";
            Targets.Add(new(name, detail, () => _accounts.Read(account, name), account));
        }

        foreach (var option in Targets) Sources.Add(option);
        foreach (var profile in _store.LoadProfiles())
            Sources.Add(new(profile.Name, $"Profile · {profile.Created:g}", () => profile));

        SelectedTarget = Targets.FirstOrDefault(o => IsSameOption(o, previousTarget)) ?? Targets.FirstOrDefault();
        SelectedSource = Sources.FirstOrDefault(o => IsSameOption(o, previousSource))
            ?? Sources.FirstOrDefault(o => o.Account?.Puuid != SelectedTarget?.Account?.Puuid)
            ?? Sources.FirstOrDefault();
        _reloading = false;

        Status = problem ?? (online is not null
            ? $"Signed in as {riot!.RiotId}."
            : "Nobody is signed in, so only video settings can be written. Sign in to the Riot Client, then Refresh.");
        riot?.Dispose();
        Compare();
    }

    private static bool IsSameOption(AccountOption option, AccountOption? other) => other is not null
        && option.IsOnline == other.IsOnline
        && (option.Account is null ? other.Account is null && option.Name == other.Name : option.Account.Puuid == other.Account?.Puuid);

    private static async Task<(RiotClient?, Snapshot?, string?)> ConnectAsync()
    {
        try
        {
            var riot = await RiotClient.ConnectAsync();
            if (riot is null) return (null, null, null);
            return (riot, CloudSettings.ToSnapshot(await riot.ReadSettingsAsync(), ""), null);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or FormatException
            or JsonException or InvalidDataException or InvalidOperationException)
        {
            return (null, null, e.Message);
        }
    }

    private async Task ResolveNamesAsync(RiotClient riot, IReadOnlyList<LocalAccount> accounts)
    {
        _store.SaveRiotIds(new Dictionary<string, string> { [riot.Puuid] = riot.RiotId });
        foreach (var region in accounts.GroupBy(a => a.Region))
        {
            try
            {
                _store.SaveRiotIds(await riot.ResolveNamesAsync([.. region.Select(a => a.Puuid)], region.Key));
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
            {
                // Names are cosmetic: the cached ones or the short PUUID are shown instead.
            }
        }
    }

    private void Compare()
    {
        _source = SelectedSource?.Load();
        _settings = _source is null || SelectedTarget is null
            ? []
            : [.. SnapshotComparer.Compare(_source, SelectedTarget.Load()).Select(d => new SettingViewModel(d, OnSelectionChanged))];

        var notes = new List<string>();
        if (SelectedTarget is { IsOnline: false } target)
            notes.Add($"Sign in to {target.Name} to change more than its video settings.");
        if (SelectedSource is { Account: not null, IsOnline: false } from)
            notes.Add($"{from.Name}'s settings are an old copy from this PC. For the latest, sign in to it and use Save as profile.");
        Notice = string.Join(' ', notes);

        Filter();
        OnSelectionChanged();
    }

    private IEnumerable<SettingViewModel> Visible() => _settings.Where(s => !OnlyDifferences || s.Difference.Differs);

    private void Filter()
    {
        var expanded = Categories.Where(c => c.IsExpanded).Select(c => c.Name).ToHashSet();
        Categories.Clear();
        foreach (var group in Visible().GroupBy(s => s.Difference.Category))
            Categories.Add(new(group.Key, [.. group], () => IncludeResets) { IsExpanded = expanded.Contains(group.Key) });
        OnPropertyChanged(nameof(IsEmpty));
    }

    private bool CanWrite(SettingViewModel setting) => setting.Difference.Kind == SettingKind.Video
        ? SelectedTarget?.Account is { Folder.Length: > 0 }
        : SelectedTarget is { IsOnline: true };

    private IEnumerable<SettingViewModel> Writable() => _settings.Where(s => s.IsSelected && CanWrite(s));

    private void OnSelectionChanged()
    {
        foreach (var category in Categories) category.Refresh();
        OnPropertyChanged(nameof(ApplyLabel));
    }

    private void Swap() => (SelectedSource, SelectedTarget) = (SelectedTarget, SelectedSource);

    private void SelectDifferences()
    {
        foreach (var setting in Visible().Where(s => s.Difference.Differs && (IncludeResets || !s.Difference.ResetsToDefault)))
            setting.IsSelected = true;
    }

    private Snapshot Shareable(string name)
    {
        var selected = _settings.Where(s => s.IsSelected).Select(s => s.Difference).ToList();
        if (selected.Count > 0) return SettingsSelection.Extract(_source!, selected, name);

        var copy = Snapshot.FromJson(_source!.ToJson());
        copy.Name = name;
        copy.Created = DateTimeOffset.Now;
        return copy;
    }

    private async Task SaveProfileAsync()
    {
        if (_dialogs.Prompt("Profile name", _source!.Name) is not { } name) return;
        await AddProfileAsync(Shareable(name));
    }

    private async Task AddProfileAsync(Snapshot snapshot)
    {
        _store.SaveProfile(snapshot);
        await ReloadAsync();
        SelectedSource = Sources.FirstOrDefault(s => s.Account is null && !s.IsOnline && s.Name == snapshot.Name) ?? SelectedSource;
        Status = $"Profile \"{snapshot.Name}\" added.";
    }

    private void Export()
    {
        if (_dialogs.PickSaveFile("my-settings") is not { } path) return;
        File.WriteAllText(path, Shareable(Path.GetFileNameWithoutExtension(path)).ToJson());
        Status = "File exported.";
    }

    private async Task ImportAsync()
    {
        if (_dialogs.PickOpenFile() is not { } path) return;
        if (new FileInfo(path).Length > 4 * 1024 * 1024) throw new FormatException("This file is unreasonably large.");
        await AddProfileAsync(Snapshot.FromJson(File.ReadAllText(path)));
    }

    private void CopyCode()
    {
        var name = SelectedSource?.Account is null ? _source!.Name : "Shared settings";
        var code = Shareable(name).ToShareCode();
        _dialogs.WriteClipboard(code);
        Status = $"Code copied ({code.Length} characters).";
    }

    private async Task RenameAsync()
    {
        var account = SelectedSource!.Account!;
        if (_dialogs.Prompt("Account name", _source!.Name) is not { } name) return;
        _store.SaveNickname(account.Puuid, name);
        await ReloadAsync();
    }

    private static void EnsureGameClosed()
    {
        if (Process.GetProcessesByName("VALORANT-Win64-Shipping").Length > 0)
            throw new InvalidOperationException("Close Valorant first: it overwrites its settings when it exits.");
    }

    private static async Task<RiotClient> ConnectAsAsync(string puuid)
    {
        var riot = await RiotClient.ConnectAsync();
        if (riot?.Puuid == puuid) return riot;
        riot?.Dispose();
        throw new InvalidOperationException("That account is not the one signed in to the Riot Client.");
    }

    private async Task ApplyAsync()
    {
        EnsureGameClosed();
        var (source, target) = (_source!, SelectedTarget!);
        var account = target.Account!;
        var selected = Writable().Select(s => s.Difference).ToList();

        var resets = selected.Count(s => s.ResetsToDefault);
        var question = $"Apply {selected.Count} setting(s) to {target.Name}?"
            + (resets > 0 ? $"\n\n{resets} of them go back to their default." : "")
            + "\n\nThe current state is backed up first.";
        if (!_dialogs.Confirm(question)) return;

        var online = selected.Where(s => s.Kind != SettingKind.Video).ToList();
        var video = SettingsSelection.VideoChanges(source, selected);
        var confirmed = true;

        await RunBusyAsync("Applying…", async () =>
        {
            // Everything that can refuse the video write is checked before anything is written online.
            if (video.Count > 0) _accounts.EnsureVideoWritable(account.Folder);

            using var riot = online.Count > 0 ? await ConnectAsAsync(account.Puuid) : null;
            var before = riot is null ? null : await riot.ReadSettingsAsync();
            Backup(target.Name, account.Puuid, before, video.Count > 0 ? account.Folder : null);

            if (riot is not null)
            {
                var after = SettingsSelection.ApplyToCloud(before!, source, online);
                await riot.WriteSettingsAsync(after);
                confirmed = SettingsSelection.AreSame(await riot.ReadSettingsAsync(), after);
            }
            if (video.Count > 0) _accounts.WriteVideo(account.Folder, video);
        });

        await ReloadAsync();
        Status = confirmed
            ? $"{selected.Count} setting(s) applied. Launch Valorant to check."
            : "Sent, but reading it back gave something else: check in game, or restore the backup.";
    }

    private void Backup(string name, string puuid, JsonObject? cloud, string? videoFolder)
    {
        var video = videoFolder is null ? null : _accounts.ReadVideoFile(videoFolder);
        _store.SaveBackup(new(name, puuid, DateTimeOffset.Now, cloud, video is null ? null : videoFolder, video));
    }

    private async Task RestoreAsync()
    {
        if (_dialogs.PickBackup(_store.LoadBackups()) is not { } backup) return;
        EnsureGameClosed();
        if (!_dialogs.Confirm($"Restore {backup.Account} as it was on {backup.Created:g}?\n\nThe current state is backed up first.")) return;

        await RunBusyAsync("Restoring…", async () =>
        {
            // The folder name comes from a file, so it has to match an account found on this PC.
            var folder = backup.VideoFile is null ? null
                : _accounts.List().FirstOrDefault(a => a.Folder == backup.VideoFolder)?.Folder
                    ?? throw new InvalidOperationException("That account's folder no longer exists.");
            if (folder is not null) _accounts.EnsureVideoWritable(folder);

            using var riot = backup.Cloud is null ? null : await ConnectAsAsync(backup.Puuid);
            var current = riot is null ? null : await riot.ReadSettingsAsync();
            Backup(backup.Account, backup.Puuid, current, folder);

            if (riot is not null) await riot.WriteSettingsAsync(backup.Cloud!);
            if (folder is not null) _accounts.ReplaceVideoFile(folder, backup.VideoFile!);
        });

        await ReloadAsync();
        Status = "Backup restored.";
    }
}
