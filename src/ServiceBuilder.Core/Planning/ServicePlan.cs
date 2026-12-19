using ServiceBuilder.Core.Library;
using ServiceBuilder.Core.Output;
using ServiceBuilder.Core.Settings;
using ServiceBuilder.Core.Sheet;

namespace ServiceBuilder.Core.Planning;

public enum RowStatus { Fixed, Remembered, Exact, Close, NotFound, WillCreate, Empty, Skipped }

/// <summary>One row of a service's running order.</summary>
public sealed class PlanRow
{
    public required TemplateSlot Slot { get; init; }
    public string SlotName { get; set; } = "";
    public SongLine? SheetSong { get; set; }
    public string? FilePath { get; set; }
    public double Volume { get; set; } = 1.0;
    public RowStatus Status { get; set; }
    public MatchResult? Match { get; set; }
    public string? Note { get; set; }
    /// <summary>The operator accepted this file (or picked it by hand).</summary>
    public bool Confirmed { get; set; }
    /// <summary>True for rows added with "Add item...".</summary>
    public bool IsExtra { get; set; }
    /// <summary>True when the operator changed the file after the plan was built.</summary>
    public bool Changed { get; set; }
}

public sealed class ServicePlan
{
    public DateOnly Date { get; init; }
    public List<PlanRow> Rows { get; } = new();
    public List<string> Warnings { get; } = new();

    public static string PlaylistPath(BuilderSettings settings, DateOnly date) =>
        Path.Combine(settings.ServiceOrderFolder, date.ToString("MMddyyyy") + ".cdplaylist");

    /// <summary>ServiceOrderFolder\MMddyyyy.cdplaylist (D4).</summary>
    public string PlaylistPath(BuilderSettings settings) => PlaylistPath(settings, Date);

    /// <summary>Sets a file by hand. Remembering is up to the caller (see ConfirmedSongChoices).</summary>
    public void SetFile(PlanRow row, string path, bool confirmed = true)
    {
        row.FilePath = path;
        row.Changed = true;
        row.Confirmed = confirmed;
        row.Note = null;
        row.Status = confirmed
            ? (row.SheetSong != null ? RowStatus.Exact : RowStatus.Fixed)
            : RowStatus.Close;
    }

    /// <summary>Adds an extra media file at index (clamped).</summary>
    public PlanRow InsertExtra(int index, string path, double volume = 1.0)
    {
        var row = new PlanRow
        {
            Slot = new TemplateSlot { Name = Path.GetFileNameWithoutExtension(path), Kind = SlotKind.ManualPick },
            SlotName = Path.GetFileNameWithoutExtension(path),
            FilePath = path,
            Volume = Math.Clamp(volume, 0, 1),
            Status = RowStatus.Fixed,
            Confirmed = true,
            IsExtra = true,
        };
        Rows.Insert(Math.Clamp(index, 0, Rows.Count), row);
        return row;
    }

    public void Move(int from, int to)
    {
        if (from < 0 || from >= Rows.Count) return;
        to = Math.Clamp(to, 0, Rows.Count - 1);
        var row = Rows[from];
        Rows.RemoveAt(from);
        Rows.Insert(to, row);
    }

    public void Remove(PlanRow row) => Rows.Remove(row);

    /// <summary>Rows with a file and a usable status, in order.</summary>
    public List<PlaylistEntry> ToPlaylistEntries() =>
        Rows.Where(r => !string.IsNullOrEmpty(r.FilePath)
                        && r.Status is not (RowStatus.NotFound or RowStatus.Empty or RowStatus.Skipped))
            .Select(r => new PlaylistEntry(r.FilePath!, Math.Clamp(double.IsFinite(r.Volume) ? r.Volume : 1.0, 0, 1)))
            .ToList();

    /// <summary>Sheet songs and files to remember after saving: Exact rows, Close rows the operator confirmed, and hand picks. Not unchanged Remembered rows.</summary>
    public List<(SongLine Song, string File)> ConfirmedSongChoices() =>
        Rows.Where(r => r.SheetSong != null && !string.IsNullOrEmpty(r.FilePath)
                        && (r.Status == RowStatus.Exact || (r.Status == RowStatus.Close && r.Confirmed)))
            .Select(r => (r.SheetSong!, r.FilePath!))
            .ToList();
}

