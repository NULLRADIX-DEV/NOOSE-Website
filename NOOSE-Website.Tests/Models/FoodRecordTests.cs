using System.Security.Claims;
using NOOSE_Website.Data.Entities.Food;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Food;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

/// <summary>A food request in a sentence, who hands out, and the words around the weekly limit.</summary>
public sealed class FoodRecordTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static ClaimsPrincipal Agent(string id, Rank rank) => ClaimsPrincipalBuilder.Agent(id).WithRank(rank).AsDivision(Division.Id).Build();

    private static ClaimsPrincipal Supervision => ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build();

    private static ClaimsPrincipal Partner => ClaimsPrincipalBuilder.Agent("ich").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private static FoodRequest Request(FoodRequestStatus status, bool granted = false) => new()
    {
        Id = "v1", CaseNumber = "VER-1", AgentId = "ich", Status = status, CreatedAt = Now.AddHours(-3), FoodRequested = 3, DrinkRequested = 1,
        FoodApproved = granted ? 2 : null, DrinkApproved = granted ? 1 : null,
        Lines =
        [
            new FoodRequestLine { Id = "l1", ItemName = "Burger", Kind = FoodKind.Food, Quantity = 3, ApprovedQuantity = granted ? 2 : null, EvidenceItemId = "burger" },
            new FoodRequestLine { Id = "l2", ItemName = "Kaffee", Kind = FoodKind.Drink, Quantity = 1, ApprovedQuantity = granted ? 1 : null, EvidenceItemId = "kaffee" },
        ],
    };

    private static FoodLimitStatus Limit(int food, int drink) => new("ich", "Luchs", Rank.SpecialAgent, Now, 5, 5, 5 - food, 5 - drink, false, false);

    [Fact]
    public void A_sentence_counts_in_words()
    {
        Assert.StartsWith("Drei Essen und ein Getränk für Luchs, wartet", FoodRecord.Sentence(Request(FoodRequestStatus.Requested), "Luchs", Now), StringComparison.Ordinal);
        Assert.Equal("Zwei Essen und ein Getränk für dich, genehmigt und noch nicht ausgegeben.", FoodRecord.Sentence(Request(FoodRequestStatus.Approved, true), null, Now));
        Assert.Equal("3× Burger und eine weitere Position", FoodRecord.Title(Request(FoodRequestStatus.Requested)));
    }

    [Fact]
    public void Deciding_is_for_the_leadership_and_handing_out_for_who_may_withdraw()
    {
        RequestStep Step(FoodRequestStatus status, ClaimsPrincipal viewer)
        {
            var request = Request(status);
            return FoodRecord.NextStep(request, FoodRights.Of(request, viewer));
        }

        Assert.Equal(RequestStep.Decide, Step(FoodRequestStatus.Requested, Agent("chef", Rank.Director)));
        Assert.Equal(RequestStep.DecideAgain, Step(FoodRequestStatus.Rejected, Agent("chef", Rank.Director)));
        Assert.Equal(RequestStep.Fulfil, Step(FoodRequestStatus.Approved, Agent("chef", Rank.Director)));
        Assert.Equal(RequestStep.AddNote, Step(FoodRequestStatus.Requested, Agent("ich", Rank.Trainee)));
        Assert.Equal(RequestStep.None, Step(FoodRequestStatus.Approved, Agent("ich", Rank.Trainee)));
        Assert.Equal(RequestStep.None, Step(FoodRequestStatus.Requested, Agent("du", Rank.SpecialAgent)));
        foreach (var status in FoodRequestStatusDisplay.All)
        {
            Assert.Equal(RequestStep.None, Step(status, Supervision));
            Assert.Equal(RequestStep.None, Step(status, Partner));
        }
    }

    [Fact]
    public void Too_little_stock_is_named_per_position()
    {
        var approved = Request(FoodRequestStatus.Approved, true);

        Assert.Null(FoodRecord.IssueProblem(approved, new Dictionary<string, int> { ["burger"] = 2, ["kaffee"] = 1 }));
        var problem = FoodRecord.IssueProblem(approved, new Dictionary<string, int> { ["burger"] = 1, ["kaffee"] = 1 });
        Assert.Contains("„Burger“ ist 1 da und 2 nötig", problem, StringComparison.Ordinal);
        Assert.DoesNotContain("Kaffee", problem, StringComparison.Ordinal);
        Assert.NotNull(FoodRecord.IssueProblem(approved, null));

        approved.Lines[1].EvidenceItemId = null;
        Assert.Contains("„Kaffee“ gehört zu keinem Gegenstand mehr", FoodRecord.IssueProblem(approved, new Dictionary<string, int> { ["burger"] = 9 }), StringComparison.Ordinal);
    }

    [Fact]
    public void The_hand_out_says_what_the_shelf_holds_now_and_afterwards()
    {
        var approved = Request(FoodRequestStatus.Approved, true);
        var stock = new Dictionary<string, int> { ["burger"] = 12, ["kaffee"] = 1 };

        var shelf = FoodRecord.Shelf(approved, stock);
        Assert.Equal([("Burger", 12, 10), ("Kaffee", 1, 0)], shelf);
        Assert.Equal("Danach bleiben auf Lager: „Burger“ 10 statt 12 und „Kaffee“ 0 statt 1.", FoodRecord.ShelfSentence(shelf));
        Assert.Equal("Von „Burger“ sind 12 auf Lager, danach 10.", FoodRecord.ShelfSentence([("Burger", 12, 10)]));
        Assert.Contains("12, danach 10", FoodRecord.Topics(approved, stock, true, null, [], FoodRecord.Sections("v1", false))[0].Scene.ToAttribute(), StringComparison.Ordinal);

        // the page reads the stock for who may hand out only
        Assert.Empty(FoodRecord.Shelf(approved, null));
        Assert.Null(FoodRecord.ShelfSentence([]));
        Assert.Empty(FoodRecord.Shelf(approved, new Dictionary<string, int> { ["burger"] = 1, ["kaffee"] = 1 }));
        Assert.Empty(FoodRecord.Shelf(Request(FoodRequestStatus.Issued, true), stock));
    }

    [Theory]
    [InlineData(3, 1, 3, 1, false)]
    [InlineData(2, 1, 3, 1, true)]
    [InlineData(5, 0, 3, 1, true)]
    [InlineData(5, -1, 3, 0, false)]
    public void The_limit_counts_per_kind_and_only_for_what_is_granted(int foodLeft, int drinkLeft, int food, int drink, bool tooMuch)
    {
        var verdict = FoodRecord.Judge(Request(FoodRequestStatus.Requested), Limit(foodLeft, drinkLeft), new Dictionary<string, int> { ["l1"] = food, ["l2"] = drink });

        Assert.Equal(tooMuch, verdict.TooMuch);
        Assert.Equal(tooMuch, FoodRecord.Basket(food, drink, Limit(foodLeft, drinkLeft)).Contains("mehr, als dir", StringComparison.Ordinal));
    }

    [Fact]
    public void The_link_into_the_evidence_room_is_for_the_house()
    {
        var issued = Request(FoodRequestStatus.Issued, true);
        (issued.IssuedAt, issued.EvidenceEntryId) = (Now, "e1");

        Assert.Contains(FoodRecord.Course(issued, true, "ASS-1"), f => f is { Label: "Herausnahme", Value: "ASS-1", Href: "/asservatenkammer/eintrag/e1" });
        Assert.Contains(FoodRecord.Course(issued, true, null), f => f is { Label: "Herausnahme", Value: "Eintrag öffnen" });
        Assert.Contains(FoodRecord.Course(issued, false, "ASS-1"), f => f is { Label: "Herausnahme", Value: null });
    }

    [Fact]
    public void Food_is_an_apple_and_drink_a_glass_of_what_is_left()
    {
        var own = FoodRecord.Larder(Limit(3, 1), 1, 2).ToAttribute();
        Assert.Contains("\"bild\":\"speise\"", own, StringComparison.Ordinal);
        // name, left, limit, drink
        Assert.Contains("[\"Essen\",2,5,0],[\"Trinken\",-1,5,1]", own, StringComparison.Ordinal);

        var topics = FoodRows.Limits([Limit(5, 0)]);
        Assert.Contains("[\"Luchs\",5,5,0]", GlassPaging.Draw(topics[0].Lines).ToAttribute(), StringComparison.Ordinal);
        Assert.Contains("[\"Luchs\",0,5,1]", GlassPaging.Draw(topics[1].Lines).ToAttribute(), StringComparison.Ordinal);
        // budgets stay glasses
        Assert.DoesNotContain("speise", GlassPaging.Draw([topics[0].Lines[0] with { Kind = null }]).ToAttribute(), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_agent_has_a_glass_per_kind()
    {
        var topics = FoodRows.Limits([Limit(5, 0), Limit(-1, 5) with { AgentId = "b", Codename = "Bär" }]);

        Assert.Equal(new[] { "essen", "trinken" }, topics.Select(t => t.Key));
        Assert.Equal(new[] { "Bär", "Luchs" }, topics[0].Lines.Select(l => l.Name));
        Assert.Equal(new[] { "Luchs", "Bär" }, topics[1].Lines.Select(l => l.Name));
        Assert.Equal("Diese Woche hat ein Agent etwas geholt.", FoodRows.LimitSentence([Limit(5, 0)]));
        Assert.StartsWith("Ein Agent liegt diese Woche über dem Limit", FoodRows.LimitSentence([Limit(5, 0), Limit(-1, 5)]), StringComparison.Ordinal);
    }

    [Fact]
    public void The_catalogue_shows_picture_and_item_to_the_house_only()
    {
        FoodItemDisplay item = new(new FoodItem { Id = "p1", EvidenceItemId = "burger", Kind = FoodKind.Food, MaxQuantity = 2 }, "Burger", true, 0);

        var house = Assert.Single(Assert.Single(FoodRows.Shelves([item], true)).Lines);
        Assert.Equal(("Zum Gegenstand", "/asservatenkammer/item/burger"), house.Way);
        Assert.True(house.Entry.Urgent);
        Assert.Contains("/dateien/asservate/burger", house.Entry.Scene!.ToAttribute(), StringComparison.Ordinal);

        var other = Assert.Single(Assert.Single(FoodRows.Shelves([item], false)).Lines);
        Assert.Null(other.Way);
        Assert.DoesNotContain("asservate", other.Entry.Scene!.ToAttribute(), StringComparison.Ordinal);
    }
}
