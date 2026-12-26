using ValSettings.Core.Local;
using ValSettings.Core.Models;

namespace ValSettings.App.ViewModels;

public sealed record AccountOption(
    string Name, string Detail, Func<Snapshot> Load, LocalAccount? Account = null, bool IsOnline = false);
