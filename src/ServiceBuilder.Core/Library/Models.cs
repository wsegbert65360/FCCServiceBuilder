namespace ServiceBuilder.Core.Library;

/// <summary>Where in the library a file lives.</summary>
public enum LibraryFolderKind
{
    /// <summary>The top of the lyrics folder (hymn lyric videos).</summary>
    Main,
    /// <summary>A "choir songs" subfolder.</summary>
    Choir,
    /// <summary>Any other folder that was added.</summary>
    Other,
}

/// <summary>One playable file in the lyrics library.</summary>
/// <param name="FullPath">Absolute path.</param>
/// <param name="NormTitle">Normalised title used for matching (see TitleNormalizer).</param>
/// <param name="VerseNote">The verse note as written, e.g. "vs 1,3", "2 verses", or null.</param>
/// <param name="VerseCount">How many verses the note names (vs 1,3 → 2; vs 1-3 → 3; 2 verses → 2; 1vs → 1), or null if unknown.</param>
/// <param name="IsProgressBar">The file name has the "p" (progress bar) marker, e.g. "(vs 1,2p)" or "(1vs)p".</param>
/// <param name="IsSpecial">An opener/closer file: leading "1" or "for end/beginning of church" in the name.</param>
public sealed record LibraryEntry(
    string FullPath,
    string NormTitle,
    string? VerseNote,
    int? VerseCount,
    bool IsProgressBar,
    LibraryFolderKind Folder,
    bool IsSpecial)
{
    public string FileName => Path.GetFileName(FullPath);
}

/// <summary>How a song was matched to a file.</summary>
public enum MatchKind
{
    /// <summary>A choice the operator made before (by hymn number or title).</summary>
    Remembered,
    /// <summary>Same normalised title, or a fuzzy score of 0.95 or more, and no choice to make.</summary>
    Exact,
    /// <summary>Probably right but the operator should look: a prefix match, a score of 0.80–0.95, or several versions to choose from.</summary>
    Close,
    /// <summary>Nothing scored 0.80 or more.</summary>
    NotFound,
}

/// <summary>A file the song might be, with its similarity score (0–1).</summary>
public sealed record MatchCandidate(LibraryEntry Entry, double Score);

/// <summary>The result of matching one sheet song.</summary>
public sealed class MatchResult
{
    public required MatchKind Kind { get; init; }

    /// <summary>The file the program would use, or null when nothing fits.</summary>
    public LibraryEntry? Best { get; init; }

    /// <summary>Ranked candidates, best first (up to 10), for the picker.</summary>
    public IReadOnlyList<MatchCandidate> Candidates { get; init; } = Array.Empty<MatchCandidate>();

    /// <summary>True when the operator must choose (for example several verse versions; plan D10).</summary>
    public bool NeedsChoice { get; init; }

    /// <summary>Short reason for the UI, e.g. "remembered (#609)", "2 verse versions — pick one".</summary>
    public string? Reason { get; init; }
}

/// <summary>Read access to remembered song choices. Implemented by SongMemory.</summary>
public interface ISongMemoryLookup
{
    /// <summary>The remembered file for a hymn number, or null. Only returns paths that exist.</summary>
    string? FindByHymn(int hymnNumber);

    /// <summary>The remembered file for a normalised sheet title, or null. Only returns paths that exist.</summary>
    string? FindByTitle(string normalizedTitle);
}
