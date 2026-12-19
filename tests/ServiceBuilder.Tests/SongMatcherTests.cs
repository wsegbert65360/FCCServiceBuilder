using ServiceBuilder.Core.Library;
using ServiceBuilder.Core.Sheet;
using Xunit;

namespace ServiceBuilder.Tests;

public class SongMatcherTests
{
    private const string Main = @"C:\lib\";
    private const string Choir = @"C:\lib\choir songs\";

    private static LibraryEntry E(string file, LibraryFolderKind kind = LibraryFolderKind.Main) =>
        LibraryIndex.CreateEntry((kind == LibraryFolderKind.Choir ? Choir : Main) + file, kind);

    private static SongMatcher Matcher(ISongMemoryLookup? memory, params LibraryEntry[] entries) =>
        new(LibraryIndex.FromEntries(entries), memory);

    private static SongMatcher Matcher(params LibraryEntry[] entries) => Matcher(null, entries);

    private static SongLine Song(string title, int? hymn = null, SongRole role = SongRole.Praise) =>
        new(role, role.ToString(), title, hymn);

    private sealed class FakeMemory : ISongMemoryLookup
    {
        public Dictionary<int, string> Hymns { get; } = new();
        public Dictionary<string, string> Titles { get; } = new();
        public string? FindByHymn(int hymnNumber) => Hymns.GetValueOrDefault(hymnNumber);
        public string? FindByTitle(string normalizedTitle) => Titles.GetValueOrDefault(normalizedTitle);
    }

    // ---- matching order ----

    [Fact]
    public void ExactTitleMatch()
    {
        var m = Matcher(E("Crown him with many Crowns (vs 1,3).mp4"), E("Other Song (vs 1,2).mp4"));
        var r = m.Match(Song("Crown Him With Many Crowns", 234));
        Assert.Equal(MatchKind.Exact, r.Kind);
        Assert.Equal("Crown him with many Crowns (vs 1,3).mp4", r.Best!.FileName);
        Assert.False(r.NeedsChoice);
        Assert.False(string.IsNullOrEmpty(r.Reason));
    }

    [Fact]
    public void RememberedByHymnNumberWins()
    {
        var a = E("Crown him with many Crowns (vs 1,3).mp4");
        var b = E("Take My Life (vs1,3).mp4");
        var mem = new FakeMemory();
        mem.Hymns[234] = b.FullPath;
        var r = Matcher(mem, a, b).Match(Song("Crown Him With Many Crowns", 234));
        Assert.Equal(MatchKind.Remembered, r.Kind);
        Assert.Equal(b.FullPath, r.Best!.FullPath);
        Assert.False(r.NeedsChoice);
        Assert.Contains("234", r.Reason);
    }

    [Fact]
    public void RememberedByTitleWhenNoHymnMatch()
    {
        var a = E("Amazing Love (1 min 40 sec).mp4");
        var b = E("Amazing Love.mp4", LibraryFolderKind.Choir);
        var mem = new FakeMemory();
        mem.Titles["amazing love"] = b.FullPath;
        var r = Matcher(mem, a, b).Match(Song("Amazing Love"));
        Assert.Equal(MatchKind.Remembered, r.Kind);
        Assert.Equal(b.FullPath, r.Best!.FullPath);
    }

    [Fact]
    public void RememberedSkipsVerseRule()
    {
        var a = E("Silent Night (vs 1,4).mp4");
        var b = E("Silent Night (4 vs all).mp4");
        var c = E("Silent Night (verse 3 only).mp4");
        var mem = new FakeMemory();
        mem.Titles["silent night"] = c.FullPath;
        var r = Matcher(mem, a, b, c).Match(Song("Silent Night"));
        Assert.Equal(MatchKind.Remembered, r.Kind);
        Assert.False(r.NeedsChoice);
    }

    [Fact]
    public void WholeWordPrefixFileShorterThanSheet()
    {
        var m = Matcher(E("Take My Life (vs1,3).mp4"), E("Take Me Back Instrumental with Lyrics.mp4"));
        var r = m.Match(Song("Take My Life and Let It Be", 609, SongRole.Invitation));
        Assert.Equal(MatchKind.Close, r.Kind);
        Assert.Equal("Take My Life (vs1,3).mp4", r.Best!.FileName);
        Assert.False(r.NeedsChoice);
        Assert.False(string.IsNullOrEmpty(r.Reason));
    }

