using System.Runtime.CompilerServices;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Services.Search;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Only these tests set a short search budget.</summary>
public sealed class SearchBudgetTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    [Fact]
    public void Search_test_host_budgets_outlast_any_load()
    {
        var settings = SearchTestHost.Settings();

        Assert.True(settings.QuickBudgetMs >= 30_000);
        Assert.True(settings.BudgetMs >= 30_000);
        Assert.True(settings.ProviderBudgetMs >= 30_000);
        Assert.Equal(1, settings.MaxConcurrency);
    }

    [Fact]
    public void Production_budgets_stay_unchanged()
    {
        var production = new SearchOptions();

        Assert.Equal(300, production.QuickBudgetMs);
        Assert.Equal(8_000, production.BudgetMs);
        Assert.Equal(2_500, production.ProviderBudgetMs);
    }

    [Fact]
    public void Only_the_host_builds_a_search_service()
    {
        var root = TestsRoot();
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.EndsWith("SearchTestHost.cs", StringComparison.Ordinal)
                && !f.EndsWith(nameof(SearchBudgetTests) + ".cs", StringComparison.Ordinal))
            .Where(f =>
            {
                var text = File.ReadAllText(f);
                return text.Contains("new SearchService(", StringComparison.Ordinal)
                    || text.Contains("Options.Create(new SearchOptions", StringComparison.Ordinal);
            })
            .Select(f => Path.GetRelativePath(root, f))
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public async Task Quick_budget_keeps_what_finished_before_it()
    {
        // fast runs first
        var order = new[] { "Faction", "Person" }.OrderBy(SearchCatalog.Index).ToArray();
        var fast = new StubProvider(order[0], blocks: false);
        var slow = new StubProvider(order[1], blocks: true);
        var tight = SearchTestHost.Settings();
        tight.QuickBudgetMs = 100;

        var hits = await SearchTestHost.NewService([slow, fast], _ctx, options: tight)
            .QuickSearchAsync("Max", ClaimsPrincipalBuilder.Agent("a1"));

        var hit = Assert.Single(hits);
        Assert.Equal(fast.Category, hit.Category);
        Assert.True(slow.Seen.IsCancellationRequested);
    }

    [Fact]
    public async Task Page_budget_names_the_category_it_cut()
    {
        var fast = new StubProvider("Person", blocks: false);
        var slow = new StubProvider("Faction", blocks: true);
        var tight = SearchTestHost.Settings();
        tight.ProviderBudgetMs = 250;

        var results = await SearchTestHost.NewService([slow, fast], _ctx, options: tight)
            .SearchAsync(new SearchCriteria { Text = "Max" }, ClaimsPrincipalBuilder.Agent("a1"));

        Assert.Contains("Person", results.Searched);
        Assert.Equal("Faction", Assert.Single(results.Incomplete));
        Assert.True(slow.Seen.IsCancellationRequested);
    }

    private static string TestsRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    // optionally blocks
    private sealed class StubProvider(string category, bool blocks) : ISearchProvider
    {
        public CancellationToken Seen { get; private set; }

        public string Category => category;

        public PartnerAccess Partner => PartnerAccess.Never;

        public bool AppliesTo(SearchViewer viewer) => true;

        public async Task<IReadOnlyList<SearchHit>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
        {
            await WaitAsync(cancellationToken);
            return [];
        }

        public async Task<IReadOnlyList<QuickHit>> QuickAsync(SearchQuery query, int max, CancellationToken cancellationToken = default)
        {
            await WaitAsync(cancellationToken);
            return [new QuickHit(category, "id-1", "Max Muster", string.Empty)];
        }

        private async Task WaitAsync(CancellationToken cancellationToken)
        {
            Seen = cancellationToken;
            if (blocks)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
        }
    }
}
