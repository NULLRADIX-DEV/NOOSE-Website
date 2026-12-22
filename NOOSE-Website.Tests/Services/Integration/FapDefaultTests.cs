using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Migrations;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Factions;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>New records start on FAP and only a confirmed way outside opens them.</summary>
public sealed class FapDefaultTests : IDisposable
{
    private const PartnerAgency Agency = PartnerAgency.LSPD;
    private const DocumentClassification Open = DocumentClassification.None;
    private const DocumentClassification Fap = DocumentClassification.Fap;

    private readonly SqliteTestContext _ctx = new();
    private int _number;

    public void Dispose() => _ctx.Dispose();

    private static ClaimsPrincipal Board() => ClaimsPrincipalBuilder.Agent("board").WithRank(Rank.Director).AsAdmin().Build();

    private static ClaimsPrincipal Field() => ClaimsPrincipalBuilder.Agent("field").WithRank(Rank.SpecialAgent).Build();

    private static ClaimsPrincipal Partner() => ClaimsPrincipalBuilder.Agent("partner").AsPartner(Agency, PartnerRank.Member).Build();

    private ICaseNumberService Numbers()
    {
        var numbers = Substitute.For<ICaseNumberService>();
        numbers.NextAsync(default!, default!, default).ReturnsForAnyArgs(_ => $"FIB-X-2026-{++_number:0000}");
        return numbers;
    }

    private PersonService People()
    {
        var threat = Substitute.For<IThreatScoreService>();
        return new PersonService(_ctx.Factory, Substitute.For<IFileStorageService>(), Substitute.For<IProfileSuggestionService>(),
            Numbers(), threat, Substitute.For<INotificationService>(), Substitute.For<IPublicWantedService>(),
            Substitute.For<IRecencyService>(), new InlineThreatScoreQueue(threat), new SapGrantService(_ctx.Factory));
    }

    private FactionService Factions(IPersonService? people = null) => new(_ctx.Factory, Numbers(), Substitute.For<IProfileSuggestionService>(),
        people ?? Substitute.For<IPersonService>(), Substitute.For<IFactionPhotoStorageService>(), Substitute.For<IThreatScoreService>(),
        Substitute.For<INotificationService>(), Substitute.For<IPublicFactionProfileService>(), Substitute.For<IRecencyService>(),
        Substitute.For<IDrugRouteService>(), new SapGrantService(_ctx.Factory));

    private PartnerShareService Shares() => new(_ctx.Factory, Substitute.For<INotificationService>());

    private PartnerAgencyProfileService Profiles() => new(_ctx.Factory, new MemoryCache(new MemoryCacheOptions()));

    private void Add(params object[] rows)
    {
        using var db = _ctx.NewContext();
        db.AddRange(rows);
        db.SaveChanges();
    }

    private static PartnerReleaseRule Rule(string type, PartnerRuleScope scope)
        => new() { Agency = Agency, EntityType = type, Scope = scope, IncludesChildren = true };

    private static PartnerShare Share(string type, string id, DateTime? until = null)
        => new() { EntityType = type, EntityId = id, Agency = Agency, IncludesChildren = true, ValidUntil = until };

    private DocumentClassification PersonLevel(string id)
    {
        using var db = _ctx.NewContext();
        return db.People.Single(p => p.Id == id).SecrecyLevel;
    }

    private DocumentClassification FactionLevel(string id)
    {
        using var db = _ctx.NewContext();
        return db.Factions.Single(f => f.Id == id).SecrecyLevel;
    }

    // ---- start level ----

    [Fact]
    public async Task A_new_record_starts_on_fap()
    {
        Assert.Equal(Fap, (await People().CreateAsync(new PersonInput { Name = "Neu" }, Field())).SecrecyLevel);
        Assert.Equal(Fap, (await Factions().CreateAsync(new FactionInput { Name = "Neu" }, Field())).SecrecyLevel);
    }

    [Fact]
    public async Task A_picked_level_beats_the_default()
        => Assert.Equal(Open, (await People().CreateAsync(new PersonInput { Name = "Neu", SecrecyLevel = Open }, Field())).SecrecyLevel);

    [Fact]
    public async Task A_rule_on_every_record_keeps_new_ones_open()
    {
        Add(Rule(nameof(Person), PartnerRuleScope.All));

        Assert.Equal(Open, (await People().CreateAsync(new PersonInput { Name = "Neu" }, Field())).SecrecyLevel);
        Assert.Equal(Fap, (await Factions().CreateAsync(new FactionInput { Name = "Neu" }, Field())).SecrecyLevel);
    }

