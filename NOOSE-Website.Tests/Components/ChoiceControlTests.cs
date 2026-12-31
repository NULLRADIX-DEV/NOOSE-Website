using Bunit;
using Microsoft.AspNetCore.Components;
using NOOSE_Website.Components.Common.Nr;

namespace NOOSE_Website.Tests.Components;

/// <summary>Which control a choice becomes, and what the switches and the time hand on.</summary>
public sealed class ChoiceControlTests
{
    private static IReadOnlyList<(string Key, string Label)> Named(params string[] labels) => labels.Select(l => (l.ToLowerInvariant(), l)).ToList();

    private static readonly IReadOnlyList<(string Key, string Label)> States = Named("Geplant", "Laufend", "Abgeschlossen", "Abgebrochen");

    [Fact]
    public async Task Four_short_answers_stand_side_by_side()
    {
        await using var context = new BunitContext();
        string? picked = null;
        var choice = context.Render<ChoiceChips>(p => p.Add(c => c.Label, "Status").Add(c => c.Choices, States).Add(c => c.Value, "laufend")
            .Add(c => c.ValueChanged, (string v) => picked = v));

        Assert.Equal(4, choice.FindAll("fieldset.arten input[type=radio]").Count);
        await choice.FindAll("input")[2].ChangeAsync(new ChangeEventArgs { Value = "on" });
        Assert.Equal("abgeschlossen", picked);
    }

    [Theory]
    [InlineData(5, 4, false)]
    [InlineData(3, 24, false)]
    [InlineData(2, 5, true)]
    public async Task More_or_longer_answers_become_a_dropdown(int count, int length, bool list)
    {
        await using var context = new BunitContext();
        string? picked = null;
        var answers = Enumerable.Range(1, count).Select(i => ($"k{i}", new string('x', length))).ToList();
        var choice = context.Render<ChoiceChips>(p => p.Add(c => c.Label, "Rang").Add(c => c.Choices, answers).Add(c => c.Value, "k1").Add(c => c.List, list)
            .Add(c => c.ValueChanged, (string v) => picked = v));

        Assert.Empty(choice.FindAll("input"));
        Assert.Equal(choice.Find("label").GetAttribute("for"), choice.Find("select.feld").Id);
        await choice.Find("select").ChangeAsync(new ChangeEventArgs { Value = "k2" });
        Assert.Equal("k2", picked);
    }

    [Fact]
    public async Task An_open_answer_asks_for_one()
    {
        await using var context = new BunitContext();
        var choice = context.Render<ChoiceChips>(p => p.Add(c => c.Label, "Rang").Add(c => c.Choices, States).Add(c => c.List, true));

        Assert.Equal("Bitte wählen", choice.Find("option[disabled]").TextContent);
    }

    [Fact]
    public async Task On_and_off_is_a_switch()
    {
        await using var context = new BunitContext();
        (string Key, bool On)? flipped = null;
        var choice = context.Render<ChoiceChips>(p => p.Add(c => c.Label, "Leaderschaft").Add(c => c.Multiple, true).Add(c => c.Choices, Named("Leitung"))
            .Add(c => c.Toggled, ((string Key, bool On) t) => flipped = t));

        await choice.Find("input.schalter[role=switch]").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(("leitung", true), flipped);
        Assert.Empty(choice.FindAll("details"));
    }

    [Theory]
    [InlineData(0, "Alles")]
    [InlineData(2, "A, B")]
    [InlineData(5, "A, B und 3 weitere")]
    public async Task Many_switches_wait_in_a_list_that_says_what_is_on(int on, string expected)
    {
        await using var context = new BunitContext();
        var choice = context.Render<ChoiceChips>(p => p.Add(c => c.Label, "Zeige").Add(c => c.Multiple, true).Add(c => c.None, "Alles")
            .Add(c => c.Choices, Named("A", "B", "C", "D", "E", "F")).Add(c => c.Values, new[] { "a", "b", "c", "d", "e" }.Take(on).ToArray()));

        Assert.Equal(expected, choice.Find("summary").TextContent.Trim());
        Assert.Equal(6, choice.FindAll("details input.schalter").Count);
    }

    [Fact]
    public async Task A_typed_time_is_understood_and_nonsense_falls_back()
    {
        await using var context = new BunitContext();
        var heard = new List<TimeSpan?>();
        var time = context.Render<TimeInput>(p => p.Add(t => t.Time, new TimeSpan(9, 15, 0)).Add(t => t.TimeChanged, (TimeSpan? t) => heard.Add(t)));

        await time.Find("input").ChangeAsync(new ChangeEventArgs { Value = "1830" });
        Assert.Equal("18:30", time.Find("input").GetAttribute("value"));
        await time.Find("input").ChangeAsync(new ChangeEventArgs { Value = "bald" });
        Assert.Equal("18:30", time.Find("input").GetAttribute("value"));
        await time.Find("input").ChangeAsync(new ChangeEventArgs { Value = string.Empty });

        Assert.Equal([new TimeSpan(18, 30, 0), null], heard);
    }

    [Theory]
    [InlineData("2026-12-29", true, "2026-12-29T07:00")]
    [InlineData("2026-12-29T18:30", false, "2026-12-29T07:00")]
    public async Task Day_and_time_make_one_moment(string start, bool open, string expected)
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.ComponentFactories.AddStub<MudBlazor.MudDatePicker>();
        string? moment = null;
        var when = context.Render<WhenInput>(p => p.Add(w => w.Clock, true).Add(w => w.ClockOptional, true).Add(w => w.Label, "Tag").Add(w => w.Value, start)
            .Add(w => w.ValueChanged, (string v) => moment = v));

        Assert.Equal(open, string.IsNullOrEmpty(when.Find("input[data-uhrzeit]").GetAttribute("value")));
        await when.Find("input[data-uhrzeit]").ChangeAsync(new ChangeEventArgs { Value = "7" });
        Assert.Equal(expected, moment);
        await when.Find("input[data-uhrzeit]").ChangeAsync(new ChangeEventArgs { Value = string.Empty });
        Assert.Equal("2026-12-29", moment);
    }
}
