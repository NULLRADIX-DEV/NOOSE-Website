using System.Security.Claims;
using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Financing;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>A funding request in a sentence, its next step for each viewer, and the words around the budget.</summary>
public sealed class FinancingRecordTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static ClaimsPrincipal Requester => ClaimsPrincipalBuilder.Agent("ich").WithRank(Rank.SpecialAgent).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal Colleague => ClaimsPrincipalBuilder.Agent("du").WithRank(Rank.SeniorSpecialAgent).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal Leader => ClaimsPrincipalBuilder.Agent("chef").WithRank(Rank.Director).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal Supervision => ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build();
    private static ClaimsPrincipal Demo => ClaimsPrincipalBuilder.Agent("demo").WithRank(Rank.Director).AsDemo().Build();
    private static ClaimsPrincipal Partner => ClaimsPrincipalBuilder.Agent("ich").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private static FinancingRequest Request(FinancingStatus status, int? granted = null) => new()
    {
        Id = "f1", CaseNumber = "FIN-1", AgentId = "ich", Status = status, CreatedAt = Now.AddDays(-2), Justification = "Für den Hafen.",
        RequestedGross = 12_000m, RequestedSubsidy = 9_600m, ApprovedSubsidy = granted is null ? null : 4_800m * granted.Value,
        Lines = [new FinancingRequestLine { Id = "l1", ItemName = "Schutzweste", UnitPrice = 6_000m, SubsidyPercent = 80, Quantity = 2, ApprovedQuantity = granted }],
    };

    private static FinancingBudgetStatus Budget(decimal consumed) => new("ich", "Luchs", Rank.SpecialAgent, 2026, 12, 10_000m, 0m, consumed, 50, false);

    [Theory]
    [InlineData(FinancingStatus.Requested, "auf eine Entscheidung.")]
    [InlineData(FinancingStatus.Approved, "noch nicht ausgezahlt.")]
    [InlineData(FinancingStatus.Withdrawn, "Luchs hat den Antrag zurückgezogen.")]
    public void A_sentence_says_how_it_stands(FinancingStatus status, string end)
        => Assert.EndsWith(end, FinancingRecord.Sentence(Request(status), "Luchs", Now), StringComparison.Ordinal);

    [Fact]
    public void The_amount_is_the_granted_one_once_decided()
    {
        Assert.StartsWith($"{Money.Format(9_600m)} für Luchs", FinancingRecord.Sentence(Request(FinancingStatus.Requested), "Luchs", Now), StringComparison.Ordinal);
        Assert.StartsWith($"{Money.Format(4_800m)} für dich", FinancingRecord.Sentence(Request(FinancingStatus.Approved, 1), null, Now), StringComparison.Ordinal);
        Assert.Equal("2× Schutzweste", FinancingRecord.Title(Request(FinancingStatus.Requested)));
        Assert.Equal("Schutzweste", FinancingRecord.Title(Request(FinancingStatus.Approved, 1)));
    }

    public static TheoryData<string, FinancingStatus, RequestStep> Steps => new()
    {
        { "Leader", FinancingStatus.Requested, RequestStep.Decide },
        { "Leader", FinancingStatus.Rejected, RequestStep.DecideAgain },
        { "Leader", FinancingStatus.Approved, RequestStep.Fulfil },
        { "Leader", FinancingStatus.Paid, RequestStep.None },
        { "Leader", FinancingStatus.Withdrawn, RequestStep.None },
        { "Requester", FinancingStatus.Requested, RequestStep.AddNote },
        { "Requester", FinancingStatus.Approved, RequestStep.None },
        { "Colleague", FinancingStatus.Requested, RequestStep.None },
        { "Supervision", FinancingStatus.Requested, RequestStep.None },
        { "Supervision", FinancingStatus.Approved, RequestStep.None },
        { "Demo", FinancingStatus.Requested, RequestStep.None },
        { "Partner", FinancingStatus.Requested, RequestStep.None },
    };

    private static ClaimsPrincipal Viewer(string name) => name switch
    {
        nameof(Leader) => Leader,
        nameof(Requester) => Requester,
        nameof(Colleague) => Colleague,
        nameof(Supervision) => Supervision,
        nameof(Demo) => Demo,
        _ => Partner,
    };

    [Theory]
    [MemberData(nameof(Steps))]
    public void The_next_step_belongs_to_who_may_take_it(string viewer, FinancingStatus status, RequestStep step)
    {
        var request = Request(status);
        Assert.Equal(step, FinancingRecord.NextStep(request, FinancingRights.Of(request, Viewer(viewer))));
    }

    [Fact]
    public void A_request_without_its_requester_cannot_be_decided()
    {
        var orphan = Request(FinancingStatus.Requested);
        orphan.AgentId = null;
        Assert.Equal(RequestStep.None, FinancingRecord.NextStep(orphan, FinancingRights.Of(orphan, Leader)));
    }

    [Fact]
    public void Only_readers_get_no_right_to_change_anything()
    {
        foreach (var viewer in new[] { Supervision, Demo, Partner })
        {
            var rights = FinancingRights.Of(Request(FinancingStatus.Requested), viewer);
            Assert.False(rights.Decide || rights.Delete || rights.OwnOpen, viewer.Identity?.Name);
        }
        Assert.True(FinancingRights.Of(Request(FinancingStatus.Requested), Requester).Delete);
        Assert.False(FinancingRights.Of(Request(FinancingStatus.Approved), Requester).Delete);
        Assert.False(FinancingRights.Of(Request(FinancingStatus.Paid), Leader).Delete);
    }

    [Fact]
    public void Without_the_basis_of_a_decision_no_budget_and_no_balance_shows()
    {
        var facts = FinancingRecord.Facts(Request(FinancingStatus.Requested), "Luchs", null);

        Assert.Equal(new[] { "Zuschuss", "Warenwert", "Beantragt von" }, facts.Select(f => f.Label));
        Assert.Contains(FinancingRecord.Facts(Request(FinancingStatus.Requested), "Luchs", new FinancingBasis(Budget(5_000m), 0m)),
            f => f.Label == "Budget übrig" && f.Urgent && f.Value == Money.Format(5_000m));
    }

    [Fact]
    public void Only_a_decider_reaches_the_booking_of_the_payout()
    {
        var paid = Request(FinancingStatus.Paid, 1);
        (paid.PaidAt, paid.KassenBuchungId) = (Now, "kb1");
        IReadOnlyList<EntryView> Profile(ClaimsPrincipal viewer)
            => FinancingRecord.Topics(paid, FinancingRights.Of(paid, viewer), [], FinancingRecord.Sections("f1", false)).Single(t => t.Key == OverviewTopics.Profile).Entries!;

        Assert.Contains(Profile(Leader), e => e.Href == "/kasse/buchung/kb1");
        Assert.DoesNotContain(Profile(Requester), e => e.Href is not null);
        Assert.DoesNotContain(Profile(Supervision), e => e.Href is not null);
    }

    [Fact]
    public void The_payout_says_what_the_cash_holds_now_and_afterwards()
    {
        var approved = Request(FinancingStatus.Approved, 1);
        var basis = new FinancingBasis(Budget(0m), 954_920m);

        Assert.Equal((954_920m, 950_120m), FinancingRecord.Payout(approved, basis));
        Assert.Equal($"Im Grüngeld liegen {Money.Format(954_920m)}, danach {Money.Format(950_120m)}.", FinancingRecord.PayoutSentence(approved, basis));
        var picture = FinancingRecord.PayoutPicture(approved, basis)!.ToAttribute();
        Assert.Contains("\"richtung\":-1", picture, StringComparison.Ordinal);
        Assert.Equal(picture, FinancingRecord.Topics(approved, FinancingRights.Of(approved, Leader), [], [], FinancingRecord.PayoutPicture(approved, basis))[0].Scene.ToAttribute());

        // paid already, or the money is missing
        Assert.Null(FinancingRecord.Payout(Request(FinancingStatus.Paid, 1), basis));
        Assert.Null(FinancingRecord.PayoutSentence(approved, new FinancingBasis(Budget(0m), 4_799m)));
    }

    /// <summary>The page reads the basis for deciders only; without it no word and no picture tells the balance.</summary>
    [Theory]
    [InlineData(nameof(Requester))]
    [InlineData(nameof(Colleague))]
    [InlineData(nameof(Supervision))]
    [InlineData(nameof(Demo))]
    [InlineData(nameof(Partner))]
    public void The_balance_stays_with_who_decides(string viewer)
    {
        var approved = Request(FinancingStatus.Approved, 1);

        Assert.False(FinancingRights.Of(approved, Viewer(viewer)).Decide);
        Assert.Null(FinancingRecord.PayoutSentence(approved, null));
        Assert.Null(FinancingRecord.PayoutPicture(approved, null));
    }

    [Fact]
    public void A_row_says_what_the_money_is_for()
    {
        var row = new FinancingRequestDisplay(Request(FinancingStatus.Requested), "Luchs");

        var view = FinancingRows.View(row, FinancingRows.OpenFirst, "Für den Hafen. Dort fehlt uns alles.", Now);
        Assert.Equal("Für den Hafen.", view.Place);
        Assert.Equal("Für den Hafen. Dort fehlt uns alles.", view.Preview.Summary);
        Assert.Contains("FIN-1", view.Preview.Hint, StringComparison.Ordinal);

        // without a word about it the row says since when it waits
        Assert.Contains("FIN-1", FinancingRows.View(row, FinancingRows.OpenFirst, null, Now).Place, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Für den Hafen.", false)]
    [InlineData("eins\nzwei\ndrei\nvier", false)]
    [InlineData("eins\nzwei\ndrei\nvier\nfünf", true)]
    [InlineData(null, false)]
    public void Only_a_reason_over_four_lines_unfolds(string? text, bool folds) => Assert.Equal(folds, ReasonWords.Long(text));

    [Fact]
    public void A_long_reason_in_one_piece_unfolds() => Assert.True(ReasonWords.Long(new string('a', 300)));

    [Theory]
    [InlineData(4_800, null)]
    [InlineData(4_799, "Es fehlen")]
    public void A_payout_needs_the_money_in_the_cash(int balance, string? problem)
    {
        var said = FinancingRecord.PayoutProblem(Request(FinancingStatus.Approved, 1), new FinancingBasis(Budget(0m), balance));

        if (problem is null)
        {
            Assert.Null(said);
        }
        else
        {
            Assert.Contains(problem, said, StringComparison.Ordinal);
        }
        Assert.NotNull(FinancingRecord.PayoutProblem(Request(FinancingStatus.Approved, 1), null));
        Assert.Contains("kein Zuschuss", FinancingRecord.PayoutProblem(Request(FinancingStatus.Approved, 0), new FinancingBasis(Budget(0m), 9_999m)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, 5_200, false, false)]
    [InlineData(1, 5_201, true, false)]
    [InlineData(0, 0, false, true)]
    public void The_decision_warns_exactly_above_the_remaining_budget(int granted, int consumed, bool tooMuch, bool nothing)
    {
        var verdict = FinancingRecord.Judge(Request(FinancingStatus.Requested), Budget(consumed), new Dictionary<string, int> { ["l1"] = granted });

        Assert.Equal((tooMuch, nothing), (verdict.TooMuch, verdict.Nothing));
    }

    [Fact]
    public void The_basket_says_who_pays_what_and_what_stays()
    {
        Assert.Contains($"Das FIB zahlt {Money.Format(4_800m)}, du {Money.Format(1_200m)}.", FinancingRecord.Basket(6_000m, 4_800m, Budget(0m)), StringComparison.Ordinal);
        Assert.Contains($"bleiben dir {Money.Format(5_200m)}", FinancingRecord.Basket(6_000m, 4_800m, Budget(0m)), StringComparison.Ordinal);
        Assert.Contains("Du kannst den Antrag stellen", FinancingRecord.Basket(6_000m, 4_800m, Budget(9_000m)), StringComparison.Ordinal);
    }

    [Fact]
    public void What_waits_for_a_decision_comes_first_and_the_oldest_before()
    {
        FinancingRequestDisplay Row(string id, FinancingStatus status, int daysAgo)
        {
            var request = Request(status);
            (request.Id, request.CreatedAt) = (id, Now.AddDays(-daysAgo));
            return new(request, "Luchs");
        }
        var rows = new[] { Row("bezahlt", FinancingStatus.Paid, 1), Row("offen-neu", FinancingStatus.Requested, 1), Row("genehmigt", FinancingStatus.Approved, 9), Row("offen-alt", FinancingStatus.Requested, 5) };

        Assert.Equal(new[] { "offen-alt", "offen-neu", "genehmigt", "bezahlt" }, FinancingRows.Ordered(rows, FinancingRows.OpenFirst).Select(r => r.Request.Id));
        Assert.StartsWith("Zwei Anträge warten auf eine Entscheidung", FinancingRows.Sentence(rows, 5m), StringComparison.Ordinal);
        Assert.Single(rows, r => FinancingRows.Matches(r, new FinancingFilter(FinancingStatus.Paid), "schutz"));
    }

    [Fact]
    public void Budgets_start_with_the_emptiest_glass()
    {
        var topic = Assert.Single(FinancingRows.Budgets([Budget(1_000m), Budget(12_000m) with { AgentId = "b", Codename = "Bär" }]));

        Assert.Equal(new[] { "Bär", "Luchs" }, topic.Lines.Select(l => l.Name));
        Assert.True(topic.Lines[0].Urgent);
        Assert.Equal("/personal/b?tab=finanzierung", topic.Lines[0].Href);
        Assert.Equal("Bär", Assert.Single(GlassPaging.Found(topic, "bä")).Name);
    }

    [Fact]
    public void The_sections_lead_back_to_the_list_the_viewer_reads()
    {
        Assert.Equal("/finanzierungen?tab=alle", FinancingRecord.Sections("f1", true)[0].Href);
        Assert.Equal("/finanzierungen", FinancingRecord.Sections("f1", false)[0].Href);
        // the old name of the overview
        Assert.Equal(OrgSections.Overview, FinancingRecord.Find(FinancingRecord.Sections("f1", true), "uebersicht").Slug);
        Assert.Equal(FinancingRecord.Comments, FinancingRecord.Find(FinancingRecord.Sections("f1", true), "kommentare").Slug);
    }
}
