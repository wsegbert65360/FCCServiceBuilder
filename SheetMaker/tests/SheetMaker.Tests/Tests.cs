using SheetMaker;
using Xunit;
using Real = ServiceBuilder.Core.Sheet;

public class CalendarTests
{
    [Theory]
    [InlineData(2024, 3, 31)]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    [InlineData(2028, 4, 16)]
    [InlineData(2029, 4, 1)]
    [InlineData(2030, 4, 21)]
    [InlineData(2038, 4, 25)]
    [InlineData(2008, 3, 23)]
    public void Easter_is_right(int y, int m, int d) => Assert.Equal(new DateOnly(y, m, d), ChurchCalendar.Easter(y));

    [Fact]
    public void March_2027_has_holy_week()
    {
        var dates = ChurchCalendar.ServiceDates(2027, 3);
        Assert.Contains(new DateOnly(2027, 3, 25), dates);   // Maundy Thursday
        Assert.Contains(new DateOnly(2027, 3, 26), dates);   // Good Friday
        Assert.Contains(new DateOnly(2027, 3, 28), dates);   // Easter
        Assert.Equal("Easter Sunday", ChurchCalendar.NoteFor(new DateOnly(2027, 3, 28)));
        Assert.Equal("Palm Sunday", ChurchCalendar.NoteFor(new DateOnly(2027, 3, 21)));
        Assert.Equal(dates.OrderBy(x => x), dates);
    }

    [Fact]
    public void Good_Friday_in_April_while_Maundy_Thursday_in_March()
    {
        // Easter 2029 is April 1: Maundy Thursday March 29, Good Friday March 30.
        Assert.Contains(new DateOnly(2029, 3, 29), ChurchCalendar.ServiceDates(2029, 3));
        Assert.Contains(new DateOnly(2029, 3, 30), ChurchCalendar.ServiceDates(2029, 3));
        Assert.Contains(new DateOnly(2029, 4, 1), ChurchCalendar.ServiceDates(2029, 4));
    }

    [Fact]
    public void December_has_Christmas_Eve_and_Advent()
    {
        var dates = ChurchCalendar.ServiceDates(2027, 12);
        Assert.Contains(new DateOnly(2027, 12, 24), dates);
        Assert.Equal("Christmas Eve service", ChurchCalendar.NoteFor(new DateOnly(2027, 12, 24)));
        Assert.Equal("First Sunday of Advent", ChurchCalendar.NoteFor(new DateOnly(2026, 11, 29)));
        Assert.Equal("Fourth Sunday of Advent", ChurchCalendar.NoteFor(new DateOnly(2026, 12, 20)));
        // 2028: Christmas Eve is a Sunday, so it is one service, not two.
        var d28 = ChurchCalendar.ServiceDates(2028, 12);
        Assert.Single(d28, x => x == new DateOnly(2028, 12, 24));
        Assert.Equal("Fourth Sunday of Advent / Christmas Eve service", ChurchCalendar.NoteFor(new DateOnly(2028, 12, 24)));
    }
}

