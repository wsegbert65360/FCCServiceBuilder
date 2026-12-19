using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Media;
using ServiceBuilder.Core.Library;
using ServiceBuilder.Core.Output;
using ServiceBuilder.Core.Planning;
using ServiceBuilder.Core.Settings;
using ServiceBuilder.Core.Sheet;
using ServiceBuilder.Services;

namespace ServiceBuilder.ViewModels;

public enum ServiceStatus { Green, Amber, Red }

/// <summary>One Sunday: its running order, warnings and Call to Worship.</summary>
public sealed class ServiceViewModel : ViewModelBase
{
    private const string MediaFilter =
        "Pictures, videos and music|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.mp4;*.mov;*.wmv;*.mkv;*.mp3;*.wav;*.flac;*.wma;*.m4a|All files|*.*";

    private readonly BuilderSession _session;
    private readonly Dictionary<PlanRow, PlanRowViewModel> _rowModels = new();
    private readonly HashSet<PlanRow> _notRemembered = new();
    private PlanRowViewModel? _selectedRow;
    private ImageSource? _ctwImage;
    private bool _ctwImageTried;
    private string? _ctwError;

    public ServiceViewModel(ServiceDay day, ServicePlan plan, BuilderSession session)
    {
        Day = day;
        Plan = plan;
        _session = session;
        CtwLines = new List<CtwLine>(day.CallToWorship);

        MoveUpCommand = new RelayCommand(() => MoveSelected(-1), () => SelectedRow != null && Plan.Rows.IndexOf(SelectedRow.Row) > 0);
        MoveDownCommand = new RelayCommand(() => MoveSelected(1), () => SelectedRow != null && Plan.Rows.IndexOf(SelectedRow.Row) < Plan.Rows.Count - 1);
        AddItemCommand = new RelayCommand(AddItem);
        EditCtwCommand = new RelayCommand(EditCtw);
        ShowCtwCommand = new RelayCommand(ShowCtw);

        SyncRows();
    }

    public ServiceDay Day { get; }
    public ServicePlan Plan { get; }

    /// <summary>The Call to Worship lines as they will be drawn. Editing these never changes the sheet.</summary>
    public List<CtwLine> CtwLines { get; private set; }

    public ObservableCollection<PlanRowViewModel> Rows { get; } = new();
    public ObservableCollection<string> Messages { get; } = new();

    /// <summary>This Sunday's lines as written on the sheet (no Call to Worship), for checking the songs against.
    /// Lines the builder did not use are marked unusual.</summary>
    public IReadOnlyList<SheetLineItem> SheetLines => _sheetLines ??= BuildSheetLines();
    private IReadOnlyList<SheetLineItem>? _sheetLines;

    /// <summary>Lines elsewhere on the sheet, outside any Sunday (often a note from whoever wrote it).</summary>
    public IReadOnlyList<string> SheetNotes => Day.SheetNotes;
    public bool HasSheetNotes => Day.SheetNotes.Count > 0;

