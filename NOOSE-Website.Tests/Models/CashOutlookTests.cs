using System.Text.Json;
using NOOSE_Website.Data.Entities.Kasse;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Kasse;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Tests.Models;

/// <summary>How long the cash lasts, counted from real deposits and payouts.</summary>
public sealed class CashOutlookTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

    private const KassenBuchungArt In = KassenBuchungArt.Einzahlung;
    private const KassenBuchungArt Out = KassenBuchungArt.Auszahlung;
    private const KassenBuchungArt Set = KassenBuchungArt.Korrektur;

    private static CashOutlook Of(decimal balance, params (double DaysAgo, KassenBuchungArt Kind, decimal Amount)[] bookings)
        => CashOutlook.Of(bookings.Select(b => (Now.AddDays(-b.DaysAgo), b.Kind, b.Amount)).ToList(), balance, Now);

    [Fact]
    public void Spending_goes_on_as_in_the_last_thirty_days()
    {
        var outlook = Of(41_000m, (200, In, 90_000m), (45, Out, 60_000m), (20, Out, 10_000m), (3, Out, 20_000m));

        Assert.Equal((CashFate.RunsOut, 30, 30_000m, 0m, 41), (outlook.Fate, outlook.Days, outlook.Spent, outlook.Received, outlook.DaysLeft ?? -1));
        Assert.Equal(new DateOnly(2027, 2, 7), outlook.EmptyOn);
        Assert.Equal("Bei Ausgaben wie in den letzten 30 Tagen reicht das Geld noch etwa 41 Tage, bis zum 7. Februar.", CashWords.Lasts(outlook));
    }

    [Fact]
    public void Income_stretches_it_and_is_named()
    {
        var outlook = Of(10_000m, (90, In, 50_000m), (10, In, 15_000m), (5, Out, 45_000m));

        Assert.Equal(10, outlook.DaysLeft);
        Assert.Equal("Bei Einnahmen und Ausgaben wie in den letzten 30 Tagen reicht das Geld noch etwa zehn Tage, bis zum 7. Januar.", CashWords.Lasts(outlook));
    }

    [Fact]
    public void A_correction_is_neither_spending_nor_income()
    {
        var outlook = Of(500m, (60, In, 9_000m), (4, Set, 500m), (2, Set, 700m));

        Assert.Equal((CashFate.Idle, 0m, 0m), (outlook.Fate, outlook.Spent, outlook.Received));
        Assert.Equal("In den letzten 30 Tagen wurde nichts ausgegeben, das Geld bleibt also liegen.", CashWords.Lasts(outlook));
    }

    [Fact]
    public void More_income_than_spending_is_said_instead_of_a_day()
    {
        var more = Of(500m, (60, In, 9_000m), (4, In, 300m), (2, Out, 200m));
        Assert.Equal(CashFate.Covered, more.Fate);
        Assert.Null(more.DaysLeft);
        Assert.Null(more.EmptyOn);
        Assert.StartsWith("Es kommt mehr herein, als hinausgeht", CashWords.Lasts(more), StringComparison.Ordinal);

        var even = Of(500m, (60, In, 9_000m), (4, In, 200m), (2, Out, 200m));
        Assert.Equal("In den letzten 30 Tagen kam genauso viel herein, wie hinausging.", CashWords.Lasts(even));
    }

    [Theory]
    [InlineData(6.9, CashFate.Unknown)]
    [InlineData(7.1, CashFate.RunsOut)]
    public void A_young_cash_box_says_nothing_before_a_week(double age, CashFate fate)
        => Assert.Equal(fate, Of(900m, (age, In, 1_000m), (1, Out, 100m)).Fate);

    [Fact]
    public void A_cash_box_younger_than_a_month_counts_its_own_days_and_not_its_opening()
    {
        var outlook = Of(9_000m, (12.4, In, 10_000m), (6, Out, 1_000m));

        Assert.Equal((12, 0m, 108), (outlook.Days, outlook.Received, outlook.DaysLeft ?? -1));
        Assert.Contains("in den letzten zwölf Tagen", CashWords.Lasts(outlook), StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_boxes_bookings_ahead_and_far_days_break_nothing()
    {
        Assert.Equal("Die Kasse ist leer.", CashWords.Lasts(Of(0m)));
        Assert.Equal(CashFate.Empty, Of(0m, (40, In, 100m), (2, Out, 100m)).Fate);
        Assert.StartsWith("Wie lange das Geld reicht", CashWords.Lasts(Of(100m, (1, In, 100m))), StringComparison.Ordinal);
        // a booking dated tomorrow is no spending yet
        Assert.Equal(CashFate.Idle, Of(100m, (50, In, 200m), (-1, Out, 100m)).Fate);
        Assert.EndsWith("noch länger als zwei Jahre.", CashWords.Lasts(Of(9_000_000_000m, (50, In, 1m), (2, Out, 0.01m))), StringComparison.Ordinal);
        Assert.EndsWith("keinen ganzen Tag mehr.", CashWords.Lasts(Of(1m, (50, In, 1m), (2, Out, 9_000m))), StringComparison.Ordinal);
        Assert.Contains("noch etwa einen Tag, bis zum 29. Dezember.", CashWords.Lasts(Of(100m, (50, In, 1m), (2, Out, 3_000m))), StringComparison.Ordinal);
        Assert.EndsWith("bis zum 23. Januar 2028.", CashWords.Lasts(Of(391m, (50, In, 1m), (2, Out, 30m))), StringComparison.Ordinal);
    }

    [Fact]
    public void Both_boxes_together_are_one()
    {
        var both = CashOutlook.Together([Of(20_000m, (90, In, 1m), (3, Out, 30_000m)), Of(10_000m, (12, In, 1m), (3, In, 15_000m))], Now);

        Assert.Equal((CashFate.RunsOut, 30, 60), (both.Fate, both.Days, both.DaysLeft ?? -1));
        var topic = MoneyInsights.Cash(KasseStatistics.Empty with { TotalDeposits = 5m, Outlook = both },
            new PeriodWords(new StatisticsScope(default, StatisticsRange.Months12), Now)).Topics[0];
        Assert.StartsWith("Beide Kassen zusammen: Bei Einnahmen und Ausgaben", topic.Note, StringComparison.Ordinal);
        Assert.Equal(CashFate.Empty, CashOutlook.Together([], Now).Fate);
    }

    [Fact]
    public void The_curve_runs_on_to_the_empty_day_only_behind_the_newest_booking()
    {
        var ledger = Enumerable.Range(0, 40).Select(i => new KassenBuchungDisplay(new KassenBuchung { Id = $"{i}", Timestamp = Now.AddDays(-i) }, "Falke", -1m, 100 + i)).ToList();
        var outlook = Of(100m, (50, In, 1m), (2, Out, 100m));

        using var newest = JsonDocument.Parse(CashWords.Curve(ledger, outlook: outlook).ToAttribute());
        Assert.True(newest.RootElement.GetProperty("data").GetProperty("leer").GetBoolean());
        var labels = newest.RootElement.GetProperty("labels").EnumerateArray().Select(l => l.GetProperty("text").GetString()).ToList();
        Assert.Equal(CashWords.CurveLimit + 1, labels.Count);
        Assert.Equal("leer am 27. Januar", labels[^1]);

        using var older = JsonDocument.Parse(CashWords.Curve(ledger, 39, outlook).ToAttribute());
        Assert.False(older.RootElement.GetProperty("data").GetProperty("leer").GetBoolean());
        Assert.Equal(CashWords.CurveLimit, older.RootElement.GetProperty("labels").GetArrayLength());
    }
}
