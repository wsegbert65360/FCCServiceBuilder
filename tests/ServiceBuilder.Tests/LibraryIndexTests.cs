using ServiceBuilder.Core.Library;
using Xunit;

namespace ServiceBuilder.Tests;

public sealed class LibraryIndexTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sb-index-" + Guid.NewGuid().ToString("N"));

    public LibraryIndexTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch { /* best effort */ }
    }

    private string Touch(string rel)
    {
        string p = Path.Combine(_root, rel.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, new byte[] { 1 });
        return p;
    }

    private static string[] Names(LibraryIndex i) => i.Entries.Select(e => e.FileName).ToArray();

    [Fact]
    public void IndexesVideoAndImageButNotAudioByDefault()
    {
        Touch("a.mp4"); Touch("b.MOV"); Touch("c.wmv"); Touch("d.mkv"); Touch("e.jpg"); Touch("f.jpeg");
        Touch("g.png"); Touch("h.bmp"); Touch("i.gif"); Touch("j.mp3"); Touch("k.exe"); Touch("l.ini"); Touch("m.docx");
        var idx = LibraryIndex.Build(new[] { new LibraryFolder(_root, LibraryFolderKind.Main, false, false) });
        Assert.Equal(new[] { "a.mp4", "b.MOV", "c.wmv", "d.mkv", "e.jpg", "f.jpeg", "g.png", "h.bmp", "i.gif" }, Names(idx));
    }

    [Fact]
    public void AudioOnlyWhenIncluded()
    {
        Touch("a.mp4"); Touch("b.mp3"); Touch("c.wav"); Touch("d.flac"); Touch("e.wma"); Touch("f.m4a");
        var idx = LibraryIndex.Build(new[] { new LibraryFolder(_root, LibraryFolderKind.Other, false, true) });
        Assert.Equal(6, idx.Entries.Count);
    }

    [Fact]
    public void SkipsSyncConflictHiddenAndSystemFiles()
    {
        Touch("Song.mp4");
        Touch("Song.sync-conflict-20261106-101920-ABC.mp4");
        string hidden = Touch("Hidden.mp4");
        File.SetAttributes(hidden, FileAttributes.Hidden);
        string sys = Touch("Sys.mp4");
        File.SetAttributes(sys, FileAttributes.System);
        var idx = LibraryIndex.Build(new[] { new LibraryFolder(_root, LibraryFolderKind.Main, false, false) });
        Assert.Equal(new[] { "Song.mp4" }, Names(idx));
    }

    [Fact]
    public void ChoirSubfolderIsChoirAndMusicLibraryIsNeverRecursedInto()
    {
        Touch("Main Song.mp4");
        Touch("choir songs/Choir Song.mp4");
        Touch("FCC Music Library/Track.mp3");
        Touch("FCC Music Library/Video.mp4");
        Touch("other/Other Song.mp4");
        var idx = LibraryIndex.Build(new[] { new LibraryFolder(_root, LibraryFolderKind.Main, true, true) });
        Assert.Equal(LibraryFolderKind.Main, idx.Entries.Single(e => e.FileName == "Main Song.mp4").Folder);
        Assert.Equal(LibraryFolderKind.Choir, idx.Entries.Single(e => e.FileName == "Choir Song.mp4").Folder);
        Assert.Equal(LibraryFolderKind.Main, idx.Entries.Single(e => e.FileName == "Other Song.mp4").Folder);
        Assert.DoesNotContain(idx.Entries, e => e.FullPath.Contains("FCC Music Library"));
    }

    [Fact]
    public void MusicLibraryIsIncludedWhenAddedExplicitly()
    {
        Touch("FCC Music Library/Track.mp3");
        var idx = LibraryIndex.Build(new[]
        {
            new LibraryFolder(Path.Combine(_root, "FCC Music Library"), LibraryFolderKind.Other, false, true),
        });
        Assert.Equal(new[] { "Track.mp3" }, Names(idx));
        Assert.Equal(LibraryFolderKind.Other, idx.Entries[0].Folder);
    }

    [Fact]
    public void ChoirSubfolderNotRecursedIsNotIncluded()
    {
        Touch("Main Song.mp4");
        Touch("choir songs/Choir Song.mp4");
        var idx = LibraryIndex.Build(new[] { new LibraryFolder(_root, LibraryFolderKind.Main, false, false) });
        Assert.Equal(new[] { "Main Song.mp4" }, Names(idx));
    }

    [Fact]
    public void MissingFoldersAreSkipped()
    {
        Touch("A.mp4");
        var idx = LibraryIndex.Build(new[]
        {
            new LibraryFolder(Path.Combine(_root, "nope"), LibraryFolderKind.Main, true, true),
            new LibraryFolder(_root, LibraryFolderKind.Main, false, false),
        });
        Assert.Single(idx.Entries);
    }

    [Fact]
    public void EntriesAreSortedByPathIgnoringCase()
    {
        Touch("b.mp4"); Touch("C.mp4"); Touch("a.mp4");
        var idx = LibraryIndex.Build(new[] { new LibraryFolder(_root, LibraryFolderKind.Main, false, false) });
        Assert.Equal(new[] { "a.mp4", "b.mp4", "C.mp4" }, Names(idx));
    }

    [Fact]
    public void FilesGetTitleVerseAndMarkerFields()
    {
        Touch("Here At Thy Table Lord (vs1,2p) .mp4");
        var idx = LibraryIndex.Build(new[] { new LibraryFolder(_root, LibraryFolderKind.Main, false, false) });
        var e = Assert.Single(idx.Entries);
        Assert.Equal("here at thy table lord", e.NormTitle);
        Assert.Equal(2, e.VerseCount);
        Assert.True(e.IsProgressBar);
    }

    [Theory]
    [InlineData("1Doxology.mp4", true)]
    [InlineData("1 On Eagle's Wings (for end of church).mp4", true)]
    [InlineData("10,000 reasons (vs 1,2).mp4", false)]
    [InlineData("1171 NE Highway.mp4", false)]
    [InlineData("Johnny Appleseed for end of church.mp4", true)]
    [InlineData("Go tell it (for beginning of church).mp4", true)]
    [InlineData("Lift up your heads (for the end of church).mp4", true)]
    [InlineData("Crown Him (vs 1,3).mp4", false)]
    public void SpecialFlag(string file, bool special) =>
        Assert.Equal(special, LibraryIndex.CreateEntry(@"C:\lib\" + file, LibraryFolderKind.Main).IsSpecial);
}
