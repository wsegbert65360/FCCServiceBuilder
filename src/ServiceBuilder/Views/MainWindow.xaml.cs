using System.Windows;

namespace ServiceBuilder.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private static string? DroppedDocx(DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
            return files.FirstOrDefault(f => string.Equals(Path.GetExtension(f), ".docx", StringComparison.OrdinalIgnoreCase));
        return null;
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedDocx(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        string? path = DroppedDocx(e);
        if (path == null)
        {
            MessageBox.Show(this, "Please drop a Word service sheet (a .docx file).", "FCC Service Builder", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (DataContext is ViewModels.MainViewModel vm) vm.LoadSheet(path);
    }
}
