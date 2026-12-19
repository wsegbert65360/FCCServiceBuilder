using ServiceBuilder.Core.Library;
using Xunit;

namespace ServiceBuilder.Tests;

public class TitleNormalizerTests
{
    [Theory]
    [InlineData("Here at Thy Table, Lord", "here at thy table lord")]
    [InlineData("Here at Thy Table, Lord #384", "here at thy table lord")]
    [InlineData("Crown Him With Many Crowns #234", "crown him with many crowns")]
    [InlineData("Draw Us In the Spirit’s Tether #392", "draw us in the spirits tether")]
    [InlineData("Draw Us In the Spirit's Tether", "draw us in the spirits tether")]
    [InlineData("Faith & Hope", "faith and hope")]
    [InlineData("Café Müller", "cafe muller")]
    [InlineData("10,000 Reasons", "10 000 reasons")]
    [InlineData("  Be   Still,  My Soul  ", "be still my soul")]
    [InlineData("", "")]
    public void SheetTitle(string input, string expected) =>
        Assert.Equal(expected, TitleNormalizer.NormalizeSheetTitle(input));

    [Theory]
    [InlineData("Here At Thy Table Lord (vs1,2p) ", "here at thy table lord")]
    [InlineData("Here At Thy Table Lord (vs1,2)", "here at thy table lord")]
    [InlineData("Draw us in the Spirts tether (vs1,2)p", "draw us in the spirts tether")]
    [InlineData("The Table (1vs)p", "the table")]
    [InlineData("Alas! And Did My Savior Bleed(2 vs)", "alas and did my savior bleed")]
    [InlineData("1Go Now in Peace (for end of church faster version)", "go now in peace")]
    [InlineData("1 On Eagle's Wings (for end of church)", "on eagles wings")]
    [InlineData("1Johnny Appleseed for end of church", "johnny appleseed")]
    [InlineData("10,000 reasons (vs 1,2)", "10 000 reasons")]
    [InlineData("Amazing Love (1 min 40 sec) (with progress bar)", "amazing love")]
    [InlineData("Jesus Call US O'er the Tumult (vs 1,3,5)", "jesus call us oer the tumult")]
    [InlineData("Tis Midnight and on Olive’s Brow (vs 1,2)", "tis midnight and on olives brow")]
    public void FileTitle(string input, string expected) =>
        Assert.Equal(expected, TitleNormalizer.NormalizeFileTitle(input));

    [Fact]
    public void SheetAndFileFormsAgree() =>
        Assert.Equal(TitleNormalizer.NormalizeSheetTitle("Here at Thy Table, Lord"),
                     TitleNormalizer.NormalizeFileTitle("Here At Thy Table Lord (vs1,2p) "));

    [Fact]
    public void TitleWordEndingInPIsKept()
    {
        Assert.Equal("keep", TitleNormalizer.NormalizeFileTitle("Keep (vs 1,2)"));
        Assert.Equal("help us keep", TitleNormalizer.NormalizeFileTitle("Help Us Keep"));
        Assert.Equal("keep up", TitleNormalizer.NormalizeFileTitle("Keep Up (vs 1,2)"));
    }

    [Theory]
    [InlineData("Song (vs 1,3)", "vs 1,3", 2, false)]
    [InlineData("Song (vs1.2)", "vs1.2", 2, false)]
    [InlineData("Song (vs 1-3)", "vs 1-3", 3, false)]
    [InlineData("Song (vs 1,4,5)", "vs 1,4,5", 3, false)]
    [InlineData("Song (2 verses)", "2 verses", 2, false)]
    [InlineData("Song (2 vs)", "2 vs", 2, false)]
    [InlineData("Song (1vs)", "1vs", 1, false)]
    [InlineData("Song (1,5)", "1,5", 2, false)]
    [InlineData("Song (verse 3 only)", "verse 3 only", 1, false)]
    [InlineData("Song (2nd verse only)", "2nd verse only", 1, false)]
    [InlineData("Song (vs 1,2p)", "vs 1,2", 2, true)]
    [InlineData("Song (vs1,2)p", "vs1,2", 2, true)]
    [InlineData("Song (1vs)p", "1vs", 1, true)]
    [InlineData("Song (vs1,4p)", "vs1,4", 2, true)]
    [InlineData("Song (2vs)p", "2vs", 2, true)]
    [InlineData("Song (Vs 1-3 all p)", "Vs 1-3 all", 3, true)]
    [InlineData("Song (vs 1,2) (with progress bar)", "vs 1,2", 2, true)]
    [InlineData("Song (vs1,2b)", "vs1,2b", 2, false)]
    [InlineData("Song (Verses 1,2,5)", "Verses 1,2,5", 3, false)]
    [InlineData("Song (vs1,2,3)", "vs1,2,3", 3, false)]
    [InlineData("Song (1-4)", "1-4", 4, false)]
    [InlineData("Song (vs 4)", "vs 4", 1, false)]
    [InlineData("Song (1,2 vs)", "1,2 vs", 2, false)]
    [InlineData("Song (all 5 verses)", "all 5 verses", 5, false)]
    public void VerseNotes(string name, string note, int count, bool p)
    {
        var r = TitleNormalizer.ParseVerseNote(name);
        Assert.Equal(note, r.note);
        Assert.Equal(count, r.count);
        Assert.Equal(p, r.progressBar);
    }

    [Theory]
    [InlineData("Song")]
    [InlineData("Song (all)")]
    [InlineData("Song (1 min 40 sec)")]
    [InlineData("Song (chorus only)")]
    [InlineData("Help (Keep)")]
    public void NoVerseNote(string name)
    {
        var r = TitleNormalizer.ParseVerseNote(name);
        Assert.Null(r.note);
        Assert.Null(r.count);
        Assert.False(r.progressBar);
    }

    [Fact]
    public void WordEndingInPAfterParenIsNotTheMarker()
    {
        Assert.False(TitleNormalizer.ParseVerseNote("Song (vs 1,2) Help").progressBar);
        Assert.False(TitleNormalizer.ParseVerseNote("Song (vs 1,2)pizza").progressBar);
        Assert.False(TitleNormalizer.ParseVerseNote("Keep (vs 1,2)").progressBar);
    }
}
