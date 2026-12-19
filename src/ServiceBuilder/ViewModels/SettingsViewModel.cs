using System.Collections.ObjectModel;
using System.Windows.Input;
using ServiceBuilder.Core.Settings;
using ServiceBuilder.Core.Sheet;
using ServiceBuilder.Services;

namespace ServiceBuilder.ViewModels;

public sealed record KindOption(SlotKind Kind, string Text);

/// <summary>One row of the service template, editable.</summary>
public sealed class SlotViewModel : ViewModelBase
{
    private string _name = "";
    private SlotKind _kind;
    private SongRole? _role;
    private string? _fixedFile, _seasonalFile;
    private bool _optional;
    private double _volumePercent = 100;

    public static IReadOnlyList<KindOption> Kinds { get; } = new[]
    {
        new KindOption(SlotKind.Fixed, "Always the same file"),
        new KindOption(SlotKind.FromSheet, "Song from the sheet"),
        new KindOption(SlotKind.CallToWorship, "Call to Worship picture"),
        new KindOption(SlotKind.ManualPick, "Choose each week"),
    };

    public static IReadOnlyList<SongRole> Roles { get; } = Enum.GetValues<SongRole>();

    public SlotViewModel() { Id = Guid.NewGuid().ToString("N"); }

    public SlotViewModel(TemplateSlot s)
    {
        Id = s.Id;
        _name = s.Name;
        _kind = s.Kind;
        _role = s.Role;
        _fixedFile = s.FixedFile;
        _seasonalFile = s.SeasonalFile;
        PickFolder = s.PickFolder;
        _optional = s.Optional;
        _volumePercent = Math.Round(s.Volume * 100);
    }

    public string Id { get; }
    public string? PickFolder { get; set; }

    public string Name { get => _name; set { if (Set(ref _name, value)) Raise(nameof(Summary)); } }
    public SlotKind Kind
    {
        get => _kind;
        set { if (Set(ref _kind, value)) { Raise(nameof(UsesRole)); Raise(nameof(UsesFile)); Raise(nameof(IsFixed)); Raise(nameof(Summary)); } }
    }
    public SongRole? Role { get => _role; set { if (Set(ref _role, value)) Raise(nameof(Summary)); } }
    public string? FixedFile { get => _fixedFile; set => Set(ref _fixedFile, value); }
    public string? SeasonalFile { get => _seasonalFile; set => Set(ref _seasonalFile, value); }
    public bool Optional { get => _optional; set => Set(ref _optional, value); }
    public double VolumePercent
    {
        get => _volumePercent;
        set { if (Set(ref _volumePercent, Math.Clamp(value, 0, 100))) Raise(nameof(VolumeText)); }
    }
    public string VolumeText => $"{VolumePercent:0}%";

    public bool UsesRole => Kind == SlotKind.FromSheet;
    public bool IsFixed => Kind == SlotKind.Fixed;
    public bool UsesFile => Kind is SlotKind.Fixed or SlotKind.FromSheet;

    public string Summary => Kind switch
    {
        SlotKind.FromSheet => $"{Name}  (sheet: {Role})",
        SlotKind.Fixed => $"{Name}  (fixed file)",
        SlotKind.CallToWorship => $"{Name}  (picture)",
        _ => $"{Name}  (choose each week)",
    };

    public TemplateSlot ToSlot() => new()
    {
        Id = Id,
        Name = Name.Trim(),
        Kind = Kind,
        Role = Kind == SlotKind.FromSheet ? (Role ?? SongRole.Praise) : null,
        FixedFile = UsesFile && !string.IsNullOrWhiteSpace(FixedFile) ? FixedFile : null,
        SeasonalFile = Kind == SlotKind.Fixed && !string.IsNullOrWhiteSpace(SeasonalFile) ? SeasonalFile : null,
        Season = Kind == SlotKind.Fixed && !string.IsNullOrWhiteSpace(SeasonalFile) ? Season.Advent : null,
        PickFolder = PickFolder,
        Optional = Optional,
        Volume = Math.Clamp(VolumePercent / 100.0, 0, 1),
    };
}

