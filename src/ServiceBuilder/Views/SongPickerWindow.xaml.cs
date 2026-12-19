using System.Windows;
using System.Windows.Input;
using ServiceBuilder.ViewModels;

namespace ServiceBuilder.Views;

public partial class SongPickerWindow : Window
{
    public SongPickerWindow(SongPickerViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.RequestClose = ok => { DialogResult = ok; };
        Loaded += (_, _) => SearchBox.Focus();
    }

    private void List_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is SongPickerViewModel vm && vm.Selected != null) vm.Use();
    }
}
