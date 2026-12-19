using Xunit;
using ServiceBuilder.Core.Settings;

namespace ServiceBuilder.Tests;

public class AdventTests
{
    [Theory]
    [InlineData(2024, "2024-12-01")]
    [InlineData(2025, "2025-11-30")]
    [InlineData(2026, "2026-11-29")]
    [InlineData(2027, "2027-11-28")]
    [InlineData(2028, "2028-12-03")]
    [InlineData(2029, "2029-12-02")]
    [InlineData(2030, "2030-12-01")]
    public void FirstSunday_matches_known_dates(int year, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), Advent.FirstSunday(year));

    [Fact]
    public void Christmas_on_a_Sunday_gives_Nov_27() =>
        Assert.Equal(new DateOnly(2022, 11, 27), Advent.FirstSunday(2022));

    [Theory]
    [InlineData("2026-11-22", false)]
    [InlineData("2026-11-29", true)]
    [InlineData("2026-12-24", true)]
    [InlineData("2026-12-25", true)]
    [InlineData("2026-12-26", false)]
    [InlineData("2027-01-03", false)]
    public void Season_boundaries(string date, bool expected) =>
        Assert.Equal(expected, Advent.IsChristmasSeason(DateOnly.Parse(date)));
}
