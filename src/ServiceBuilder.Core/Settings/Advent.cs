namespace ServiceBuilder.Core.Settings;

/// <summary>Advent dates, worked out for any year.</summary>
public static class Advent
{
    /// <summary>The 4th Sunday before December 25 (Nov 27 when Dec 25 is a Sunday).</summary>
    public static DateOnly FirstSunday(int year)
    {
        var christmas = new DateOnly(year, 12, 25);
        int back = christmas.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)christmas.DayOfWeek;
        return christmas.AddDays(-back - 21);
    }

    /// <summary>True from the first Sunday of Advent through December 25.</summary>
    public static bool IsChristmasSeason(DateOnly date) =>
        date >= FirstSunday(date.Year) && date <= new DateOnly(date.Year, 12, 25);
}
