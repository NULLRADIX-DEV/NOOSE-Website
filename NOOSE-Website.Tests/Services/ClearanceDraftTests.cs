using System.Security.Claims;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace NOOSE_Website.Tests.Services;

/// <summary>What an editor offers, warns about and sends for the clearance level and SAP list of a record.</summary>
public sealed class ClearanceDraftTests
{
    private const DocumentClassification Sap = DocumentClassification.Sap;

    private static ClaimsPrincipal Dsc() => ClaimsPrincipalBuilder.Agent("dsc").WithRank(Rank.DeputySectionChief);

    private static ClaimsPrincipal Special() => ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.SpecialAgent);

    private static ClaimsPrincipal Board() => ClaimsPrincipalBuilder.Agent("ad").WithRank(Rank.AssistantDirector);

    private static SapMemberView Member(string id, bool selectable = true)
        => new(id, $"Codename-{id}", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), selectable);

    private static async Task<ClearanceDraft> StoredAsync(ClaimsPrincipal user, DocumentClassification level, params SapMemberView[] members)
    {
        var grants = Substitute.For<ISapGrantService>();
        grants.GetAsync(nameof(Person), "p1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(members);
        return await ClearanceDraft.ForRecordAsync(grants, nameof(Person), "p1", level, user);
    }

    // ---------- options ----------

    [Fact]
    public async Task A_stored_level_the_editor_cannot_assign_stays_in_the_picker()
    {
        var draft = await StoredAsync(Special(), Sap, Member("a1"));

        Assert.Equal([DocumentClassification.None, DocumentClassification.Fap, Sap], draft.Options);
        Assert.True(draft.IsOneWay(DocumentClassification.None));
        Assert.False(draft.IsOneWay(Sap));
        Assert.False((await StoredAsync(Dsc(), Sap, Member("dsc"))).IsOneWay(DocumentClassification.None));
    }

    [Fact]
    public void A_partner_gets_no_picker_and_a_writer_does()
    {
        ClaimsPrincipal partner = ClaimsPrincipalBuilder.Agent().AsPartner(PartnerAgency.LSPD, PartnerRank.Member);

        Assert.False(ClearanceDraft.ForNew(partner).HasChoice);
        Assert.True(ClearanceDraft.ForNew(Special()).HasChoice);
    }

    // ---------- what is sent ----------

    [Fact]
    public async Task An_untouched_list_is_not_sent()
    {
        var draft = await StoredAsync(Special(), Sap, Member("a1"), Member("a2"));

        Assert.Null(draft.ListToSend(Sap));

        // order is irrelevant
        draft.AgentIds = ["a2", "a1"];
        Assert.Null(draft.ListToSend(Sap));
    }

    [Fact]
    public async Task A_changed_list_is_sent_whole()
    {
        var draft = await StoredAsync(Special(), Sap, Member("a1"), Member("gone", selectable: false));

        draft.AgentIds = ["a1", "gone", "a2"];

        Assert.Equal(["a1", "gone", "a2"], draft.ListToSend(Sap));
        Assert.Null(draft.Problem(Sap));
    }

    [Fact]
    public async Task Another_level_sends_no_list()
    {
        var draft = await StoredAsync(Board(), Sap, Member("a1"));
        draft.AgentIds = ["a1", "a2"];

        Assert.Null(draft.ListToSend(DocumentClassification.Leadership));
        // back again
        Assert.Equal(["a1", "a2"], draft.ListToSend(Sap));
    }

    [Fact]
    public void A_new_list_without_a_pick_is_left_to_the_service()
    {
        var draft = ClearanceDraft.ForNew(Dsc());

        Assert.Null(draft.ListToSend(Sap));
        Assert.Null(draft.Problem(Sap));

        draft.AgentIds = ["a1"];
        Assert.Equal(["a1"], draft.ListToSend(Sap));
    }

    [Fact]
    public async Task A_new_list_names_a_selectable_editor_too()
    {
        var draft = ClearanceDraft.ForNew(Dsc());
        draft.EditorSelectable = true;

        // nobody picked
        Assert.Null(draft.ListToSend(Sap));

        draft.AgentIds = ["a1"];
        Assert.Equal(["a1", "dsc"], draft.ListToSend(Sap));

        // stored lists stay
        var stored = await StoredAsync(Board(), Sap, Member("a1"));
        stored.EditorSelectable = true;
        stored.AgentIds = ["a1", "a2"];
        Assert.Equal(["a1", "a2"], stored.ListToSend(Sap));
    }

    [Fact]
    public async Task An_emptied_list_is_stopped_and_never_sent()
    {
        var draft = await StoredAsync(Board(), Sap, Member("a1"), Member("gone", selectable: false));

        draft.AgentIds = [];
        Assert.Equal(SapGrantService.EmptyList, draft.Problem(Sap));
        Assert.Null(draft.ListToSend(Sap));

        // nobody active left
        draft.AgentIds = ["gone"];
        Assert.Equal(SapGrantService.EmptyList, draft.Problem(Sap));

        // leaving SAP works
        Assert.Null(draft.Problem(DocumentClassification.Leadership));
    }

    [Fact]
    public async Task A_list_that_did_not_load_is_never_sent()
    {
        var grants = Substitute.For<ISapGrantService>();
        grants.GetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("db"));

        var draft = await ClearanceDraft.ForRecordAsync(grants, nameof(Person), "p1", Sap, Special());
        draft.AgentIds = ["a2"];

        Assert.Null(draft.Members);
        Assert.Null(draft.StoredIds);
        Assert.Null(draft.ListToSend(Sap));
        Assert.Null(draft.Problem(Sap));
        Assert.False(draft.LosesAccess(Sap));
    }

    [Fact]
    public async Task The_list_is_only_loaded_on_sap()
    {
        var grants = Substitute.For<ISapGrantService>();

        var draft = await ClearanceDraft.ForRecordAsync(grants, nameof(Person), "p1", DocumentClassification.Fap, Special());

        Assert.Empty(draft.AgentIds);
        await grants.DidNotReceiveWithAnyArgs().GetAsync(default!, default!, default!);
    }

    // ---------- own access ----------

    [Fact]
    public async Task Taking_yourself_off_the_list_costs_the_access()
    {
        var draft = await StoredAsync(Special(), Sap, Member("a1"), Member("a2"));
        Assert.False(draft.LosesAccess(Sap));

        draft.AgentIds = ["a2"];

        Assert.True(draft.LosesAccess(Sap));
        Assert.False(draft.LosesAccess(DocumentClassification.Fap));
    }

    [Fact]
    public async Task The_board_never_loses_access_and_a_new_list_takes_the_editor_along()
    {
        var board = await StoredAsync(Board(), Sap, Member("a1"));
        board.AgentIds = ["a2"];
        Assert.False(board.LosesAccess(Sap));

        var fresh = ClearanceDraft.ForNew(Dsc());
        fresh.AgentIds = ["a1"];
        Assert.False(fresh.LosesAccess(Sap));
    }

    // ---------- newer state ----------

    [Fact]
    public async Task Rebase_takes_the_new_list_unless_the_editor_picked()
    {
        var untouched = await StoredAsync(Special(), Sap, Member("a1"));
        untouched.Rebase(await StoredAsync(Special(), Sap, Member("a1"), Member("a3")));
        Assert.Equal(["a1", "a3"], untouched.AgentIds);
        Assert.Null(untouched.ListToSend(Sap));

        var picked = await StoredAsync(Special(), Sap, Member("a1"));
        picked.AgentIds = ["a1", "a2"];
        picked.Rebase(await StoredAsync(Special(), Sap, Member("a1"), Member("a3")));
        Assert.Equal(["a1", "a2"], picked.ListToSend(Sap));
    }

    [Fact]
    public async Task Rebase_takes_the_new_level()
    {
        var draft = await StoredAsync(Board(), DocumentClassification.None);

        draft.Rebase(await StoredAsync(Board(), DocumentClassification.Tru));

        Assert.Equal(DocumentClassification.Tru, draft.Stored);
    }
}
