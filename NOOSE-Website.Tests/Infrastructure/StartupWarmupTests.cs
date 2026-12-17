using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Warm-up after start: read-only, one failing step never stops the rest.</summary>
public sealed class StartupWarmupTests
{
    private static ServiceProvider Build(SqliteTestContext ctx, RareData rare, Action<ServiceCollection>? tweak = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(rare);
        services.AddSingleton<ITagService>(new TagService(ctx.Factory, rare));
        services.AddSingleton(Substitute.For<ICustomFieldDefinitionService>());
        services.AddSingleton(Substitute.For<ILawService>());
        services.AddSingleton(Substitute.For<IFinancingCatalogService>());
        services.AddSingleton(Substitute.For<IFoodCatalogService>());
        services.AddSingleton(Substitute.For<ISystemSettingService>());
        services.AddSingleton(Substitute.For<IPersonService>());
        services.AddSingleton(Substitute.For<IFactionService>());
        services.AddSingleton(Substitute.For<ICaseService>());
        services.AddSingleton(Substitute.For<IOperationService>());
        services.AddSingleton(Substitute.For<IPersonGroupService>());
        services.AddSingleton(Substitute.For<IPartyService>());
        services.AddSingleton(Substitute.For<IDrugRouteService>());
        services.AddSingleton(Substitute.For<IAgentActivityService>());
        tweak?.Invoke(services);
        return services.BuildServiceProvider();
    }

    private static StartupWarmup NewWarmup()
        => new(Substitute.For<IServiceScopeFactory>(), Substitute.For<Microsoft.Extensions.Hosting.IHostApplicationLifetime>(),
            NullLogger<StartupWarmup>.Instance);

    [Fact]
    public async Task Warmup_writes_nothing()
    {
        using var ctx = new SqliteTestContext();
        await using (var seed = ctx.NewContext())
        {
            seed.Tags.Add(new Tag { Name = "t" });
            seed.Cases.Add(Seed.Case("c1", "Fall"));
            await seed.SaveChangesAsync();
        }
        await using var sp = Build(ctx, RareDataTests.Fresh());

        async Task<int[]> CountsAsync()
        {
            await using var db = ctx.NewContext();
            return [db.AccessLogs.Count(), db.AuditLogs.Count(), db.Notifications.Count()];
        }

        var before = await CountsAsync();
        await NewWarmup().RunAsync(sp, CancellationToken.None);
        Assert.Equal(before, await CountsAsync());
    }

    [Fact]
    public async Task Warmup_fills_rare_data()
    {
        using var ctx = new SqliteTestContext();
        var rare = RareDataTests.Fresh();
        await using (var seed = ctx.NewContext())
        {
            seed.Tags.Add(new Tag { Name = "eins" });
            await seed.SaveChangesAsync();
        }
        await using var sp = Build(ctx, rare);
        var generation = rare.Generation(RareData.Areas.Tags);

        await NewWarmup().RunAsync(sp, CancellationToken.None);

        await using (var db = ctx.NewContext())
        {
            db.Tags.Add(new Tag { Name = "zwei" });
            await db.SaveChangesAsync();
        }
        Assert.Equal(generation, rare.Generation(RareData.Areas.Tags));
        Assert.Single(await sp.GetRequiredService<ITagService>().GetAllAsync());
    }

    [Fact]
    public async Task Warmup_survives_a_failing_step()
    {
        using var ctx = new SqliteTestContext();
        var law = Substitute.For<ILawService>();
        law.GetBooksAsync(Arg.Any<CancellationToken>(), Arg.Any<PartnerAgency?>(), Arg.Any<string?>())
            .ThrowsAsync(new InvalidOperationException("boom"));
        var people = Substitute.For<IPersonService>();
        await using var sp = Build(ctx, RareDataTests.Fresh(), s =>
        {
            s.AddSingleton(law);
            s.AddSingleton(people);
        });

        await NewWarmup().RunAsync(sp, CancellationToken.None);

        await people.Received().GetPageAsync(Arg.Any<NOOSE_Website.Models.Lists.PersonListQuery>(),
            Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Viewer_is_an_internal_agent_without_extra_rights()
    {
        var viewer = StartupWarmup.Viewer(Rank.SpecialAgent);

        Assert.True(viewer.IsInternalAgent());
        Assert.False(viewer.IsAdmin());
        Assert.False(viewer.IsOnlyReader());
        Assert.False(viewer.IsDemo());
        Assert.False(viewer.IsPartner());
        Assert.Equal("warmup-2", viewer.FindFirst(ClaimTypes.NameIdentifier)?.Value);
    }
}
