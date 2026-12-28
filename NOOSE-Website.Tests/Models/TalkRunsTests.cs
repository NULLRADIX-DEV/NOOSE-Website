using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

/// <summary>Days, runs and the mark for what is new in a conversation.</summary>
public sealed class TalkRunsTests
{
    // noon keeps every time zone of a test machine on the same day
    private static readonly DateTime Noon = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

    private static TalkLine Line(string id, string who, bool own, DateTime at) => new(id, who, own, at, $"Text {id}");

    [Fact]
    public void A_run_names_its_sender_once_until_a_pause()
    {
        var rows = TalkRuns.Of([Line("a", "Luchs", false, Noon), Line("b", "Luchs", false, Noon.AddMinutes(2)), Line("c", "Luchs", false, Noon.AddMinutes(20)),
            Line("d", "Falke", true, Noon.AddMinutes(21))], null, Noon);

        Assert.Equal([true, false, true, true], rows.Select(r => r.Head).ToArray());
        Assert.Equal(["Heute", null, null, null], rows.Select(r => r.Day).ToArray());
    }

    [Fact]
    public void Two_accounts_with_one_name_stay_apart()
    {
        var rows = TalkRuns.Of([Line("a", "Falke", false, Noon) with { WhoId = "1" }, Line("b", "Falke", false, Noon) with { WhoId = "2" }], null, Noon);

        Assert.All(rows, r => Assert.True(r.Head));
    }

    [Fact]
    public void Other_readers_open_a_new_run()
    {
        var rows = TalkRuns.Of([Line("a", "FIB", true, Noon) with { Mark = "An den Bewerber" }, Line("b", "FIB", true, Noon) with { Mark = "Nur intern sichtbar" }], null, Noon);

        Assert.True(rows[1].Head);
    }

    [Fact]
    public void A_new_day_and_the_mark_for_new_ones_open_a_run()
    {
        var rows = TalkRuns.Of([Line("a", "Luchs", false, Noon.AddDays(-1)), Line("b", "Luchs", false, Noon), Line("c", "Luchs", false, Noon.AddMinutes(1))], "c", Noon);

        Assert.Equal(["Gestern", "Heute", null], rows.Select(r => r.Day).ToArray());
        Assert.Equal([false, false, true], rows.Select(r => r.New).ToArray());
        Assert.All(rows, r => Assert.True(r.Head));
    }

    [Theory]
    [InlineData(0, "Heute")]
    [InlineData(-1, "Gestern")]
    [InlineData(-3, "Freitag, 25. Dezember")]
    [InlineData(-400, "Sonntag, 23. November 2025")]
    public void A_day_is_said_in_words(int days, string expected) => Assert.Equal(expected, TalkRuns.Day(Noon.AddDays(days), Noon));

    [Fact]
    public void An_edit_says_its_time_and_the_day_only_when_it_is_another()
    {
        var line = Line("a", "Falke", true, Noon);

        Assert.Null(TalkRuns.Edited(line));
        Assert.Equal($"bearbeitet {TalkRuns.Time(Noon.AddMinutes(5))}", TalkRuns.Edited(line with { EditedAt = Noon.AddMinutes(5) }));
        Assert.Equal($"bearbeitet {MonthWords.Moment(Noon.AddDays(2))}", TalkRuns.Edited(line with { EditedAt = Noon.AddDays(2) }));
    }

    [Fact]
    public void Only_what_came_after_the_newest_known_line_is_news()
    {
        var lines = new[] { Line("old", "Luchs", false, Noon), Line("a", "Luchs", false, Noon), Line("b", "Luchs", false, Noon) };

        Assert.Empty(TalkRuns.Since(lines, null));
        // an older page is no news
        Assert.Empty(TalkRuns.Since(lines, new HashSet<string> { "a", "b" }));
        Assert.Equal(["b"], TalkRuns.Since(lines, new HashSet<string> { "old", "a" }).Select(l => l.Id).ToArray());
    }

    [Fact]
    public void Waiting_begins_after_the_last_answer()
    {
        var (asked, answered, again, more) = (Line("1", "Bürger", false, Noon), Line("2", "FIB", true, Noon), Line("3", "Bürger", false, Noon), Line("4", "Bürger", false, Noon));

        Assert.Equal("3", TalkRuns.Unanswered([asked, answered, again, more]));
        Assert.Null(TalkRuns.Unanswered([asked, answered]));
        // everything is new then
        Assert.Null(TalkRuns.Unanswered([asked]));
        Assert.Null(TalkRuns.Unanswered([]));
    }
}
