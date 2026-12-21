using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Prefetch;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Warming a record head: only the service's own head load, same visibility, no rows written.</summary>
public sealed class RecordHeadPrefetcherTests : IDisposable
{
    private const string Id = "0b9d5e7c-3a41-4f6e-9c2d-7a1e5b8f4d03";

    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("agent").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Leader = ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
        .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build();

    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private static PrefetchCache NewCache()
        => new(new PartnerReleaseGeneration(), new ManualTimeProvider(DateTimeOffset.UtcNow));

    private static RecordHeadPrefetcher Build(IPersonService? people = null)
        => new(people ?? Substitute.For<IPersonService>(), Substitute.For<IFactionService>(),
            Substitute.For<ICaseService>(), Substitute.For<IOperationService>(), Substitute.For<IPersonGroupService>(),
            Substitute.For<IPartyService>(), Substitute.For<ITaskforceService>(), Substitute.For<IDrugRouteService>(),
            NullLogger<RecordHeadPrefetcher>.Instance);

    private PersonService RealPeople()
    {
        var threat = Substitute.For<IThreatScoreService>();
        return new PersonService(_ctx.Factory, Substitute.For<IFileStorageService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<ICaseNumberService>(), threat,
            Substitute.For<INotificationService>(), Substitute.For<IPublicWantedService>(),
            Substitute.For<IRecencyService>(), new InlineThreatScoreQueue(threat), new SapGrantService(_ctx.Factory));
    }

    private async Task SeedAsync(Action<Person>? configure = null)
    {
        await using var db = _ctx.NewContext();
        db.People.Add(Seed.Person(Id, "Max", configure));
        await db.SaveChangesAsync();
    }

    private async Task<Person?> TakeAsync(PrefetchCache cache, ClaimsPrincipal user)
        => cache.TryTake<Person?>(RecordHeadPrefetcher.KeyFor(nameof(Person), Id), ViewerScope.From(user), out var head)
            ? await head
            : throw new InvalidOperationException("miss");

    [Theory]
    [InlineData("/personen/", true)]
    [InlineData("/fraktionen/", true)]
    [InlineData("/vorgaenge/", true)]
    [InlineData("/operationen/", true)]
    [InlineData("/personengruppen/", true)]
    [InlineData("/parteien/", true)]
    [InlineData("/taskforces/", true)]
    [InlineData("/drogenrouten/", true)]
    [InlineData("/personen/neu", false)]
    [InlineData("/personen/abc", false)]
    [InlineData("/personen/0b9d5e7c-3a41-4f6e-9c2d-7a1e5b8f4d0", false)]
    [InlineData("/personen/0B9D5E7C-3A41-4F6E-9C2D-7A1E5B8F4D03", false)]
    [InlineData("/personen/1/bearbeiten", false)]
    [InlineData("/unbekannt/", false)]
    [InlineData("/personal/", false)]
    [InlineData("/termine/", false)]
    public void Matches_only_record_routes_with_a_guid(string prefix, bool expected)
    {
        var path = prefix.EndsWith('/') ? prefix + Id : prefix;
        Assert.Equal(expected, Build().Matches(path));
    }

    [Theory]
    [InlineData("/personen")]
    [InlineData("/personen/" + Id + "/bearbeiten")]
    [InlineData("/personen/" + Id + "/druck")]
    [InlineData("/personen/" + Id + "?tab=x")]
    [InlineData("/personen/" + Id + "#a")]
    [InlineData("/personen/neu/" + Id)]
    public void Does_not_match_lists_edit_print_or_deeper_paths(string path) => Assert.False(Build().Matches(path));

    [Fact]
    public async Task Warm_then_take_gives_the_head_to_the_same_viewer_only()
    {
        await SeedAsync();
        var cache = NewCache();
        await Build(RealPeople()).WarmAsync("/personen/" + Id, Leader, cache, default);

        Assert.False(cache.TryTake<Person?>(RecordHeadPrefetcher.KeyFor(nameof(Person), Id), ViewerScope.From(Agent), out _));
        await Build(RealPeople()).WarmAsync("/personen/" + Id, Leader, cache, default);
        var head = await TakeAsync(cache, Leader);

        Assert.Equal(Id, head?.Id);
    }

    [Fact]
    public async Task Warmed_hidden_record_yields_null()
    {
        await SeedAsync(p => p.SecrecyLevel = DocumentClassification.Leadership);
        var cache = NewCache();
        await Build(RealPeople()).WarmAsync("/personen/" + Id, Agent, cache, default);

        Assert.Null(await TakeAsync(cache, Agent));
    }

    [Fact]
    public async Task Warmed_unshared_record_yields_null_for_a_partner()
    {
        await SeedAsync();
        var cache = NewCache();
        await Build(RealPeople()).WarmAsync("/personen/" + Id, Partner, cache, default);

        Assert.Null(await TakeAsync(cache, Partner));
    }

    [Fact]
    public async Task Warming_writes_no_access_or_audit_rows()
    {
        await SeedAsync();
        await using (var before = _ctx.NewContext())
        {
            before.AccessLogs.RemoveRange(before.AccessLogs);
            before.AuditLogs.RemoveRange(before.AuditLogs);
            await before.SaveChangesAsync();
        }
        await Build(RealPeople()).WarmAsync("/personen/" + Id, Leader, NewCache(), default);

        await using var db = _ctx.NewContext();
        Assert.Empty(await db.AccessLogs.ToListAsync());
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task Head_warmed_before_a_revocation_still_yields_no_head_on_open()
    {
        await SeedAsync();
        var cache = NewCache();
        await Build(RealPeople()).WarmAsync("/personen/" + Id, Agent, cache, default);
        await using (var db = _ctx.NewContext())
        {
            (await db.People.SingleAsync(p => p.Id == Id)).SecrecyLevel = DocumentClassification.Leadership;
            await db.SaveChangesAsync();
        }
        var user = Substitute.For<ICurrentUserService>();
        user.GetAsync().Returns(new CurrentUserInfo("agent", "agent", false, false, false));
        var open = new RecordOpenService(new AccessLogService(_ctx.Factory, user), _ctx.Factory,
            new RecordOpenOptions(MaxConcurrency: 1));
        var scope = ViewerScope.From(Agent);

        var result = await open.OpenAsync(nameof(Person), Id, scope,
            c => cache.TakeOrLoadAsync(RecordHeadPrefetcher.KeyFor(nameof(Person), Id), scope,
                c2 => RealPeople().GetHeadAsync(Id, scope, c2), c));

        Assert.Null(result.Head);
        await using var check = _ctx.NewContext();
        Assert.Empty(await check.AccessLogs.ToListAsync());
    }

    [Fact]
    public async Task Failing_service_is_swallowed()
    {
        var people = Substitute.For<IPersonService>();
        people.GetHeadAsync(Arg.Any<string>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("down"));

        await Build(people).WarmAsync("/personen/" + Id, Leader, NewCache(), default);
    }
}