    [Theory]
    [InlineData(true, DocumentClassification.None)]
    [InlineData(false, DocumentClassification.Fap)]
    public async Task A_rule_on_bad_factions_opens_only_those(bool bad, DocumentClassification expected)
    {
        Add(Rule(nameof(Faction), PartnerRuleScope.BadFactions));

        Assert.Equal(expected, (await Factions().CreateAsync(new FactionInput { Name = "Neu", IsBadFaction = bad }, Field())).SecrecyLevel);
    }

    [Fact]
    public async Task A_partner_starts_open()
    {
        await using var db = _ctx.NewContext();

        Assert.Equal(Open, await DefaultClearance.ForNewAsync(db, nameof(Document), Partner()));
        Assert.Equal(Fap, await DefaultClearance.ForNewAsync(db, nameof(Document), Field()));
    }

    [Fact]
    public async Task The_draft_shows_the_level_the_service_takes()
    {
        Add(Rule(nameof(Faction), PartnerRuleScope.BadFactions));
        var draft = await new ClearanceDefaults(_ctx.Factory).ForNewAsync(nameof(Faction), Field());

        Assert.Equal(Fap, draft.Stored);
        draft.SetBadFaction(true);
        Assert.Equal(Open, draft.Stored);
        draft.SetBadFaction(true);
        Assert.Equal(Open, draft.Stored);
        draft.SetBadFaction(false);
        Assert.Equal(Fap, draft.Stored);
        Assert.True(draft.IsNew);
    }

    // ---- releases ----

    [Fact]
    public async Task A_release_needs_the_confirmation_and_then_opens_the_record()
    {
        Add(Seed.Person("p", "P", p => p.SecrecyLevel = Fap));

        await Assert.ThrowsAsync<ReleaseOpeningRequiredException>(() => Shares().SetParentAsync(nameof(Person), "p", Agency, true, false, Board()));
        Assert.Equal(Fap, PersonLevel("p"));
        await Shares().SetParentAsync(nameof(Person), "p", Agency, true, false, Board(), openRecord: true);

        Assert.Equal(Open, PersonLevel("p"));
        await using var db = _ctx.NewContext();
        Assert.Contains(await db.AuditLogs.Where(a => a.EntityId == "p" && a.Action == AuditAction.Justified).Select(a => a.ChangesJson).ToListAsync(),
            j => j!.Contains("Freigabe an LSPD", StringComparison.Ordinal));
        Assert.Equal(["p"], await db.People.OnlyPartnerVisible(db, Agency, "partner").Select(p => p.Id).ToListAsync());
    }

    [Theory]
    [InlineData(DocumentClassification.Leadership)]
    [InlineData(DocumentClassification.Sap)]
    [InlineData(DocumentClassification.DepartmentGiu)]
    public async Task A_restricted_record_stays_closed_even_when_confirmed(DocumentClassification level)
    {
        Add(Seed.Person("p", "P", p => p.SecrecyLevel = level));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Shares().SetParentAsync(nameof(Person), "p", Agency, true, false, Board(), openRecord: true));

