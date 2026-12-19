using ServiceBuilder.Core.Sheet;
using Xunit;

namespace ServiceBuilder.Tests;

public class SheetParserTests
{
    private static MonthSheet Load(string name) => SheetParser.Parse(Fixture.Path(name));

    private static ServiceDay On(MonthSheet s, int y, int m, int d) =>
        s.Services.Single(x => x.Date == new DateOnly(y, m, d));

    // ---- January 2027 (the reference sheet) -------------------------------------------------

    [Fact]
    public void January_HasFiveServicesWithTitle()
    {
        var sheet = Load("January 2027.docx");
        Assert.Equal("January 2027 worksheet-updated 12/17/2026", sheet.Title);
        Assert.Equal(
            new[] { 3, 10, 17, 24, 31 }.Select(d => new DateOnly(2027, 1, d)),
            sheet.Services.Select(s => s.Date));
        Assert.Equal("January 3, 2027", sheet.Services[0].DateHeading);
        Assert.Empty(sheet.Warnings);
        Assert.All(sheet.Services, s => Assert.Empty(s.Warnings));
    }

    [Fact]
    public void January3_SheetLinesAreTheServiceAsWrittenWithoutTheCallToWorship()
    {
        var jan3 = On(Load("January 2027.docx"), 2027, 1, 3);
        Assert.Equal(new[]
        {
            "January 3, 2027",
            "Sermon: Kindness: Show Kindness",
            "Scripture: Matthew 25:31-46",
            "Praise: Crown Him With Many Crowns #234",
            "Prayer: Help Us Accept Each Other #487",
            "Communion: Here at Thy Table, Lord #384",
            "Invitation: Take My Life and Let It Be #609",
            "Children Sermon: Jesus Glasses",
        }, jan3.SheetLines);
    }

    [Fact]
    public void SheetLines_KeepUnusualLinesAndNotesBeforeTheFirstDate()
    {
        var sheet = SheetParser.ParseParagraphs(new[]
        {
            "January 2027 worksheet",
            "Please call me if anything looks wrong - Linda",
            "January 3, 2027",
            "Sermon: Kindness",
            "Praise: Crown Him With Many Crowns #234",
            "Special Note: no choir this week",
            "Call to Worship:",
            "Leader: Come.",
            "People: We come.",
        });
        Assert.Equal(new[] { "Please call me if anything looks wrong - Linda" }, sheet.Notes);
        var svc = sheet.Services.Single();
        Assert.Equal(sheet.Notes, svc.SheetNotes);
        Assert.Contains("Special Note: no choir this week", svc.SheetLines);
        Assert.Contains("Special Note: no choir this week", svc.IgnoredLines);
        Assert.DoesNotContain(svc.SheetLines, l => l.StartsWith("Leader") || l.StartsWith("People") || l.StartsWith("Call to"));
    }

    [Theory]
    [InlineData(3, "Crown Him With Many Crowns", 234, "Help Us Accept Each Other", 487, "Here at Thy Table, Lord", 384, "Take My Life and Let It Be", 609)]
    [InlineData(10, "Joyful Joyful We Adore Thee", 2, "I Am Thine O Lord", 601, "Bread of the World In Mercy Broken", 387, "10,000 Reasons", null)]
    [InlineData(17, "Great Is Thy Faithfulness", 86, "Take Time to Be Holy", 572, "The Table", null, "Take My Life", 609)]
    [InlineData(24, "Jesus Thou Joy of Loving Hearts", 101, "Near to the Heart of God", 581, "Amazing Love", null, "My Jesus I Love Thee", 349)]
    [InlineData(31, "Love Divine All Love Excelling", null, "My Faith Looks Up To Thee", 576, "Draw Us In the Spirit’s Tether", 392, "O Love That Will Not Let Me Go", 540)]
    public void January_SongTable(int day, string praise, int? praiseNo, string prayer, int? prayerNo,
        string communion, int? communionNo, string invitation, int? invitationNo)
    {
        var svc = On(Load("January 2027.docx"), 2027, 1, day);

        void Check(SongRole role, string title, int? no)
        {
            var song = svc.Song(role);
            Assert.NotNull(song);
            Assert.Equal(title, song!.Title);
            Assert.Equal(no, song.HymnNumber);
            Assert.False(song.FromMonthEnd);
        }

        Check(SongRole.Praise, praise, praiseNo);
        Check(SongRole.Prayer, prayer, prayerNo);
        Check(SongRole.Communion, communion, communionNo);
        Check(SongRole.Invitation, invitation, invitationNo);
    }

