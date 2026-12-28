using System.Runtime.CompilerServices;
using System.Text.Json;
using NOOSE_Website.Models.Absences;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Models;

/// <summary>Who is away, in words and as a strip of days; never why.</summary>
public sealed class AbsenceWordsTests
{
    // a Tuesday
    private static readonly DateOnly Today = new(2026, 12, 15);

    private static AbsenceRow Row(string name, int from, int to, string? reason = null)
        => new(name, $"id-{name}", name, Today.AddDays(from), Today.AddDays(to), to - from + 1, AbsenceCategory.Vacation, reason, null, null, false);

    [Fact]
    public void The_sentence_names_who_is_away_and_who_goes_next()
    {
        Assert.Equal("Heute fehlt niemand.", AbsenceWords.Sentence([], Today));
        Assert.Equal("Luchs fehlt bis Freitag. Als Nächstes geht Habicht, ab morgen.", AbsenceWords.Sentence([Row("Habicht", 1, 2), Row("Luchs", -2, 3)], Today));
        Assert.Equal("Heute fehlen Bär, Eule, Fuchs und zwei weitere.",
            AbsenceWords.Sentence([Row("Bär", 0, 1), Row("Eule", 0, 2), Row("Fuchs", 0, 3), Row("Greif", 0, 4), Row("Wolf", 0, 5)], Today));
    }

    [Fact]
    public void Two_overlapping_absences_count_one_agent_with_the_later_end()
        => Assert.Equal(Today.AddDays(6), Assert.Single(AbsenceWords.Away([Row("Luchs", -2, 1), Row("Luchs", 0, 6)], Today)).ToDate);

    [Theory]
    [InlineData(0, 0, "am 15.\u00a0Dezember")]
    [InlineData(0, 3, "vom 15. bis 18.\u00a0Dezember")]
    [InlineData(10, 20, "vom 25.\u00a0Dezember bis 4.\u00a0Januar 2027")]
    public void A_period_reads_like_a_sentence(int from, int to, string text)
        => Assert.Equal(text, AbsenceWords.Period(Today.AddDays(from), Today.AddDays(to), Today));

    [Fact]
    public void A_month_holds_every_gap_that_touches_it()
    {
        var rows = new[] { Row("Vorbei", -12, -10), Row("Jetzt", -1, 1), Row("Kommt", 5, 6), Row("Januar", 16, 30), Row("November", -40, -20) };

        Assert.Equal(new[] { "Jetzt", "Kommt", "Januar", "Vorbei" }, AbsenceWords.OfMonth(rows, Today, Today).Select(r => r.Codename));
        Assert.Equal("Im Dezember 2026 fehlen bisher vier Agenten.", AbsenceWords.MonthSentence(AbsenceWords.OfMonth(rows, Today, Today), Today, Today));
        Assert.Equal("Im November 2026 hat niemand gefehlt.", AbsenceWords.MonthSentence([], new DateOnly(2026, 11, 1), Today));
    }

    [Fact]
    public void The_month_of_the_address_survives_a_round_trip()
    {
        Assert.Equal(new DateOnly(2027, 1, 1), AbsenceWords.ReadMonth("2027-01", Today));
        Assert.Equal(new DateOnly(2026, 12, 1), AbsenceWords.ReadMonth("quatsch", Today));
        Assert.Equal("2027-01", AbsenceWords.KeyOf(new DateOnly(2027, 1, 1), Today));
        Assert.Null(AbsenceWords.KeyOf(new DateOnly(2026, 12, 1), Today));
    }

    [Fact]
    public void The_strip_carries_names_and_days_but_no_reason()
    {
        var scene = AbsenceWords.Strip([Row("Luchs", -20, 3, "Reha")], Today, Today, 0).ToAttribute();
        using var data = JsonDocument.Parse(scene);
        var strip = data.RootElement.GetProperty("data");

        Assert.DoesNotContain("Reha", scene, StringComparison.Ordinal);
        Assert.Equal("fehlband", strip.GetProperty("bild").GetString());
        Assert.Equal("""[["Luchs",0,17]]""", strip.GetProperty("reihen").GetRawText());
        // the first of December 2026 is a Tuesday
        Assert.Equal((31, 1, 14), (strip.GetProperty("tage").GetInt32(), strip.GetProperty("start").GetInt32(), strip.GetProperty("heute").GetInt32()));
    }

    [Theory]
    [InlineData(-3, -1, "ganze Zeitraum")]
    [InlineData(-1, 1, "beginnt in der Vergangenheit")]
    [InlineData(0, 1, null)]
    public void A_period_in_the_past_is_pointed_out(int from, int to, string? words)
    {
        var said = AbsenceWords.PastWarning(Today.AddDays(from).ToDateTime(TimeOnly.MinValue), Today.AddDays(to).ToDateTime(TimeOnly.MinValue), Today);

        Assert.Equal(words is null, said is null);
        Assert.Contains(words ?? string.Empty, said ?? string.Empty, StringComparison.Ordinal);
    }

    // ---------- the drawings of money and gaps ----------

    private static string Script(string name, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot", "nr", name));

    [Fact]
    public void The_stage_knows_both_drawings()
    {
        Assert.Contains("export const GELD = { stapel, speise, fehlband };", Script("geld-bilder.js"), StringComparison.Ordinal);
        Assert.Contains("...GELD,", Script("buehne.js"), StringComparison.Ordinal);
    }

    [Fact]
    public void Coins_show_the_whole_and_the_part_that_counts()
    {
        using var data = JsonDocument.Parse(MoneyScenes.Booked(-200m, 800m).ToAttribute());
        var drawn = data.RootElement.GetProperty("data");

        Assert.Equal(-1, drawn.GetProperty("richtung").GetInt32());
        Assert.Equal(1_000m, drawn.GetProperty("stapel")[0][1].GetDecimal());
        Assert.Equal(800m, drawn.GetProperty("stapel")[0][2].GetDecimal());
    }

    [Fact]
    public void A_chosen_position_beyond_the_first_page_of_stacks_is_still_shown()
    {
        var stacks = Enumerable.Range(0, 8).Select(i => new CoinStack($"P{i}", 1m, 1m)).ToList();
        using var data = JsonDocument.Parse(MoneyScenes.Stacks(stacks, 7).ToAttribute());
        var drawn = data.RootElement.GetProperty("data");

        Assert.Equal(2, drawn.GetProperty("stapel").GetArrayLength());
        Assert.Equal(1, drawn.GetProperty("current").GetInt32());
    }
}
