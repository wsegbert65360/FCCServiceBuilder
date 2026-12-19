using System.Windows;
using ServiceBuilder.ViewModels;

namespace ServiceBuilder.Views;

public partial class CtwEditWindow : Window
{
    public CtwEditViewModel ViewModel { get; }

    public CtwEditWindow(CtwEditViewModel vm, string title)
    {
        InitializeComponent();
        ViewModel = vm;
        DataContext = vm;
        Title = "FCC Service Builder - " + title;
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
