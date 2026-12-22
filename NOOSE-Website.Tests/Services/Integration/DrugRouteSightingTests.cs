using System.Security.Claims;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.DrugRoutes;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Sightings on a drug route: who may write them, what counts, who may read them.</summary>
public sealed class DrugRouteSightingTests
{
    private static ClaimsPrincipal Leader()
        => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    private static ClaimsPrincipal Field(string id)
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).Build();

    private static ClaimsPrincipal Supervision()
        => ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build();

    private static int _caseNo;

    private static DrugRouteService NewService(SqliteTestContext ctx)
    {
        var caseNo = Substitute.For<ICaseNumberService>();
        caseNo.NextAsync(Arg.Any<AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => $"FIB-DR-2026-{Interlocked.Increment(ref _caseNo):0000}");
        return new DrugRouteService(ctx.Factory, caseNo, Substitute.For<IPersonService>(),
            Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>(),
            Substitute.For<IDrugRoutePhotoStorageService>(), new SapGrantService(ctx.Factory));
    }

    private static Task<DrugRoute> RouteAsync(DrugRouteService svc, string name = "Kokain Nord",
        DocumentClassification level = DocumentClassification.None)
        => svc.CreateAsync(new DrugRouteInput { Designation = name, SecrecyLevel = level }, Leader());

    private static DrugRouteSightingInput Seen(int count, string? stationId = null, DateTime? at = null, string? note = null)
        => new() { PersonCount = count, StationId = stationId, SeenAt = at ?? DateTime.UtcNow.AddMinutes(-1), Note = note };

    [Fact]
    public async Task A_sighting_names_its_station_and_its_agent()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1"));
            db.SaveChanges();
        }
        var svc = NewService(ctx);
        var route = await RouteAsync(svc);
        var station = await svc.StationAddAsync(route.Id, new() { Location = "Hafen" }, Leader());

        await svc.SightingAddAsync(route.Id, Seen(5, station.Id, note: " zwei Fahrzeuge "), Field("a1"));
        await svc.SightingAddAsync(route.Id, Seen(0, at: DateTime.UtcNow.AddHours(-2)), Field("a1"));

        var rows = await svc.GetSightingsAsync(route.Id, DateTime.UtcNow.AddDays(-1), ViewerScope.From(Field("a2")));
        Assert.Equal([5, 0], rows.Select(r => r.PersonCount));
        Assert.Equal(["Hafen", DrugRouteRules.WholeRoute], rows.Select(r => r.Station));
        Assert.Equal("zwei Fahrzeuge", rows[0].Note);
        Assert.All(rows, r => Assert.Equal("a1", r.AgentId));
        Assert.All(rows, r => Assert.False(string.IsNullOrWhiteSpace(r.AgentName)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(501)]
    public async Task A_count_out_of_range_is_refused(int count)
    {
        using var ctx = new SqliteTestContext();
        var svc = NewService(ctx);
        var route = await RouteAsync(svc);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SightingAddAsync(route.Id, Seen(count), Leader()));
    }

    [Fact]
    public async Task A_sighting_in_the_future_is_refused()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewService(ctx);
        var route = await RouteAsync(svc);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SightingAddAsync(route.Id, Seen(1, at: DateTime.UtcNow.AddHours(1)), Leader()));
    }

    [Fact]
    public async Task Another_routes_station_is_refused()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewService(ctx);
        var a = await RouteAsync(svc);
        var b = await RouteAsync(svc, "Meth Süd");
        var foreign = await svc.StationAddAsync(b.Id, new() { Location = "Labor" }, Leader());

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SightingAddAsync(a.Id, Seen(1, foreign.Id), Leader()));
    }

    [Fact]
    public async Task Only_the_author_and_leadership_change_or_remove_a_sighting()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewService(ctx);
        var route = await RouteAsync(svc);
        var sighting = await svc.SightingAddAsync(route.Id, Seen(3), Field("a1"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SightingChangeAsync(sighting.Id, Seen(9), Field("a2")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SightingRemoveAsync(sighting.Id, Field("a2")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SightingRemoveAsync(sighting.Id, Supervision()));

        await svc.SightingChangeAsync(sighting.Id, Seen(4), Field("a1"));
        await svc.SightingChangeAsync(sighting.Id, Seen(6), Leader());
        using (var db = ctx.NewContext())
        {
            Assert.Equal(6, db.DrugRouteSightings.Single().PersonCount);
        }
        await svc.SightingRemoveAsync(sighting.Id, Field("a1"));
        using var check = ctx.NewContext();
        Assert.Empty(check.DrugRouteSightings);
    }

    [Fact]
    public async Task A_removed_station_stays_named_and_the_sighting_stays_editable()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewService(ctx);
        var route = await RouteAsync(svc);
        var station = await svc.StationAddAsync(route.Id, new() { Location = "Hafen" }, Leader());
        var sighting = await svc.SightingAddAsync(route.Id, Seen(3, station.Id), Leader());
        using (var db = ctx.NewContext())
        {
            db.DrugRouteStations.Single().IsDeleted = true;
            db.SaveChanges();
        }

        await svc.SightingChangeAsync(sighting.Id, Seen(5, station.Id), Leader());

        var row = Assert.Single(await svc.GetSightingsAsync(route.Id, DateTime.UtcNow.AddDays(-1), ViewerScope.From(Leader())));
        Assert.Equal("Hafen (entfernt)", row.Station);
        Assert.Equal(5, row.PersonCount);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SightingAddAsync(route.Id, Seen(1, station.Id), Leader()));
    }

    [Fact]
    public async Task A_classified_route_hides_its_sightings_and_takes_none()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewService(ctx);
        var route = await RouteAsync(svc, "Geheimroute", DocumentClassification.Leadership);
        await svc.SightingAddAsync(route.Id, Seen(3), Leader());

        Assert.Empty(await svc.GetSightingsAsync(route.Id, DateTime.UtcNow.AddDays(-1), ViewerScope.From(Field("a1"))));
        await Assert.ThrowsAnyAsync<Exception>(() => svc.SightingAddAsync(route.Id, Seen(1), Field("a1")));
    }

    [Fact]
    public async Task A_partner_never_reads_sightings_even_of_a_route_released_whole()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewService(ctx);
        var route = await RouteAsync(svc);
        await svc.SightingAddAsync(route.Id, Seen(3), Leader());
        using (var db = ctx.NewContext())
        {
            db.PartnerShares.Add(new()
            {
                EntityType = nameof(DrugRoute), EntityId = route.Id, Agency = PartnerAgency.Parlament, IncludesChildren = true,
            });
            db.SaveChanges();
        }

        var partner = TestScopes.Partner(PartnerAgency.Parlament);
        Assert.NotNull(await svc.GetDetailAsync(route.Id, partner));
        Assert.Empty(await svc.GetSightingsAsync(route.Id, DateTime.UtcNow.AddDays(-1), partner));
    }
}
