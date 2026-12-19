using System.Windows;
using ServiceBuilder.Services;

namespace ServiceBuilder.Views;

public partial class OverwriteWindow : Window
{
    public OverwriteChoice Choice { get; private set; } = OverwriteChoice.Skip;

    public OverwriteWindow(string path)
    {
        InitializeComponent();
        Message.Text = "A playlist for this Sunday is already saved:\n\n" + path + "\n\nWhat should happen?";
    }

    private void Overwrite_Click(object sender, RoutedEventArgs e) { Choice = OverwriteChoice.Overwrite; DialogResult = true; }
    private void Keep_Click(object sender, RoutedEventArgs e) { Choice = OverwriteChoice.KeepBoth; DialogResult = true; }
    private void Skip_Click(object sender, RoutedEventArgs e) { Choice = OverwriteChoice.Skip; DialogResult = true; }
}
