using System.Windows.Media;
using ServiceBuilder.Core.Sheet;
using ServiceBuilder.Services;
using ServiceBuilder.ViewModels;

namespace ServiceBuilder.UiTests;

/// <summary>A user interface that answers from a script instead of showing windows.</summary>
internal sealed class FakeUi : IUserInterface
{
    public List<string> Errors { get; } = new();
    public List<string> Infos { get; } = new();
    public bool ConfirmAnswer { get; set; } = true;
    public Queue<string?> Files { get; } = new();
    public Queue<string?> Folders { get; } = new();
    public Func<SongPickerViewModel, SongPickResult?>? Picker { get; set; }
    public IReadOnlyList<CtwLine>? EditedCtw { get; set; }
    public OverwriteChoice Overwrite { get; set; } = OverwriteChoice.Overwrite;
    public int OverwriteAsked { get; private set; }
    public SaveSummary? Summary { get; private set; }
    public List<string> Opened { get; } = new();
    public bool SettingsAccepted { get; set; } = true;
    public Action<SettingsViewModel>? SettingsEdit { get; set; }

    public void ShowError(string message) => Errors.Add(message);
    public void ShowInfo(string message, string? title = null) => Infos.Add(message);
    public bool Confirm(string question, string? title = null) => ConfirmAnswer;
    public string? BrowseForFile(string title, string filter, string? initialFolder) => Files.Count > 0 ? Files.Dequeue() : null;
    public string? BrowseForFolder(string title, string? initialFolder) => Folders.Count > 0 ? Folders.Dequeue() : null;
    public SongPickResult? PickSong(SongPickerViewModel picker) => Picker?.Invoke(picker);
    public IReadOnlyList<CtwLine>? EditCtw(IReadOnlyList<CtwLine> lines, string title) => EditedCtw;
    public OverwriteChoice AskOverwrite(string playlistPath) { OverwriteAsked++; return Overwrite; }
    public void ShowSummary(SaveSummary summary) => Summary = summary;
    public void ShowCtwPreview(ImageSource image, string title) { }
    public bool EditSettings(SettingsViewModel settings) { SettingsEdit?.Invoke(settings); return SettingsAccepted; }
    public void OpenPath(string path) => Opened.Add(path);
}
