using System.Security.Claims;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Search;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Search;

public class QuickSearchParallelTests
{
    private static ClaimsPrincipal Lead() => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    private static ClaimsPrincipal Partner()
        => ClaimsPrincipalBuilder.Agent("partner-1").AsPartner(PartnerAgency.DoJ, PartnerRank.Member).Build();

    private static SearchService Svc(
        IEnumerable<ISearchProvider> providers, int concurrency = 4, int budgetMs = 2_000, ITestLockService? locks = null)
        => new(providers, null!, new SearchTestHost.UnrestrictedPartnerPolicy(),
            Options.Create(new SearchOptions { MaxConcurrency = concurrency, QuickBudgetMs = budgetMs }),
            NullLogger<SearchService>.Instance, DbFanOutGate.Unbounded, new FullSearchLimit(int.MaxValue), locks);

    private static Func<SearchQuery, int, CancellationToken, Task<IReadOnlyList<QuickHit>>> Hits(
        string category, int delayMs, params string[] names)
        => async (_, _, ct) =>
        {
            if (delayMs > 0)
            {
                await Task.Delay(delayMs, ct);
            }
            return names.Select((n, i) => new QuickHit(category, $"{category}-{i}", n, string.Empty)).ToList();
        };

    [Fact]
    public async Task Parallel_quick_search_keeps_catalog_order()
    {
        // reverse completion
        var providers = new[]
        {
            new FakeProvider(nameof(Person), Hits(nameof(Person), 160, "Anna Alpha", "Anton Beta")),
            new FakeProvider(nameof(Faction), Hits(nameof(Faction), 120, "Anna Gamma")),
            new FakeProvider(nameof(Case), Hits(nameof(Case), 80, "Anna Delta", "Anna Epsilon", "Anna Zeta")),
            new FakeProvider(nameof(Operation), Hits(nameof(Operation), 40)),
            new FakeProvider(nameof(PersonGroup), Hits(nameof(PersonGroup), 0, "Anna Eta")),
        };

        var hits = await Svc(providers.Reverse()).QuickSearchAsync("anna", Lead(), 20);

        // frozen expectation
        string[] expected =
        [
            "Person-0", "Faction-0", "PersonGroup-0", "Case-0", "Person-1", "Case-1", "Case-2",
        ];
        Assert.Equal(expected, hits.Select(h => h.TargetId).ToArray());
    }

    [Fact]
    public async Task Quick_search_runs_providers_concurrently()
    {
        var gate = new TaskCompletionSource();
        var arrived = 0;
        Func<string, Func<SearchQuery, int, CancellationToken, Task<IReadOnlyList<QuickHit>>>> waiting = category =>
            async (_, _, ct) =>
            {
                if (Interlocked.Increment(ref arrived) == 3)
                {
                    gate.TrySetResult();
                }
                await gate.Task.WaitAsync(ct);
                return [new QuickHit(category, category, $"Treffer {category}", string.Empty)];
            };
        var providers = new[]
        {
            new FakeProvider(nameof(Person), waiting(nameof(Person))),
            new FakeProvider(nameof(Faction), waiting(nameof(Faction))),
            new FakeProvider(nameof(Case), waiting(nameof(Case))),
        };

        var hits = await Svc(providers, concurrency: 4, budgetMs: 5_000).QuickSearchAsync("treffer", Lead(), 10);

        Assert.Equal(3, hits.Count);
    }

    [Fact]
    public async Task Slow_provider_is_dropped_at_budget()
    {
        var providers = new[]
        {
            new FakeProvider(nameof(Person), Hits(nameof(Person), 0, "Anna Alpha")),
            new FakeProvider(nameof(Faction), Hits(nameof(Faction), 60_000, "Anna Gamma")),
            new FakeProvider(nameof(Case), Hits(nameof(Case), 0, "Anna Delta")),
        };

        var hits = await Svc(providers, budgetMs: 100).QuickSearchAsync("anna", Lead(), 10);

        Assert.Equal(["Person-0", "Case-0"], hits.Select(h => h.TargetId).ToArray());
    }

    [Fact]
    public async Task Failing_provider_does_not_hide_the_rest()
    {
        var providers = new[]
        {
            new FakeProvider(nameof(Person), Hits(nameof(Person), 0, "Anna Alpha")),
            new FakeProvider(nameof(Faction), (_, _, _) => throw new InvalidOperationException("boom")),
            new FakeProvider(nameof(Case), Hits(nameof(Case), 0, "Anna Delta")),
        };

        var hits = await Svc(providers).QuickSearchAsync("anna", Lead(), 10);

        Assert.Equal(["Person-0", "Case-0"], hits.Select(h => h.TargetId).ToArray());
    }

    [Fact]
    public async Task Viewer_cancel_still_propagates()
    {
        using var cts = new CancellationTokenSource();
        var providers = new[]
        {
            new FakeProvider(nameof(Person), async (_, _, ct) =>
            {
                await cts.CancelAsync();
                await Task.Delay(Timeout.Infinite, ct);
                return [];
            }),
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Svc(providers).QuickSearchAsync("anna", Lead(), 10, cts.Token));
    }

    [Fact]
    public async Task Partner_cap_and_locked_providers_unchanged()
    {
        var calls = new List<string>();
        Func<string, Func<SearchQuery, int, CancellationToken, Task<IReadOnlyList<QuickHit>>>> track = category =>
            (_, _, _) =>
            {
                lock (calls)
                {
                    calls.Add(category);
                }
                return Task.FromResult<IReadOnlyList<QuickHit>>(
                    [new QuickHit(category, category, "Anna " + category, string.Empty)]);
            };
        var providers = new[]
        {
            new FakeProvider(nameof(Person), track(nameof(Person)), PartnerAccess.ViaShare),
            new FakeProvider(nameof(Faction), track(nameof(Faction)), PartnerAccess.ViaShare),
            new FakeProvider(nameof(Job), track(nameof(Job))),
        };

        var partnerHits = await Svc(providers).QuickSearchAsync("anna", Partner(), 10);
        Assert.DoesNotContain(partnerHits, h => h.Category == nameof(Job));
        Assert.Equal(2, partnerHits.Count);

        calls.Clear();
        var locks = Substitute.For<ITestLockService>();
        locks.GetActiveAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new TestLock("a", "t", ["personen"]));
        var lockedHits = await Svc(providers, locks: locks).QuickSearchAsync("anna", Lead(), 10);

        Assert.DoesNotContain(lockedHits, h => h.Category == nameof(Person));
        Assert.DoesNotContain(nameof(Person), calls);
        Assert.Equal(2, lockedHits.Count);
    }

    private sealed class FakeProvider(
        string category,
        Func<SearchQuery, int, CancellationToken, Task<IReadOnlyList<QuickHit>>> quick,
        PartnerAccess partner = PartnerAccess.Never) : ISearchProvider
    {
        public string Category => category;

        public PartnerAccess Partner => partner;

        public bool AppliesTo(SearchViewer viewer) => true;

        public Task<IReadOnlyList<SearchHit>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SearchHit>>([]);

        public Task<IReadOnlyList<QuickHit>> QuickAsync(SearchQuery query, int max, CancellationToken cancellationToken = default)
            => quick(query, max, cancellationToken);
    }
}
