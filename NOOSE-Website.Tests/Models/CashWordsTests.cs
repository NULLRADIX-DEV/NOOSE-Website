using NOOSE_Website.Data.Entities.Kasse;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Kasse;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>What the cash pages say; every amount comes from the ledger as the service folded it.</summary>
public sealed class CashWordsTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Local);

    private static KassenBuchungDisplay Row(string id, KassenBuchungArt kind, decimal amount, decimal delta, decimal after, int daysAgo, string? reason = null,
        string by = "a", string? request = null)
        => new(new KassenBuchung
        {
            Id = id, CaseNumber = $"KB-{id}", Account = KassenKonto.Gruengeld, Kind = kind, Amount = amount, Reason = reason, BookedById = by,
            Timestamp = Now.AddDays(-daysAgo).ToUniversalTime(),
        }, by == "a" ? "Falke" : "Greif", delta, after, request, request is null ? null : "FIN-1");

    private static IReadOnlyList<KassenBuchungDisplay> Ledger =>
    [
        Row("3", KassenBuchungArt.Korrektur, 900m, -50m, 900m, 0, "Abgleich"),
        Row("2", KassenBuchungArt.Auszahlung, 50m, -50m, 950m, 0, "Funkgerät", "b", "antrag-1"),
        Row("1", KassenBuchungArt.Einzahlung, 1_000m, 1_000m, 1_000m, 3),
    ];

    [Fact]
    public void Bookings_stand_under_their_days_with_sign_and_reason()
    {
        var days = CashWords.Days(Ledger, null, 20, Now);

        Assert.Equal(2, days.Count);
        Assert.Equal(new[] { 2, 1 }, days.Select(d => d.Rows.Count));
        Assert.Equal(new[] { "Abgleich", "Funkgerät", "Einzahlung ohne Grund" }, days.SelectMany(d => d.Rows).Select(r => r.Title));
        Assert.Equal(new[] { Money.Signed(-50m), Money.Signed(-50m), Money.Signed(1_000m) }, days.SelectMany(d => d.Rows).Select(r => r.Shown));
        Assert.Contains("Stand gesetzt", days[0].Rows[0].Note, StringComparison.Ordinal);
        Assert.Equal(("Antrag", "/finanzierungen/antrag-1"), days[0].Rows[1].Also);
        Assert.Null(days[0].Rows[0].Also);
    }

    [Fact]
    public void A_filter_by_agent_leaves_the_balance_curve_whole()
    {
        var days = CashWords.Days(Ledger, "b", 20, Now);

        Assert.Equal("Funkgerät", Assert.Single(Assert.Single(days).Rows).Title);
        Assert.Equal(1, CashWords.Count(Ledger, "b"));
        // three balances, the filter hides rows only
        Assert.Equal(3, ((int[])days[0].Rows[0].Scene!.Data!["values"]!).Length);
        Assert.Equal(new[] { "Falke", "Greif" }, CashWords.Bookers(Ledger).Select(b => b.Name));
    }

    [Fact]
    public void Older_bookings_come_on_demand()
        => Assert.Equal(new[] { "Abgleich" }, CashWords.Days(Ledger, null, 1, Now).SelectMany(d => d.Rows).Select(r => r.Title));

    [Fact]
    public void The_curve_ends_at_the_newest_booking_and_marks_the_chosen_one()
    {
        var today = CashWords.Curve(Ledger);
        Assert.Equal(2, today.Data!["current"]);
        Assert.Equal(new[] { Money.Format(1_000m), Money.Format(950m), Money.Format(900m) }, today.Labels!.Select(l => l.Text));

        Assert.Equal(0, CashWords.Curve(Ledger, 2).Data!["current"]);
    }

    [Fact]
    public void A_long_ledger_moves_the_window_to_the_chosen_booking()
    {
        var ledger = Enumerable.Range(0, 40).Select(i => Row(i.ToString(), KassenBuchungArt.Einzahlung, 1m, 1m, 40 - i, i)).ToList();

        var oldest = CashWords.Curve(ledger, 39);

        Assert.Equal(CashWords.CurveLimit, ((int[])oldest.Data!["values"]!).Length);
        Assert.Equal(0, oldest.Data!["current"]);
        Assert.Equal(Money.Format(1m), oldest.Labels![0].Text);
    }

    [Theory]
    [InlineData(100, 40, "Im Grüngeld liegen 100")]
    [InlineData(100, 100, "Im Grüngeld liegen 100")]
    [InlineData(100, -20, "So viel ist nicht da")]
    public void The_sentence_while_typing_says_what_stays(int now, int after, string start)
        => Assert.StartsWith(start, CashWords.Projection(KassenKonto.Gruengeld, now, after), StringComparison.Ordinal);

    [Fact]
    public void A_missing_cover_is_named_with_its_amount()
    {
        BountyCoverage black = new(KassenKonto.Schwarzgeld, 500m, 200m), green = new(KassenKonto.Gruengeld, 0m, 900m);

        var missing = CashWords.Bounties([black, green]).Topics[0];
        Assert.Equal($"Im Schwarzgeld fehlen {Money.Format(300m)}, wenn alles fällig wird.", missing.Sentence);
        Assert.True(missing.Rows[0].Urgent);

        Assert.Contains("beide Kassen decken alles", CashWords.Bounties([black with { Balance = 900m }, green]).Topics[0].Sentence, StringComparison.Ordinal);
        Assert.Equal("Gerade ist kein Kopfgeld versprochen.", CashWords.Bounties([green]).Topics[0].Sentence);
        Assert.Empty(CashWords.Bounties(null).Topics[0].Rows);
    }

    [Fact]
    public void A_booking_says_what_for_and_a_correction_says_the_new_balance()
    {
        Assert.Equal(Money.Format(900m), BookingRecord.Name(Ledger[0]));
        Assert.Equal(Money.Signed(-50m), BookingRecord.Name(Ledger[1]));
        Assert.Equal("Funkgerät, bezahlt aus dem Grüngeld.", BookingRecord.Sentence(Ledger[1]));
        Assert.Equal("In das Grüngeld eingezahlt, ohne Angabe woher.", BookingRecord.Sentence(Ledger[2]));
        Assert.Equal(3, BookingRecord.Facts(Ledger[1], Now).Count);
    }

    [Fact]
    public void The_booking_leads_to_its_request()
    {
        var links = BookingRecord.Sections(Ledger[1].Buchung);
        var profile = BookingRecord.Topics(Ledger[1], [], links)[0];

        Assert.Contains(profile.Entries!, e => e.Href == "/finanzierungen/antrag-1");
        Assert.DoesNotContain(BookingRecord.Topics(Ledger[2], [], links)[0].Entries!, e => e.Href?.StartsWith("/finanzierungen", StringComparison.Ordinal) == true);
    }
}
