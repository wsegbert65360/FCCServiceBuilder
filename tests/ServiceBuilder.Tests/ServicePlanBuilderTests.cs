using Xunit;
using ServiceBuilder.Core.Library;
using ServiceBuilder.Core.Planning;
using ServiceBuilder.Core.Settings;
using ServiceBuilder.Core.Sheet;

namespace ServiceBuilder.Tests;

public class ServicePlanBuilderTests
{
    private const string Root = @"C:\Sync";
    private static BuilderSettings Settings() => BuilderSettings.CreateDefault(Root);

    private static ServiceDay Day(string date, bool ctw = true, params (SongRole, string, int?)[] songs)
    {
        var d = new ServiceDay { Date = DateOnly.Parse(date), DateHeading = date };
        foreach (var (r, t, n) in songs) d.Songs.Add(new SongLine(r, r.ToString(), t, n));
        if (ctw) { d.CallToWorship.Add(new CtwLine("Leader", "Come")); d.CallToWorship.Add(new CtwLine("People", "We come")); }
        return d;
    }

    private static MatchResult Result(MatchKind kind, string? file, bool choice = false) => new()
    {
        Kind = kind,
        Best = file == null ? null : new LibraryEntry(file, "x", null, null, false, LibraryFolderKind.Main, false),
        NeedsChoice = choice,
    };

    private static Func<SongLine, MatchResult> Fake(MatchKind kind = MatchKind.Exact) =>
        s => kind == MatchKind.NotFound ? Result(kind, null) : Result(kind, $@"{Root}\Church lyrics\{s.Title}.mp4");

    private static ServiceDay Full(string date) => Day(date, true,
        (SongRole.Praise, "Praise T", 1), (SongRole.Prayer, "Prayer T", null),
        (SongRole.Communion, "Comm T", 3), (SongRole.Invitation, "Inv T", null));

    [Fact]
    public void Builds_12_rows_in_template_order()
    {
        var plan = ServicePlanBuilder.Build(Full("2027-01-03"), Settings(), Fake(), _ => true);
        Assert.Equal(12, plan.Rows.Count);
        Assert.Equal("Pre-service music", plan.Rows[0].SlotName);
        Assert.Equal("Ending Song", plan.Rows[11].SlotName);
        Assert.Equal(RowStatus.Empty, plan.Rows[1].Status); // manual pick
        Assert.Equal(RowStatus.WillCreate, plan.Rows[2].Status);
        Assert.Equal($@"{Root}\Call to Worship\2027-01-03 Call to Worship.jpg", plan.Rows[2].FilePath);
        Assert.Equal(0.56, plan.Rows[0].Volume);
        Assert.Equal(@"C:\Sync\Church Service Order\01032027.cdplaylist", plan.PlaylistPath(Settings()));
    }

    [Theory]
    [InlineData("2026-11-29", "45 min of Christmas Songs.mp4")]
    [InlineData("2026-12-24", "45 min of Christmas Songs.mp4")]
    [InlineData("2026-11-22", "2 hours of Christian Music.mp4")]
    [InlineData("2027-01-03", "2 hours of Christian Music.mp4")]
    public void Advent_switches_pre_service_file(string date, string expected)
    {
        var plan = ServicePlanBuilder.Build(Full(date), Settings(), Fake(), _ => true);
        Assert.EndsWith(expected, plan.Rows[0].FilePath);
        Assert.Equal(RowStatus.Fixed, plan.Rows[0].Status);
    }

    [Fact]
    public void Missing_fixed_file_warns_and_is_not_in_playlist()
    {
        var plan = ServicePlanBuilder.Build(Full("2027-01-03"), Settings(), Fake(), p => !p.Contains("Doxology"));
        var dox = plan.Rows.Single(r => r.SlotName == "Doxology");
        Assert.Equal(RowStatus.NotFound, dox.Status);
        Assert.Contains(plan.Warnings, w => w.Contains("Doxology"));
        Assert.DoesNotContain(plan.ToPlaylistEntries(), e => e.FullPath.Contains("Doxology"));
    }

    [Fact]
    public void Closing_from_sheet_replaces_fallback_and_fallback_used_when_absent()
    {
        var withClosing = Full("2027-01-03");
        withClosing.Songs.Add(new SongLine(SongRole.Closing, "Closing Song", "Go Now in Peace", null, true));
        var p1 = ServicePlanBuilder.Build(withClosing, Settings(), Fake(), _ => true);
        Assert.EndsWith("Go Now in Peace.mp4", p1.Rows[11].FilePath);
        Assert.Equal(RowStatus.Exact, p1.Rows[11].Status);

        var p2 = ServicePlanBuilder.Build(Full("2027-01-03"), Settings(), Fake(), _ => true);
        Assert.Contains("Give Thanks", p2.Rows[11].FilePath);
        Assert.Equal(RowStatus.Fixed, p2.Rows[11].Status);
        Assert.Null(p2.Rows[11].SheetSong);
    }

