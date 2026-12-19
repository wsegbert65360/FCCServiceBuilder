using System.Globalization;

namespace SheetMaker;

/// <summary>One dated service on the sheet and everything typed for it.</summary>
public sealed class ServiceEntry
{
    public DateOnly Date { get; set; }
    /// <summary>Text after the date on the heading line, e.g. "Easter Sunday" or "Baptism Sunday".</summary>
    public string Note { get; set; } = "";
    public string Sermon { get; set; } = "";
    public string Scripture { get; set; } = "";
    public string AdventCandle { get; set; } = "";
    public string Praise { get; set; } = "";
    public string Prayer { get; set; } = "";
    public string Communion { get; set; } = "";
    public string Invitation { get; set; } = "";
    public string ChildrenSermon { get; set; } = "";
    /// <summary>One line per speaker, each starting "Leader:", "People:" or "All:".</summary>
    public string CallToWorship { get; set; } = "";
    /// <summary>Anything else for this service, written as typed, one paragraph per line.</summary>
    public string OtherLines { get; set; } = "";

    public static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");

    /// <summary>"January 3, 2027" or "January 3, 2027 Easter Sunday".</summary>
    public string Heading
    {
        get
        {
            var h = Date.ToString("MMMM d, yyyy", Us);
            return string.IsNullOrWhiteSpace(Note) ? h : h + " " + Note.Trim();
        }
    }

    public string ListText =>
        Date.ToString("ddd MMM d", Us) + (string.IsNullOrWhiteSpace(Note) ? "" : "  -  " + Note.Trim());
}

/// <summary>A whole monthly sheet.</summary>
public sealed class MonthPlan
{
    public List<ServiceEntry> Services { get; } = new();
    /// <summary>The closing song for every service of the month, written once at the end of the sheet.</summary>
    public string ClosingSong { get; set; } = "";

    public static MonthPlan ForMonth(int year, int month)
    {
        var plan = new MonthPlan();
        foreach (var d in ChurchCalendar.ServiceDates(year, month))
            plan.Services.Add(new ServiceEntry { Date = d, Note = ChurchCalendar.NoteFor(d) });
        return plan;
    }

    /// <summary>"January 2027", or "November-December 2026" when the sheet runs over two months.</summary>
    public string MonthName
    {
        get
        {
            if (Services.Count == 0) return "";
            var first = Services.Min(s => s.Date);
            var last = Services.Max(s => s.Date);
            if (first.Month == last.Month && first.Year == last.Year)
                return first.ToString("MMMM yyyy", ServiceEntry.Us);
            if (first.Year == last.Year)
                return first.ToString("MMMM", ServiceEntry.Us) + "-" + last.ToString("MMMM yyyy", ServiceEntry.Us);
            return first.ToString("MMMM yyyy", ServiceEntry.Us) + "-" + last.ToString("MMMM yyyy", ServiceEntry.Us);
        }
    }

    public string Title(DateTime updated) =>
        $"{MonthName} worksheet-updated {updated.ToString("M/d/yyyy", ServiceEntry.Us)}";

    public void SortServices() => Services.Sort((a, b) => a.Date.CompareTo(b.Date));
}
