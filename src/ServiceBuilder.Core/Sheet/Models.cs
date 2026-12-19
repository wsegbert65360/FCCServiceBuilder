namespace ServiceBuilder.Core.Sheet;

/// <summary>The part of the service a song from the sheet belongs to.</summary>
public enum SongRole
{
    Opening,
    Praise,
    Prayer,
    Communion,
    Offertory,
    Invitation,
    Closing,
    Choir,
}

/// <summary>A song line from the sheet, e.g. "Praise:  Crown Him With Many Crowns #234".</summary>
/// <param name="Role">Which slot it is for.</param>
/// <param name="Label">The label exactly as written ("Praise", "Closing Song").</param>
/// <param name="Title">The song title without the hymn number, trimmed. Original spelling and punctuation kept.</param>
/// <param name="HymnNumber">The hymnal number after '#', if any.</param>
/// <param name="FromMonthEnd">True when the line was written once at the end of the sheet and applies to every service.</param>
public sealed record SongLine(SongRole Role, string Label, string Title, int? HymnNumber, bool FromMonthEnd = false)
{
    /// <summary>A note written after the title on the sheet, e.g. "verse 1,3" or "chorus only"; null when there is none.</summary>
    public string? Note { get; init; }

    /// <summary>Title plus " #234" when there is a hymn number; for display.</summary>
    public string DisplayText => HymnNumber is int n ? $"{Title} #{n}" : Title;
}

/// <summary>One spoken part of the responsive Call to Worship.</summary>
/// <param name="Role">"Leader", "People" or "All".</param>
/// <param name="Text">The words, exactly as on the sheet (smart quotes and dashes kept).</param>
public sealed record CtwLine(string Role, string Text);

/// <summary>One dated service in the sheet.</summary>
public sealed class ServiceDay
{
    public required DateOnly Date { get; init; }

    /// <summary>The heading paragraph as written, e.g. "January 3, 2027".</summary>
    public required string DateHeading { get; init; }

    public string? Sermon { get; set; }
    public string? Scripture { get; set; }
    public string? ChildrenSermon { get; set; }

    /// <summary>Songs in the order they appear on the sheet.</summary>
    public List<SongLine> Songs { get; } = new();

    /// <summary>The Call to Worship reading. Empty when the service has none.</summary>
    public List<CtwLine> CallToWorship { get; } = new();

    /// <summary>Problems worth showing the operator (never fatal).</summary>
    public List<string> Warnings { get; } = new();

    /// <summary>Labelled lines the parser did not recognise, kept so nothing is silently dropped.</summary>
    public List<string> IgnoredLines { get; } = new();

    /// <summary>The lines of this service exactly as written on the sheet (date, sermon, scripture, songs and
    /// anything else), in sheet order, without the Call to Worship reading. For checking against at a glance.</summary>
    public List<string> SheetLines { get; } = new();

    /// <summary>Lines on the sheet outside any service (for example a note from whoever wrote the sheet).
    /// The same list for every service of the sheet.</summary>
    public IReadOnlyList<string> SheetNotes { get; set; } = Array.Empty<string>();

    /// <summary>The song for a role, or null.</summary>
    public SongLine? Song(SongRole role) => Songs.FirstOrDefault(s => s.Role == role);
}

/// <summary>Everything read from one monthly service sheet.</summary>
public sealed class MonthSheet
{
    /// <summary>The first non-empty paragraph before the first date, e.g. "January 2027 worksheet-updated 12/17/2026".</summary>
    public string? Title { get; set; }

    public string? SourcePath { get; set; }

    public List<ServiceDay> Services { get; } = new();

    /// <summary>Lines before the first date heading other than the title (often a note from the sheet's author).</summary>
    public List<string> Notes { get; } = new();

    /// <summary>Sheet-wide problems (never fatal).</summary>
    public List<string> Warnings { get; } = new();
}
