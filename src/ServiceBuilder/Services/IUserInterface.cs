using System.Windows.Media;
using ServiceBuilder.Core.Sheet;
using ServiceBuilder.ViewModels;

namespace ServiceBuilder.Services;

public enum OverwriteChoice { Overwrite, KeepBoth, Skip }

/// <summary>What the operator chose in the song picker.</summary>
public sealed record SongPickResult(string Path, bool Remember);

/// <summary>Everything the view models need from the screen. The WPF version shows windows; tests use a fake.</summary>
public interface IUserInterface
{
    void ShowError(string message);
    void ShowInfo(string message, string? title = null);
    bool Confirm(string question, string? title = null);

    string? BrowseForFile(string title, string filter, string? initialFolder);
    string? BrowseForFolder(string title, string? initialFolder);

    /// <summary>Shows the song picker. Null when cancelled.</summary>
    SongPickResult? PickSong(SongPickerViewModel picker);

    /// <summary>Shows the Call to Worship text editor. Null when cancelled.</summary>
    IReadOnlyList<CtwLine>? EditCtw(IReadOnlyList<CtwLine> lines, string title);

    /// <summary>Asked at most once per save run.</summary>
    OverwriteChoice AskOverwrite(string playlistPath);

    void ShowSummary(SaveSummary summary);
    void ShowCtwPreview(ImageSource image, string title);

    /// <summary>Shows the settings window. True when the operator pressed Save.</summary>
    bool EditSettings(SettingsViewModel settings);

    /// <summary>Opens a file or folder the way Explorer would (default program).</summary>
    void OpenPath(string path);
}
