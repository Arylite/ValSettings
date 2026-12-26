using System.Windows;

namespace ValSettings.App.Views;

public partial class PromptDialog : Window
{
    public PromptDialog(string title, string value)
    {
        InitializeComponent();
        Title = title;
        Input.Text = value;
        Input.SelectAll();
        Input.Focus();
    }

    public string Value => Input.Text.Trim();

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