    [Fact]
    public void January_EveryServiceGetsTheMonthEndClosingSong()
    {
        foreach (var svc in Load("January 2027.docx").Services)
        {
            var closing = svc.Song(SongRole.Closing);
            Assert.NotNull(closing);
            Assert.Equal("Go Now in Peace", closing!.Title);
            Assert.Null(closing.HymnNumber);
            Assert.True(closing.FromMonthEnd);
            Assert.Equal(5, svc.Songs.Count);
        }
    }

    [Theory]
    [InlineData(3, 7)]
    [InlineData(10, 5)]
    [InlineData(17, 5)]
    [InlineData(24, 7)]
    [InlineData(31, 7)]
    public void January_CtwSpeakerCounts(int day, int expected)
    {
        var svc = On(Load("January 2027.docx"), 2027, 1, day);
        Assert.Equal(expected, svc.CallToWorship.Count);
        Assert.All(svc.CallToWorship, l => Assert.Contains(l.Role, new[] { "Leader", "People" }));
        // strictly alternating Leader / People
        for (int i = 0; i < svc.CallToWorship.Count; i++)
            Assert.Equal(i % 2 == 0 ? "Leader" : "People", svc.CallToWorship[i].Role);
    }

    [Fact]
    public void January3_MergedParagraphIsSplit()
    {
        var ctw = On(Load("January 2027.docx"), 2027, 1, 3).CallToWorship;
        Assert.Equal("People", ctw[5].Role);
        Assert.StartsWith("Lord, grow our hearts", ctw[5].Text);
        Assert.EndsWith("Light of Jesus.", ctw[5].Text);
        Assert.Equal("Leader", ctw[6].Role);
        Assert.StartsWith("Let our worship today inspire", ctw[6].Text);
    }

    [Fact]
    public void January10_SoftLineBreakIsSplit()
    {
        var ctw = On(Load("January 2027.docx"), 2027, 1, 10).CallToWorship;
        Assert.Equal("People", ctw[3].Role);
        Assert.EndsWith("hearts eager to show kindness.", ctw[3].Text);
        Assert.Equal("Leader", ctw[4].Role);
        Assert.StartsWith("Let our worship today shape", ctw[4].Text);
    }

