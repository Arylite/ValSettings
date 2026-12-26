using System.Windows;
using System.Windows.Controls;
using ValSettings.App.Services;
using ValSettings.App.ViewModels;

namespace ValSettings.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel = new MainViewModel(new DialogService(this));
        Loaded += async (_, _) => await _viewModel.ReloadAsync();
    }

    private void OnToggleIdentical(object sender, RoutedEventArgs e) =>
        _viewModel.OnlyDifferences = !((MenuItem)sender).IsChecked;
}
