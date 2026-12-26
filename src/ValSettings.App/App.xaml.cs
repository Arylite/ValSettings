using System.Windows;
using System.Windows.Threading;

namespace ValSettings.App;

public partial class App : Application
{
    public App() => DispatcherUnhandledException += OnUnhandledException;

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(e.Exception.Message, "ValSettings", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
