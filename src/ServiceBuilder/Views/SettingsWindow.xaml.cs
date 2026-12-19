using System.Windows;
using ServiceBuilder.ViewModels;

namespace ServiceBuilder.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm && vm.Validate() is { } problem)
        {
            MessageBox.Show(this, problem, "FCC Service Builder", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        DialogResult = true;
    }
}
