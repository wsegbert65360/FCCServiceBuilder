using ServiceBuilder.Core.Output;
using ServiceBuilder.Core.Planning;
using ServiceBuilder.Core.Sheet;
using ServiceBuilder.ViewModels;

namespace ServiceBuilder.Services;

public enum SaveOutcome { Written, Skipped, Failed }

public sealed class ServiceSaveResult
{
    public required DateOnly Date { get; init; }
    public SaveOutcome Outcome { get; set; }
    public string? PlaylistPath { get; set; }
    public string? CtwPath { get; set; }
    public string? Error { get; set; }
    /// <summary>Rows that were not put in the playlist, in plain words.</summary>
    public List<string> LeftOut { get; } = new();
    public List<string> Notes { get; } = new();

    public bool CanOpen => Outcome == SaveOutcome.Written;
    public string DateText => Date.ToString("dddd, MMMM d", System.Globalization.CultureInfo.CurrentCulture);
    public string OutcomeText => Outcome switch
    {
        SaveOutcome.Written => "Saved",
        SaveOutcome.Skipped => "Skipped",
        _ => "Not saved",
    };
}

public sealed class SaveSummary
{
    public List<ServiceSaveResult> Services { get; } = new();
    public List<string> Problems { get; } = new();
    public int WrittenCount => Services.Count(s => s.Outcome == SaveOutcome.Written);
    public ServiceSaveResult? FirstWritten => Services.FirstOrDefault(s => s.Outcome == SaveOutcome.Written);
}

/// <summary>Writes the Call to Worship pictures and the playlists, and updates song memory (plan section 5, step 4).</summary>
public sealed class ServiceSaver
{
    private readonly BuilderSession _session;

    public ServiceSaver(BuilderSession session) => _session = session;

    public SaveSummary Save(IEnumerable<ServiceViewModel> services)
    {
        var summary = new SaveSummary();
        OverwriteChoice? choice = null;   // asked once per run, then used for every existing file
        bool remembered = false;

        foreach (var svc in services)
        {
            var result = new ServiceSaveResult { Date = svc.Day.Date };
            summary.Services.Add(result);
            try
            {
                var plan = svc.Plan;
                string path = plan.PlaylistPath(_session.Settings);

                if (File.Exists(path))
                {
                    choice ??= _session.Ui.AskOverwrite(path);
                    if (choice == OverwriteChoice.Skip)
                    {
                        result.Outcome = SaveOutcome.Skipped;
                        result.PlaylistPath = path;
                        result.Notes.Add("The playlist already exists, so it was left as it is.");
                        continue;
                    }
                    if (choice == OverwriteChoice.KeepBoth) path = UniquePath(path);
                }

                // The Call to Worship picture.
                string? ctwPath = null;
                var ctwRow = plan.Rows.FirstOrDefault(r => r.Slot.Kind == Core.Settings.SlotKind.CallToWorship && r.Status == RowStatus.WillCreate);
                if (ctwRow?.FilePath is { } target)
                {
                    try
                    {
                        CtwRenderer.SaveJpeg(svc.Day.Date, svc.CtwLines, target);
                        ctwPath = target;
                        result.CtwPath = target;
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"Could not save the Call to Worship picture for {svc.Day.Date}", ex);
                        result.Notes.Add("The Call to Worship picture could not be saved (" + ex.Message + "), so it is not in the playlist.");
                    }
                }

                var entries = plan.ToPlaylistEntries();
                if (ctwRow != null && ctwPath == null)
                    entries = entries.Where(e => !string.Equals(e.FullPath, ctwRow.FilePath, StringComparison.OrdinalIgnoreCase)).ToList();

                foreach (var row in plan.Rows)
                {
                    bool leftOut = row.Status is RowStatus.NotFound or RowStatus.Empty
                                   || (row.Status == RowStatus.WillCreate && ctwPath == null);
                    if (!leftOut) continue;
                    result.LeftOut.Add(DescribeLeftOut(row));
                }

                if (entries.Count == 0)
                {
                    result.Outcome = SaveOutcome.Failed;
                    result.Error = "There was nothing to put in the playlist.";
                    continue;
                }

                PlaylistWriter.Write(path, entries);
                result.PlaylistPath = path;
                result.Outcome = SaveOutcome.Written;

                // Remember the choices that were confirmed (only after the playlist was written).
                foreach (var (song, file) in ChoicesToRemember(svc))
                {
                    _session.Memory.Remember(song, file, svc.Day.Date);
                    remembered = true;
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Could not save the service for {svc.Day.Date}", ex);
                result.Outcome = SaveOutcome.Failed;
                result.Error = ex.Message;
            }
        }

        if (remembered)
        {
            try { _session.Memory.Save(); }
            catch (Exception ex)
            {
                Log.Error("Could not save song memory", ex);
                summary.Problems.Add("The playlists were saved, but the program could not remember your song choices (" + ex.Message + ").");
            }
        }
        return summary;
    }

    private static IEnumerable<(SongLine Song, string File)> ChoicesToRemember(ServiceViewModel svc)
    {
        var skip = svc.RowsNotToRemember;
        var seen = new HashSet<(SongLine, string)>();
        foreach (var pair in svc.Plan.ConfirmedSongChoices())
            if (!skip.Any(r => ReferenceEquals(r.SheetSong, pair.Song) && r.FilePath == pair.File) && seen.Add(pair))
                yield return pair;
        // Matches that were remembered already and not changed: write them again so "last used" stays up to date.
        foreach (var r in svc.Plan.Rows)
            if (r.Status == RowStatus.Remembered && r.SheetSong != null && !string.IsNullOrEmpty(r.FilePath) && !r.Changed)
                yield return (r.SheetSong, r.FilePath!);
    }

    private static string DescribeLeftOut(PlanRow row)
    {
        string name = row.SlotName;
        if (row.Status == RowStatus.NotFound)
            return row.SheetSong != null
                ? $"{name}: no file found for \"{row.SheetSong.DisplayText}\""
                : $"{name}: the file was not found";
        if (row.Status == RowStatus.WillCreate) return $"{name}: the picture could not be made";
        string optional = row.Slot.Optional ? " (optional)" : "";
        return $"{name}: nothing chosen{optional}" + (string.IsNullOrWhiteSpace(row.Note) ? "" : $" - {row.Note}");
    }

    /// <summary>"01032027.cdplaylist" becomes "01032027 (2).cdplaylist", then "(3)" and so on.</summary>
    public static string UniquePath(string path)
    {
        string dir = Path.GetDirectoryName(path) ?? "";
        string name = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        for (int i = 2; ; i++)
        {
            string candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate)) return candidate;
        }
    }
}
