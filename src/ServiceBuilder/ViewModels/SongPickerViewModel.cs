using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using ServiceBuilder.Core.Library;
using ServiceBuilder.Services;

namespace ServiceBuilder.ViewModels;

public enum PickerTab { Suggestions, Favourites, Recent }

/// <summary>One file in the picker's list.</summary>
public sealed class CandidateViewModel : ViewModelBase
{
    private bool _isFavorite;

    public CandidateViewModel(LibraryEntry entry, bool isFavorite, string lastUsedText)
    {
        Entry = entry;
        _isFavorite = isFavorite;
        LastUsedText = lastUsedText;
    }

    public LibraryEntry Entry { get; }
    public string FullPath => Entry.FullPath;
    public string FileName => Entry.FileName;

    public string FolderText => Entry.Folder switch
    {
        LibraryFolderKind.Main => "Church lyrics",
        LibraryFolderKind.Choir => "Choir songs",
        _ => Path.GetFileName(Path.GetDirectoryName(Entry.FullPath)) ?? "Other folder",
    };

    public string VerseText => Entry.VerseNote == null ? "" : (Entry.VerseNote + (Entry.IsProgressBar ? ", progress bar" : ""));

    public string LastUsedText { get; }

    public bool IsFavorite
    {
        get => _isFavorite;
        set { if (Set(ref _isFavorite, value)) Raise(nameof(Star)); }
    }

    public string Star => IsFavorite ? "★" : "";
}

/// <summary>The "Change..." window: search the library, look at favourites and recent songs, preview, browse.</summary>
public sealed class SongPickerViewModel : ViewModelBase
{
    private readonly BuilderSession _session;
    private readonly IReadOnlyList<LibraryEntry> _suggestions;
    private readonly string? _browseFolder;
    private readonly string? _preselect;
    private string _searchText = "";
    private PickerTab _tab = PickerTab.Suggestions;
    private CandidateViewModel? _selected;
    private bool _remember = true;

    public SongPickerViewModel(BuilderSession session, string heading, string initialQuery,
        IReadOnlyList<LibraryEntry> suggestions, string? preselectPath, string? browseFolder = null)
    {
        _session = session;
        Heading = heading;
        _suggestions = suggestions;
        _preselect = preselectPath;
        _browseFolder = browseFolder;

        // With no suggestions to show, start with a search for the sheet's title.
        if (_suggestions.Count == 0) _searchText = initialQuery;

        PreviewCommand = new RelayCommand(Preview, () => Selected != null);
        BrowseCommand = new RelayCommand(Browse);
        ToggleFavoriteCommand = new RelayCommand(ToggleFavorite, () => Selected != null);
        UseCommand = new RelayCommand(Use, () => Selected != null);
        Reload();
    }

