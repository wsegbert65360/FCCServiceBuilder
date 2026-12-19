using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using ServiceBuilder.Core.Sheet;
using ServiceBuilder.ViewModels;
using ServiceBuilder.Views;

namespace ServiceBuilder.Services;

/// <summary>The real windows and dialogs.</summary>
public sealed class WpfUserInterface : IUserInterface
{
    private const string Title = "FCC Service Builder";

    private static Window? Owner()
    {
        var app = Application.Current;
        if (app == null) return null;
        return app.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible) ?? app.MainWindow;
    }

    private static bool? ShowDialog(Window w)
    {
        var owner = Owner();
        if (owner != null && owner.IsVisible && !ReferenceEquals(owner, w)) w.Owner = owner;
        return w.ShowDialog();
    }

    public void ShowError(string message)
    {
        var owner = Owner();
        if (owner != null) MessageBox.Show(owner, message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        else MessageBox.Show(message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    public void ShowInfo(string message, string? title = null)
    {
        var owner = Owner();
        string t = title ?? Title;
        if (owner != null) MessageBox.Show(owner, message, t, MessageBoxButton.OK, MessageBoxImage.Information);
        else MessageBox.Show(message, t, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public bool Confirm(string question, string? title = null)
    {
        var owner = Owner();
        string t = title ?? Title;
        var r = owner != null
            ? MessageBox.Show(owner, question, t, MessageBoxButton.YesNo, MessageBoxImage.Question)
            : MessageBox.Show(question, t, MessageBoxButton.YesNo, MessageBoxImage.Question);
        return r == MessageBoxResult.Yes;
    }

    public string? BrowseForFile(string title, string filter, string? initialFolder)
    {
        var dlg = new OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
        if (!string.IsNullOrEmpty(initialFolder) && Directory.Exists(initialFolder)) dlg.InitialDirectory = initialFolder;
        var owner = Owner();
        bool? ok = owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
        return ok == true ? dlg.FileName : null;
    }

    public string? BrowseForFolder(string title, string? initialFolder)
    {
        var dlg = new OpenFolderDialog { Title = title };
        if (!string.IsNullOrEmpty(initialFolder) && Directory.Exists(initialFolder)) dlg.InitialDirectory = initialFolder;
        var owner = Owner();
        bool? ok = owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
        return ok == true ? dlg.FolderName : null;
    }

    public SongPickResult? PickSong(SongPickerViewModel picker)
    {
        var window = new SongPickerWindow(picker);
        return ShowDialog(window) == true ? picker.Result : null;
    }

    public IReadOnlyList<CtwLine>? EditCtw(IReadOnlyList<CtwLine> lines, string title)
    {
        var vm = new CtwEditViewModel(lines);
        var window = new CtwEditWindow(vm, title);
        return ShowDialog(window) == true ? vm.ToLines() : null;
    }

    public OverwriteChoice AskOverwrite(string playlistPath)
    {
        var window = new OverwriteWindow(playlistPath);
        return ShowDialog(window) == true ? window.Choice : OverwriteChoice.Skip;
    }

    public void ShowSummary(SaveSummary summary) => ShowDialog(new SummaryWindow(summary));

    public void ShowCtwPreview(ImageSource image, string title) => ShowDialog(new CtwPreviewWindow(image, title));

    public bool EditSettings(SettingsViewModel settings) => ShowDialog(new SettingsWindow(settings)) == true;

    public void OpenPath(string path) => Shell.Open(path);
}
