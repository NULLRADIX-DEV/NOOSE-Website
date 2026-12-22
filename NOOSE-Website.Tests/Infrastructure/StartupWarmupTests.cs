using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Startup warm-up tests.</summary>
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

    private static ServiceProvider BuildReal(SqliteTestContext ctx)
    {
        var rare = RareDataTests.Fresh();
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new RecencySettings(30, 90, false));
        var threat = Substitute.For<IThreatScoreService>();
        var people = new PersonService(ctx.Factory, Substitute.For<IFileStorageService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<ICaseNumberService>(),
            threat, Substitute.For<INotificationService>(), Substitute.For<IPublicWantedService>(), recency,
            new InlineThreatScoreQueue(threat), new SapGrantService(ctx.Factory));
        var factions = new FactionService(ctx.Factory, Substitute.For<ICaseNumberService>(),
            Substitute.For<IProfileSuggestionService>(), people, Substitute.For<IFactionPhotoStorageService>(),
            threat, Substitute.For<INotificationService>(), Substitute.For<IPublicFactionProfileService>(), recency,
            Substitute.For<IDrugRouteService>(), new SapGrantService(ctx.Factory));
        var cases = new CaseService(ctx.Factory, Substitute.For<ICaseNumberService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<INotificationService>(), recency,
            new SapGrantService(ctx.Factory));
        var root = Path.Combine(Path.GetTempPath(), "noose-warmup-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var env = Substitute.For<IWebHostEnvironment>();
        env.ContentRootPath.Returns(root);
        var settings = new SystemSettingService(ctx.Factory, new MemoryCache(new MemoryCacheOptions()), env,
            Options.Create(new FileUploadOptions()));
        return Build(ctx, rare, s =>
        {
            s.AddSingleton<IPersonService>(people);
            s.AddSingleton<IFactionService>(factions);
            s.AddSingleton<ICaseService>(cases);
            s.AddSingleton<ISystemSettingService>(settings);
            s.AddSingleton<ICustomFieldDefinitionService>(new CustomFieldDefinitionService(ctx.Factory, rare));
            s.AddSingleton<ILawService>(new LawService(ctx.Factory, Substitute.For<IPublicLawService>(), rare));
            s.AddSingleton<IFinancingCatalogService>(new FinancingCatalogService(ctx.Factory,
                Substitute.For<IProfileSuggestionService>(), rare));
            s.AddSingleton<IFoodCatalogService>(new FoodCatalogService(ctx.Factory,
                Substitute.For<IEvidenceService>(), rare));
        });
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
            seed.People.Add(Seed.Person("p1"));
            seed.Factions.Add(Seed.Faction("f1"));
            seed.Cases.Add(Seed.Case("c1", "Fall"));
            await seed.SaveChangesAsync();
        }
        await using var sp = BuildReal(ctx);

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
    public async Task Warmup_runs_off_the_start_callback()
    {
        using var ctx = new SqliteTestContext();
        var started = new CancellationTokenSource();
        var life = Substitute.For<Microsoft.Extensions.Hosting.IHostApplicationLifetime>();
        using var got = new ManualResetEventSlim();
        life.ApplicationStarted.Returns(_ => { got.Set(); return started.Token; });
        using var entered = new ManualResetEventSlim();
        var warmupThread = 0;
        var scope = Substitute.For<IServiceScope>();
        var tags = Substitute.For<ITagService>();
        tags.GetAllAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            warmupThread = Environment.CurrentManagedThreadId;
            entered.Set();
            return Task.FromResult(new List<Tag>());
        });
        await using var sp = Build(ctx, RareDataTests.Fresh(), s => s.AddSingleton(tags));
        scope.ServiceProvider.Returns(sp);
        var factory = Substitute.For<IServiceScopeFactory>();
        factory.CreateScope().Returns(scope);
        var warmup = new StartupWarmup(factory, life, NullLogger<StartupWarmup>.Instance);
        // no sync context
        await Task.Run(() => warmup.StartAsync(CancellationToken.None));
        // token read first
        Assert.True(got.Wait(TimeSpan.FromSeconds(10)));

        var callbackThread = 0;
        var caller = new Thread(() =>
        {
            callbackThread = Environment.CurrentManagedThreadId;
            started.Cancel();
            // hold thread
            entered.Wait(TimeSpan.FromSeconds(10));
        });
        caller.Start();
        Assert.True(caller.Join(TimeSpan.FromSeconds(15)));
        await warmup.StopAsync(CancellationToken.None);

        Assert.True(entered.IsSet);
        Assert.NotEqual(callbackThread, warmupThread);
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
