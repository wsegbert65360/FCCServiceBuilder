using System.Text.RegularExpressions;
using SheetMaker.Parsing;

namespace SheetMaker;

/// <summary>Opens an existing monthly sheet (hand-made or made here) so it can be changed and saved again.
/// Uses the same parser as FCC Service Builder.</summary>
public static class SheetReader
{
    private static readonly Regex DatePrefix = new(
        @"^[A-Za-z]+\.?\s+\d{1,2}(?:st|nd|rd|th)?(?:\s*[,.]\s*\d{4})?\s*[,.]?\s*", RegexOptions.Compiled);

    private static readonly Regex AdventRx = new(@"^Advent\s+Candle\s*:\s*(?<v>.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>The song as typed on the sheet ("When the Saints Go Marching In (not in hymnal)"), so notes keep
    /// their brackets; falls back to the parsed title and number.</summary>
    private static string AsWritten(ServiceDay svc, SongLine song, HashSet<int> used)
    {
        var rx = new Regex("^" + Regex.Escape(song.Label) + @"(?:\s*:\s*|\s+)(?<v>.+)$", RegexOptions.IgnoreCase);
        for (int i = 0; i < svc.SheetLines.Count; i++)
        {
            if (used.Contains(i)) continue;
            var m = rx.Match(svc.SheetLines[i]);
            if (m.Success && m.Groups["v"].Value.Contains(song.Title, StringComparison.Ordinal))
            {
                used.Add(i);
                return m.Groups["v"].Value.Trim();
            }
        }
        return song.DisplayText + (song.Note is { Length: > 0 } n ? " " + n : "");
    }

    public static MonthPlan Read(string path, out List<string> warnings)
    {
        var sheet = SheetParser.Parse(path);
        warnings = new List<string>(sheet.Warnings);
        var plan = new MonthPlan();

        foreach (var svc in sheet.Services)
        {
            var e = new ServiceEntry
            {
                Date = svc.Date,
                Note = DatePrefix.Replace(svc.DateHeading, "").Trim(),
                Sermon = svc.Sermon ?? "",
                Scripture = svc.Scripture ?? "",
                ChildrenSermon = svc.ChildrenSermon ?? "",
                CallToWorship = string.Join(Environment.NewLine, svc.CallToWorship.Select(c => $"{c.Role}: {c.Text}")),
            };

            var other = new List<string>();
            var used = new HashSet<int>();
            foreach (var song in svc.Songs.Where(x => !x.FromMonthEnd))
            {
                var text = AsWritten(svc, song, used);
                switch (song.Role)
                {
                    case SongRole.Praise when e.Praise.Length == 0: e.Praise = text; break;
                    case SongRole.Prayer when e.Prayer.Length == 0: e.Prayer = text; break;
                    case SongRole.Communion when e.Communion.Length == 0: e.Communion = text; break;
                    case SongRole.Invitation when e.Invitation.Length == 0: e.Invitation = text; break;
                    default: other.Add($"{song.Label}: {text}"); break;
                }
            }
            foreach (var line in svc.IgnoredLines)
            {
                var m = AdventRx.Match(line);
                if (m.Success && e.AdventCandle.Length == 0) e.AdventCandle = m.Groups["v"].Value.Trim();
                else other.Add(line);
            }
            e.OtherLines = string.Join(Environment.NewLine, other);
            plan.Services.Add(e);
        }

        var closing = sheet.Services.SelectMany(s => s.Songs).FirstOrDefault(s => s.FromMonthEnd && s.Role == SongRole.Closing);
        if (closing != null) plan.ClosingSong = closing.DisplayText;

        plan.SortServices();
        return plan;
    }
}