public class SheetTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static MonthPlan SamplePlan()
    {
        var plan = MonthPlan.ForMonth(2027, 3);
        var s = plan.Services[0];
        s.Sermon = "Kindness: Show Kindness";
        s.Scripture = "Matthew 25:31-46";
        s.Praise = "Crown Him With Many Crowns #234";
        s.Prayer = "Help Us Accept Each Other #487";
        s.Communion = "The Table";
        s.Invitation = "Take My Life and Let It Be #609";
        s.ChildrenSermon = "Jesus Glasses";
        s.OtherLines = "Camp Daily Statement: Be kind.";
        s.CallToWorship = "Leader: Come let us worship.\r\nPeople: We come with joy.\r\nAll: Praise the Lord!";
        plan.ClosingSong = "Go Now in Peace";
        return plan;
    }

    [Fact]
    public void FCC_Service_Builder_reads_what_we_write()
    {
        var plan = SamplePlan();
        var path = Path.Combine(Path.GetTempPath(), $"sheetmaker-{Guid.NewGuid():N}.docx");
        try
        {
            SheetWriter.Save(plan, path, new DateTime(2027, 2, 15));
            var sheet = Real.SheetParser.Parse(path);

            Assert.Equal("March 2027 worksheet-updated 2/15/2027", sheet.Title);
            Assert.Empty(sheet.Warnings);
            Assert.Equal(plan.Services.Select(x => x.Date), sheet.Services.Select(x => x.Date));

            var first = sheet.Services[0];
            Assert.Equal("Kindness: Show Kindness", first.Sermon);
            Assert.Equal("Matthew 25:31-46", first.Scripture);
            Assert.Equal("Jesus Glasses", first.ChildrenSermon);
            Assert.Equal("Crown Him With Many Crowns", first.Song(Real.SongRole.Praise)!.Title);
            Assert.Equal(234, first.Song(Real.SongRole.Praise)!.HymnNumber);
            Assert.Equal("The Table", first.Song(Real.SongRole.Communion)!.Title);
            Assert.Equal(609, first.Song(Real.SongRole.Invitation)!.HymnNumber);
            Assert.Equal(new[] { "Leader", "People", "All" }, first.CallToWorship.Select(c => c.Role));
            Assert.Equal("We come with joy.", first.CallToWorship[1].Text);
            Assert.Equal(new[] { "Camp Daily Statement: Be kind." }, first.IgnoredLines);

            // The closing song is for every service of the month.
            Assert.All(sheet.Services, svc => Assert.Equal("Go Now in Peace", svc.Song(Real.SongRole.Closing)!.Title));

            var easter = sheet.Services.Single(x => x.Date == new DateOnly(2027, 3, 28));
            Assert.Equal("March 28, 2027 Easter Sunday", easter.DateHeading);
            Assert.Contains(sheet.Services, x => x.Date == new DateOnly(2027, 3, 25));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Round_trip_keeps_everything()
    {
        var plan = SamplePlan();
        var path = Path.Combine(Path.GetTempPath(), $"sheetmaker-{Guid.NewGuid():N}.docx");
        try
        {
            SheetWriter.Save(plan, path, DateTime.Today);
            var back = SheetReader.Read(path, out _);
            Assert.Equal(plan.Services.Count, back.Services.Count);
            var a = plan.Services[0];
            var b = back.Services[0];
            Assert.Equal(a.Sermon, b.Sermon);
            Assert.Equal(a.Praise, b.Praise);
            Assert.Equal(a.Communion, b.Communion);
            Assert.Equal(a.OtherLines, b.OtherLines);
            Assert.Equal(SheetWriter.Lines(a.CallToWorship), SheetWriter.Lines(b.CallToWorship));
            Assert.Equal("Go Now in Peace", back.ClosingSong);
            Assert.Equal(plan.Services.Select(x => x.Note), back.Services.Select(x => x.Note));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("January 2027.docx")]
    [InlineData("November-December 2026.docx")]
    public void A_hand_made_sheet_opens_and_saves_with_the_same_content(string name)
    {
        var original = Real.SheetParser.Parse(Fixture(name));
        var plan = SheetReader.Read(Fixture(name), out _);
        var path = Path.Combine(Path.GetTempPath(), $"sheetmaker-{Guid.NewGuid():N}.docx");
        try
        {
            SheetWriter.Save(plan, path, DateTime.Today);
            var again = Real.SheetParser.Parse(path);
            Assert.Equal(original.Services.Select(s => s.Date), again.Services.Select(s => s.Date));
            for (int i = 0; i < original.Services.Count; i++)
            {
                var o = original.Services[i];
                var n = again.Services[i];
                Assert.Equal(o.DateHeading.Replace(",", "").Trim(), n.DateHeading.Replace(",", "").Trim());
                Assert.Equal(o.Sermon, n.Sermon);
                Assert.Equal(o.Scripture, n.Scripture);
                Assert.Equal(o.ChildrenSermon, n.ChildrenSermon);
                Assert.Equal(o.Songs.Select(x => (x.Role, x.Title, x.HymnNumber)), n.Songs.Select(x => (x.Role, x.Title, x.HymnNumber)));
                Assert.Equal(o.CallToWorship, n.CallToWorship);
            }
        }
        finally { File.Delete(path); }
    }
}

public class PasteTests
{
    [Fact]
    public void Pasted_call_to_worship_is_tidied_to_one_line_per_speaker()
    {
        var pasted = "Leader: Ask the beasts, and they will teach you, the birds\r\n  of the heavens.\r\nAll: Speak to the earth. Leader:  Let us worship!\r\n";
        Assert.Equal(new[]
        {
            "Leader: Ask the beasts, and they will teach you, the birds of the heavens.",
            "All: Speak to the earth.",
            "Leader: Let us worship!",
        }, SheetWriter.TidyCallToWorship(pasted));
    }
}
