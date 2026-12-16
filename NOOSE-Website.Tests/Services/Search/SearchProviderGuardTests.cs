using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Search;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Search;

public class SearchProviderGuardTests
{
    private static ClaimsPrincipal Lead() => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    private static SearchService Svc(
        IEnumerable<ISearchProvider> providers, ListLogger log, DbFanOutGate? gate = null, FullSearchLimit? limit = null,
        int quickBudgetMs = 2_000)
        => new(providers, null!, new SearchTestHost.UnrestrictedPartnerPolicy(),
            Options.Create(new SearchOptions { MaxConcurrency = 4, QuickBudgetMs = quickBudgetMs }),
            log, gate ?? DbFanOutGate.Unbounded, limit ?? new FullSearchLimit(int.MaxValue));

    [Fact]
    public async Task Quick_provider_cancel_without_a_cancelled_budget_is_logged()
    {
        var log = new ListLogger();
        var providers = new[] { new Fake(nameof(Person), (_, _) => throw new OperationCanceledException()) };

        var hits = await Svc(providers, log).QuickSearchAsync("anna", Lead(), 5);

        Assert.Empty(hits);
        Assert.Contains(log.Lines, l => l.Contains(nameof(Person)));
    }

    [Fact]
    public async Task Full_provider_cancel_without_a_cancelled_budget_is_logged()
    {
        var log = new ListLogger();
        var providers = new[] { new Fake(nameof(Person), (_, _) => throw new OperationCanceledException()) };

        var result = await Svc(providers, log).SearchAsync(new SearchCriteria { Text = "anna" }, Lead());

        Assert.Contains(nameof(Person), result.Incomplete);
        Assert.Contains(log.Lines, l => l.Contains(nameof(Person)));
    }

    [Fact]
    public async Task A_spent_budget_is_not_logged()
    {
        var log = new ListLogger();
        var providers = new[]
        {
            new Fake(nameof(Person), async (_, ct) =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return [];
            }),
        };

        await Svc(providers, log, quickBudgetMs: 100).QuickSearchAsync("anna", Lead(), 5, CancellationToken.None);
        Assert.Empty(log.Lines);
    }

    [Fact]
    public async Task Full_search_calls_stay_under_their_own_limit_and_never_deadlock()
    {
        var running = 0;
        var peak = 0;
        Func<SearchQuery, CancellationToken, Task<IReadOnlyList<SearchHit>>> slow = async (_, ct) =>
        {
            var now = Interlocked.Increment(ref running);
            int seen;
            while (now > (seen = Volatile.Read(ref peak)) && Interlocked.CompareExchange(ref peak, now, seen) != seen)
            {
            }
            await Task.Delay(40, ct);
            Interlocked.Decrement(ref running);
            return [];
        };
        var providers = new[]
        {
            new Fake(nameof(Person), slow), new Fake(nameof(Faction), slow), new Fake(nameof(Case), slow),
        };
        var result = await Svc(providers, new ListLogger(), new DbFanOutGate(8), new FullSearchLimit(1))
            .SearchAsync(new SearchCriteria { Text = "anna" }, Lead());

        Assert.Equal(1, peak);
        Assert.Empty(result.Incomplete);
    }

    [Fact]
    public async Task A_full_gate_does_not_deadlock_with_the_search_limit()
    {
        var providers = new[]
        {
            new Fake(nameof(Person), (_, _) => Task.FromResult<IReadOnlyList<SearchHit>>([])),
            new Fake(nameof(Faction), (_, _) => Task.FromResult<IReadOnlyList<SearchHit>>([])),
        };

        var result = await Svc(providers, new ListLogger(), new DbFanOutGate(1), new FullSearchLimit(1))
            .SearchAsync(new SearchCriteria { Text = "anna" }, Lead());

        Assert.Empty(result.Incomplete);
    }

    private sealed class ListLogger : ILogger<SearchService>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Lines)
            {
                Lines.Add(formatter(state, exception));
            }
        }
    }

    private sealed class Fake(
        string category,
        Func<SearchQuery, CancellationToken, Task<IReadOnlyList<SearchHit>>> search) : ISearchProvider
    {
        public string Category => category;

        public PartnerAccess Partner => PartnerAccess.Never;

        public bool AppliesTo(SearchViewer viewer) => true;

        public Task<IReadOnlyList<SearchHit>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
            => search(query, cancellationToken);

        public async Task<IReadOnlyList<QuickHit>> QuickAsync(
            SearchQuery query, int max, CancellationToken cancellationToken = default)
        {
            await search(query, cancellationToken);
            return [];
        }
    }
}