    [Fact]
    public void January_SermonScriptureAndChildrenSermonAreFilled()
    {
        var sheet = Load("January 2027.docx");
        var j3 = On(sheet, 2027, 1, 3);
        Assert.Equal("Kindness: Show Kindness", j3.Sermon);
        Assert.Equal("Matthew 25:31-46", j3.Scripture);
        Assert.Equal("Jesus Glasses", j3.ChildrenSermon);
        Assert.All(sheet.Services, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Sermon));
            Assert.False(string.IsNullOrWhiteSpace(s.Scripture));
            Assert.False(string.IsNullOrWhiteSpace(s.ChildrenSermon));
        });
        Assert.Equal("Who Am I Becoming? The Issue of Goodness", On(sheet, 2027, 1, 10).Sermon);
        Assert.Equal("Cang, Clash or Care?", On(sheet, 2027, 1, 31).ChildrenSermon);   // spelling kept as written
    }

    [Fact]
    public void January_SmartPunctuationAndSpellingAreKept()
    {
        var sheet = Load("January 2027.docx");
        Assert.Contains("walls—and", On(sheet, 2027, 1, 31).CallToWorship[4].Text);
        Assert.Contains("God’s mercy", On(sheet, 2027, 1, 17).CallToWorship[2].Text);
        Assert.Contains("compaasion", On(sheet, 2027, 1, 24).CallToWorship[6].Text);
        Assert.Equal("Surrounded By God’s Love", On(sheet, 2027, 1, 31).Sermon);
    }

    [Fact]
    public void January_BlankParagraphsInsideTheCtwAreIgnored()
    {
        var sheet = Load("January 2027.docx");
        Assert.All(sheet.Services.SelectMany(s => s.CallToWorship), l => Assert.False(string.IsNullOrWhiteSpace(l.Text)));
    }

    // ---- every fixture ----------------------------------------------------------------------

    public static IEnumerable<object[]> AllFixtures() =>
        new[]
        {
            "August 2026 (1).docx", "August 2026.docx", "January 2027.docx", "July 2026.docx", "June 2026.docx",
            "May 2026.docx", "November-December 2026.docx", "October 2026.docx", "September  2026.docx",
        }.Select(n => new object[] { n });

    [Theory]
    [MemberData(nameof(AllFixtures))]
    public void EveryFixture_ParsesWithDatesAndSongs(string name)
    {
        var sheet = Load(name);
        Assert.False(string.IsNullOrWhiteSpace(sheet.Title));
        Assert.NotEmpty(sheet.Services);
        Assert.Equal(sheet.Services.Select(s => s.Date).OrderBy(d => d), sheet.Services.Select(s => s.Date));
        foreach (var svc in sheet.Services)
        {
            Assert.NotEqual(default, svc.Date);
            Assert.NotEmpty(svc.Songs);
            Assert.All(svc.Songs, s => Assert.False(string.IsNullOrWhiteSpace(s.Title)));
            Assert.NotEmpty(svc.CallToWorship);
        }
    }

    [Theory]
    [MemberData(nameof(AllFixtures))]
    public void EveryFixture_AllCtwRolesAreKnown(string name)
    {
        var roles = Load(name).Services.SelectMany(s => s.CallToWorship).Select(l => l.Role).Distinct();
        Assert.All(roles, r => Assert.Contains(r, new[] { "Leader", "People", "All" }));
    }

    [Fact]
    public void August_BothVersionsGiveTheSameCtwEvenThoughOneIsWrappedWithSoftBreaks()
    {
        var a = Load("August 2026.docx");
        var b = Load("August 2026 (1).docx");
        Assert.Equal(5, a.Services.Count);
        Assert.Equal(5, b.Services.Count);
        for (int i = 0; i < 5; i++)
            Assert.Equal(a.Services[i].CallToWorship, b.Services[i].CallToWorship);
    }

    [Fact]
    public void August_Facts()
    {
        var sheet = Load("August 2026.docx");
        Assert.Equal(new DateOnly(2026, 8, 2), sheet.Services[0].Date);
        Assert.Equal("August 9, 2026 Blessing of the Backpacks", sheet.Services[1].DateHeading);
        var aug2 = sheet.Services[0];
        Assert.Equal(5, aug2.CallToWorship.Count);
        Assert.Equal("All", aug2.CallToWorship[1].Role);
        Assert.Equal("Invitation", aug2.Song(SongRole.Invitation)!.Label);
        Assert.Equal("On Eagles Wings", aug2.Song(SongRole.Invitation)!.Title);   // "chorus" is a note, not part of the title
        Assert.Contains(aug2.IgnoredLines, l => l.StartsWith("Camp Daily Statement"));
        Assert.Equal(7, sheet.Services[3].CallToWorship.Count);                   // Aug 23
        // closing written as "Closing for August This Little Light of Mine" (no colon) at the end
        Assert.All(sheet.Services, s =>
        {
            var c = s.Song(SongRole.Closing)!;
            Assert.Equal("This Little Light of Mine", c.Title);
            Assert.True(c.FromMonthEnd);
        });
        Assert.Equal("When You Do This Remember Me", sheet.Services[4].Song(SongRole.Communion)!.Title);
        Assert.Equal(400, sheet.Services[4].Song(SongRole.Communion)!.HymnNumber);   // "Me#400"
        Assert.Null(sheet.Services[2].Sermon);                                        // empty label value
    }

    [Fact]
    public void August1_EmptySongValueGivesAWarningNotAnException()
    {
        var aug30 = Load("August 2026 (1).docx").Services[4];
        Assert.Null(aug30.Song(SongRole.Communion));
        Assert.Contains(aug30.Warnings, w => w.Contains("Communion") && w.Contains("no song title"));
    }

    [Fact]
    public void July_Facts()
    {
        var sheet = Load("July 2026.docx");
        Assert.Equal(new[] { 5, 12, 22, 26 }, sheet.Services.Select(s => s.Date.Day));
        Assert.All(sheet.Services, s => Assert.Equal("Sanctuary", s.Song(SongRole.Closing)!.Title));
        Assert.All(sheet.Services, s => Assert.True(s.Song(SongRole.Closing)!.FromMonthEnd));
        Assert.Equal(5, sheet.Services[0].CallToWorship.Count);
        Assert.Equal("Leader", sheet.Services[0].CallToWorship[0].Role);
        Assert.StartsWith("Rejoice in the Lord, O you righteous!", sheet.Services[0].CallToWorship[0].Text);
        // wrapped continuation lines are joined to their speaker
        Assert.Contains("praise from the upright is beautiful", sheet.Services[0].CallToWorship[0].Text);
        // Jul 22 is a Wednesday on the sheet: reported, not hidden
        Assert.Contains(sheet.Services[2].Warnings, w => w.Contains("Wednesday"));
        Assert.Equal("Praise Him! Praise Him!", sheet.Services[2].Song(SongRole.Praise)!.Title);
        Assert.Null(sheet.Services[2].Song(SongRole.Praise)!.HymnNumber);
        Assert.Contains("(Kids Church Camp stories)", sheet.Services[3].IgnoredLines);
    }

    [Fact]
    public void June_Facts()
    {
        var sheet = Load("June 2026.docx");
        Assert.Equal(new[] { 7, 14, 21, 28 }, sheet.Services.Select(s => s.Date.Day));
        // "June 14,2026" and "June 28. 2026" are read; the first service has no "Call to Worship:" line at all
        Assert.Equal(5, sheet.Services[0].CallToWorship.Count);
        Assert.StartsWith("O God, open our eyes", sheet.Services[0].CallToWorship[0].Text);
        var closing = sheet.Services[0].Song(SongRole.Closing)!;
        Assert.StartsWith("On Eagle", closing.Title);
        Assert.EndsWith("s Wings", closing.Title);
        Assert.Equal(77, closing.HymnNumber);
        Assert.True(closing.FromMonthEnd);
        // Father's Day: two speakers in one wrapped paragraph
        Assert.Equal(5, sheet.Services[2].CallToWorship.Count);
        Assert.Equal("Give Thanks For Life", sheet.Services[1].Song(SongRole.Praise)!.Title);
        Assert.Equal(649, sheet.Services[1].Song(SongRole.Praise)!.HymnNumber);
        Assert.Equal("Gather Us In", sheet.Services[2].Song(SongRole.Communion)!.Title);
        Assert.Equal(284, sheet.Services[2].Song(SongRole.Communion)!.HymnNumber);
    }

    [Fact]
    public void May_Facts()
    {
        var sheet = Load("May 2026.docx");
        Assert.Equal(new[] { 3, 10, 17, 24, 31 }, sheet.Services.Select(s => s.Date.Day));
        Assert.All(sheet.Services, s => Assert.Equal(new DateOnly(2026, 5, s.Date.Day), s.Date));
        // "May 43, 2026" is repaired to the only Sunday it could mean, and the operator is told
        Assert.Contains(sheet.Services[0].Warnings, w => w.Contains("not a real date"));
        // "May 24, 2025" on a 2026 sheet
        Assert.Equal("May 24, 2025 Memorial Day", sheet.Services[3].DateHeading);
        Assert.Contains(sheet.Services[3].Warnings, w => w.Contains("2025"));
        Assert.Equal("Sanctuary", sheet.Services[0].Song(SongRole.Prayer)!.Title);
        Assert.Equal("Take My Life", sheet.Services[4].Song(SongRole.Praise)!.Title);
        Assert.Equal(609, sheet.Services[4].Song(SongRole.Praise)!.HymnNumber);
        Assert.Equal("O Jesus I Have Promised", sheet.Services[4].Song(SongRole.Prayer)!.Title);   // "Prayer:O Jesus" (no space)
        Assert.Equal(6, sheet.Services[0].CallToWorship.Count);
        // "Leader:Open our eyes" with no space after the colon
        Assert.Equal("Leader", sheet.Services[2].CallToWorship[4].Role);
        Assert.StartsWith("Open our eyes", sheet.Services[2].CallToWorship[4].Text);
        Assert.Null(sheet.Services[0].Song(SongRole.Closing));   // May has no closing line at all
    }

    [Fact]
    public void NovemberDecember_Facts()
    {
        var sheet = Load("November-December 2026.docx");
        Assert.Equal(10, sheet.Services.Count);
        Assert.Equal(
            new[] { (11, 1), (11, 8), (11, 15), (11, 22), (11, 29), (12, 6), (12, 13), (12, 20), (12, 24), (12, 27) },
            sheet.Services.Select(s => (s.Date.Month, s.Date.Day)));
        Assert.All(sheet.Services, s => Assert.Equal(2026, s.Date.Year));

        // the closing song is written on the line after an empty "Closing song:" label
        Assert.All(sheet.Services, s =>
        {
            var c = s.Song(SongRole.Closing)!;
            Assert.Equal("Give Thanks With a Grateful Heart", c.Title);
            Assert.True(c.FromMonthEnd);
        });

        var nov1 = sheet.Services[0];
        Assert.Equal("When the Saints Go Marching In", nov1.Song(SongRole.Invitation)!.Title);   // "(not in hymnal)" is a note
        Assert.Equal(5, nov1.CallToWorship.Count);
        Assert.Equal("Leader", nov1.CallToWorship[0].Role);
        Assert.Equal("People", nov1.CallToWorship[1].Role);

        Assert.Equal("Gather Us In", sheet.Services[3].Song(SongRole.Communion)!.Title);
        Assert.Equal(284, sheet.Services[3].Song(SongRole.Communion)!.HymnNumber);                // "# 284"
        Assert.Equal(150, sheet.Services[5].Song(SongRole.Invitation)!.HymnNumber);               // "Sing 150"
        Assert.Contains(sheet.Services[4].IgnoredLines, l => l.StartsWith("Advent Candle"));

        // Christmas Eve lists its hymns under story labels that are not in the label table
        var xmas = sheet.Services[8];
        Assert.Equal(7, xmas.CallToWorship.Count);
        Assert.Equal(7, xmas.IgnoredLines.Count);
        Assert.Contains(xmas.IgnoredLines, l => l.StartsWith("The Birth in the Manger"));
        Assert.Contains(xmas.Warnings, w => w.Contains("No song lines of its own"));
        Assert.Null(xmas.ChildrenSermon);                                                         // "none"

        // the "Beginning Nov 30th, ..." note after the closing song is not read as a song
        Assert.Null(sheet.Services[9].Song(SongRole.Opening));
        Assert.Contains(sheet.Services[9].IgnoredLines, l => l.StartsWith("Beginning Nov 30th"));
        Assert.Empty(sheet.Warnings);
    }

    [Fact]
    public void October_Facts()
    {
        var sheet = Load("October 2026.docx");
        Assert.Equal(new[] { 4, 11, 18, 25 }, sheet.Services.Select(s => s.Date.Day));
        Assert.All(sheet.Services, s => Assert.Equal("Go Now in Peace", s.Song(SongRole.Closing)!.Title));
        Assert.Equal(7, sheet.Services[1].CallToWorship.Count);
        Assert.Equal("At the Cross", sheet.Services[1].Song(SongRole.Invitation)!.Title);
        Assert.Contains("death—even death", sheet.Services[1].CallToWorship[0].Text);
        Assert.Equal(5, sheet.Services[0].CallToWorship.Count);                                   // merged paragraph split
    }

    [Fact]
    public void September_Facts()
    {
        var sheet = Load("September  2026.docx");
        Assert.Equal(new[] { 6, 13, 20, 27 }, sheet.Services.Select(s => s.Date.Day));
        // CTW before Children Sermon, "All:" speaker, and "Call to Worship" without a colon
        Assert.Equal(7, sheet.Services[0].CallToWorship.Count);
        Assert.Equal("All", sheet.Services[0].CallToWorship[1].Role);
        Assert.Equal("Why Do We Work?", sheet.Services[0].ChildrenSermon);
        Assert.Equal(5, sheet.Services[2].CallToWorship.Count);                                   // empty "All:" / "Leader:" lines dropped
        Assert.Equal(4, sheet.Services[3].CallToWorship.Count);
        Assert.All(sheet.Services, s =>
        {
            var c = s.Song(SongRole.Closing)!;
            Assert.Equal("Turn Your Eyes Upon Jesus", c.Title);   // "Chorus only" is a note
            Assert.True(c.FromMonthEnd);
        });
        Assert.Equal("Turn Your Eyes Upon Jesus", sheet.Services[2].Song(SongRole.Invitation)!.Title);
    }

    // ---- ParseParagraphs: small inputs ------------------------------------------------------

    [Fact]
    public void Paragraphs_YearComesFromTheTitle_WithAWarning()
    {
        var sheet = SheetParser.ParseParagraphs(new[]
        {
            "March 2028 worksheet", "March 5", "Praise: A Song #1", "Call to Worship:", "Leader: Hi", "People: Hello",
        });
        var svc = Assert.Single(sheet.Services);
        Assert.Equal(new DateOnly(2028, 3, 5), svc.Date);
        Assert.Contains(svc.Warnings, w => w.Contains("no year"));
    }

    [Fact]
    public void Paragraphs_YearComesFromTheFileNameWhenTheTitleHasNone()
    {
        var sheet = SheetParser.ParseParagraphs(new[] { "worksheet", "March 5", "Praise: A Song #1" }, @"C:\x\March 2029.docx");
        Assert.Equal(new DateOnly(2029, 3, 5), sheet.Services[0].Date);
        Assert.Contains(sheet.Services[0].Warnings, w => w.Contains("file name"));
    }

    [Fact]
    public void Paragraphs_YearRollsOverFromDecemberToJanuary()
    {
        var sheet = SheetParser.ParseParagraphs(new[]
        {
            "December 2026 through January 2027", "December 27", "Praise: A #1", "January 3", "Praise: B #2",
        });
        Assert.Equal(new DateOnly(2026, 12, 27), sheet.Services[0].Date);
        Assert.Equal(new DateOnly(2027, 1, 3), sheet.Services[1].Date);
    }

    [Fact]
    public void Paragraphs_CtwWithoutHeadingStartsAtTheFirstSpeakerAndStopsAtALabel()
    {
        var sheet = SheetParser.ParseParagraphs(new[]
        {
            "T", "January 3, 2027", "Sermon: S", "Leader: One", "  continued", "All: Two", "Children Sermon: Kids", "Leader: not part of it?",
        });
        var svc = sheet.Services[0];
        Assert.Equal("One continued", svc.CallToWorship[0].Text);
        Assert.Equal("Two", svc.CallToWorship[1].Text);
        Assert.Equal("Kids", svc.ChildrenSermon);
    }

    [Fact]
    public void Paragraphs_OtherLabelsAreRecognised()
    {
        var sheet = SheetParser.ParseParagraphs(new[]
        {
            "T", "January 3, 2027", "Opening Hymn: Come #5", "Offertory: Bring It #9", "Special Music: Choir Piece",
            "Children's Sermon: Kids", "Closing Hymn: Bye #7",
        });
        var svc = sheet.Services[0];
        Assert.Equal("Come", svc.Song(SongRole.Opening)!.Title);
        Assert.Equal("Bring It", svc.Song(SongRole.Offertory)!.Title);
        Assert.Equal("Choir Piece", svc.Song(SongRole.Choir)!.Title);
        Assert.Equal("Opening Hymn", svc.Song(SongRole.Opening)!.Label);
        Assert.Equal("Kids", svc.ChildrenSermon);
        Assert.False(svc.Song(SongRole.Closing)!.FromMonthEnd);   // before any CTW, with a colon: the service's own
    }

    [Fact]
    public void Paragraphs_OwnClosingSongBeatsTheMonthEndOne()
    {
        var sheet = SheetParser.ParseParagraphs(new[]
        {
            "T", "January 3, 2027", "Closing: Mine #1", "Call to Worship:", "Leader: A",
            "January 10, 2027", "Praise: P #2", "Call to Worship:", "Leader: B", "Closing Song Everyone's",
        });
        var a = sheet.Services[0].Song(SongRole.Closing)!;
        Assert.Equal("Mine", a.Title);
        Assert.False(a.FromMonthEnd);
        var b = sheet.Services[1].Song(SongRole.Closing)!;
        Assert.Equal("Everyone's", b.Title);
        Assert.True(b.FromMonthEnd);
    }

    [Fact]
    public void Paragraphs_BadContentGivesWarningsNotExceptions()
    {
        var sheet = SheetParser.ParseParagraphs(new[]
        {
            "T", "January 3, 2027", "Praise:", "Praise: Again #3", "Praise: Twice #4", "Sermon: One", "Sermon: Two",
            "January 99, 2027", "Praise: Lost #5",
        });
        var svc = Assert.Single(sheet.Services);
        Assert.Contains(svc.Warnings, w => w.Contains("no song title"));
        Assert.Contains(svc.Warnings, w => w.Contains("More than one Praise"));
        Assert.Contains(svc.Warnings, w => w.Contains("More than one Sermon"));
        Assert.Contains(svc.Warnings, w => w.Contains("No Call to Worship"));
        Assert.Contains(sheet.Warnings, w => w.Contains("January 99, 2027"));
    }

    [Fact]
    public void Paragraphs_NoHeadingsGivesAWarning()
    {
        var sheet = SheetParser.ParseParagraphs(new[] { "just text", "more text" });
        Assert.Empty(sheet.Services);
        Assert.Single(sheet.Warnings);
    }

    [Theory]
    [InlineData("Crown Him With Many Crowns #234", "Crown Him With Many Crowns", 234, "")]
    [InlineData("Crown Him With Many Crowns # 234  ", "Crown Him With Many Crowns", 234, "")]
    [InlineData("Remember Me#400", "Remember Me", 400, "")]
    [InlineData("10,000 Reasons", "10,000 Reasons", null, "")]
    [InlineData("Gather Us In #284 verse 1,3", "Gather Us In", 284, "verse 1,3")]
    [InlineData("Silent Night #145 verse 1", "Silent Night", 145, "verse 1")]
    [InlineData("Silent Night  verse 3 only", "Silent Night", null, "verse 3 only")]
    [InlineData("On Eagles Wings chorus", "On Eagles Wings", null, "chorus")]
    [InlineData("Song (not in hymnal)", "Song", null, "not in hymnal")]
    [InlineData("Hark the Herald Angels Sing 150", "Hark the Herald Angels Sing", 150, "")]
    public void SongValue(string value, string title, int? no, string note)
    {
        var (t, n, nt) = SheetParser.ParseSongValue(value);
        Assert.Equal(title, t);
        Assert.Equal(no, n);
        Assert.Equal(note, nt);
    }

    [Fact]
    public void SongNoteIsKeptOnTheSongLine()
    {
        var (title, no, note) = SheetParser.ParseSongValue("Gather Us In #284 verse 1,3");
        var line = new SongLine(SongRole.Praise, "Praise", title, no) { Note = note.Length > 0 ? note : null };
        Assert.Equal("verse 1,3", line.Note);
        Assert.Null(new SongLine(SongRole.Praise, "Praise", "X", null).Note);
    }

    // ---- DocxText ---------------------------------------------------------------------------

    [Fact]
    public void DocxText_ReadsParagraphsIncludingEmptyOnes()
    {
        var p = DocxText.ReadParagraphs(Fixture.Path("January 2027.docx"));
        Assert.Equal("January 2027 worksheet-updated 12/17/2026", p[0]);
        Assert.Contains("", p);
        Assert.Contains("January 3, 2027", p);
        Assert.Contains(p, x => x.Contains('\n'));   // Jan 10 has a soft line break
        Assert.DoesNotContain(p, x => x.Contains('\u00A0') || x.Contains("  "));
    }

    [Fact]
    public void DocxText_WorksWhileTheFileIsOpenElsewhere()
    {
        var copy = Path.Combine(Path.GetTempPath(), "sb-open-" + Guid.NewGuid().ToString("N") + ".docx");
        File.Copy(Fixture.Path("January 2027.docx"), copy);
        try
        {
            using var holder = new FileStream(copy, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
            Assert.NotEmpty(DocxText.ReadParagraphs(copy));
        }
        finally { File.Delete(copy); }
    }

    [Fact]
    public void DocxText_RejectsAFileThatIsNotADocx()
    {
        var bad = Path.Combine(Path.GetTempPath(), "sb-bad-" + Guid.NewGuid().ToString("N") + ".docx");
        File.WriteAllText(bad, "this is not a zip file");
        try { Assert.Throws<InvalidDataException>(() => DocxText.ReadParagraphs(bad)); }
        finally { File.Delete(bad); }
    }

    [Fact]
    public void DocxText_RejectsAZipThatIsNotAWordDocument()
    {
        var bad = Path.Combine(Path.GetTempPath(), "sb-zip-" + Guid.NewGuid().ToString("N") + ".docx");
        using (var fs = File.Create(bad))
        using (var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
            zip.CreateEntry("hello.txt");
        try { Assert.Throws<InvalidDataException>(() => DocxText.ReadParagraphs(bad)); }
        finally { File.Delete(bad); }
    }
}