    [Fact]
    public void WholeWordPrefixSheetShorterThanFile()
    {
        var m = Matcher(E("Holy Holy Holy Lord God Almighty (vs1,2).mp4"));
        var r = m.Match(Song("Holy Holy Holy"));
        Assert.Equal(MatchKind.Close, r.Kind);
        Assert.NotNull(r.Best);
    }

    [Fact]
    public void SingleWordIsNotAPrefixMatch()
    {
        var m = Matcher(E("Joy to the World (vs 1-3 all).mp4"));
        var r = m.Match(Song("Joy"));
        Assert.Equal(MatchKind.NotFound, r.Kind);
    }

    [Fact]
    public void PrefixMustBeWholeWords()
    {
        var m = Matcher(E("Take My Lifeboat (vs 1,2).mp4"));
        var r = m.Match(Song("Take My Life and Let It Be"));
        Assert.NotEqual(MatchKind.Exact, r.Kind);
        Assert.DoesNotContain("starts with", r.Reason);
    }

    [Fact]
    public void FuzzyHandlesMisspelledFile()
    {
        var m = Matcher(E("Love Devine, All Loves Excelling (vs 1,2).mp4"), E("Come Share the Lord (vs 1,2).mp4"));
        var r = m.Match(Song("Love Divine All Love Excelling"));
        Assert.True(r.Kind is MatchKind.Exact or MatchKind.Close);
        Assert.Equal("Love Devine, All Loves Excelling (vs 1,2).mp4", r.Best!.FileName);
    }

    [Fact]
    public void NotFoundGivesTopFiveCandidates()
    {
        var entries = Enumerable.Range(0, 8).Select(i => E($"Hymn Number {i} (vs 1,2).mp4")).ToArray();
        var r = Matcher(entries).Match(Song("Zzzzzz Qqqqq Xxxxx"));
        Assert.Equal(MatchKind.NotFound, r.Kind);
        Assert.Null(r.Best);
        Assert.Equal(5, r.Candidates.Count);
        Assert.False(string.IsNullOrEmpty(r.Reason));
    }

    [Fact]
    public void ExactBeatsMisspelledDuplicate()
    {
        var m = Matcher(E("Jy Jesus I Love Thee (vs1,2).mp4"), E("My Jesus I Love Thee (vs 1,2).mp4"));
        var r = m.Match(Song("My Jesus I Love Thee", 349));
        Assert.Equal("My Jesus I Love Thee (vs 1,2).mp4", r.Best!.FileName);
        Assert.Equal(MatchKind.Exact, r.Kind);
    }

    [Fact]
    public void EmptyTitleIsNotFound() =>
        Assert.Equal(MatchKind.NotFound, Matcher(E("A B (vs 1,2).mp4")).Match(Song("  ")).Kind);

    // ---- tie-breaks ----

    [Fact]
    public void ProgressBarVersionWinsTie()
    {
        var m = Matcher(E("Here At Thy Table Lord (vs1,2).mp4"), E("Here At Thy Table Lord (vs1,2p) .mp4"));
        var r = m.Match(Song("Here at Thy Table, Lord", 384, SongRole.Communion));
        Assert.True(r.Best!.IsProgressBar);
        Assert.False(r.NeedsChoice);
        Assert.Equal(MatchKind.Exact, r.Kind);
    }

    [Fact]
    public void MainBeatsChoirBeatsOther()
    {
        var other = LibraryIndex.CreateEntry(@"D:\x\Amazing Love.mp4", LibraryFolderKind.Other);
        var m = Matcher(other, E("Amazing Love.mp4", LibraryFolderKind.Choir), E("Amazing Love.mp4"));
        Assert.Equal(Main + "Amazing Love.mp4", m.Match(Song("Amazing Love")).Best!.FullPath);
        var m2 = Matcher(other, E("Amazing Love.mp4", LibraryFolderKind.Choir));
        Assert.Equal(LibraryFolderKind.Choir, m2.Match(Song("Amazing Love")).Best!.Folder);
    }

    [Fact]
    public void ProgressBarBeatsFolderOnlyWithinSameFolder()
    {
        // Main plain beats Choir p: folder comes before the p marker.
        var m = Matcher(E("Amazing Love (vs 1,2).mp4"), E("Amazing Love (vs 1,2p).mp4", LibraryFolderKind.Choir));
        Assert.Equal(LibraryFolderKind.Main, m.Match(Song("Amazing Love")).Best!.Folder);
    }

