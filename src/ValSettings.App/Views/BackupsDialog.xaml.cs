using System.Windows;
using ValSettings.Core.Models;

namespace ValSettings.App.Views;

public partial class BackupsDialog : Window
{
    public BackupsDialog(IReadOnlyList<Backup> backups)
    {
        InitializeComponent();
        List.ItemsSource = backups;
    }

    public Backup? Selected => List.SelectedItem as Backup;

    private void OnRestore(object sender, RoutedEventArgs e)
    {
        if (Selected is not null) DialogResult = true;
    }
}
