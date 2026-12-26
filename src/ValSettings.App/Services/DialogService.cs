using System.Windows;
using Microsoft.Win32;
using ValSettings.App.Views;
using ValSettings.Core.Models;

namespace ValSettings.App.Services;

public sealed class DialogService(Window owner) : IDialogService
{
    private const string Filter = "ValSettings file|*.valsettings";

    public bool Confirm(string question) =>
        MessageBox.Show(owner, question, "ValSettings", MessageBoxButton.OKCancel) == MessageBoxResult.OK;

    public string? Prompt(string title, string value)
    {
        var dialog = new PromptDialog(title, value) { Owner = owner };
        return dialog.ShowDialog() == true && dialog.Value.Length > 0 ? dialog.Value : null;
    }

    public string? PickOpenFile()
    {
        var dialog = new OpenFileDialog { Filter = Filter };
        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public string? PickSaveFile(string suggestedName)
    {
        var dialog = new SaveFileDialog { Filter = Filter, FileName = suggestedName };
        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public Backup? PickBackup(IReadOnlyList<Backup> backups)
    {
        var dialog = new BackupsDialog(backups) { Owner = owner };
        return dialog.ShowDialog() == true ? dialog.Selected : null;
    }

    public string ReadClipboard() => Clipboard.GetText();

    public void WriteClipboard(string text) => Clipboard.SetText(text);
}
