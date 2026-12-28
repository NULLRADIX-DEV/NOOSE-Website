using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Activities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Factions;
using NOOSE_Website.Models.Financing;
using NOOSE_Website.Models.Food;
using NOOSE_Website.Models.Informants;
using NOOSE_Website.Models.Kasse;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Presentations;
using NOOSE_Website.Models.Taskforces;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Images;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Demo seed fills every area once.</summary>
public sealed class DemoDataSeedTests
{
    private sealed class DemoUser : ICurrentUserService
    {
        public Task<CurrentUserInfo> GetAsync() => Task.FromResult(Get());

        public CurrentUserInfo Get() => new(DemoIdentity.AgentId, DemoIdentity.Codename, true, false, false);
    }

    // upsert needs MySQL
    private sealed class CountingCaseNumbers : ICaseNumberService
    {
        private int _next;

        public Task<string> NextAsync(AppDbContext db, string prefix, CancellationToken cancellationToken = default)
            => Task.FromResult($"FIB-{prefix}-2026-{++_next:0000}");
    }

    private static ClaimsPrincipal Bootstrap()
    {
        var identity = new ClaimsIdentity("Test");
        identity.AddClaim(new Claim(AgentClaimTypes.IsAdmin, "true"));
        identity.AddClaim(new Claim(AgentClaimTypes.IsBootstrap, "true"));
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, DemoIdentity.AgentId));
        identity.AddClaim(new Claim(AgentClaimTypes.Status, AgentStatus.Active.ToString()));
        identity.AddClaim(new Claim(AgentClaimTypes.Rank, ((int)Rank.Director).ToString()));
        identity.AddClaim(new Claim(AgentClaimTypes.Division, ((int)Division.Id).ToString()));
        identity.AddClaim(new Claim(AgentClaimTypes.IsTRU, "false"));
        return new ClaimsPrincipal(identity);
    }

    private static (DemoDataService Service, TestDbContextFactory Factory, AppDbContext IdentityDb) Build(SqliteTestContext ctx,
        IEvidenceImageStorageService? evidenceImages = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(ctx.Connection)
            .AddInterceptors(new AuditSaveChangesInterceptor(new DemoUser()))
            .Options;
        var factory = new TestDbContextFactory(options);
        var identityDb = new AppDbContext(options);
        var users = new UserManager<Agent>(new UserStore<Agent>(identityDb), Options.Create(new IdentityOptions()),
            new PasswordHasher<Agent>(), [], [], new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<Agent>>.Instance);
        var cache = new MemoryCache(new MemoryCacheOptions());
        var situation = new PublicSituationService(factory, new PublicModuleService(factory, cache), cache);
        return (new DemoDataService(factory, new CountingCaseNumbers(), users, situation, NOOSE_Website.Tests.Infrastructure.RareDataTests.Fresh(),
            evidenceImages: evidenceImages), factory, identityDb);
    }

    [Fact]
    public async Task Some_items_get_a_drawing_with_a_shape_of_its_own()
    {
        using var ctx = new SqliteTestContext();
        var drawn = new Dictionary<string, byte[]>();
        var storage = Substitute.For<IEvidenceImageStorageService>();
        storage.SaveAsync(Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>()).Returns(call =>
        {
            using var copy = new MemoryStream();
            call.Arg<Stream>().CopyTo(copy);
            var name = $"{drawn.Count}.png";
            drawn[name] = copy.ToArray();
            return name;
        });
        var (service, factory, identityDb) = Build(ctx, storage);
        await using var _ = identityDb;

        await service.SeedAsync(Bootstrap());

        await using var db = factory.CreateDbContext();
        var pictured = await db.EvidenceItems.Where(i => i.ImageFileName != null).ToListAsync();
        Assert.Contains(pictured, i => i.Name == "Combat Pistol");
        Assert.Equal(drawn.Count, pictured.Count);
        Assert.True(await db.EvidenceItems.AnyAsync(i => i.ImageFileName == null));
        Assert.All(pictured, i =>
        {
            Assert.Equal("image/png", i.ImageContentType);
            Assert.NotNull(ImageShape.From(new MemoryStream(drawn[i.ImageFileName!])));
        });

        Assert.Equal(0, await service.SeedAsync(Bootstrap()));
        Assert.Equal(drawn.Count, pictured.Count);
    }

    [Fact]
    public async Task Seeds_every_area_once()
    {
        using var ctx = new SqliteTestContext();
        var (service, factory, identityDb) = Build(ctx);
        await using var _ = identityDb;

        var first = await service.SeedAsync(Bootstrap());
        var second = await service.SeedAsync(Bootstrap());

        Assert.True(first > 300, $"nur {first} Zeilen");
        Assert.Equal(0, second);

        await using var db = factory.CreateDbContext();
        Assert.True(await db.Users.CountAsync(u => u.Rank != null && u.Status == AgentStatus.Active) >= 14);
        // nobody pending
        var activeInternal = await db.Users.Where(u => u.Rank != null && u.Status == AgentStatus.Active).ToListAsync();
        Assert.All(activeInternal.Where(u => DepartmentRules.MayHold(u.Rank)), u => Assert.NotNull(u.Department));
        Assert.All(activeInternal.Where(u => !DepartmentRules.MayHold(u.Rank)), u => Assert.Null(u.Department));
        Assert.DoesNotContain(activeInternal, u => DepartmentRules.IsPending(u));
        Assert.Equal(3, activeInternal.Select(u => u.Department).Where(d => d is not null).Distinct().Count());
        // the personnel area has partners and a probation about to end
        Assert.Equal(5, await db.Users.CountAsync(u => u.PartnerAgency != null && u.Rank == null));
        var probations = await db.AgentProbations.Where(p => p.ClosedAt == null).ToListAsync();
        Assert.Equal(2, probations.Count);
        Assert.Single(probations, p => p.EndsAt <= DateTime.UtcNow.AddDays(ProbationRules.ReminderLeadDays));
        Assert.Equal(10, await db.Cases.CountAsync());
        Assert.Equal(7, await db.Operations.CountAsync());
        var protocols = await db.OperationEvidenceProtocols.Include(p => p.Lines).Include(p => p.Operation).OrderBy(p => p.Number).ToListAsync();
        Assert.Equal(new[] { EvidenceOrigin.Vehicle, EvidenceOrigin.Person }, protocols.Select(p => p.Origin).ToArray());
        Assert.All(protocols, p =>
        {
            Assert.NotEmpty(p.Lines);
            Assert.False(p.Operation!.IsRestricted);
            Assert.Equal(p.SecuredAt, p.CreatedAt);
            Assert.Equal(p.SecuredById, p.CreatedById);
        });
        Assert.NotNull(protocols[1].PersonId);
        Assert.False(await db.EvidenceEntries.AnyAsync(e => e.ProtocolId != null));
        Assert.Equal(4, await db.Taskforces.CountAsync());
        Assert.True(await db.Jobs.AnyAsync());
        Assert.True(await db.Appointments.AnyAsync());
        Assert.True(await db.Announcements.AnyAsync());
        Assert.True(await db.Documents.AnyAsync());
        Assert.True(await db.Bewerbungen.AnyAsync());
        // the process pages have something to show
        var attempts = await db.BewerbungTestAssignments.ToListAsync();
        Assert.Equal(2, attempts.Count);
        Assert.Single(attempts, x => x.CompletedAt != null && x.GradedAt == null);
        Assert.Single(attempts, x => x.GradedAt != null && x.FinalPoints * 100 >= x.FinalMaxPoints * x.FinalPassPercent);
        // and so has the service area, for who corrects, listens or has to think of something
        var internalTests = await db.AgentTestAssignments.ToListAsync();
        Assert.Equal(2, internalTests.Count(x => x.CompletedAt != null && x.GradedAt == null));
        Assert.Equal(2, internalTests.Count(x => x.CompletedAt == null));
        Assert.Single(internalTests, x => x.GradedAt != null && x.Passed == true);
        Assert.DoesNotContain(internalTests, x => x.AgentId == DemoIdentity.AgentId);
        Assert.True(await db.Funkkanaele.CountAsync() >= 5);
        Assert.True(await db.Followups.CountAsync(f => f.ResponsibleAgentId == DemoIdentity.AgentId && !f.Done) >= 4);
        Assert.Equal(2, await db.Notifications.CountAsync(n => n.RecipientId == DemoIdentity.AgentId && n.Type == NotificationType.RecordModified));
        Assert.Equal(2, await db.Bewertungsboegen.CountAsync());
        Assert.Single(await db.Bewerbungssperren.ToListAsync());
        Assert.All(await db.Bewerbungen.Where(x => x.Status == BewerbungStatus.Angenommen || x.Status == BewerbungStatus.Abgelehnt).ToListAsync(),
            x => Assert.False(string.IsNullOrWhiteSpace(x.DecisionNote)));
        Assert.Equal(1, await db.Bewerbungen.CountAsync(x => x.Status == BewerbungStatus.Angenommen));
        Assert.Equal(1, await db.Bewerbungen.CountAsync(x => x.Status == BewerbungStatus.Abgelehnt));
        Assert.True(await db.Warrants.CountAsync() >= 4);
        Assert.True(await db.Requests.AnyAsync());
        // one deck shows every layout an author can pick
        var layouts = await db.PresentationSlides.Select(s => s.Layout).Distinct().ToListAsync();
        Assert.Equal(PresentationDisplay.EditableLayouts.Order(), layouts.Order());
        Assert.True(await db.DisciplinaryProceedings.AnyAsync());
        Assert.True(await db.ParliamentaryInquiries.AnyAsync());
        Assert.True(await db.ThreatScoreHistory.AnyAsync());
        Assert.True(await db.ClassificationHistory.AnyAsync());
        Assert.True(await db.MeetingMeasures.AnyAsync());
        Assert.True(await db.AgentRankHistories.AnyAsync(h => h.AgentId == "demo-agent-wolf"));

        // the search and FIBI, for a visitor who may store neither
        var searches = await db.SavedSearch.Where(s => s.AgentId == DemoIdentity.AgentId).ToListAsync();
        Assert.Equal(3, searches.Count);
        Assert.All(searches, s => Assert.NotNull(SavedSearchRules.Parse(s.SearchParameterJson)));
        Assert.Single(searches, s => s.IsWatched && SavedSearchRules.ReadKeys(s.UnseenHitsJson).Count == 1);
        Assert.Equal(3, await db.NooseiConversations.CountAsync(c => c.AgentId == DemoIdentity.AgentId));
        Assert.True(await db.LlmRequests.AnyAsync(r => r.AgentId == DemoIdentity.AgentId && !r.Success));
        var answers = await db.NooseiMessages.Where(m => m.Role == "assistant").ToListAsync();
        Assert.Equal(new[] { NooseiProposalState.Open, NooseiProposalState.Executed, NooseiProposalState.Dismissed }.Order(),
            answers.SelectMany(m => NooseiProposalJson.Read(m.ProposalsJson)).Select(p => p.State).Order());
        // only open records are named
        var named = answers.SelectMany(m => NooseiSources.Parse(m.SourcesJson).Chips).Where(c => c.Type == "Person").Select(c => c.Id).Distinct().ToList();
        Assert.False(await db.People.AnyAsync(p => named.Contains(p.Id) && p.SecrecyLevel != DocumentClassification.None));

        // history for latecomers
        var late = await db.People.Where(p => p.SecrecyLevel == DocumentClassification.DepartmentCiu).Select(p => p.Id).SingleAsync();
        Assert.True(await db.ClassificationHistory.AnyAsync(h => h.EntityId == late));

        // every level once
        var levels = await db.People.Select(p => p.SecrecyLevel).Distinct().ToListAsync();
        Assert.Equal(Enum.GetValues<DocumentClassification>().Order(), levels.Order());
        var sapCase = await db.Cases.SingleAsync(c => c.SecrecyLevel == DocumentClassification.Sap);
        Assert.Equal(2, await db.SapGrants.CountAsync(g => g.EntityType == "Case" && g.EntityId == sapCase.Id));
        Assert.True(await db.SapGrants.AnyAsync(g => g.EntityType == "Person"));
        var grant = await db.AgentClearanceGrants.SingleAsync();
        Assert.Equal(ClearanceProgram.Rap, grant.Program);
        Assert.InRange(grant.ValidUntil!.Value, DateTime.UtcNow.AddDays(6), DateTime.UtcNow.AddDays(8));

        // colleague as author
        var comment = await db.Comments.SingleAsync(c => c.Text.StartsWith("Lage ist ruhig"));
        Assert.Equal("demo-agent-marder", comment.CreatedById);
        Assert.True(comment.CreatedAt < DateTime.UtcNow.AddDays(-3));
    }

    // facts of an overview whose value is an agent
    private static readonly string[] NamesAnAgent =
        ["Leitung", "Ermittlungsleitung", "Aktenf\u00fchrung", "F\u00fchrung", "Bearbeiter", "Beantragt von", "Angefordert von", "Gebucht von", "Agent", "Von"];

    [Fact]
    public async Task Facts_that_name_an_agent_lead_to_the_file_for_agents_and_nowhere_for_partners()
    {
        using var ctx = new SqliteTestContext();
        var (service, factory, identityDb) = Build(ctx);
        await using var _ = identityDb;
        await service.SeedAsync(Bootstrap());

        List<FactView> facts;
        await using (var db = factory.CreateDbContext())
        {
            facts = (await OverviewFactsAsync(db)).Where(f => NamesAnAgent.Contains(f.Label) && !string.IsNullOrWhiteSpace(f.Value)).ToList();
        }
        // every kind of record is there
        Assert.Equal(NamesAnAgent.Order(), facts.Select(f => f.Label).Distinct().Order());
        Assert.All(facts, f => Assert.NotEmpty(f.Agents));

        await using var context = new BunitContext();
        IRenderedComponent<FactGrid> Read(ClaimsPrincipal user) => context.Render<FactGrid>(p => p.Add(g => g.Facts, facts)
            .AddCascadingValue(Task.FromResult(new AuthenticationState(user))));

        var agent = Read(ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build());
        Assert.Equal(facts.Count, agent.FindAll("dd").Count);
        Assert.All(agent.FindAll("dd"), dd => Assert.StartsWith("/personal/", dd.QuerySelector("a")?.GetAttribute("href"), StringComparison.Ordinal));

        var partner = Read(ClaimsPrincipalBuilder.Agent("me").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build());
        Assert.Empty(partner.FindAll("a"));
        Assert.All(facts.SelectMany(f => f.Agents), a => Assert.DoesNotContain(a.Id!, partner.Markup, StringComparison.Ordinal));
    }

    private static async Task<List<FactView>> OverviewFactsAsync(AppDbContext db)
    {
        var now = DateTime.UtcNow;
        var names = await db.Users.ToDictionaryAsync(u => u.Id, u => u.Codename);
        string Name(string? id) => id is not null && names.TryGetValue(id, out var name) ? name : string.Empty;

        var facts = new List<FactView>();
        foreach (var group in (await db.OperationAgents.Include(a => a.Agent).ToListAsync()).GroupBy(a => a.OperationId))
        {
            facts.AddRange(OperationFacts.Choose(new OperationFactInput { Leads = OperationEntries.Leads(group.ToList()) }, now).Facts);
        }
        foreach (var group in (await db.FactionAgents.Include(a => a.Agent).ToListAsync()).GroupBy(a => a.FactionId))
        {
            facts.AddRange(FactionFacts.Choose(new FactionFactInput { Leads = OrgEntries.Leads(FactionEntries.Agents(group)) }, now).Facts);
        }
        foreach (var record in await db.Taskforces.ToListAsync())
        {
            var leads = (await db.TaskforceAgents.Include(a => a.Agent).Where(a => a.TaskforceId == record.Id).ToListAsync())
                .Where(a => TaskforceRoleDisplay.IsLead(a.Role)).Select(a => (NamedAgent.From(a.AgentId, a.Agent), a.Role)).ToList();
            facts.AddRange(TaskforceRecord.Facts(record, leads, false));
        }
        foreach (var person in await db.People.Where(p => p.KeeperId != null).ToListAsync())
        {
            facts.AddRange(PersonFacts.Choose(new PersonFactInput
            {
                CaseNumber = person.CaseNumber, Keeper = Name(person.KeeperId), Keepers = NamedAgent.Of(person.KeeperId, Name(person.KeeperId)), ChangedAt = now,
            }, now).Facts);
        }
        facts.AddRange((await db.KassenBuchungen.ToListAsync())
            .SelectMany(b => BookingRecord.Facts(new KassenBuchungDisplay(b, Name(b.BookedById), b.Amount, b.Amount), now)));
        facts.AddRange((await db.FinancingRequests.Include(r => r.Lines).ToListAsync())
            .SelectMany(r => FinancingRecord.Facts(r, Name(r.AgentId), null)));
        facts.AddRange((await db.FoodRequests.Include(r => r.Lines).ToListAsync())
            .SelectMany(r => FoodRecord.Facts(r, Name(r.AgentId), null)));
        facts.AddRange((await db.EvidenceEntries.ToListAsync())
            .SelectMany(e => EvidenceRecords.Facts(new EvidenceEntryDisplay(e, "Lager", null, Name(e.HandlerAgentId), []))));
        facts.AddRange((await db.AgentActivities.ToListAsync())
            .SelectMany(a => ActivityRecord.Facts(new AgentActivityDetailView { Activity = a, OwnerName = Name(a.CreatedById) })));
        facts.AddRange((await db.Presentations.ToListAsync())
            .SelectMany(p => PresentationRules.Facts(new PresentationView(p, [], [], Name(p.OwnerId), string.Empty, false, []))));
        facts.AddRange((await db.Informants.ToListAsync())
            .SelectMany(i => InformantRules.Overview(new InformantDisplay(i.Id, i.CaseNumber, "Quelle", null, i.Reliability, i.Status,
                i.HandlerId, Name(i.HandlerId), null, null, null, null, null, null, null, false), null, null).Facts));
        return facts;
    }
}