    [Fact]
    public void SpecialFileLosesUnlessClosing()
    {
        var plain = E("Amazing Grace (My Chains are Gone).mp4");
        var special = E("1Amazing Grace (for end of church).mov");
        var m = Matcher(plain, special);
        Assert.Equal(plain.FullPath, m.Match(Song("Amazing Grace", role: SongRole.Praise)).Best!.FullPath);
        Assert.Equal(special.FullPath, m.Match(Song("Amazing Grace", role: SongRole.Closing)).Best!.FullPath);
    }

    [Fact]
    public void ShorterFileNameThenOrdinal()
    {
        var m = Matcher(E("Be Still My Soul (vs1,2) long extra.mp4"), E("Be Still My Soul (vs1,2).mp4"));
        // Both normalise differently ("long extra"), so only the second is an exact match.
        Assert.Equal("Be Still My Soul (vs1,2).mp4", m.Match(Song("Be Still My Soul")).Best!.FileName);

        var m2 = Matcher(E("Be Still My Soul (vs1,2).mov"), E("Be Still My Soul (vs1,2).mp4"));
        Assert.Equal("Be Still My Soul (vs1,2).mov", m2.Match(Song("Be Still My Soul")).Best!.FileName); // ordinal
    }

    // ---- verses (D10) ----

    [Fact]
    public void SeveralVerseVersionsWithoutATwoNeedsChoice()
    {
        var m = Matcher(E("Silent Night (verse 1 only).mp4"), E("Silent Night (verse 3 only).mp4"),
                        E("Silent Night (vs 1,4,5).mp4"));
        var r = m.Match(Song("Silent Night"));
        Assert.True(r.NeedsChoice);
        Assert.Equal(MatchKind.Close, r.Kind);
        Assert.Equal("2 verse versions — pick one", r.Reason);
        Assert.NotNull(r.Best);
    }

    [Fact]
    public void ExactlyOneTwoVerseVersionIsPickedAutomatically()
    {
        var m = Matcher(E("Silent Night (verse 1 only).mp4"), E("Silent Night (vs 1,4).mp4"),
                        E("Silent Night (4 vs all).mp4"));
        var r = m.Match(Song("Silent Night"));
        Assert.False(r.NeedsChoice);
        Assert.Equal(MatchKind.Exact, r.Kind);
        Assert.Equal("Silent Night (vs 1,4).mp4", r.Best!.FileName);
        Assert.False(string.IsNullOrEmpty(r.Reason));
    }

    [Fact]
    public void PAndPlainOfSameVerseSetAreNotAChoice()
    {
        var m = Matcher(E("Bread of the World, in Mercy Broken (vs 1,2).mp4"),
                        E("Bread of the World, in Mercy Broken (vs 1,2p).mp4"));
        var r = m.Match(Song("Bread of the World In Mercy Broken", 387, SongRole.Communion));
        Assert.False(r.NeedsChoice);
        Assert.True(r.Best!.IsProgressBar);
    }

    [Fact]
    public void TwoVerseVersionWithPAndPlainPlusAnotherCountPicksTheP()
    {
        var m = Matcher(E("Song One (vs 1,2).mp4"), E("Song One (vs 1,2p).mp4"), E("Song One (all).mp4"));
        var r = m.Match(Song("Song One"));
        Assert.False(r.NeedsChoice);
        Assert.Equal("Song One (vs 1,2p).mp4", r.Best!.FileName);
    }

    [Fact]
    public void ThreeVerseVersionsNoTwoNeedsChoice()
    {
        var m = Matcher(E("When God is a Child (vs 1).mov"), E("When God is a Child (vs 1,2,3).mov"),
                        E("When God is a Child (vs1,2,3,4 all).mov"));
        var r = m.Match(Song("When God is a Child"));
        Assert.True(r.NeedsChoice);
        Assert.Equal("3 verse versions — pick one", r.Reason);
    }

    [Fact]
    public void SingleVersionNeverNeedsChoice() =>
        Assert.False(Matcher(E("Take My Life (vs1,3).mp4")).Match(Song("Take My Life")).NeedsChoice);

    // ---- search ----

