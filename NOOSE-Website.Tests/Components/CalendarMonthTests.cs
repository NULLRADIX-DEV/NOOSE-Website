using Bunit;
using Microsoft.AspNetCore.Components.Web;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Components.Duty.Nr;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Meetings;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Components;

/// <summary>The month under mouse and keyboard, and the heads of a meeting.</summary>
public sealed class CalendarMonthTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    private static readonly CalendarItemView[] None = [];

    private static BunitContext Context()
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    private static CalendarItemView Item(string id, DateOnly day, int? hour = null, CalendarTone tone = CalendarTone.Strong)
        => new(id, day, "Eintrag " + id, hour is { } h ? new TimeOnly(h, 0) : null) { Href = "/kalender/" + id, Tone = tone, Span = "Zeit " + id };

    [Fact]
    public async Task A_full_day_counts_the_rest_and_opens_beside_the_grid()
    {
        await using var context = Context();
        DateOnly? opened = null;
        CalendarItemView[] items =
            [Item("ruhig", Today, tone: CalendarTone.Quiet), Item("d", Today, 20), Item("a", Today, 9), Item("b", Today, 11), Item("c", Today, 15)];

        var grid = context.Render<MonthGrid>(p => p.Add(g => g.Month, Today).Add(g => g.Today, Today).Add(g => g.Items, items)
            .Add(g => g.OnDay, (DateOnly? day) => opened = day));
        var cell = grid.Find(".tag.heute");

        // by the clock, the quiet one last and therefore only counted
        Assert.Equal(["/kalender/a", "/kalender/b"], cell.QuerySelectorAll("a").Select(a => a.GetAttribute("href")!));
        Assert.Equal("3 weitere", cell.QuerySelector(".mehr-tage")!.TextContent);

        await grid.Find(".tag.heute .mehr-tage").ClickAsync(new MouseEventArgs());
        Assert.Equal(Today, opened);
    }

    [Fact]
    public async Task An_open_day_closes_with_escape()
    {
        await using var context = Context();
        DateOnly? opened = Today;
        var grid = context.Render<MonthGrid>(p => p.Add(g => g.Month, Today).Add(g => g.Items, None).Add(g => g.Open, Today)
            .Add(g => g.OnDay, (DateOnly? day) => opened = day)
            .Add(g => g.Sheet, day => $"<p>Blatt {day.Day}</p>"));

        Assert.Equal("Blatt 15", grid.Find("section.tagblatt p").TextContent);
        Assert.Equal("true", grid.Find(".tagtaste[aria-expanded=true]").GetAttribute("aria-expanded"));

        await grid.Find(".monat").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });
        Assert.Null(opened);
    }

    [Theory]
    [InlineData("ArrowRight", 16)]
    [InlineData("ArrowLeft", 14)]
    [InlineData("ArrowDown", 22)]
    [InlineData("ArrowUp", 8)]
    [InlineData("Home", 14)]
    [InlineData("End", 20)]
    public async Task One_day_is_reached_by_tab_and_the_arrows_walk_on(string key, int expected)
    {
        await using var context = Context();
        var grid = context.Render<MonthGrid>(p => p.Add(g => g.Month, Today).Add(g => g.Today, Today).Add(g => g.Items, None)
            .Add(g => g.OnDay, (DateOnly? _) => { }));

        Assert.StartsWith("Dienstag, 15. Dezember", Reached(grid), StringComparison.Ordinal);

        await grid.Find(".tagtaste[tabindex='0']").KeyDownAsync(new KeyboardEventArgs { Key = key });

        Assert.Contains($", {expected}. Dezember", Reached(grid), StringComparison.Ordinal);
    }

    private static string Reached(IRenderedComponent<MonthGrid> grid)
        => Assert.Single(grid.FindAll(".tagtaste[tabindex='0']")).GetAttribute("aria-label")!;

    [Fact]
    public async Task The_keyboard_turns_the_month()
    {
        await using var context = Context();
        DateOnly? turned = null;
        var grid = context.Render<MonthGrid>(p => p.Add(g => g.Month, Today).Add(g => g.Today, Today).Add(g => g.Items, None)
            .Add(g => g.OnDay, (DateOnly? _) => { })
            .Add(g => g.OnTurn, (DateOnly day) => turned = day));

        await grid.Find(".tagtaste[tabindex='0']").KeyDownAsync(new KeyboardEventArgs { Key = "PageDown" });

        Assert.Equal(new DateOnly(2027, 1, 15), turned);
    }

    [Fact]
    public async Task A_week_shows_seven_days_and_where_the_clock_stands()
    {
        await using var context = Context();
        CalendarItemView[] items = [Item("a", Today, 9), Item("b", Today, 15)];
        var grid = context.Render<MonthGrid>(p => p.Add(g => g.Month, Today).Add(g => g.Week, true).Add(g => g.Today, Today)
            .Add(g => g.Now, new TimeOnly(12, 0)).Add(g => g.Limit, 8).Add(g => g.Items, items));

        Assert.Equal(7, grid.FindAll("div.tag").Count);
        Assert.Equal("Zeit a", grid.Find(".tag.heute time").TextContent);
        var order = grid.Find(".tag.heute").Children.Where(c => c.LocalName == "a" || c.ClassList.Contains("jetzt")).Select(c => c.LocalName);
        Assert.Equal(["a", "span", "a"], order);
    }

    [Fact]
    public async Task Heads_are_lit_and_only_leadership_may_touch_them()
    {
        await using var context = Context();
        MeetingAttendanceRow[] rows =
        [
            new("1", "Falke", Rank.Director, MeetingAttendanceStatus.Present, MeetingAbsenceOrigin.None, null, null, null, null),
            new("2", "Specht", Rank.Trainee, MeetingAttendanceStatus.Open, MeetingAbsenceOrigin.None, null, null, null, null),
        ];
        var shown = context.Render<AttendanceHeads>(p => p.Add(h => h.Rows, rows));

        Assert.Empty(shown.FindAll("button"));
        Assert.Equal("Falke, anwesend", shown.Find(".da").GetAttribute("aria-label"));

        MeetingAttendanceRow? touched = null;
        var led = context.Render<AttendanceHeads>(p => p.Add(h => h.Rows, rows).Add(h => h.OnToggle, (MeetingAttendanceRow row) => touched = row));
        await led.Find("button[aria-pressed=false]").ClickAsync(new MouseEventArgs());

        Assert.Equal("2", touched!.AgentId);
    }
}