    private IReadOnlyList<SheetLineItem> BuildSheetLines()
    {
        var unusual = new HashSet<string>(Day.IgnoredLines);
        return Day.SheetLines.Select((l, i) => new SheetLineItem(l, i == 0, i > 0 && unusual.Contains(l))).ToList();
    }

    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }
    public ICommand AddItemCommand { get; }
    public ICommand EditCtwCommand { get; }
    public ICommand ShowCtwCommand { get; }

    /// <summary>Rows whose choice the operator does not want remembered ("Remember this choice" was off).</summary>
    public IReadOnlyCollection<PlanRow> RowsNotToRemember => _notRemembered;

    public string DateText => Day.Date.ToString("dddd, MMMM d", CultureInfo.CurrentCulture);
    public string ShortDateText => Day.Date.ToString("MMM d", CultureInfo.CurrentCulture);
    public string Heading => string.IsNullOrWhiteSpace(Day.Sermon) ? Day.DateHeading : Day.Sermon!;

    public PlanRowViewModel? SelectedRow
    {
        get => _selectedRow;
        set => Set(ref _selectedRow, value);
    }

    // ---- status ----

    public ServiceStatus Status { get; private set; }

    public string StatusText => Status switch
    {
        ServiceStatus.Green => "Everything is ready",
        ServiceStatus.Amber => "Please take a look",
        _ => "Something is missing",
    };

    public Brush StatusBrush => Status switch
    {
        ServiceStatus.Green => new SolidColorBrush(Color.FromRgb(0x2E, 0xA0, 0x43)),
        ServiceStatus.Amber => new SolidColorBrush(Color.FromRgb(0xF0, 0xA2, 0x00)),
        _ => new SolidColorBrush(Color.FromRgb(0xD3, 0x2F, 0x2F)),
    };

    private ServiceStatus ComputeStatus()
    {
        bool red = false, amber = Day.Warnings.Count > 0 || Plan.Warnings.Count > 0;
        foreach (var r in Plan.Rows)
        {
            switch (r.Status)
            {
                case RowStatus.NotFound: red = true; break;
                case RowStatus.Empty when !r.Slot.Optional: red = true; break;
                case RowStatus.Close when !r.Confirmed: amber = true; break;
            }
        }
        return red ? ServiceStatus.Red : amber ? ServiceStatus.Amber : ServiceStatus.Green;
    }

    // ---- rows ----

    /// <summary>Rebuilds the grid from the plan (after a move, add, remove or change) and keeps the selection.</summary>
    public void SyncRows()
    {
        var keep = SelectedRow?.Row;
        Rows.Clear();
        int n = 1;
        foreach (var r in Plan.Rows)
        {
            if (!_rowModels.TryGetValue(r, out var vm)) _rowModels[r] = vm = new PlanRowViewModel(this, r);
            vm.Number = n++;
            vm.Refresh();
            Rows.Add(vm);
        }
        SelectedRow = keep != null && _rowModels.TryGetValue(keep, out var sel) && Rows.Contains(sel) ? sel : null;
        RefreshStatus();
    }

    public void RefreshStatus()
    {
        Status = ComputeStatus();
        Messages.Clear();
        foreach (var w in Day.Warnings) Messages.Add(w);
        foreach (var w in Plan.Warnings) Messages.Add(w);
        foreach (var l in Day.IgnoredLines) Messages.Add("Not used from the sheet: " + l);
        foreach (var l in Day.SheetNotes) Messages.Add("Note on the sheet: " + l);
        foreach (var r in Plan.Rows)
        {
            if (r.Status == RowStatus.NotFound && r.SheetSong != null)
                Messages.Add($"{r.SlotName}: no lyric video was found for \"{r.SheetSong.DisplayText}\". Use Change... to pick one.");
            else if (r.Status == RowStatus.Empty && !r.Slot.Optional)
                Messages.Add($"{r.SlotName}: nothing is chosen yet. Use Change... to pick a file, or it will be left out.");
        }
        Raise(nameof(Status));
        Raise(nameof(StatusText));
        Raise(nameof(StatusBrush));
        Raise(nameof(HasMessages));
        foreach (var vm in Rows) vm.Refresh();
        Raise(nameof(CtwSummary));
        Raise(nameof(HasCtw));
    }

    public bool HasMessages => Messages.Count > 0;

    // ---- row actions ----

    public void ConfirmRow(PlanRowViewModel row)
    {
        row.Row.Confirmed = true;
        RefreshStatus();
    }

    public void RemoveRow(PlanRowViewModel row)
    {
        if (!row.Row.IsExtra) return;
        Plan.Remove(row.Row);
        _rowModels.Remove(row.Row);
        _notRemembered.Remove(row.Row);
        if (ReferenceEquals(SelectedRow, row)) SelectedRow = null;
        SyncRows();
    }

    private void MoveSelected(int delta)
    {
        if (SelectedRow == null) return;
        int from = Plan.Rows.IndexOf(SelectedRow.Row);
        int to = from + delta;
        if (from < 0 || to < 0 || to >= Plan.Rows.Count) return;
        Plan.Move(from, to);
        SyncRows();
    }

    /// <summary>Opens the song picker (or a file dialog for fixed rows) and applies the choice.</summary>
    public void ChangeRow(PlanRowViewModel row)
    {
        var plan = row.Row;
        string? chosen;
        bool remember = true;

        if (plan.Slot.Kind == SlotKind.FromSheet)
        {
            var picker = CreatePicker(plan);
            var result = _session.Ui.PickSong(picker);
            if (result == null) return;
            chosen = result.Path;
            remember = result.Remember;
        }
        else
        {
            string? folder = plan.Slot.Kind == SlotKind.ManualPick ? plan.Slot.PickFolder : null;
            if (folder == null && plan.FilePath != null) folder = Path.GetDirectoryName(plan.FilePath);
            chosen = _session.Ui.BrowseForFile($"Choose the file for \"{plan.SlotName}\"", MediaFilter, folder);
            if (chosen == null) return;
        }

        Plan.SetFile(plan, chosen);
        if (!remember) _notRemembered.Add(plan); else _notRemembered.Remove(plan);
        SyncRows();
    }

    public SongPickerViewModel CreatePicker(PlanRow plan)
    {
        IReadOnlyList<LibraryEntry> suggestions = Array.Empty<LibraryEntry>();
        if (plan.Match is { } m)
        {
            var cands = m.Candidates.Select(c => c.Entry);
            // When the choice is between versions of one title, show just those versions.
            if (m.NeedsChoice && m.Best != null)
                cands = cands.Where(e => e.NormTitle == m.Best.NormTitle);
            suggestions = cands.ToList();
        }
        string title = plan.SheetSong?.Title ?? "";
        string heading = plan.SheetSong != null
            ? $"Choose the file for: {plan.SlotName} - {plan.SheetSong.DisplayText}"
            : $"Choose the file for: {plan.SlotName}";
        return new SongPickerViewModel(_session, heading, title, suggestions, plan.FilePath, plan.Slot.PickFolder);
    }

    private void AddItem()
    {
        string? folder = SelectedRow?.Row.FilePath is { } p ? Path.GetDirectoryName(p) : _session.Settings.LyricsFolder;
        string? file = _session.Ui.BrowseForFile("Add a picture, video or song to this Sunday", MediaFilter, folder);
        if (file == null) return;
        int index = SelectedRow == null ? Plan.Rows.Count : Plan.Rows.IndexOf(SelectedRow.Row) + 1;
        var row = Plan.InsertExtra(index, file, _session.Settings.DefaultVolume);
        SyncRows();
        SelectedRow = _rowModels.GetValueOrDefault(row);
    }

    // ---- Call to Worship ----

    public bool HasCtw => CtwLines.Count > 0;

    public string CtwSummary => CtwLines.Count == 0 ? "There is no Call to Worship on the sheet for this Sunday."
        : CtwLines.Count == 1 ? "1 line" : $"{CtwLines.Count} lines";

    public string? CtwError { get => _ctwError; private set => Set(ref _ctwError, value); }

    /// <summary>The picture as it will be saved, or null when there is none (or it could not be drawn).</summary>
    public ImageSource? CtwImage
    {
        get
        {
            if (!_ctwImageTried)
            {
                _ctwImageTried = true;
                if (CtwLines.Count > 0)
                {
                    try { _ctwImage = CtwRenderer.Render(Day.Date, CtwLines); CtwError = null; }
                    catch (Exception ex)
                    {
                        Log.Error("Could not draw the Call to Worship preview", ex);
                        CtwError = "The Call to Worship picture could not be drawn: " + ex.Message;
                    }
                }
            }
            return _ctwImage;
        }
    }

    public void EditCtw()
    {
        var edited = _session.Ui.EditCtw(CtwLines, $"Call to Worship - {DateText}");
        if (edited == null) return;
        SetCtwLines(edited);
    }

    public void SetCtwLines(IReadOnlyList<CtwLine> lines)
    {
        CtwLines = lines.Where(l => !string.IsNullOrWhiteSpace(l.Text)).ToList();
        _ctwImage = null;
        _ctwImageTried = false;
        var row = Plan.Rows.FirstOrDefault(r => r.Slot.Kind == SlotKind.CallToWorship);
        if (row != null)
        {
            if (CtwLines.Count == 0)
            {
                row.Status = RowStatus.Empty;
                row.Note = "no Call to Worship";
            }
            else
            {
                row.Status = RowStatus.WillCreate;
                row.Note = CtwLines.Count == 1 ? "1 line" : $"{CtwLines.Count} lines";
                row.FilePath ??= Path.Combine(_session.Settings.CallToWorshipFolder, CtwRenderer.FileNameFor(Day.Date));
            }
        }
        Raise(nameof(CtwImage));
        SyncRows();
    }

    private void ShowCtw()
    {
        var image = CtwImage;
        if (image == null)
        {
            if (CtwError != null) _session.Ui.ShowError(CtwError);
            return;
        }
        _session.Ui.ShowCtwPreview(image, $"Call to Worship - {DateText}");
    }
}

/// <summary>One line of a Sunday as written on the sheet.</summary>
/// <param name="Text">The line exactly as on the sheet.</param>
/// <param name="IsHeading">The date line.</param>
/// <param name="IsUnusual">A line the builder did not recognise, worth reading.</param>
public sealed record SheetLineItem(string Text, bool IsHeading, bool IsUnusual);