/// <summary>The Settings window. Works on its own copy; <see cref="ApplyTo"/> writes it into the real settings.</summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private readonly BuilderSession _session;
    private string _syncRoot = "", _lyrics = "", _ctw = "", _order = "", _beginning = "";
    private bool _includeChoir, _includeMusicLibrary;
    private double _defaultVolumePercent;
    private SlotViewModel? _selectedSlot;
    private string _toolsMessage = "";

    public SettingsViewModel(BuilderSession session, string? churchDisplaySettingsPath = null)
    {
        _session = session;
        ChurchDisplaySettingsPath = churchDisplaySettingsPath ?? AppPaths.ChurchDisplaySettingsFile;
        var s = session.Settings;
        _syncRoot = s.SyncRoot;
        _lyrics = s.LyricsFolder;
        _ctw = s.CallToWorshipFolder;
        _order = s.ServiceOrderFolder;
        _beginning = s.BeginningMusicFolder;
        _includeChoir = s.IncludeChoirFolder;
        _includeMusicLibrary = s.IncludeMusicLibraryAudio;
        _defaultVolumePercent = Math.Round(s.DefaultVolume * 100);
        foreach (var slot in s.ServiceTemplate) Slots.Add(new SlotViewModel(slot));
        SelectedSlot = Slots.FirstOrDefault();

        BrowseSyncRootCommand = new RelayCommand(() => Browse("Choose the FCC Sync Folder", () => SyncRoot, v => SyncRoot = v));
        BrowseLyricsCommand = new RelayCommand(() => Browse("Choose the lyrics folder", () => LyricsFolder, v => LyricsFolder = v));
        BrowseCtwCommand = new RelayCommand(() => Browse("Choose where Call to Worship pictures are saved", () => CallToWorshipFolder, v => CallToWorshipFolder = v));
        BrowseOrderCommand = new RelayCommand(() => Browse("Choose where service playlists are saved", () => ServiceOrderFolder, v => ServiceOrderFolder = v));
        BrowseBeginningCommand = new RelayCommand(() => Browse("Choose the beginning music folder", () => BeginningMusicFolder, v => BeginningMusicFolder = v));
        BrowseFixedFileCommand = new RelayCommand(() => BrowseSlotFile(false), () => SelectedSlot?.UsesFile == true);
        BrowseSeasonalFileCommand = new RelayCommand(() => BrowseSlotFile(true), () => SelectedSlot?.Kind == SlotKind.Fixed);
        ClearSeasonalFileCommand = new RelayCommand(() => { if (SelectedSlot != null) SelectedSlot.SeasonalFile = null; });
        AddSlotCommand = new RelayCommand(AddSlot);
        RemoveSlotCommand = new RelayCommand(RemoveSlot, () => SelectedSlot != null);
        MoveSlotUpCommand = new RelayCommand(() => MoveSlot(-1), () => SelectedSlot != null && Slots.IndexOf(SelectedSlot) > 0);
        MoveSlotDownCommand = new RelayCommand(() => MoveSlot(1), () => SelectedSlot != null && Slots.IndexOf(SelectedSlot) < Slots.Count - 1);
        ImportCommand = new RelayCommand(ImportFromChurchDisplay);
        LearnCommand = new RelayCommand(LearnFromOldPlaylists);
    }

    public string ChurchDisplaySettingsPath { get; }

    public string SyncRoot
    {
        get => _syncRoot;
        set
        {
            string old = _syncRoot;
            if (!Set(ref _syncRoot, value)) return;
            // Folders that were still in the usual place under the old sync folder follow it.
            LyricsFolder = Follow(LyricsFolder, old, value, "Church lyrics");
            CallToWorshipFolder = Follow(CallToWorshipFolder, old, value, "Call to Worship");
            ServiceOrderFolder = Follow(ServiceOrderFolder, old, value, "Church Service Order");
            BeginningMusicFolder = Follow(BeginningMusicFolder, old, value, "Music for beginning of church");
        }
    }

    private static string Follow(string current, string oldRoot, string newRoot, string name) =>
        string.Equals(current.TrimEnd('\\', '/'), Path.Combine(oldRoot, name), StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(newRoot, name) : current;

    public string LyricsFolder { get => _lyrics; set => Set(ref _lyrics, value); }
    public string CallToWorshipFolder { get => _ctw; set => Set(ref _ctw, value); }
    public string ServiceOrderFolder { get => _order; set => Set(ref _order, value); }
    public string BeginningMusicFolder { get => _beginning; set => Set(ref _beginning, value); }
    public bool IncludeChoirFolder { get => _includeChoir; set => Set(ref _includeChoir, value); }
    public bool IncludeMusicLibraryAudio { get => _includeMusicLibrary; set => Set(ref _includeMusicLibrary, value); }

    public double DefaultVolumePercent
    {
        get => _defaultVolumePercent;
        set { if (Set(ref _defaultVolumePercent, Math.Clamp(value, 0, 100))) Raise(nameof(DefaultVolumeText)); }
    }
    public string DefaultVolumeText => $"{DefaultVolumePercent:0}%";

    public ObservableCollection<SlotViewModel> Slots { get; } = new();
    public SlotViewModel? SelectedSlot { get => _selectedSlot; set => Set(ref _selectedSlot, value); }

    /// <summary>The result of the last "Import" or "Learn" button, in plain words.</summary>
    public string ToolsMessage { get => _toolsMessage; private set => Set(ref _toolsMessage, value); }

    public ICommand BrowseSyncRootCommand { get; }
    public ICommand BrowseLyricsCommand { get; }
    public ICommand BrowseCtwCommand { get; }
    public ICommand BrowseOrderCommand { get; }
    public ICommand BrowseBeginningCommand { get; }
    public ICommand BrowseFixedFileCommand { get; }
    public ICommand BrowseSeasonalFileCommand { get; }
    public ICommand ClearSeasonalFileCommand { get; }
    public ICommand AddSlotCommand { get; }
    public ICommand RemoveSlotCommand { get; }
    public ICommand MoveSlotUpCommand { get; }
    public ICommand MoveSlotDownCommand { get; }
    public ICommand ImportCommand { get; }
    public ICommand LearnCommand { get; }

    private void Browse(string title, Func<string> get, Action<string> set)
    {
        string? chosen = _session.Ui.BrowseForFolder(title, Directory.Exists(get()) ? get() : null);
        if (!string.IsNullOrEmpty(chosen)) set(chosen);
    }

    private void BrowseSlotFile(bool seasonal)
    {
        if (SelectedSlot == null) return;
        string? current = seasonal ? SelectedSlot.SeasonalFile : SelectedSlot.FixedFile;
        string? folder = !string.IsNullOrEmpty(current) ? Path.GetDirectoryName(_session.Settings.ResolvePath(current)) : LyricsFolder;
        string? file = _session.Ui.BrowseForFile(seasonal ? "Choose the Christmas-season file" : "Choose the file",
            "Videos, pictures and music|*.mp4;*.mov;*.wmv;*.mkv;*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.mp3;*.wav;*.flac;*.wma;*.m4a|All files|*.*", folder);
        if (file == null) return;
        if (seasonal) SelectedSlot.SeasonalFile = file; else SelectedSlot.FixedFile = file;
    }

    private void AddSlot()
    {
        var slot = new SlotViewModel { Name = "New item", Kind = SlotKind.Fixed, VolumePercent = DefaultVolumePercent };
        int at = SelectedSlot == null ? Slots.Count : Slots.IndexOf(SelectedSlot) + 1;
        Slots.Insert(at, slot);
        SelectedSlot = slot;
    }

    private void RemoveSlot()
    {
        if (SelectedSlot == null) return;
        int i = Slots.IndexOf(SelectedSlot);
        Slots.Remove(SelectedSlot);
        SelectedSlot = Slots.Count == 0 ? null : Slots[Math.Min(i, Slots.Count - 1)];
    }

    private void MoveSlot(int delta)
    {
        if (SelectedSlot == null) return;
        int from = Slots.IndexOf(SelectedSlot), to = from + delta;
        if (to < 0 || to >= Slots.Count) return;
        Slots.Move(from, to);
    }

    /// <summary>Reads Church Display's settings (never changes them) and puts its usual files into the template editor.</summary>
    public void ImportFromChurchDisplay()
    {
        if (!File.Exists(ChurchDisplaySettingsPath))
        {
            ToolsMessage = "Church Display's settings were not found, so nothing was copied.";
            return;
        }
        var (imported, notes) = BuilderSettings.ImportSlotsFromChurchDisplay(ChurchDisplaySettingsPath);
        Slots.Clear();
        foreach (var slot in imported.ServiceTemplate) Slots.Add(new SlotViewModel(slot));
        SelectedSlot = Slots.FirstOrDefault();
        ToolsMessage = string.Join(Environment.NewLine, notes) + Environment.NewLine +
                       "Press Save to keep these changes.";
    }

    /// <summary>Uses the old playlists in the Service Order folder to fill the "last used" hints.</summary>
    public void LearnFromOldPlaylists()
    {
        try
        {
            int used = OldPlaylists.Learn(_session.Memory, ServiceOrderFolder, out int skipped);
            ToolsMessage = used == 0
                ? "No old playlists were found in " + ServiceOrderFolder + "."
                : $"Learned from {used} old playlist{(used == 1 ? "" : "s")}." +
                  (skipped > 0 ? $" {skipped} file{(skipped == 1 ? " was" : "s were")} skipped because the name is not a date." : "");
        }
        catch (Exception ex)
        {
            Log.Error("Learning from old playlists failed", ex);
            ToolsMessage = "That did not work: " + ex.Message;
        }
    }

    /// <summary>Why the settings cannot be saved yet, or null when they are fine.</summary>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(SyncRoot)) return "Please choose the FCC Sync Folder.";
        if (string.IsNullOrWhiteSpace(LyricsFolder)) return "Please choose the lyrics folder.";
        if (string.IsNullOrWhiteSpace(CallToWorshipFolder)) return "Please choose the Call to Worship folder.";
        if (string.IsNullOrWhiteSpace(ServiceOrderFolder)) return "Please choose the Service Order folder.";
        if (Slots.Any(s => string.IsNullOrWhiteSpace(s.Name))) return "Every item in the service order needs a name.";
        return null;
    }

    public void ApplyTo(BuilderSettings s)
    {
        s.SyncRoot = SyncRoot;   // first: the other folders are stored relative to it
        s.LyricsFolder = LyricsFolder;
        s.CallToWorshipFolder = CallToWorshipFolder;
        s.ServiceOrderFolder = ServiceOrderFolder;
        s.BeginningMusicFolder = BeginningMusicFolder;
        s.IncludeChoirFolder = IncludeChoirFolder;
        s.IncludeMusicLibraryAudio = IncludeMusicLibraryAudio;
        s.DefaultVolume = Math.Clamp(DefaultVolumePercent / 100.0, 0, 1);
        s.ServiceTemplate = Slots.Select(x => x.ToSlot()).ToList();
    }
}
