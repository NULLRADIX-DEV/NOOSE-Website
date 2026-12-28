using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for the drug route head and part loaders on SQLite.</summary>
public sealed class DrugRouteHeadTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private DrugRouteService NewService()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IPersonService>(),
            Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>(),
            Substitute.For<IDrugRoutePhotoStorageService>(), new SapGrantService(_ctx.Factory));

    private int _seq;

    private void SeedFull(string id, Action<DrugRoute>? configure = null)
    {
        using var db = _ctx.NewContext();
        if (!db.Factions.Any(f => f.Id == "f-1"))
        {
            db.Factions.Add(Seed.Faction("f-1", "Ballas"));
            db.DrugRouteCategories.Add(new DrugRouteCategory { Id = "kat-1", Name = "Drogen" });
        }
        var route = new DrugRoute
        {
            Id = id,
            CaseNumber = "FIB-DR-2026-" + (++_seq).ToString("0000"),
            Designation = "Route " + id,
            CategoryId = "kat-1",
            Substance = "Kokain",
            Description = "Beschreibung",
            Findings = "Erkenntnisse",
            Remarks = "Bemerkung",
            FactionId = "f-1",
            Classification = Classification.SuspicionCase,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        route.Photos.Add(new DrugRoutePhoto { Id = id + "-f1", DrugRouteId = id, FileNameSaved = "a.png", OriginalName = "a.png", ContentType = "image/png", SizeBytes = 10, IsTitleImage = true, CreatedAt = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), StationId = "st-1", Caption = "Unterschrift", CreatedById = "creator", ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc), ModifiedById = "modifier" });
        route.Photos.Add(new DrugRoutePhoto { Id = id + "-f2", DrugRouteId = id, FileNameSaved = "b.png", OriginalName = "b.png", ContentType = "image/png", SizeBytes = 20, IsDeleted = true });
        configure?.Invoke(route);
        db.DrugRoutes.Add(route);
        db.SaveChanges();
    }

    private void SeedShare(string id, PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(DrugRoute), EntityId = id, Agency = agency });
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
        SeedFull("r-visible");
        SeedFull("r-vs", x => x.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("r-vs-tru", x => x.SecrecyLevel = DocumentClassification.Tru);
        SeedFull("r-vs-hrb", x => x.SecrecyLevel = DocumentClassification.Hrb);
        SeedFull("r-deleted", x => x.IsDeleted = true);
        SeedShare("r-visible", PartnerAgency.LSPD);
        SeedShare("r-vs", PartnerAgency.LSPD);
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
        return (scope, kind == "unknown" ? "r-missing" : "r-" + kind);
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
        SeedFull("r-vs", x => x.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("r-deleted", x => x.IsDeleted = true);
        SeedFull("r-open");
        using (var db = _ctx.NewContext())
        {
            db.People.Add(Seed.Person("pm"));
            foreach (var id in new[] { "r-vs", "r-deleted", "r-open" })
            {
                db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(DrugRoute), EntityId = id, Timestamp = DateTime.UtcNow });
                db.DrugRouteStations.Add(new DrugRouteStation { Id = "s-" + id, DrugRouteId = id, SortOrder = 1, Location = "Hafen" });
                db.DrugRoutePeople.Add(new DrugRoutePerson { Id = "m-" + id, DrugRouteId = id, PersonId = "pm" });
            }
            db.SaveChanges();
        }
        var (scope, id2) = kind switch
        {
            "vs" => (Rank2(), "r-vs"),
            "deleted" => (Leadership(), "r-deleted"),
            "unknown" => (Leadership(), "r-missing"),
            _ => (Partner(), "r-open"),
        };
        var svc = NewService();

        Assert.Null(await svc.GetHeadAsync(id2, scope));
        Assert.Null(await svc.GetBodyAsync(id2, scope));
        Assert.Empty(await svc.GetClassificationHistoryAsync(id2, scope));
        Assert.Empty(await svc.GetStationsAsync(id2, scope));
        Assert.Empty(await svc.GetPeopleAsync(id2, scope));
    }

    [Fact]
    public async Task Visible_record_yields_every_part()
    {
        SeedFull("r-open");
        using (var db = _ctx.NewContext())
        {
            db.People.Add(Seed.Person("pm"));
            db.DrugRouteStations.Add(new DrugRouteStation { DrugRouteId = "r-open", SortOrder = 1, Location = "Hafen" });
            db.DrugRoutePeople.Add(new DrugRoutePerson { DrugRouteId = "r-open", PersonId = "pm" });
            db.SaveChanges();
        }
        var svc = NewService();

        Assert.Single(await svc.GetStationsAsync("r-open", Leadership()));
        Assert.Single(await svc.GetPeopleAsync("r-open", Leadership()));
    }

    [Fact]
    public async Task Faction_the_viewer_may_not_open_stays_unnamed()
    {
        SeedFull("r-open");
        using (var db = _ctx.NewContext())
        {
            db.Factions.Single(f => f.Id == "f-1").SecrecyLevel = DocumentClassification.Leadership;
            db.SaveChanges();
        }
        var svc = NewService();

        var detail = await svc.GetDetailAsync("r-open", Rank2());
        var head = await svc.GetHeadAsync("r-open", Rank2());

        Assert.NotNull(head);
        Assert.Null(detail!.Faction);
        Assert.Null(head.Faction);
        Assert.Equal("f-1", head.FactionId);
        Assert.Equal("Ballas", (await svc.GetHeadAsync("r-open", Leadership()))!.Faction?.Name);
    }

    [Fact]
    public async Task Partner_head_photos_match_the_detail()
    {
        SeedFull("r-open");
        SeedShare("r-open", PartnerAgency.LSPD);
        var svc = NewService();

        var detail = await svc.GetDetailAsync("r-open", Partner());
        var head = await svc.GetHeadAsync("r-open", Partner());

        Assert.NotNull(detail);
        Assert.NotNull(head);
        Assert.Equal(detail.Photos.Select(p => p.Id).Order(), head.Photos.Select(p => p.Id).Order());
    }

    [Fact]
    public async Task Head_carries_no_long_text()
    {
        SeedFull("r-open");

        var head = await NewService().GetHeadAsync("r-open", Leadership());

        Assert.NotNull(head);
        Assert.Null(head.Description);
        Assert.Null(head.Findings);
        Assert.Null(head.Remarks);
        Assert.Single(head.Photos);
        Assert.Equal("Route r-open", head.Designation);
        Assert.Equal("Kokain", head.Substance);
    }

    [Fact]
    public async Task Head_plus_body_equals_detail()
    {
        SeedFull("r-open", x =>
        {
            x.IsArchived = true;
            x.ArchivedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
            x.ArchivedById = "arch";
            x.ArchiveReason = "Grund";
            x.ModifiedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            x.ModifiedById = "mod";
            x.CreatedById = "cre";
            x.AgingDisabled = true;
            x.SecrecyLevel = DocumentClassification.Tru;
        });
        var svc = NewService();
        var scope = Leadership();

        var detail = (await svc.GetDetailAsync("r-open", scope))!;
        var head = (await svc.GetHeadAsync("r-open", scope))!;
        var body = (await svc.GetBodyAsync("r-open", scope))!;
        head.Description = body.Description;
        head.Findings = body.Findings;
        head.Remarks = body.Remarks;

        HeadAsserts.AllScalarsSeeded(detail, nameof(DrugRoute.IsDeleted), nameof(DrugRoute.DeletedAt), nameof(DrugRoute.DeletedById), nameof(DrugRoute.Stations), nameof(DrugRoute.People));
        HeadAsserts.SameProperties(detail, head, nameof(DrugRoute.Faction), nameof(DrugRoute.Category), nameof(DrugRoute));
        Assert.Equal(detail.Faction?.Name, head.Faction?.Name);
        Assert.Equal("Drogen", head.Category?.Name);
        Assert.NotNull(detail.Description);
    }
}
