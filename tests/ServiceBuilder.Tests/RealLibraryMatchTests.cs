using ServiceBuilder.Core.Library;
using ServiceBuilder.Core.Sheet;
using Xunit;
using Xunit.Abstractions;

namespace ServiceBuilder.Tests;

/// <summary>
/// Integration test against the real lyrics library (read only). Does nothing, with a message,
/// when the folder does not exist (for example on another computer or a build server).
/// </summary>
public class RealLibraryMatchTests
{
    private const string LibraryPath = @"C:\Users\Win 11\Desktop\FCC Sync Folder\Church lyrics";
    private readonly ITestOutputHelper _out;

    public RealLibraryMatchTests(ITestOutputHelper output) => _out = output;


    public static IEnumerable<object?[]> January2027() => new[]
    {
        // title, hymn, role, expected file, expected kind
        new object?[] { "Crown Him With Many Crowns", 234, SongRole.Praise, "Crown him with many Crowns (vs 1,3).mp4", MatchKind.Exact },
        new object?[] { "Help Us Accept Each Other", 487, SongRole.Prayer, "Help Us Accept Each Other (vs 1,2).mp4", MatchKind.Exact },
        // plain and p versions tie; the p version wins (D3)
        new object?[] { "Here at Thy Table, Lord", 384, SongRole.Communion, "Here At Thy Table Lord (vs1,2p) .mp4", MatchKind.Exact },
        // sheet title is longer than "Take My Life": whole-word prefix rule, so Close
        new object?[] { "Take My Life and Let It Be", 609, SongRole.Invitation, "Take My Life (vs1,3).mp4", MatchKind.Close },
        new object?[] { "Joyful Joyful We Adore Thee", 2, SongRole.Praise, "Joyful, Joyful, We Adore Thee (vs 1,2).mp4", MatchKind.Exact },
        new object?[] { "I Am Thine O Lord", 601, SongRole.Prayer, "I Am Thine O Lord (vs 1,4).mp4", MatchKind.Exact },
        new object?[] { "Bread of the World In Mercy Broken", 387, SongRole.Communion, "Bread of the World, in Mercy Broken (vs 1,2p).mp4", MatchKind.Exact },
        new object?[] { "10,000 Reasons", null, SongRole.Invitation, "10,000 reasons (vs 1,2).mp4", MatchKind.Exact },
        new object?[] { "Great Is Thy Faithfulness", 86, SongRole.Praise, "Great is thy Faithfulness (vs1.2).mp4", MatchKind.Exact },
        new object?[] { "Take Time to Be Holy", 572, SongRole.Prayer, "Take time to be holy (vs1,2).mp4", MatchKind.Exact },
        new object?[] { "The Table", null, SongRole.Communion, "The Table (1vs)p.mp4", MatchKind.Exact },
        new object?[] { "Take My Life", 609, SongRole.Invitation, "Take My Life (vs1,3).mp4", MatchKind.Exact },
        // file says "Though" for "Thou": fuzzy score 0.94 is Close
        new object?[] { "Jesus Thou Joy of Loving Hearts", 101, SongRole.Praise, "Jesus, Though Joy of Loving Hearts (vs1,2).mp4", MatchKind.Close },
        new object?[] { "Near to the Heart of God", 581, SongRole.Prayer, "Near to the Heart of God (vs 1,2).mp4", MatchKind.Exact },
        // main-folder plain, main-folder "with progress bar" and choir copies all tie: the progress bar version wins
        new object?[] { "Amazing Love", null, SongRole.Communion, "Amazing Love (1 min 40 sec) (with progress bar).mp4", MatchKind.Exact },
        // "Jy Jesus I Love Thee" is a misspelt duplicate and must not win
        new object?[] { "My Jesus I Love Thee", 349, SongRole.Invitation, "My Jesus I Love Thee (vs 1,2).mp4", MatchKind.Exact },
        // "Love Devine, All Loves Excelling": misspelt file, fuzzy score 0.93 is Close
        new object?[] { "Love Divine All Love Excelling", null, SongRole.Praise, "Love Devine, All Loves Excelling (vs 1,2).mp4", MatchKind.Close },
        new object?[] { "My Faith Looks Up To Thee", 576, SongRole.Prayer, "My Faith Looks Up To Thee (vs1,2).mp4", MatchKind.Exact },
        // "Spirts": fuzzy 0.99; plain and p versions tie, the p version wins
        new object?[] { "Draw Us In the Spirit's Tether", 392, SongRole.Communion, "Draw us in the Spirts tether (vs1,2)p.mp4", MatchKind.Exact },
        // "Wilt" for "Will": fuzzy 0.98
        new object?[] { "O Love That Will Not Let Me Go", 540, SongRole.Invitation, "O Love That Wilt Not Let Me Go (Vs 1,2).mp4", MatchKind.Exact },
        // closing slot: the special "1…" file is preferred
        new object?[] { "Go Now in Peace", null, SongRole.Closing, "1Go Now in Peace (for end of church faster version).mov", MatchKind.Exact },
    };

    [Fact]
    public void January2027_AllTwentyOneSongsAreCovered() => Assert.Equal(21, January2027().Count());

    [Fact]
    public void January2027_ExpectedFilesAreChosen()
    {
        if (!Directory.Exists(LibraryPath))
        {
            _out.WriteLine($"SKIPPED: lyrics library not found at {LibraryPath}");
            return;
        }

        var index = LibraryIndex.Build(new[] { new LibraryFolder(LibraryPath, LibraryFolderKind.Main, true, false) });
        var matcher = new SongMatcher(index);
        var failures = new List<string>();

        foreach (object?[] row in January2027())
        {
            var (title, hymn, role) = ((string)row[0]!, (int?)row[1], (SongRole)row[2]!);
            string expectedFile = (string)row[3]!;
            var expectedKind = (MatchKind)row[4]!;

            MatchResult r = matcher.Match(new SongLine(role, role.ToString(), title, hymn));
            _out.WriteLine($"{title} -> {r.Best?.FileName} | {r.Kind} | choice={r.NeedsChoice} | {r.Reason}");

            if (r.Best?.FileName != expectedFile) failures.Add($"{title}: expected '{expectedFile}', got '{r.Best?.FileName}'");
            else if (r.Kind != expectedKind) failures.Add($"{title}: expected {expectedKind}, got {r.Kind}");
            else if (r.NeedsChoice) failures.Add($"{title}: unexpected NeedsChoice ({r.Reason})");
            else if (string.IsNullOrEmpty(r.Reason)) failures.Add($"{title}: no reason");
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void RealLibraryIndexSkipsConflictCopiesAndHasChoirSongs()
    {
        if (!Directory.Exists(LibraryPath))
        {
            _out.WriteLine($"SKIPPED: lyrics library not found at {LibraryPath}");
            return;
        }

        var index = LibraryIndex.Build(new[] { new LibraryFolder(LibraryPath, LibraryFolderKind.Main, true, false) });
        Assert.DoesNotContain(index.Entries, e => e.FileName.Contains("sync-conflict"));
        Assert.DoesNotContain(index.Entries, e => e.FullPath.Contains("FCC Music Library"));
        Assert.Contains(index.Entries, e => e.Folder == LibraryFolderKind.Choir);
        Assert.Contains(index.Entries, e => e.Folder == LibraryFolderKind.Main);
        Assert.Contains(index.Entries, e => e.FileName == "1Doxology.mp4" && e.IsSpecial);
    }
}
