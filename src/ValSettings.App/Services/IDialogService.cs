using ValSettings.Core.Models;

namespace ValSettings.App.Services;

public interface IDialogService
{
    bool Confirm(string question);
    string? Prompt(string title, string value);
    string? PickOpenFile();
    string? PickSaveFile(string suggestedName);
    Backup? PickBackup(IReadOnlyList<Backup> backups);
    string ReadClipboard();
    void WriteClipboard(string text);
}