    public string Heading { get; }
    public ObservableCollection<CandidateViewModel> Candidates { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value)) Reload(); }
    }

    public PickerTab Tab
    {
        get => _tab;
        set { if (Set(ref _tab, value)) { Raise(nameof(IsSuggestions)); Raise(nameof(IsFavourites)); Raise(nameof(IsRecent)); Reload(); } }
    }

    // Radio buttons bind to these.
    public bool IsSuggestions { get => Tab == PickerTab.Suggestions; set { if (value) Tab = PickerTab.Suggestions; } }
    public bool IsFavourites { get => Tab == PickerTab.Favourites; set { if (value) Tab = PickerTab.Favourites; } }
    public bool IsRecent { get => Tab == PickerTab.Recent; set { if (value) Tab = PickerTab.Recent; } }

    public bool Searching => !string.IsNullOrWhiteSpace(_searchText);

    public string EmptyText { get; private set; } = "";

    public CandidateViewModel? Selected
    {
        get => _selected;
        set { if (Set(ref _selected, value)) Raise(nameof(SelectedIsFavorite)); }
    }

    public bool SelectedIsFavorite => Selected?.IsFavorite == true;

    /// <summary>"Remember this choice" (on by default).</summary>
    public bool Remember { get => _remember; set => Set(ref _remember, value); }

    public SongPickResult? Result { get; private set; }

    /// <summary>The window sets this to close itself (true = a file was chosen).</summary>
    public Action<bool>? RequestClose { get; set; }

    public ICommand PreviewCommand { get; }
    public ICommand BrowseCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand UseCommand { get; }

    // ---- list ----

    private void Reload()
    {
        IEnumerable<LibraryEntry> entries;
        string empty;
        if (Searching)
        {
            entries = _session.Matcher.Search(_searchText.Trim(), 30).Select(c => c.Entry);
            empty = "Nothing matches what you typed.";
        }
        else
        {
            switch (Tab)
            {
                case PickerTab.Favourites:
                    entries = _session.Memory.Favorites.Select(ToEntry);
                    empty = "No favourites yet. Select a song and press the star button to add it.";
                    break;
                case PickerTab.Recent:
                    entries = _session.Memory.Recent(40).Select(ToEntry);
                    empty = "No songs have been used yet.";
                    break;
                default:
                    entries = _suggestions;
                    empty = "No suggestions. Type a title above, or use Browse for file.";
                    break;
            }
        }

        Candidates.Clear();
        foreach (var e in entries)
            Candidates.Add(new CandidateViewModel(e, _session.Memory.IsFavorite(e.FullPath), LastUsedText(e.FullPath)));
        EmptyText = empty;
        Raise(nameof(EmptyText));
        Raise(nameof(Searching));
        Raise(nameof(HasCandidates));

        Selected = (_preselect != null ? Candidates.FirstOrDefault(c => string.Equals(c.FullPath, _preselect, StringComparison.OrdinalIgnoreCase)) : null)
                   ?? Candidates.FirstOrDefault();
    }

    public bool HasCandidates => Candidates.Count > 0;

    private LibraryEntry ToEntry(string path) =>
        _session.Index.Entries.FirstOrDefault(e => string.Equals(e.FullPath, path, StringComparison.OrdinalIgnoreCase))
        ?? LibraryIndex.CreateEntry(path, LibraryFolderKind.Other);

    private string LastUsedText(string path)
    {
        var last = _session.Memory.LastUsed(path);
        if (last is not { } l) return "";
        string date = l.Date.ToString("MMM d", CultureInfo.CurrentCulture);
        return l.Role is { } role ? $"last used {date} ({role})" : $"last used {date}";
    }

    // ---- actions ----

    private void Preview()
    {
        if (Selected == null) return;
        try { _session.Ui.OpenPath(Selected.FullPath); }
        catch (Exception ex)
        {
            Log.Error("Could not open a preview", ex);
            _session.Ui.ShowError("The file could not be opened: " + ex.Message);
        }
    }

    private void Browse()
    {
        string? start = _browseFolder ?? _session.Settings.LyricsFolder;
        string? path = _session.Ui.BrowseForFile("Choose a file",
            "Videos, pictures and music|*.mp4;*.mov;*.wmv;*.mkv;*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.mp3;*.wav;*.flac;*.wma;*.m4a|All files|*.*", start);
        if (path == null) return;
        Result = new SongPickResult(path, Remember);
        RequestClose?.Invoke(true);
    }

    private void ToggleFavorite()
    {
        if (Selected == null) return;
        string path = Selected.FullPath;
        bool now = !_session.Memory.IsFavorite(path);
        if (now) _session.Memory.AddFavorite(path); else _session.Memory.RemoveFavorite(path);
        try { _session.Memory.Save(); }
        catch (Exception ex) { Log.Error("Could not save favourites", ex); _session.Ui.ShowError("The favourite could not be saved: " + ex.Message); }

        foreach (var c in Candidates.Where(c => string.Equals(c.FullPath, path, StringComparison.OrdinalIgnoreCase)))
            c.IsFavorite = now;
        Raise(nameof(SelectedIsFavorite));
        if (!now && Tab == PickerTab.Favourites && !Searching) Reload();
    }

    /// <summary>Chooses the selected file.</summary>
    public void Use()
    {
        if (Selected == null) return;
        Result = new SongPickResult(Selected.FullPath, Remember);
        RequestClose?.Invoke(true);
    }
}
