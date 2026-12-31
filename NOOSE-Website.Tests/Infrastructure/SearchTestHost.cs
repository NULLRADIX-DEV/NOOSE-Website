using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Search;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Builds a real <see cref="SearchService"/> over the registered provider set.</summary>
/// <remarks>
/// Goes through <c>AddSearchProviders</c> rather than a hand-written list, so a provider missing from the
/// composition root fails here too.
/// MaxConcurrency is pinned to 1: <see cref="SqliteTestContext"/> hands every context the same open connection,
/// and two concurrent commands on one SQLite connection are undefined behaviour.
/// </remarks>
public static class SearchTestHost
{
    private const int GenerousMs = 30_000;

    /// <summary>Budgets no load reaches, one provider at a time.</summary>
    public static SearchOptions Settings() => new()
    {
        BudgetMs = GenerousMs,
        ProviderBudgetMs = GenerousMs,
        QuickBudgetMs = GenerousMs,
        MaxConcurrency = 1,
    };

    public static SearchService NewService(
        SqliteTestContext ctx,
        IPartnerVisibilityPolicyService? partnerPolicy = null,
        SearchOptions? options = null,
        ITestLockService? testLocks = null)
        => NewService(Providers(ctx), ctx, partnerPolicy, options, testLocks);

    /// <summary>Same over a given provider set.</summary>
    public static SearchService NewService(
        IEnumerable<ISearchProvider> providers,
        SqliteTestContext ctx,
        IPartnerVisibilityPolicyService? partnerPolicy = null,
        SearchOptions? options = null,
        ITestLockService? testLocks = null)
    {
        var settings = options ?? Settings();
        settings.MaxConcurrency = 1;

        return new SearchService(
            providers,
            ctx.Factory,
            partnerPolicy ?? new UnrestrictedPartnerPolicy(),
            Options.Create(settings),
            NullLogger<SearchService>.Instance,
            DbFanOutGate.Unbounded,
            new FullSearchLimit(int.MaxValue),
            testLocks);
    }

    /// <summary>Fake providers without a database, so concurrency stays as given.</summary>
    public static SearchService WithoutDatabase(
        IEnumerable<ISearchProvider> providers,
        SearchOptions options,
        ILogger<SearchService>? log = null,
        DbFanOutGate? gate = null,
        FullSearchLimit? limit = null,
        ITestLockService? testLocks = null)
        => new(
            providers,
            null!,
            new UnrestrictedPartnerPolicy(),
            Options.Create(options),
            log ?? NullLogger<SearchService>.Instance,
            gate ?? DbFanOutGate.Unbounded,
            limit ?? new FullSearchLimit(int.MaxValue),
            testLocks);

    /// <summary>All providers the composition root registers, for tests that assert over the roster.</summary>
    public static IReadOnlyList<ISearchProvider> Providers(SqliteTestContext ctx)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IDbContextFactory<AppDbContext>>(ctx.Factory);
        services.AddSearchProviders();
        return services.BuildServiceProvider().GetServices<ISearchProvider>().ToList();
    }

    /// <summary>The default: no partner rank is configured, so no rank narrows anything.</summary>
    public sealed class UnrestrictedPartnerPolicy : IPartnerVisibilityPolicyService
    {
        public Task<IReadOnlySet<string>?> GetAllowedTypesAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlySet<string>?>(null);

        public Task<IReadOnlySet<string>?> GetVisibleTabsAsync(
            ClaimsPrincipal user, string typeKey, string recordId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlySet<string>?>(null);

        public Task<IReadOnlyDictionary<string, IReadOnlySet<string>?>> GetVisibleTabsManyAsync(PartnerAgency agency,
            string? meId, string typeKey, IReadOnlyCollection<string> recordIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<string, IReadOnlySet<string>?>>(
                recordIds.ToDictionary(id => id, _ => (IReadOnlySet<string>?)null));
    }

    /// <summary>A partner rank restricted to the named type keys.</summary>
    public sealed class RankRestrictedPartnerPolicy(params string[] allowed) : IPartnerVisibilityPolicyService
    {
        private readonly IReadOnlySet<string> _allowed = allowed.ToHashSet(StringComparer.Ordinal);

        public Task<IReadOnlySet<string>?> GetAllowedTypesAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlySet<string>?>(user.IsPartner() ? _allowed : null);

        public Task<IReadOnlySet<string>?> GetVisibleTabsAsync(
            ClaimsPrincipal user, string typeKey, string recordId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlySet<string>?>(null);

        public Task<IReadOnlyDictionary<string, IReadOnlySet<string>?>> GetVisibleTabsManyAsync(PartnerAgency agency,
            string? meId, string typeKey, IReadOnlyCollection<string> recordIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<string, IReadOnlySet<string>?>>(
                recordIds.ToDictionary(id => id, _ => (IReadOnlySet<string>?)null));
    }
}