    [Fact]
    public void SearchRanksBestFirstAndLimits()
    {
        var m = Matcher(E("Crown him with many Crowns (vs 1,3).mp4"), E("Come Thou Fount (vs 1,2).mp4"),
                        E("Take My Life (vs1,3).mp4"), E("Crown of Thorns (vs 1,2).mp4"));
        var hits = m.Search("crown him");
        Assert.Equal("Crown him with many Crowns (vs 1,3).mp4", hits[0].Entry.FileName);
        Assert.True(hits.Count <= 20);
        Assert.Single(m.Search("crown", 1));
    }

    [Fact]
    public void SearchFindsPartialWords()
    {
        var m = Matcher(E("Take My Life (vs1,3).mp4"), E("Great is thy Faithfulness (vs1.2).mp4"));
        Assert.Equal("Great is thy Faithfulness (vs1.2).mp4", m.Search("faith")[0].Entry.FileName);
    }

    [Fact]
    public void SearchEmptyQueryReturnsNothing() =>
        Assert.Empty(Matcher(E("A Song (vs 1,2).mp4")).Search("  "));

    [Fact]
    public void ResultsAreDeterministic()
    {
        var entries = new[] { E("Amazing Love.mp4"), E("Amazing Love (vs 1,2p).mp4"), E("Amazing Love.mp4", LibraryFolderKind.Choir) };
        var a = Matcher(entries).Match(Song("Amazing Love"));
        var b = Matcher(entries.Reverse().ToArray()).Match(Song("Amazing Love"));
        Assert.Equal(a.Best!.FullPath, b.Best!.FullPath);
        Assert.Equal(a.Candidates.Select(c => c.Entry.FullPath), b.Candidates.Select(c => c.Entry.FullPath));
    }

    // ---- verse notes from the sheet ----

    [Fact]
    public void SheetNameNamingVersesPicksThatVersionWithoutAsking()
    {
        var m = Matcher(E("Crown Him (vs 1).mp4"), E("Crown Him (vs 1,3).mp4"), E("Crown Him (vs 1-3).mp4"));
        var r = m.Match(new SongLine(SongRole.Praise, "Praise", "Crown Him", null) { Note = "verse 1,3" });
        Assert.Equal("Crown Him (vs 1,3).mp4", r.Best!.FileName);
        Assert.False(r.NeedsChoice);
        Assert.Equal(MatchKind.Exact, r.Kind);
    }

    [Fact]
    public void SheetNamingVersesBeatsTheTwoVerseRule()
    {
        var m = Matcher(E("Crown Him (vs 1,2).mp4"), E("Crown Him (vs 1-3).mp4"));
        var r = m.Match(new SongLine(SongRole.Praise, "Praise", "Crown Him", null) { Note = "vs 1-3" });
        Assert.Equal("Crown Him (vs 1-3).mp4", r.Best!.FileName);
    }

    [Fact]
    public void SheetNoteWithNoMatchingVersionFallsBackToTheNormalRules()
    {
        var m = Matcher(E("Crown Him (vs 1).mp4"), E("Crown Him (vs 1-3).mp4"));
        var r = m.Match(new SongLine(SongRole.Praise, "Praise", "Crown Him", null) { Note = "verse 2,4" });
        Assert.True(r.NeedsChoice);
    }

    [Fact]
    public void ChorusNoteDoesNotChangeMatching()
    {
        var m = Matcher(E("Crown Him (vs 1).mp4"), E("Crown Him (vs 1-3).mp4"));
        Assert.True(m.Match(new SongLine(SongRole.Praise, "Praise", "Crown Him", null) { Note = "chorus only" }).NeedsChoice);
    }

    [Theory]
    [InlineData("verse 1,3", "1,3")]
    [InlineData("vs 1,3", "1,3")]
    [InlineData("vs1.2", "1,2")]
    [InlineData("verses 1-3", "1,2,3")]
    [InlineData("verse 1 and 4", "1,4")]
    [InlineData("1,3", "1,3")]
    [InlineData("vs 2", "2")]
    [InlineData("1,2p", "1,2")]
    [InlineData("chorus only", null)]
    [InlineData("2 verses", null)]
    [InlineData("1vs", null)]
    [InlineData("not in hymnal", null)]
    [InlineData("", null)]
    public void ParseVerseSet(string note, string? expected)
    {
        var set = TitleNormalizer.ParseVerseSet(note);
        Assert.Equal(expected, set == null ? null : string.Join(",", set));
    }
}
