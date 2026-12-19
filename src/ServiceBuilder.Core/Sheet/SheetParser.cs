using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ServiceBuilder.Core.Sheet;

/// <summary>
/// Turns the paragraphs of a monthly service sheet into a <see cref="MonthSheet"/>.
/// Reads the text, never the formatting. Problems in the content become warnings, not exceptions.
/// </summary>
public static class SheetParser
{
    // ---- patterns ---------------------------------------------------------------------------

    private const string MonthNames =
        "January|February|March|April|May|June|July|August|September|October|November|December|" +
        "Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sept|Sep|Oct|Nov|Dec";

    // "January 3, 2027", "June 14,2026", "June 28. 2026", "August 9, 2026   Blessing of the Backpacks", "August 9".
    private static readonly Regex HeadingRx = new(
        @"^(?<month>" + MonthNames + @")\.?\s+(?<day>\d{1,2})(?:st|nd|rd|th)?(?![\d])(?:\s*[,.]\s*(?<year>\d{4})(?!\d))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex YearRx = new(@"(?<!\d)(19|20)\d{2}(?!\d)", RegexOptions.Compiled);

    private static readonly Regex SpeakerStartRx = new(
        @"^(?<role>Leader|People|All)\s*:\s*(?<text>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Splits a paragraph where a second speaker starts in the middle ("... Jesus. Leader:  Let our ...").
    private static readonly Regex SpeakerSplitRx = new(@"(?=\b(?:Leader|People|All)\s*:)", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex UnknownLabelRx = new(@"^[A-Z][A-Za-z' ]{0,48}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex HymnNoRx = new(
        @"^(?<title>.*?)\s*#\s*(?<no>\d{1,4})(?!\d)(?<rest>.*)$", RegexOptions.Compiled);

    private static readonly Regex BareNoRx = new(@"^(?<title>.*[A-Za-z]{3,})\s+(?<no>\d{1,3})$", RegexOptions.Compiled);
    private static readonly Regex TrailingParenRx = new(@"\s*\((?<note>[^()]*)\)\s*$", RegexOptions.Compiled);
    private static readonly Regex TrailingNoteRx = new(
        @"\s+(?<note>(?:vs\.?|verses?|chorus)\b.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Colon-less song lines ("Closing Song Go Now in Peace"). Deliberately narrow so that a wrapped CTW line
    // that merely starts with "Praise ..." is never taken for a song.
    private static readonly Regex ColonlessSongRx = new(
        @"^(?<label>Closing(?:\s+(?:Song|Hymn))?(?:\s+for\s+[A-Za-z]+)?|(?:Opening|Praise|Prayer|Communion|Invitation|Offertory|Choir)\s+(?:Song|Hymn))\s+(?<value>\S.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private enum Kind { None, Speaker, CallToWorship, Sermon, Scripture, ChildrenSermon, Song, Unknown }

    private sealed record LabelDef(Regex Pattern, Kind Kind, SongRole? Role);

    private static LabelDef L(string pattern, Kind kind, SongRole? role = null) =>
        new(new Regex("^(?:" + pattern + ")$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled), kind, role);

    private const string SongWord = @"(?:\s+(?:Song|Hymn))?";

    // The fixed label table. Labels are compared after quotes are straightened and spaces collapsed.
    private static readonly LabelDef[] Labels =
    {
        L(@"Sermon", Kind.Sermon),
        L(@"Scripture(?:\s+Reading)?", Kind.Scripture),
        L(@"Children'?s?\s+(?:Sermon|Message|Time)", Kind.ChildrenSermon),
        L(@"Call\s+to\s+Worship", Kind.CallToWorship),
        L(@"Praise" + SongWord, Kind.Song, SongRole.Praise),
        L(@"Prayer" + SongWord, Kind.Song, SongRole.Prayer),
        L(@"Communion" + SongWord, Kind.Song, SongRole.Communion),
        L(@"Invitation" + SongWord, Kind.Song, SongRole.Invitation),
        L(@"(?:Opening|Beginning)" + SongWord, Kind.Song, SongRole.Opening),
        L(@"(?:Closing|Ending)" + SongWord + @"(?:\s+for\s+[A-Za-z]+)?", Kind.Song, SongRole.Closing),
        L(@"Offertory(?:\s+(?:Song|Hymn|Music))?", Kind.Song, SongRole.Offertory),
        L(@"(?:Choir|Special\s+Music|Anthem)(?:\s+(?:Song|Anthem))?", Kind.Song, SongRole.Choir),
    };

    // ---- public API -------------------------------------------------------------------------

    public static MonthSheet Parse(string docxPath)
    {
        var paragraphs = DocxText.ReadParagraphs(docxPath);
        return ParseParagraphs(paragraphs, docxPath);
    }

    public static MonthSheet ParseParagraphs(IReadOnlyList<string> paragraphs, string? sourcePath = null)
    {
        var sheet = new MonthSheet { SourcePath = sourcePath };

        // Flatten soft line breaks into separate lines; blank lines are dropped.
        var lines = new List<string>();
        foreach (var p in paragraphs)
            foreach (var part in (p ?? "").Replace("\r", "").Split('\n'))
            {
                var t = part.Trim();
                if (t.Length > 0) lines.Add(t);
            }

        // Split into the title and one block per date heading.
        var blocks = new List<Block>();
        Block? cur = null;
        foreach (var line in lines)
        {
            var m = HeadingRx.Match(line);
            if (m.Success)
            {
                cur = new Block(line, m);
                blocks.Add(cur);
            }
            else if (cur != null) cur.Lines.Add(line);
            else if (sheet.Title == null) sheet.Title = line;
            else sheet.Notes.Add(line);
        }

        if (blocks.Count == 0)
            sheet.Warnings.Add("No date headings (like \"January 3, 2027\") were found, so no services could be read.");

        var titleYears = YearsIn(sheet.Title);
        var fileName = sourcePath == null ? null : Path.GetFileNameWithoutExtension(sourcePath);
        var fileYears = YearsIn(fileName);

        var monthEnd = new List<SongLine>();
        int prevMonth = 0, prevYear = 0;

        for (int i = 0; i < blocks.Count; i++)
        {
            var b = blocks[i];
            var dateWarnings = new List<string>();
            var date = ResolveDate(b, titleYears, fileYears, prevMonth, prevYear, dateWarnings);
            if (date == null)
            {
                sheet.Warnings.Add($"Could not read a valid date from the heading \"{b.Heading}\"; the lines under it were skipped.");
                continue;
            }
            prevMonth = date.Value.Month;
            prevYear = date.Value.Year;

            var svc = new ServiceDay { Date = date.Value, DateHeading = b.Heading, SheetNotes = sheet.Notes };
            svc.SheetLines.Add(b.Heading);
            svc.Warnings.AddRange(dateWarnings);
            if (date.Value.DayOfWeek != DayOfWeek.Sunday)
                svc.Warnings.Add($"{date.Value:MMMM d, yyyy} is a {date.Value.DayOfWeek}, not a Sunday.");

            bool isLast = i == blocks.Count - 1;
            ParseBlock(b, svc, isLast, monthEnd, sheet);
            sheet.Services.Add(svc);
        }

        var ownSongCount = sheet.Services.ToDictionary(x => x, x => x.Songs.Count);

        // Month-wide songs go to every service that has no song of that role.
        foreach (var s in monthEnd)
            foreach (var svc in sheet.Services)
                if (svc.Song(s.Role) == null)
                    svc.Songs.Add(s);

        foreach (var svc in sheet.Services)
        {
            if (svc.CallToWorship.Count == 0) svc.Warnings.Add("No Call to Worship found.");
            if (ownSongCount[svc] == 0)
                svc.Warnings.Add(svc.Songs.Count == 0
                    ? "No songs found."
                    : "No song lines of its own on the sheet (only month-wide songs apply); see the ignored lines.");
        }

        return sheet;
    }

    // ---- blocks -----------------------------------------------------------------------------

    private sealed class Block
    {
        public Block(string heading, Match m) { Heading = heading; Match = m; }
        public string Heading { get; }
        public Match Match { get; }
        public List<string> Lines { get; } = new();
    }

    private sealed class Speaker
    {
        public string Role = "";
        public readonly StringBuilder Text = new();
    }

    private sealed record Classified(Kind Kind, SongRole? Role, string Label, string Value, bool Colonless);

    private static void ParseBlock(Block block, ServiceDay svc, bool isLast, List<SongLine> monthEnd, MonthSheet sheet)
    {
        var speakers = new List<Speaker>();
        bool ctwActive = false;
        bool noSpeakerWarned = false;
        (SongRole Role, string Label, bool MonthEnd)? pending = null;

        void AddCtwText(string text)
        {
            foreach (var seg in SpeakerSplitRx.Split(text))
            {
                var t = seg.Trim();
                if (t.Length == 0) continue;
                var m = SpeakerStartRx.Match(t);
                if (m.Success)
                {
                    var sp = new Speaker { Role = CanonicalSpeaker(m.Groups["role"].Value) };
                    sp.Text.Append(m.Groups["text"].Value.Trim());
                    speakers.Add(sp);
                }
                else
                {
                    if (speakers.Count == 0)
                    {
                        if (!noSpeakerWarned)
                            svc.Warnings.Add("Call to Worship text appears before any Leader/People/All label; it is shown as All.");
                        noSpeakerWarned = true;
                        speakers.Add(new Speaker { Role = "All" });
                    }
                    var last = speakers[^1];
                    if (last.Text.Length > 0) last.Text.Append(' ');
                    last.Text.Append(t);
                }
            }
        }

        void AddSong(SongRole role, string label, string value, bool fromMonthEnd)
        {
            var (title, no, note) = ParseSongValue(value);
            if (title.Length == 0)
            {
                (fromMonthEnd ? sheet.Warnings : svc.Warnings).Add($"\"{label}\" has no song title.");
                return;
            }
            var song = new SongLine(role, label, title, no, fromMonthEnd) { Note = note.Length > 0 ? note : null };
            if (note.Length > 0)
                (fromMonthEnd ? sheet.Warnings : svc.Warnings).Add(
                    $"\"{label}: {title}\" has a note on the sheet that is not part of the title: \"{note}\".");
            if (fromMonthEnd) monthEnd.Add(song);
            else
            {
                if (svc.Song(role) != null)
                    svc.Warnings.Add($"More than one {role} song line (\"{label}\").");
                svc.Songs.Add(song);
            }
        }

        foreach (var line in block.Lines)
        {
            var c = Classify(line);
            bool partOfCtw = c.Kind is Kind.Speaker or Kind.CallToWorship || (c.Kind == Kind.None && ctwActive && pending == null);
            if (!partOfCtw) svc.SheetLines.Add(line);

            if (pending is { } p)
            {
                pending = null;
                if (c.Kind == Kind.None)
                {
                    AddSong(p.Role, p.Label, line, p.MonthEnd);
                    continue;
                }
                (p.MonthEnd ? sheet.Warnings : svc.Warnings).Add($"\"{p.Label}\" has no song title.");
            }

            switch (c.Kind)
            {
                case Kind.Speaker:
                    ctwActive = true;
                    AddCtwText(line);
                    break;

                case Kind.CallToWorship:
                    ctwActive = true;
                    if (c.Value.Length > 0) AddCtwText(c.Value);
                    break;

                case Kind.Sermon:
                    ctwActive = false;
                    svc.Sermon = SetOnce(svc.Sermon, c.Value, "Sermon", svc);
                    break;
                case Kind.Scripture:
                    ctwActive = false;
                    svc.Scripture = SetOnce(svc.Scripture, c.Value, "Scripture", svc);
                    break;
                case Kind.ChildrenSermon:
                    ctwActive = false;
                    svc.ChildrenSermon = SetOnce(svc.ChildrenSermon, c.Value, "Children's Sermon", svc);
                    break;

                case Kind.Song:
                {
                    // A closing line after the Call to Worship at the end of the sheet, or one written without a
                    // colon, is month-wide: it applies to every service without a closing song of its own.
                    bool hasCtw = speakers.Any(s => s.Text.Length > 0);
                    bool monthWide = isLast && c.Role == SongRole.Closing && (hasCtw || c.Colonless);
                    ctwActive = false;
                    if (c.Value.Length == 0) pending = (c.Role!.Value, c.Label, monthWide);
                    else AddSong(c.Role!.Value, c.Label, c.Value, monthWide);
                    break;
                }

                case Kind.Unknown:
                    ctwActive = false;
                    svc.IgnoredLines.Add(line);
                    break;

                default: // an unlabelled line
                    if (ctwActive) AddCtwText(line);
                    else svc.IgnoredLines.Add(line);
                    break;
            }
        }

        if (pending is { } q)
            (q.MonthEnd ? sheet.Warnings : svc.Warnings).Add($"\"{q.Label}\" has no song title.");

        foreach (var sp in speakers)
        {
            var text = sp.Text.ToString().Trim();
            if (text.Length > 0) svc.CallToWorship.Add(new CtwLine(sp.Role, text));
        }
    }

    private static string? SetOnce(string? existing, string value, string name, ServiceDay svc)
    {
        if (value.Length == 0) return existing;
        if (value.Equals("none", StringComparison.OrdinalIgnoreCase)) return existing;
        if (existing != null)
        {
            svc.Warnings.Add($"More than one {name} line; the first one is used.");
            return existing;
        }
        return value;
    }

    // ---- line classification ----------------------------------------------------------------

    private static Classified Classify(string line)
    {
        if (SpeakerStartRx.IsMatch(line))
            return new Classified(Kind.Speaker, null, "", line, false);

        int colon = line.IndexOf(':');
        if (colon > 0 && colon <= 50)
        {
            var rawLabel = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            var norm = NormalizeLabel(rawLabel);
            foreach (var def in Labels)
                if (def.Pattern.IsMatch(norm))
                    return new Classified(def.Kind, def.Role, rawLabel, value, false);
            if (UnknownLabelRx.IsMatch(norm) && norm.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 6)
                return new Classified(Kind.Unknown, null, rawLabel, value, false);
        }

        // "Call to Worship" on its own line, with no colon.
        var whole = NormalizeLabel(line);
        if (Regex.IsMatch(whole, @"^Call\s+to\s+Worship$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return new Classified(Kind.CallToWorship, null, line, "", false);

        var cm = ColonlessSongRx.Match(line);
        if (cm.Success)
        {
            var label = cm.Groups["label"].Value;
            var norm = NormalizeLabel(label);
            foreach (var def in Labels)
                if (def.Kind == Kind.Song && def.Pattern.IsMatch(norm))
                    return new Classified(Kind.Song, def.Role, label, cm.Groups["value"].Value.Trim(), true);
        }

        return new Classified(Kind.None, null, "", line, false);
    }

    private static string NormalizeLabel(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
            sb.Append(ch is '\u2019' or '\u2018' or '`' or '\u00B4' or '\uFFFD' ? '\'' : ch);
        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    private static string CanonicalSpeaker(string s) => s.ToLowerInvariant() switch
    {
        "leader" => "Leader",
        "people" => "People",
        _ => "All",
    };

    // ---- song values ------------------------------------------------------------------------

    /// <summary>"Crown Him With Many Crowns #234" gives title and number; anything after the title that is not
    /// part of it ("(not in hymnal)", "verse 1,3", "chorus only") is returned as a note.</summary>
    public static (string Title, int? HymnNumber, string Note) ParseSongValue(string value)
    {
        var v = value.Trim();
        var notes = new List<string>();

        // Parenthesised notes at the end: "(any way to do verse 1 and 4?)", "(not in hymnal)".
        for (var pm = TrailingParenRx.Match(v); pm.Success && pm.Index > 0; pm = TrailingParenRx.Match(v))
        {
            notes.Insert(0, pm.Groups["note"].Value.Trim());
            v = v[..pm.Index].TrimEnd();
        }

        int? number = null;
        var hm = HymnNoRx.Match(v);
        if (hm.Success && int.TryParse(hm.Groups["no"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
        {
            number = n;
            var rest = hm.Groups["rest"].Value.Trim();
            if (rest.Length > 0) notes.Insert(0, rest);
            v = hm.Groups["title"].Value.Trim();
        }
        else
        {
            var bm = BareNoRx.Match(v);
            if (bm.Success && int.TryParse(bm.Groups["no"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var bn))
            {
                number = bn;
                v = bm.Groups["title"].Value.Trim();
            }
            else
            {
                var nm = TrailingNoteRx.Match(v);
                if (nm.Success && nm.Index > 0)
                {
                    notes.Insert(0, nm.Groups["note"].Value.Trim());
                    v = v[..nm.Index].TrimEnd();
                }
            }
        }

        v = v.Trim().TrimEnd(',', ';').Trim();
        return (v, number, string.Join("; ", notes.Where(x => x.Length > 0)));
    }

    // ---- dates ------------------------------------------------------------------------------

    private static List<int> YearsIn(string? s)
    {
        var list = new List<int>();
        if (string.IsNullOrEmpty(s)) return list;
        foreach (Match m in YearRx.Matches(s))
        {
            var y = int.Parse(m.Value, CultureInfo.InvariantCulture);
            if (!list.Contains(y)) list.Add(y);
        }
        return list;
    }

    private static int MonthNumber(string name)
    {
        var key = name.TrimEnd('.').ToLowerInvariant();
        string[] months = { "january", "february", "march", "april", "may", "june", "july", "august", "september", "october", "november", "december" };
        for (int i = 0; i < months.Length; i++)
            if (months[i] == key || (key.Length >= 3 && months[i].StartsWith(key, StringComparison.Ordinal)))
                return i + 1;
        return 0;
    }

    private static DateOnly? ResolveDate(Block b, List<int> titleYears, List<int> fileYears, int prevMonth, int prevYear, List<string> warnings)
    {
        var m = b.Match;
        int month = MonthNumber(m.Groups["month"].Value);
        if (month == 0) return null;
        int day = int.Parse(m.Groups["day"].Value, CultureInfo.InvariantCulture);

        // Year.
        int year;
        if (m.Groups["year"].Success)
        {
            year = int.Parse(m.Groups["year"].Value, CultureInfo.InvariantCulture);
        }
        else
        {
            var pool = titleYears.Count > 0 ? titleYears : fileYears;
            string source;
            if (prevYear > 0)
            {
                year = month < prevMonth ? prevYear + 1 : prevYear;   // a December sheet running into January
                source = "previous service";
            }
            else if (pool.Count > 0)
            {
                year = pool[0];
                source = titleYears.Count > 0 ? "sheet title" : "file name";
            }
            else
            {
                year = DateTime.Today.Year;
                source = "current year; none was found in the sheet title or file name";
            }
            warnings.Add($"The heading \"{Trunc(b.Heading)}\" has no year; used {year} (from the {source}).");
        }

        // A year that is not mentioned in the title, on a date that is not a Sunday, is probably a typo
        // (for example "May 24, 2025" on a May 2026 sheet).
        var knownYears = titleYears.Count > 0 ? titleYears : new List<int>();
        if (m.Groups["year"].Success && knownYears.Count > 0 && !knownYears.Contains(year))
        {
            var fix = knownYears.FirstOrDefault(y => IsValid(y, month, day) && new DateOnly(y, month, day).DayOfWeek == DayOfWeek.Sunday);
            if (fix != 0 && IsValid(year, month, day) && new DateOnly(year, month, day).DayOfWeek != DayOfWeek.Sunday)
            {
                warnings.Add($"The heading \"{Trunc(b.Heading)}\" says {year}, but the sheet title says {string.Join("/", knownYears)}; used {fix} (that date is a Sunday).");
                year = fix;
            }
            else
            {
                warnings.Add($"The year {year} in the heading \"{Trunc(b.Heading)}\" does not match the sheet title ({string.Join("/", knownYears)}).");
            }
        }

        if (IsValid(year, month, day)) return new DateOnly(year, month, day);

        // Impossible day such as "May 43": try the digits one at a time and accept a single day that is a Sunday.
        var digits = m.Groups["day"].Value;
        var candidates = new List<int>();
        for (int i = 0; i < digits.Length && digits.Length > 1; i++)
        {
            var alt = digits.Remove(i, 1);
            if (int.TryParse(alt, NumberStyles.None, CultureInfo.InvariantCulture, out var d) && IsValid(year, month, d)
                && new DateOnly(year, month, d).DayOfWeek == DayOfWeek.Sunday && !candidates.Contains(d))
                candidates.Add(d);
        }
        if (candidates.Count == 1)
        {
            warnings.Add($"\"{Trunc(b.Heading)}\" is not a real date; read it as {new DateOnly(year, month, candidates[0]):MMMM d, yyyy} (the only nearby Sunday).");
            return new DateOnly(year, month, candidates[0]);
        }
        return null;
    }

    private static bool IsValid(int year, int month, int day) =>
        year is >= 1 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month);

    private static string Trunc(string s) => s.Length <= 50 ? s : s[..50] + "...";
}
