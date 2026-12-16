using System.Reflection;
using System.Text.Json;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Threat;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for the faction head and part loaders over in-memory SQLite.</summary>
public sealed class FactionHeadTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private static FactionService NewService(Microsoft.EntityFrameworkCore.IDbContextFactory<AppDbContext> factory,
        IDrugRouteService? routes = null)
        => new(factory, Substitute.For<ICaseNumberService>(), Substitute.For<IProfileSuggestionService>(),
            Substitute.For<IPersonService>(), Substitute.For<IFactionPhotoStorageService>(),
            Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>(),
            Substitute.For<IPublicFactionProfileService>(), Substitute.For<IRecencyService>(),
            routes ?? Substitute.For<IDrugRouteService>());

    private FactionService NewService(IDrugRouteService? routes = null) => NewService(_ctx.Factory, routes);

    private static readonly string DetailJson = JsonSerializer.Serialize(new ThreatScoreDetail
    {
        PartialScores =
        [
            new ThreatPartialScore(ThreatDetailRedaction.PersonDocHeat, 3, 12, 20, ["doc"]),
            new ThreatPartialScore("Einstufung", 1, 5, 10, ["stufe"]),
        ],
        Score = 17,
        Confidence = 60,
    }, ThreatScoreService.JsonOptions);

    private void SeedFull(string id, Action<Faction>? configure = null)
    {
        using var db = _ctx.NewContext();
        var faction = Seed.Faction(id, "Full Faction", f =>
        {
            f.Kind = "Gang";
            f.Radio = "101.1";
            f.Estate = "Villa";
            f.Targets = "Gebiet";
            f.Description = "Lange Beschreibung";
            f.RecognitionColor = "#112233";
            f.ThreatScore = 17;
            f.ThreatConfidence = 60;
            f.ThreatDetailJson = DetailJson;
            f.Classification = Classification.SuspicionCase;
            f.EstimatedMemberCount = 12;
            f.Ranks.Add(new FactionRank { Id = id + "-r1", FactionId = id, Designation = "Boss", Order = 1 });
            f.Ranks.Add(new FactionRank { Id = id + "-r2", FactionId = id, Designation = "Soldat", Order = 2 });
            f.WeaponStock.Add(new FactionWeaponStock { Id = id + "-w", FactionId = id, Designation = "Pistole", Quantity = "4" });
            f.Inventory.Add(new FactionInventory { Id = id + "-i", FactionId = id, Designation = "Funk", Quantity = "2" });
            f.Photos.Add(new FactionPhoto { Id = id + "-f1", FactionId = id, FileNameSaved = "a.png", OriginalName = "a.png", ContentType = "image/png", SizeBytes = 10, IsTitleImage = true, CreatedAt = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), CreatedById = "creator", ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc), ModifiedById = "modifier" });
            f.Photos.Add(new FactionPhoto { Id = id + "-f2", FactionId = id, FileNameSaved = "b.png", OriginalName = "b.png", ContentType = "image/png", SizeBytes = 20, CreatedAt = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc) });
            f.Photos.Add(new FactionPhoto { Id = id + "-f3", FactionId = id, FileNameSaved = "c.png", OriginalName = "c.png", ContentType = "image/png", SizeBytes = 30, IsDeleted = true });
            configure?.Invoke(f);
        });
        db.Factions.Add(faction);
        db.SaveChanges();
    }

    private static void Everything(Faction f)
    {
        f.IsClassified = true;
        f.IsTRUClassified = true;
        f.IsHRBClassified = true;
        f.AgingDisabled = true;
        f.CreatedById = "creator";
        f.ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
        f.ModifiedById = "modifier";
        f.IsArchived = true;
        f.ArchivedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        f.ArchivedById = "archiver";
        f.ArchiveReason = "Grund";
        f.Darkchat = "chat";
        f.IssuingTimes = "20 Uhr";
        f.IsStateFaction = true;
        f.IsBadFaction = true;
        f.ScoreCalculatedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        f.MembersRefreshedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        f.StockRefreshedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        f.ActivitiesRefreshedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        f.DocsRefreshedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    private void SeedShare(string id, PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Faction), EntityId = id, Agency = agency });
        db.SaveChanges();
    }

    private void SeedBlockedDocs(PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerAgencyProfiles.Add(new PartnerAgencyProfile { Agency = agency, BlockedContent = PartnerContent.Docs });
        db.SaveChanges();
    }

    private static ViewerScope Rank2() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("r2").WithRank(Rank.SpecialAgent).Build());
    private static ViewerScope Leadership() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());
    private static ViewerScope Aufsicht() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").AsTeamLead().WithRank(Rank.Trainee).Build());
    private static ViewerScope Partner() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("pa").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build());
    private static ViewerScope Tru() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("tru").WithRank(Rank.Trainee).AsTru().Build());
    private static ViewerScope Hrb() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("hrb").WithRank(Rank.Trainee).AsHrb().Build());

    public static TheoryData<string, string> Matrix()
    {
        var data = new TheoryData<string, string>();
        foreach (var viewer in new[] { "rank2", "leadership", "aufsicht", "partner-released", "partner-unreleased", "tru", "hrb" })
        {
            foreach (var kind in new[] { "visible", "vs", "vs-tru", "vs-hrb", "deleted", "unknown" })
            {
                data.Add(viewer, kind);
            }
        }
        return data;
    }

    private (ViewerScope Scope, string Id) Arrange(string viewer, string kind)
    {
        SeedFull("f-visible");
        SeedFull("f-vs", f => f.IsClassified = true);
        SeedFull("f-vs-tru", f => { f.IsClassified = true; f.IsTRUClassified = true; });
        SeedFull("f-vs-hrb", f => { f.IsClassified = true; f.IsHRBClassified = true; });
        SeedFull("f-deleted", f => f.IsDeleted = true);
        SeedShare("f-visible", PartnerAgency.LSPD);
        SeedShare("f-vs", PartnerAgency.LSPD);
        var scope = viewer switch
        {
            "rank2" => Rank2(),
            "leadership" => Leadership(),
            "aufsicht" => Aufsicht(),
            "tru" => Tru(),
            "hrb" => Hrb(),
            "partner-unreleased" => ViewerScope.From(ClaimsPrincipalBuilder.Agent("pb").AsPartner(PartnerAgency.LSMD, PartnerRank.Member).Build()),
            _ => Partner(),
        };
        return (scope, kind == "unknown" ? "f-missing" : "f-" + kind);
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Head_is_null_exactly_when_detail_is_null(string viewer, string kind)
    {
        var (scope, id) = Arrange(viewer, kind);
        var svc = NewService();

        var detail = await svc.GetDetailAsync(id, scope);
        var head = await svc.GetHeadAsync(id, scope);

        Assert.Equal(detail is null, head is null);
        if (head is not null)
        {
            Assert.Equal(detail!.Id, head.Id);
        }
    }

    [Theory]
    [InlineData("vs")]
    [InlineData("deleted")]
    [InlineData("unknown")]
    [InlineData("partner-unreleased")]
    public async Task Hidden_record_yields_nothing_from_every_part(string kind)
    {
        SeedFull("f-vs", f => f.IsClassified = true);
        SeedFull("f-deleted", f => f.IsDeleted = true);
        SeedFull("f-open");
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead-1"));
            db.People.Add(Seed.Person("pm"));
            foreach (var id in new[] { "f-vs", "f-deleted", "f-open" })
            {
                db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(Faction), EntityId = id, Timestamp = DateTime.UtcNow });
                db.FactionMembers.Add(new FactionMember { Id = "m-" + id, FactionId = id, PersonId = "pm" });
                db.FactionAgents.Add(new FactionAgent { Id = "a-" + id, FactionId = id, AgentId = "lead-1", IsInvestigationLead = true });
            }
            db.SaveChanges();
        }
        var (scope, id2) = kind switch
        {
            "vs" => (Rank2(), "f-vs"),
            "deleted" => (Leadership(), "f-deleted"),
            "unknown" => (Leadership(), "f-missing"),
            _ => (Partner(), "f-open"),
        };
        // the route service answers for any faction id, as it does in production: only the faction check holds it back
        var routes = Substitute.For<IDrugRouteService>();
        routes.GetForFactionAsync(default!, default!, default).ReturnsForAnyArgs(Task.FromResult(new List<DrugRoute> { new() { Id = "r-1" } }));
        var svc = NewService(routes);

        Assert.Null(await svc.GetHeadAsync(id2, scope));
        Assert.Null(await svc.GetBodyAsync(id2, scope));
        Assert.Null(await svc.GetThreatDetailJsonAsync(id2, scope));
        Assert.Empty(await svc.GetClassificationHistoryAsync(id2, scope));
        Assert.Empty(await svc.GetMembersAsync(id2, scope));
        Assert.Empty(await svc.GetInvestigationLeadAsync(id2, scope));
        Assert.Empty(await svc.GetRoutesAsync(id2, scope));
        await routes.DidNotReceiveWithAnyArgs().GetForFactionAsync(default!, default!, default);
    }

    [Fact]
    public async Task Visible_record_yields_every_part()
    {
        SeedFull("f-open");
        var scope = Leadership();
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead-1"));
            db.FactionAgents.Add(new FactionAgent { Id = "a-1", FactionId = "f-open", AgentId = "lead-1", IsInvestigationLead = true });
            db.SaveChanges();
        }
        var routes = Substitute.For<IDrugRouteService>();
        routes.GetForFactionAsync("f-open", default!, default).ReturnsForAnyArgs(Task.FromResult(new List<DrugRoute> { new() { Id = "r-1" } }));
        var svc = NewService(routes);

        Assert.NotNull(await svc.GetHeadAsync("f-open", scope));
        Assert.NotNull(await svc.GetBodyAsync("f-open", scope));
        Assert.Equal(DetailJson, await svc.GetThreatDetailJsonAsync("f-open", scope));
        Assert.Single(await svc.GetInvestigationLeadAsync("f-open", scope));
        Assert.Single(await svc.GetRoutesAsync("f-open", scope));
    }

    [Fact]
    public async Task Head_carries_no_long_text_and_no_stock()
    {
        SeedFull("f-open");

        var head = await NewService().GetHeadAsync("f-open", Leadership());

        Assert.NotNull(head);
        Assert.Null(head.Estate);
        Assert.Null(head.Targets);
        Assert.Null(head.Description);
        Assert.Null(head.ThreatDetailJson);
        Assert.Empty(head.Ranks);
        Assert.Empty(head.WeaponStock);
        Assert.Empty(head.Inventory);
        Assert.Equal(2, head.Photos.Count);
        Assert.Equal("Full Faction", head.Name);
        Assert.Equal("Gang", head.Kind);
    }

    [Fact]
    public async Task Head_plus_body_equals_detail()
    {
        SeedFull("f-open", Everything);
        var svc = NewService();
        var scope = Leadership();

        var detail = (await svc.GetDetailAsync("f-open", scope))!;
        HeadAsserts.AllScalarsSeeded(detail, nameof(Faction.IsDeleted), nameof(Faction.DeletedAt), nameof(Faction.DeletedById), nameof(Faction.Members), nameof(Faction.Agents));
        var head = (await svc.GetHeadAsync("f-open", scope))!;
        var body = (await svc.GetBodyAsync("f-open", scope))!;
        head.Estate = body.Estate;
        head.Targets = body.Targets;
        head.Description = body.Description;
        head.Ranks = body.Ranks;
        head.WeaponStock = body.WeaponStock;
        head.Inventory = body.Inventory;
        head.ThreatDetailJson = await svc.GetThreatDetailJsonAsync("f-open", scope);

        AssertSameProperties(detail, head);
        Assert.NotEmpty(detail.Ranks);
    }

    private static void AssertSameProperties(object expected, object actual)
    {
        foreach (var prop in expected.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0 || (prop.Name == nameof(Faction) && expected is not Faction))
            {
                continue;
            }
            var left = prop.GetValue(expected);
            var right = prop.GetValue(actual);
            if (left is System.Collections.IEnumerable lists && left is not string)
            {
                var a = lists.Cast<object>().OrderBy(o => ((dynamic)o).Id).ToList();
                var b = ((System.Collections.IEnumerable)right!).Cast<object>().OrderBy(o => ((dynamic)o).Id).ToList();
                Assert.True(a.Count == b.Count, $"{expected.GetType().Name}.{prop.Name} count {a.Count} vs {b.Count}");
                for (var i = 0; i < a.Count; i++)
                {
                    AssertSameProperties(a[i], b[i]);
                }
            }
            else
            {
                Assert.True(Equals(left, right), $"{expected.GetType().Name}.{prop.Name}: {left} vs {right}");
            }
        }
    }

    [Fact]
    public async Task Partner_threat_detail_is_redacted_like_detail()
    {
        SeedFull("f-open");
        SeedShare("f-open", PartnerAgency.LSPD);
        SeedBlockedDocs(PartnerAgency.LSPD);
        var svc = NewService();

        var json = await svc.GetThreatDetailJsonAsync("f-open", Partner());
        var detail = await svc.GetDetailAsync("f-open", Partner());

        Assert.Equal(detail!.ThreatDetailJson, json);
        Assert.NotEqual(DetailJson, json);
        Assert.DoesNotContain(ThreatDetailRedaction.PersonDocHeat, json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Members_are_loaded_once_for_count_and_panel()
    {
        SeedFull("f-open");
        using (var db = _ctx.NewContext())
        {
            db.People.Add(Seed.Person("pm"));
            db.FactionMembers.Add(new FactionMember { Id = "m-1", FactionId = "f-open", PersonId = "pm", IsLead = true });
            db.SaveChanges();
        }
        var counter = new QueryCounter();
        var svc = NewService(counter.FactoryFor(_ctx));
        var scope = Leadership();

        var members = await svc.GetMembersAsync("f-open", scope);
        var once = counter.Commands;
        var shown = await PreloadedList.OrLoadAsync(members, () => svc.GetMembersAsync("f-open", scope));

        Assert.Equal(once, counter.Commands);
        Assert.Single(shown);
        Assert.Single(await PreloadedList.OrLoadAsync(null, () => svc.GetMembersAsync("f-open", scope)));
        Assert.True(counter.Commands > once);
    }
}