public static class ServicePlanBuilder
{
    public static ServicePlan Build(ServiceDay day, BuilderSettings settings, Func<SongLine, MatchResult> match,
        Func<string, bool>? fileExists = null)
    {
        fileExists ??= File.Exists;
        var plan = new ServicePlan { Date = day.Date };
        bool season = Advent.IsChristmasSeason(day.Date);

        foreach (var slot in settings.ServiceTemplate)
        {
            var row = new PlanRow { Slot = slot, SlotName = slot.Name, Volume = Math.Clamp(slot.Volume, 0, 1) };
            plan.Rows.Add(row);

            switch (slot.Kind)
            {
                case SlotKind.Fixed:
                    SetFixed(plan, row, slot, season, settings, fileExists);
                    break;

                case SlotKind.FromSheet:
                    var song = slot.Role is SongRole role ? day.Song(role) : null;
                    if (song != null)
                    {
                        row.SheetSong = song;
                        ApplyMatch(row, match(song));
                    }
                    else if (!string.IsNullOrWhiteSpace(slot.FixedFile))
                    {
                        SetFixed(plan, row, slot, season, settings, fileExists);
                        row.Note = "not on the sheet; using the usual file";
                    }
                    else
                    {
                        row.Status = slot.Optional ? RowStatus.Skipped : RowStatus.Empty;
                        row.Note = "not on the sheet";
                    }
                    break;

                case SlotKind.CallToWorship:
                    if (day.CallToWorship.Count > 0)
                    {
                        row.FilePath = Path.Combine(settings.CallToWorshipFolder, day.Date.ToString("yyyy-MM-dd") + " Call to Worship.jpg");
                        row.Status = RowStatus.WillCreate;
                        row.Note = $"{day.CallToWorship.Count} lines";
                    }
                    else
                    {
                        row.Status = RowStatus.Empty;
                        row.Note = "no Call to Worship on the sheet";
                        plan.Warnings.Add($"{day.Date:MMM d}: no Call to Worship on the sheet.");
                    }
                    break;

                case SlotKind.ManualPick:
                    row.Status = RowStatus.Empty;
                    row.Note = "pick a file";
                    break;
            }
        }
        return plan;
    }

    private static void SetFixed(ServicePlan plan, PlanRow row, TemplateSlot slot, bool season, BuilderSettings settings, Func<string, bool> fileExists)
    {
        string? file = season && slot.Season == Season.Advent && !string.IsNullOrWhiteSpace(slot.SeasonalFile)
            ? slot.SeasonalFile : slot.FixedFile;
        if (string.IsNullOrWhiteSpace(file))
        {
            row.Status = slot.Optional ? RowStatus.Skipped : RowStatus.Empty;
            return;
        }
        file = settings.ResolvePath(file);
        row.FilePath = file;
        row.Confirmed = true;
        if (fileExists(file)) row.Status = RowStatus.Fixed;
        else
        {
            row.Status = RowStatus.NotFound;
            row.Note = "file not found";
            plan.Warnings.Add($"{slot.Name}: file not found: {file}");
        }
    }

    private static void ApplyMatch(PlanRow row, MatchResult m)
    {
        row.Match = m;
        row.Note = m.Reason;
        row.FilePath = m.Best?.FullPath;
        switch (m.Kind)
        {
            case MatchKind.Remembered: row.Status = RowStatus.Remembered; row.Confirmed = true; break;
            case MatchKind.Exact: row.Status = RowStatus.Exact; row.Confirmed = true; break;
            case MatchKind.Close: row.Status = RowStatus.Close; break;
            default: row.Status = RowStatus.NotFound; row.FilePath = null; break;
        }
        // A match that needs a choice is never confirmed on its own.
        if (m.NeedsChoice && row.Status != RowStatus.NotFound) { row.Status = RowStatus.Close; row.Confirmed = false; }
    }
}
