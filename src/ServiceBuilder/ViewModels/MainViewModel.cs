using System.Collections.ObjectModel;
using System.Windows.Input;
using ServiceBuilder.Core.Planning;
using ServiceBuilder.Core.Sheet;
using ServiceBuilder.Services;

namespace ServiceBuilder.ViewModels;

/// <summary>The main window: the open sheet, its Sundays, and saving.</summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly BuilderSession _session;
    private string? _sheetPath;
    private string _sheetTitle = "";
    private string _statusMessage = "Open a service sheet to begin. You can also drag the .docx file onto this window.";
    private string? _libraryWarning;
    private ServiceViewModel? _selected;
    private bool _hasSheet;

    public MainViewModel(BuilderSession session)
    {
        _session = session;
        OpenSheetCommand = new RelayCommand(OpenSheet);
        SaveThisCommand = new RelayCommand(SaveThis, () => SelectedService != null);
        SaveAllCommand = new RelayCommand(SaveAll, () => Services.Count > 0);
        SettingsCommand = new RelayCommand(OpenSettings);
        _libraryWarning = session.RefreshLibrary();
    }

    public BuilderSession Session => _session;

    public ObservableCollection<ServiceViewModel> Services { get; } = new();

    public ServiceViewModel? SelectedService
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public string SheetTitle { get => _sheetTitle; private set => Set(ref _sheetTitle, value); }
    public string StatusMessage { get => _statusMessage; private set => Set(ref _statusMessage, value); }
    public bool HasSheet { get => _hasSheet; private set => Set(ref _hasSheet, value); }

    /// <summary>A problem with the lyrics folder, shown under the top bar. Empty when all is well.</summary>
    public string LibraryWarning => _libraryWarning ?? "";
    public bool HasLibraryWarning => !string.IsNullOrEmpty(_libraryWarning);

    public int LibraryFileCount => _session.Index.Entries.Count;

    public ICommand OpenSheetCommand { get; }
    public ICommand SaveThisCommand { get; }
    public ICommand SaveAllCommand { get; }
    public ICommand SettingsCommand { get; }

    // ---- opening ----

    public void OpenSheet()
    {
        string? folder = _session.Settings.LastSheetFolder;
        if (folder == null || !Directory.Exists(folder))
            folder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string? path = _session.Ui.BrowseForFile("Open a service sheet", "Service sheets (*.docx)|*.docx", folder);
        if (path != null) LoadSheet(path);
    }

    /// <summary>Reads a sheet and builds a plan for every Sunday in it. Shows a plain message instead of failing.</summary>
    public bool LoadSheet(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                _session.Ui.ShowError("That file was not found:\n" + path);
                return false;
            }
            if (!string.Equals(Path.GetExtension(path), ".docx", StringComparison.OrdinalIgnoreCase))
            {
                _session.Ui.ShowError("This program reads Word service sheets (.docx files). That file is a " +
                                      Path.GetExtension(path) + " file.");
                return false;
            }

            MonthSheet sheet;
            try { sheet = SheetParser.Parse(path); }
            catch (Exception ex)
            {
                Log.Error("Could not read sheet " + path, ex);
                _session.Ui.ShowError("The service sheet could not be read.\n\nIf it is open in Word, close it and try again. " +
                                      "Otherwise check that it is a normal Word (.docx) file.\n\n(" + ex.Message + ")");
                return false;
            }

            _libraryWarning = _session.RefreshLibrary();
            Raise(nameof(LibraryWarning));
            Raise(nameof(HasLibraryWarning));
            Raise(nameof(LibraryFileCount));

            var services = new List<ServiceViewModel>();
            foreach (var day in sheet.Services)
            {
                var plan = ServicePlanBuilder.Build(day, _session.Settings, _session.Matcher.Match);
                services.Add(new ServiceViewModel(day, plan, _session));
            }

            _sheetPath = path;
            Services.Clear();
            foreach (var s in services) Services.Add(s);
            SelectedService = Services.FirstOrDefault();
            HasSheet = true;
            SheetTitle = !string.IsNullOrWhiteSpace(sheet.Title) ? sheet.Title! : Path.GetFileNameWithoutExtension(path);

            var notes = new List<string>();
            notes.Add(Services.Count == 1 ? "1 service found." : $"{Services.Count} services found.");
            if (sheet.Warnings.Count > 0) notes.AddRange(sheet.Warnings);
            StatusMessage = string.Join("  ", notes);
            if (Services.Count == 0)
                _session.Ui.ShowInfo("No dated services were found in this sheet. Each Sunday should start with a date line such as \"January 3, 2027\".");

            try
            {
                _session.Settings.LastSheetFolder = Path.GetDirectoryName(path);
                _session.Settings.Save();
            }
            catch (Exception ex) { Log.Error("Could not remember the sheet folder", ex); }
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Opening the sheet failed", ex);
            _session.Ui.ShowError("Something went wrong while opening the sheet: " + ex.Message);
            return false;
        }
    }

    // ---- saving ----

    public void SaveThis()
    {
        if (SelectedService != null) Save(new[] { SelectedService });
    }

    public void SaveAll()
    {
        if (Services.Count > 0) Save(Services.ToList());
    }

    public SaveSummary? LastSummary { get; private set; }

    private void Save(IReadOnlyList<ServiceViewModel> services)
    {
        try
        {
            var summary = new ServiceSaver(_session).Save(services);
            LastSummary = summary;
            foreach (var s in services) s.RefreshStatus();
            StatusMessage = summary.WrittenCount == 0
                ? "Nothing was saved."
                : summary.WrittenCount == 1 ? "1 service saved." : $"{summary.WrittenCount} services saved.";
            _session.Ui.ShowSummary(summary);
        }
        catch (Exception ex)
        {
            Log.Error("Saving failed", ex);
            _session.Ui.ShowError("The service could not be saved: " + ex.Message);
        }
    }

    // ---- settings ----

    public void OpenSettings()
    {
        var vm = new SettingsViewModel(_session);
        if (!_session.Ui.EditSettings(vm)) return;
        string oldRoot = _session.Settings.SyncRoot;
        try
        {
            vm.ApplyTo(_session.Settings);
            _session.Settings.Save();
        }
        catch (Exception ex)
        {
            Log.Error("Could not save settings", ex);
            _session.Ui.ShowError("The settings could not be saved: " + ex.Message);
            return;
        }

        _libraryWarning = _session.RefreshLibrary();
        Raise(nameof(LibraryWarning));
        Raise(nameof(HasLibraryWarning));
        Raise(nameof(LibraryFileCount));

        if (!string.Equals(oldRoot, _session.Settings.SyncRoot, StringComparison.OrdinalIgnoreCase))
            _session.Ui.ShowInfo("You moved the FCC Sync Folder. Please close the program and open it again so that remembered songs are found in the new place.");

        if (_sheetPath != null)
            LoadSheet(_sheetPath);   // rebuild the plans with the new settings
    }
}