    [Fact]
    public void Missing_sheet_song_without_fallback_is_empty_or_skipped_when_optional()
    {
        var s = Settings();
        s.ServiceTemplate.First(t => t.Id == "ending").FixedFile = null;
        var day = Day("2027-01-03", true, (SongRole.Praise, "P", null));
        var plan = ServicePlanBuilder.Build(day, s, Fake(), _ => true);
        Assert.Equal(RowStatus.Empty, plan.Rows.Single(r => r.SlotName == "Prayer Song").Status);
        Assert.Equal(RowStatus.Empty, plan.Rows[11].Status);

        s.ServiceTemplate.First(t => t.Id == "prayer").Optional = true;
        plan = ServicePlanBuilder.Build(day, s, Fake(), _ => true);
        Assert.Equal(RowStatus.Skipped, plan.Rows.Single(r => r.SlotName == "Prayer Song").Status);
    }

    [Fact]
    public void No_ctw_lines_gives_empty_row_and_warning()
    {
        var plan = ServicePlanBuilder.Build(Day("2027-01-03", false), Settings(), Fake(), _ => true);
        Assert.Equal(RowStatus.Empty, plan.Rows[2].Status);
        Assert.Null(plan.Rows[2].FilePath);
        Assert.Contains(plan.Warnings, w => w.Contains("Call to Worship"));
    }

    [Fact]
    public void ToPlaylistEntries_skips_empty_notfound_and_skipped()
    {
        var plan = ServicePlanBuilder.Build(Full("2027-01-03"), Settings(), Fake(MatchKind.NotFound), _ => true);
        var entries = plan.ToPlaylistEntries();
        // Fixed: pre-service, lords prayer, gloria, scooby, doxology, ending fallback + CTW = 7; 4 songs not found, beginning empty
        Assert.Equal(7, entries.Count);
        Assert.Equal(0.56, entries[0].Volume);
        Assert.Equal(0.5, entries.Single(e => e.FullPath.Contains("Scooby")).Volume);
        Assert.Contains("Call to Worship", entries[1].FullPath);
    }

    [Fact]
    public void ConfirmedSongChoices_rules()
    {
        MatchResult M(SongLine s) => s.Role switch
        {
            SongRole.Praise => Result(MatchKind.Exact, @"C:\f\praise.mp4"),
            SongRole.Prayer => Result(MatchKind.Remembered, @"C:\f\prayer.mp4"),
            SongRole.Communion => Result(MatchKind.Close, @"C:\f\comm.mp4"),
            _ => Result(MatchKind.NotFound, null),
        };
        var plan = ServicePlanBuilder.Build(Full("2027-01-03"), Settings(), M, _ => true);

        var c = plan.ConfirmedSongChoices();
        Assert.Single(c); // only Exact; Remembered not re-saved, Close unconfirmed
        Assert.Equal("Praise T", c[0].Song.Title);

        var comm = plan.Rows.Single(r => r.SlotName == "Communion Song");
        comm.Confirmed = true;
        Assert.Equal(2, plan.ConfirmedSongChoices().Count);

        var prayer = plan.Rows.Single(r => r.SlotName == "Prayer Song");
        plan.SetFile(prayer, @"C:\f\other.mp4");
        Assert.Equal(3, plan.ConfirmedSongChoices().Count);
        Assert.Contains(plan.ConfirmedSongChoices(), x => x.File == @"C:\f\other.mp4");

        var inv = plan.Rows.Single(r => r.SlotName == "Invitation Song");
        plan.SetFile(inv, @"C:\f\inv.mp4");
        Assert.Equal(RowStatus.Exact, inv.Status);
        Assert.Contains(plan.ToPlaylistEntries(), e => e.FullPath == @"C:\f\inv.mp4");
        // fixed rows and the ending fallback are never remembered
        Assert.DoesNotContain(plan.ConfirmedSongChoices(), x => x.File.Contains("Doxology"));
    }

    [Fact]
    public void NeedsChoice_match_is_not_auto_confirmed()
    {
        var plan = ServicePlanBuilder.Build(Full("2027-01-03"), Settings(),
            s => Result(MatchKind.Exact, @"C:\f\a.mp4", choice: true), _ => true);
        var row = plan.Rows.Single(r => r.SlotName == "Praise Song");
        Assert.Equal(RowStatus.Close, row.Status);
        Assert.False(row.Confirmed);
        Assert.Empty(plan.ConfirmedSongChoices());
    }

    [Fact]
    public void Insert_move_remove()
    {
        var plan = ServicePlanBuilder.Build(Full("2027-01-03"), Settings(), Fake(), _ => true);
        var extra = plan.InsertExtra(3, @"C:\x\Extra.mp3", 2.0);
        Assert.Equal(3, plan.Rows.IndexOf(extra));
        Assert.Equal(1.0, extra.Volume);
        Assert.Equal(13, plan.Rows.Count);
        plan.Move(3, 0);
        Assert.Same(extra, plan.Rows[0]);
        plan.Move(0, 99);
        Assert.Same(extra, plan.Rows[^1]);
        plan.Remove(extra);
        Assert.Equal(12, plan.Rows.Count);
        Assert.DoesNotContain(plan.ConfirmedSongChoices(), c => c.File.Contains("Extra"));
    }
}
