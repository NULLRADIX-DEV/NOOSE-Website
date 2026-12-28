using System.Text.Json;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

public class DashboardScenesTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private static InventoryCell Cell(DashboardRecordType type, int count, bool? restricted = false, bool done = false,
        RecencyLevel recency = RecencyLevel.Fresh)
        => new(type, done, type == DashboardRecordType.Taskforce ? null : Classification.Unknown,
            type == DashboardRecordType.Person ? HazardLevel.High : null, recency, restricted, count);

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static JsonElement Data(Scene scene) => Parse(scene.ToAttribute()).GetProperty("data");

    private static IReadOnlyList<DistributionSegment> Kinds(params int[] counts)
        => counts.Select((n, i) => new DistributionSegment($"Art {i}", n)).ToList();

    [Fact]
    public void One_particle_stands_for_n_records_above_6000()
    {
        var cells = DashboardScenes.Cells(
            [Cell(DashboardRecordType.Person, 12_999), Cell(DashboardRecordType.Operation, 1)], leadership: true);

        var per = DashboardScenes.PerDot(DashboardScenes.Total(cells));
        var cube = Parse(DashboardScenes.Cube(cells)).EnumerateArray().ToList();

        Assert.Equal(3, per);
        Assert.Equal("Jeder Punkt steht für 3 Akten.", DashboardWording.DotSentence(per));
        Assert.InRange(cube.Sum(c => c.GetProperty("zahl").GetInt32()), 1, 7200);
        // true figures travel
        Assert.Equal(13_000, cube.Sum(c => c.GetProperty("echt").GetInt32()));
        Assert.All(cube, c => Assert.True(c.GetProperty("zahl").GetInt32() >= 1));
        Assert.Equal(1, DashboardScenes.PerDot(6000));
        Assert.Equal("Jeder Punkt ist eine Akte.", DashboardWording.DotSentence(1));
    }

    [Fact]
    public void More_than_forty_requests_scale_the_balls()
    {
        Assert.Equal(1, DashboardScenes.PerBall(Kinds(30, 10)));

        var kinds = Kinds(30, 15, 1, 0);
        var data = Data(DashboardScenes.Balls(kinds));

        Assert.Equal(2, DashboardScenes.PerBall(kinds));
        Assert.Equal(new[] { 15, 8, 1, 0 }, data.GetProperty("antraege").EnumerateArray().Select(a => a[1].GetInt32()));
        Assert.Equal(new[] { 30, 15, 1, 0 }, data.GetProperty("echt").EnumerateArray().Select(a => a.GetInt32()));
        Assert.Equal("Jede Kugel steht für 2 Anträge.", DashboardWording.BallSentence(2));
    }

    [Fact]
    public void More_than_ninety_changes_a_day_scale_the_beads()
    {
        var day = new DateOnly(2026, 12, 27);
        IReadOnlyList<ChartDay> days = [new(day.AddDays(-2), 0), new(day.AddDays(-1), 1), new(day, 200)];

        var data = Data(DashboardScenes.Beads(days));

        Assert.Equal(3, DashboardScenes.PerBead(days));
        Assert.Equal(new[] { 0, 1, 67 }, data.GetProperty("werte").EnumerateArray().Select(a => a.GetInt32()));
        Assert.Equal(new[] { 0, 1, 200 }, data.GetProperty("echt").EnumerateArray().Select(a => a.GetInt32()));
        Assert.Equal(1, DashboardScenes.PerBead([new(day, 90)]));
        Assert.Null(DashboardWording.BeadSentence(1));
    }

    [Fact]
    public void Orders_a_viewer_may_not_see_are_absent()
    {
        IReadOnlyList<InventoryCell> inventory =
            [Cell(DashboardRecordType.Person, 3, restricted: true), Cell(DashboardRecordType.Person, 2)];

        var cells = DashboardScenes.Cells(inventory, leadership: false);

        Assert.DoesNotContain(DashboardScenes.Orders(inventory, leadership: false), o => o.Name == "Freigabe");
        Assert.DoesNotContain(DashboardScenes.Figures(cells, leadership: false), f => f.Name == "Eingestufte Akten");
        // key stays away
        Assert.DoesNotContain("\"zu\"", DashboardScenes.Cube(cells), StringComparison.Ordinal);
        Assert.Equal(5, Assert.Single(cells).Count);

        var led = DashboardScenes.Cells(inventory, leadership: true);
        Assert.Contains(DashboardScenes.Orders(inventory, leadership: true), o => o.Name == "Freigabe");
        Assert.Equal(3, DashboardScenes.Figures(led, leadership: true).Single(f => f.Name == "Eingestufte Akten").Count);
    }

    [Fact]
    public void Own_pulse_is_titled_Deine_Änderungen()
    {
        Assert.Equal("Deine Änderungen", DashboardWording.PulseHeading(ownOnly: true));
        Assert.Equal("Was ist im Dienst los?", DashboardWording.PulseHeading(ownOnly: false));
    }

    [Fact]
    public void Kinds_of_records_fall_into_the_groups_of_the_picture()
    {
        var cells = DashboardScenes.Cells(
        [
            Cell(DashboardRecordType.Faction, 1), Cell(DashboardRecordType.PersonGroup, 2), Cell(DashboardRecordType.Party, 3),
            Cell(DashboardRecordType.Case, 4), Cell(DashboardRecordType.Case, 5, done: true),
            Cell(DashboardRecordType.Taskforce, 1), Cell(DashboardRecordType.DrugRoute, 2),
        ], leadership: false);

        Assert.Equal(6, DashboardScenes.Count(cells, "art", "organisationen"));
        Assert.Equal(4, DashboardScenes.Count(cells, "art", "offen"));
        Assert.Equal(5, DashboardScenes.Count(cells, "art", "fertig"));
        Assert.Equal(3, DashboardScenes.Count(cells, "art", "sonstige"));
        Assert.Equal(1, DashboardScenes.Count(cells, "einstufung", "ohne"));
    }

    [Fact]
    public void A_short_history_is_padded_to_eight_scores()
    {
        var trace = DashboardScenes.Trace([0, 50], 50);

        Assert.Equal(new[] { 15, 15, 15, 15, 15, 15, 15, 50 }, trace.Values);
        Assert.Equal(50, trace.Score);
        Assert.Equal(8, DashboardScenes.Trace(null, 30).Values.Count);
    }

    [Theory]
    [InlineData(0, 0, "Gerade ist nichts fällig, kein Antrag wartet auf eine Entscheidung.")]
    [InlineData(1, 1, "Ein Reminder steht an, ein Antrag wartet auf eine Entscheidung.")]
    [InlineData(4, 17, "4 Reminder stehen an, 17 Anträge warten auf eine Entscheidung.")]
    [InlineData(0, null, "Gerade ist nichts fällig.")]
    [InlineData(null, 1, "Ein Antrag wartet auf eine Entscheidung.")]
    public void The_sentence_follows_the_numbers(int? due, int? requests, string expected)
        => Assert.Equal(expected, DashboardWording.Summary(due, requests));

    [Fact]
    public void Follow_ups_come_most_overdue_first_and_at_most_five()
    {
        var due = Enumerable.Range(0, 7)
            .Select(i => new FollowupDashboardItem($"{i}", $"Akte {i}", null, Now.AddDays(-i), i == 0 ? null : "Prüfen"))
            .ToList();

        var lines = DashboardWording.Followups(due, Now);

        Assert.Equal(new[] { "Akte 6", "Akte 5", "Akte 4", "Akte 3", "Akte 2" }, lines.Select(l => l.Title));
        Assert.Equal("Prüfen, seit 21.12. überfällig", lines[0].Sub);
        Assert.All(lines, l => Assert.True(l.Pressing));
        Assert.Equal("Heute fällig", Assert.Single(DashboardWording.Followups(due.Take(1), Now)).Sub);
        var clock = ReminderTimes.Clock(Now.AddMinutes(1));
        Assert.Equal($"Heute um {clock}", Assert.Single(DashboardWording.Followups([due[0] with { DueAt = Now.AddMinutes(1), HasTime = true }], Now)).Sub);
    }

    [Fact]
    public void The_requests_line_names_the_first_kinds_that_wait()
    {
        IReadOnlyList<DistributionSegment> kinds = [new("Hochstufung", 1), new("Registrierung", 0), new("Taskforce", 3)];

        var line = DashboardWording.Requests(kinds, "/dashboard#kapitel-antraege", 4);

        Assert.Equal("4 offene Anträge", line?.Title);
        Assert.Equal("Darunter eine Hochstufung und 3 Taskforces", line?.Sub);
        Assert.Null(DashboardWording.Requests(Kinds(0, 0), "/dashboard", 4));
    }

    [Fact]
    public void First_steps_take_one_line_and_name_the_next_open_one()
    {
        Onboarding.Step[] steps =
        [
            new("a", "Erster", "Text eins", "Icon", "/profil", true),
            new("b", "Zweiter", "Text zwei", "Icon", "/handbuch", false),
            new("c", "Dritter", "Text drei", "Icon", null, false),
        ];

        Assert.Equal(new UrgentView("Erste Schritte, 1 von 3 erledigt", "Text zwei", "/handbuch", false), DashboardWording.FirstSteps(steps));
        Assert.Null(DashboardWording.FirstSteps(steps.Select(s => s with { Done = true }).ToList()));
        Assert.Null(DashboardWording.FirstSteps([]));
    }
}