        Assert.Equal(PartnerShareService.NotReleasable, ex.Message);
        Assert.Equal(level, PersonLevel("p"));
    }

    [Fact]
    public async Task A_single_entry_opens_its_record()
    {
        Add(Seed.Person("p", "P", p => p.SecrecyLevel = Fap), new PersonDoc { Id = "doc", PersonId = "p" });

        await Shares().SetChildAsync(nameof(PersonDoc), "doc", Agency, true, Board(), openRecord: true);

        Assert.Equal(Open, PersonLevel("p"));
    }

    [Fact]
    public async Task A_type_release_opens_fap_and_leaves_the_rest()
    {
        Add(Seed.Person("a", "A", p => p.SecrecyLevel = Fap), Seed.Person("b", "B", p => p.SecrecyLevel = Fap),
            Seed.Person("c", "C", p => p.SecrecyLevel = DocumentClassification.Tru), Seed.Person("d", "D"));

        var ex = await Assert.ThrowsAsync<ReleaseOpeningRequiredException>(() => Shares().SetTypeAsync(nameof(Person), Agency, true, false, Board()));
        Assert.StartsWith("2 Akten", ex.Message, StringComparison.Ordinal);
        Assert.Equal(3, await Shares().SetTypeAsync(nameof(Person), Agency, true, false, Board(), openRecords: true));

        Assert.Equal([Open, Open, DocumentClassification.Tru, Open], new[] { "a", "b", "c", "d" }.Select(PersonLevel));
    }

    // ---- rules ----

    [Fact]
    public async Task Saving_a_rule_opens_what_it_covers()
    {
        Add(Seed.Faction("bad", "Bad", f => (f.IsBadFaction, f.SecrecyLevel) = (true, Fap)),
            Seed.Faction("good", "Good", f => f.SecrecyLevel = Fap),
            Seed.Person("in", "In", p => p.SecrecyLevel = Fap), Seed.Person("out", "Out", p => p.SecrecyLevel = Fap),
            new FactionMember { FactionId = "bad", PersonId = "in" });
        PartnerRuleView[] rules = [new(nameof(Person), PartnerRuleScope.BadFactionMembers, true)];

        await Assert.ThrowsAsync<ReleaseOpeningRequiredException>(
            () => Profiles().SaveAsync(Agency, PartnerFeature.None, PartnerContent.None, rules, Board()));
        await using (var db = _ctx.NewContext())
        {
            Assert.Empty(await db.PartnerReleaseRules.ToListAsync());
        }
        await Profiles().SaveAsync(Agency, PartnerFeature.None, PartnerContent.None, rules, Board(), openRecords: true);

        // both must open
        Assert.Equal((Open, Fap), (FactionLevel("bad"), FactionLevel("good")));
        Assert.Equal((Open, Fap), (PersonLevel("in"), PersonLevel("out")));
        // unchanged asks nothing
        await Profiles().SaveAsync(Agency, PartnerFeature.None, PartnerContent.None, rules, Board());
    }

    [Theory]
    [InlineData(true, DocumentClassification.None)]
    [InlineData(false, DocumentClassification.Fap)]
    public async Task Joining_a_bad_faction_opens_the_person_only_under_a_rule(bool rule, DocumentClassification expected)
    {
        Add(Seed.Faction("bad", "Bad", f => f.IsBadFaction = true), Seed.Person("p", "P", p => p.SecrecyLevel = Fap));
        if (rule)
        {
            Add(Rule(nameof(Person), PartnerRuleScope.BadFactionMembers));
        }

        await Factions().MemberAddAsync("bad", new MemberInput { PersonId = "p" }, Field());

        Assert.Equal(expected, PersonLevel("p"));
    }

    [Fact]
    public async Task A_bad_faction_coming_back_from_the_archive_opens_with_its_members()
    {
        Add(Rule(nameof(Person), PartnerRuleScope.BadFactionMembers), Seed.Person("p", "P", p => p.SecrecyLevel = Fap),
            Seed.Faction("bad", "Bad", f => (f.IsBadFaction, f.IsArchived, f.SecrecyLevel) = (true, true, Fap)),
            new FactionMember { FactionId = "bad", PersonId = "p" });

        await Factions().UnarchiveAsync("bad", Board());

        Assert.Equal((Open, Open), (FactionLevel("bad"), PersonLevel("p")));
    }

    [Fact]
    public async Task A_bad_faction_coming_back_from_the_trash_opens_with_its_members()
    {
        Add(Rule(nameof(Person), PartnerRuleScope.BadFactionMembers), Seed.Person("p", "P", p => p.SecrecyLevel = Fap),
            Seed.Faction("bad", "Bad", f => (f.IsBadFaction, f.IsDeleted, f.SecrecyLevel) = (true, true, Fap)),
            new FactionMember { FactionId = "bad", PersonId = "p" });

        await Factions().RestoreAsync("bad", Board());

        Assert.Equal((Open, Open), (FactionLevel("bad"), PersonLevel("p")));
    }

    // ---- merging ----

    [Theory]
    [InlineData(DocumentClassification.None, DocumentClassification.Fap)]
    [InlineData(DocumentClassification.Fap, DocumentClassification.None)]
    public async Task Merging_open_with_fap_stays_open(DocumentClassification source, DocumentClassification target)
    {
        Add(Seed.Person("src", "S", p => p.SecrecyLevel = source), Seed.Person("dst", "D", p => p.SecrecyLevel = target));

        await new PersonMergeService(_ctx.Factory, Substitute.For<IPublicWantedService>(), new SapGrantService(_ctx.Factory))
            .MergeAsync("src", "dst", Board());

        Assert.Equal(Open, PersonLevel("dst"));
    }

    // ---- existing records ----

    private void Migrate()
    {
        using var db = _ctx.NewContext();
        foreach (var sql in Phase155_FapVorgabe.Backups("datetime('now')").Concat(Phase155_FapVorgabe.Moves()))
        {
            db.Database.ExecuteSqlRaw(sql);
        }
    }

    [Fact]
    public async Task The_migration_moves_only_what_nothing_leads_outside()
    {
        var past = DateTime.UtcNow.AddDays(-2);
        Add(Seed.Agent("partner", configure: a => a.PartnerAgency = Agency),
            Seed.Person("plain", "1"), Seed.Person("trash", "2", p => p.IsDeleted = true),
            Seed.Person("shared", "3"), Share(nameof(Person), "shared"),
            Seed.Person("ended", "4"), Share(nameof(Person), "ended", past),
            Seed.Person("entry", "5"), new PersonDoc { Id = "doc", PersonId = "entry" }, Share(nameof(PersonDoc), "doc"),
            Seed.Person("comment", "6"), new Comment { Id = "c", EntityType = nameof(Person), EntityId = "comment", Text = "x" }, Share(nameof(Comment), "c"),
            Seed.Person("unit", "7"), new PartnerUnitShare { EntityType = nameof(Person), EntityId = "unit", PartnerUnitId = PartnerUnits.DojSid },
            Seed.Person("byPartner", "8", p => p.CreatedById = "partner"),
            Seed.Person("wanted", "9"), new OeffentlicheFahndung { PersonId = "wanted", Status = PublicWantedStatus.Veroeffentlicht },
            Seed.Person("retracted", "10"), new OeffentlicheFahndung { PersonId = "retracted", Status = PublicWantedStatus.Zurueckgezogen },
            Seed.Person("linked", "11"), new InvestigationPerson { InvestigationId = "inv", Name = "x", PersonId = "linked" },
            Seed.Person("secret", "12", p => p.SecrecyLevel = DocumentClassification.Hrb),
            Seed.Faction("profile", "P"), new OeffentlichesFraktionsprofil { FactionId = "profile", Status = PublicProfileStatus.Veroeffentlicht },
            Seed.Faction("bad", "B", f => f.IsBadFaction = true));

        Migrate();
        Migrate();

        await using var db = _ctx.NewContext();
        var levels = await db.People.IgnoreQueryFilters().ToDictionaryAsync(p => p.Id, p => p.SecrecyLevel);
        Assert.Equal(["ended", "plain", "retracted", "trash"], levels.Where(l => l.Value == Fap).Select(l => l.Key).Order(StringComparer.Ordinal));
        Assert.Equal(DocumentClassification.Hrb, levels["secret"]);
        Assert.Equal((Open, Fap), (FactionLevel("profile"), FactionLevel("bad")));
        Assert.All(await db.People.IgnoreQueryFilters().ToListAsync(), p => Assert.Null(p.ModifiedAt));
    }

    [Theory]
    [InlineData(PartnerRuleScope.All)]
    [InlineData(PartnerRuleScope.BadFactionMembers)]
    public async Task Partners_see_the_same_records_after_the_migration(PartnerRuleScope scope)
    {
        Add(Seed.Agent("partner", configure: a => a.PartnerAgency = Agency), Rule(nameof(Person), scope),
            Seed.Faction("bad", "B", f => f.IsBadFaction = true), Seed.Faction("old", "O", f => (f.IsBadFaction, f.IsArchived) = (true, true)),
            Seed.Person("in", "1"), Seed.Person("out", "2"), Seed.Person("was", "3"), Seed.Person("shared", "4"),
            new FactionMember { FactionId = "bad", PersonId = "in" }, new FactionMember { FactionId = "old", PersonId = "was" },
            Share(nameof(Person), "shared"));
        var before = await SeenAsync();

        Migrate();

        Assert.Equal(before, await SeenAsync());
        Assert.Equal(scope == PartnerRuleScope.All ? Open : Fap, PersonLevel("out"));
        // rule needs it
        Assert.Equal((scope == PartnerRuleScope.BadFactionMembers ? Open : Fap, Fap), (FactionLevel("bad"), FactionLevel("old")));

        async Task<List<string>> SeenAsync()
        {
            await using var db = _ctx.NewContext();
            return await db.People.OnlyPartnerVisible(db, Agency, "partner").Select(p => p.Id).OrderBy(i => i).ToListAsync();
        }
    }
}
