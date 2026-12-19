using System.Windows;
using System.Windows.Controls;
using ServiceBuilder.Services;

namespace ServiceBuilder.Views;

public partial class SummaryWindow : Window
{
    private readonly SaveSummary _summary;

    public SummaryWindow(SaveSummary summary)
    {
        InitializeComponent();
        _summary = summary;
        Items.ItemsSource = summary.Services;
        int ok = summary.WrittenCount;
        Headline.Text = ok == 0 ? "Nothing was saved."
            : ok == 1 ? "1 Sunday was saved." : $"{ok} Sundays were saved.";
        Problems.Text = string.Join(" ", summary.Problems);
        if (ok == 0) Headline.Foreground = System.Windows.Media.Brushes.Firebrick;
    }

    private void OpenPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is string path && path.Length > 0) OpenSafely(path);
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        string? path = _summary.FirstWritten?.PlaylistPath ?? _summary.Services.FirstOrDefault(s => s.PlaylistPath != null)?.PlaylistPath;
        string? folder = path == null ? null : System.IO.Path.GetDirectoryName(path);
        if (folder != null) OpenSafely(folder);
    }

    private void OpenSafely(string path)
    {
        try { Shell.Open(path); }
        catch (Exception ex)
        {
            Log.Error("Could not open " + path, ex);
            MessageBox.Show(this, "That could not be opened: " + ex.Message, "FCC Service Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
