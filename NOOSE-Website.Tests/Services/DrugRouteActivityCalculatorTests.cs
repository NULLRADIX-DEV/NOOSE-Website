using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services.Statistics;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>Figures behind the sightings of a drug route.</summary>
public sealed class DrugRouteActivityCalculatorTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 18, 0, 0, DateTimeKind.Utc);

    private static readonly StatisticsScope Month = new(TestScopes.Leader, StatisticsRange.Days30);

    private static SightingPoint Point(DateTime at, int count, string? key = null, string name = "Ganze Route")
        => new(at, count, key, name);

    [Fact]
    public void Average_and_peak_are_per_sighting()
    {
        var figures = DrugRouteActivityCalculator.Figures(
            [Point(Now.AddHours(-3), 0), Point(Now.AddHours(-1), 9), Point(Now.AddHours(-2), 3)]);

        Assert.Equal(3, figures.Sightings);
        Assert.Equal(4, figures.Average);
        Assert.Equal(9, figures.Peak);
        Assert.Equal(Now.AddHours(-1), figures.LastAt);
    }

    [Fact]
    public void No_sighting_gives_empty_figures()
    {
        var activity = DrugRouteActivityCalculator.Build([], Month, Now);

        Assert.Equal(SightingFigures.Empty, activity.Total);
        Assert.Empty(activity.Dates);
        Assert.True(activity.Busy.IsEmpty);
        Assert.Empty(activity.Groups);
    }

    [Fact]
    public void Days_without_a_sighting_are_left_out_and_an_empty_route_counts_as_zero()
    {
        var activity = DrugRouteActivityCalculator.Build(
            [Point(Now.AddDays(-10), 4), Point(Now.AddDays(-10), 8), Point(Now.AddDays(-2), 0)], Month, Now);

        Assert.Equal([Now.Date.AddDays(-10), Now.Date.AddDays(-2)], activity.Dates);
        Assert.Equal([6d, 0d], activity.Trend[0].Values);
        Assert.Equal([8d, 0d], activity.Trend[1].Values);
    }

    [Fact]
    public void Older_sightings_fall_out_of_the_window()
    {
        var activity = DrugRouteActivityCalculator.Build(
            [Point(Now.AddDays(-60), 40), Point(Now.AddDays(-1), 2)], Month, Now);

        Assert.Equal(1, activity.Total.Sightings);
        Assert.Equal(2, activity.Total.Peak);
    }

    [Fact]
    public void Busy_hours_average_in_local_time()
    {
        var at = new DateTime(2026, 12, 21, 20, 15, 0, DateTimeKind.Utc);
        var local = at.ToLocalTime();

        var busy = DrugRouteActivityCalculator.BusyHours([Point(at, 4), Point(at.AddMinutes(10), 7)]);

        Assert.Equal(6, busy.Cells[((int)local.DayOfWeek + 6) % 7][local.Hour]);
        Assert.Equal(6, busy.Max);
        Assert.Equal(6, busy.Cells.Sum(row => row.Sum()));
    }

    [Fact]
    public void Groups_keep_stations_apart_and_put_the_busiest_first()
    {
        var groups = DrugRouteActivityCalculator.Groups(
        [
            Point(Now, 2, "s1", "Hafen"), Point(Now, 4, "s1", "Hafen"),
            Point(Now, 9, "s2", "Hafen"), Point(Now, 1),
        ]);

        Assert.Equal(["s2", "s1", null], groups.Select(g => g.Key));
        Assert.Equal(3, groups[1].Figures.Average);
        Assert.Equal("Ganze Route", groups[2].Name);
    }
}
