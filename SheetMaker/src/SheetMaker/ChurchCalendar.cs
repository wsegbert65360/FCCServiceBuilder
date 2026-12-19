namespace SheetMaker;

/// <summary>Church calendar dates worked out for any year. No internet, no lookup tables.</summary>
public static class ChurchCalendar
{
    /// <summary>Western (Gregorian) Easter Sunday, by the Anonymous Gregorian algorithm.</summary>
    public static DateOnly Easter(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100, d = b / 4, e = b % 4;
        int f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
        int month = (h + l - 7 * m + 114) / 31;
        int day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }

    public static DateOnly PalmSunday(int year) => Easter(year).AddDays(-7);
    public static DateOnly MaundyThursday(int year) => Easter(year).AddDays(-3);
    public static DateOnly GoodFriday(int year) => Easter(year).AddDays(-2);
    public static DateOnly ChristmasEve(int year) => new(year, 12, 24);

    /// <summary>The 4th Sunday before December 25 (Nov 27 when Dec 25 is a Sunday).</summary>
    public static DateOnly FirstSundayOfAdvent(int year)
    {
        var christmas = new DateOnly(year, 12, 25);
        int back = christmas.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)christmas.DayOfWeek;
        return christmas.AddDays(-back - 21);
    }

    /// <summary>A note for the date heading, such as "Easter Sunday", or "" for an ordinary Sunday.</summary>
    public static string NoteFor(DateOnly date)
    {
        int y = date.Year;
        var notes = new List<string>();
        if (date == PalmSunday(y)) notes.Add("Palm Sunday");
        if (date == MaundyThursday(y)) notes.Add("Maundy Thursday");
        if (date == GoodFriday(y)) notes.Add("Good Friday");
        if (date == Easter(y)) notes.Add("Easter Sunday");

        var advent1 = FirstSundayOfAdvent(y);
        string[] ordinals = { "First", "Second", "Third", "Fourth" };
        for (int n = 0; n < 4; n++)
            if (date == advent1.AddDays(7 * n)) notes.Add($"{ordinals[n]} Sunday of Advent");

        if (date == ChristmasEve(y)) notes.Add("Christmas Eve service");
        if (date.Month == 12 && date.Day == 25) notes.Add("Christmas Day");
        return string.Join(" / ", notes);
    }

    /// <summary>True for the dates that get an Advent Candle line (the four Sundays of Advent and Christmas Eve).</summary>
    public static bool HasAdventCandle(DateOnly date)
    {
        var first = FirstSundayOfAdvent(date.Year);
        return (date >= first && date <= ChristmasEve(date.Year) && date.DayOfWeek == DayOfWeek.Sunday)
               || date == ChristmasEve(date.Year);
    }

    /// <summary>Every service in a month: each Sunday, plus Maundy Thursday, Good Friday and Christmas Eve
    /// when they fall in that month. In date order, one entry per date.</summary>
    public static List<DateOnly> ServiceDates(int year, int month)
    {
        var dates = new SortedSet<DateOnly>();
        int days = DateTime.DaysInMonth(year, month);
        for (int d = 1; d <= days; d++)
        {
            var date = new DateOnly(year, month, d);
            if (date.DayOfWeek == DayOfWeek.Sunday) dates.Add(date);
        }
        foreach (var special in new[] { MaundyThursday(year), GoodFriday(year), ChristmasEve(year) })
            if (special.Month == month) dates.Add(special);
        return dates.ToList();
    }
}
