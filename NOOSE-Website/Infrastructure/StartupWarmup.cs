using System.Diagnostics;
using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Services.Prefetch;

namespace NOOSE_Website.Infrastructure;

/// <summary>After start, fills the rare-data caches and runs each list's first page once.</summary>
public sealed class StartupWarmup(IServiceScopeFactory scopes, IHostApplicationLifetime life,
    ILogger<StartupWarmup> log) : BackgroundService
{
    private static readonly Rank[] Ranks = [Rank.SpecialAgent, Rank.DeputySectionChief];

    /// <summary>Synthetic internal agent without extra rights; never leaves the process.</summary>
    public static ClaimsPrincipal Viewer(Rank rank)
    {
        var identity = new ClaimsIdentity("Warmup");
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, $"warmup-{(int)rank}"));
        identity.AddClaim(new Claim(AgentClaimTypes.Codename, "Warmup"));
        identity.AddClaim(new Claim(AgentClaimTypes.Status, AgentStatus.Active.ToString()));
        identity.AddClaim(new Claim(AgentClaimTypes.Rank, ((int)rank).ToString()));
        identity.AddClaim(new Claim(AgentClaimTypes.Division, ((int)Division.Id).ToString()));
        identity.AddClaim(new Claim(AgentClaimTypes.IsTRU, "false"));
        identity.AddClaim(new Claim(AgentClaimTypes.IsHRB, "false"));
        identity.AddClaim(new Claim(AgentClaimTypes.IsAdmin, "false"));
        identity.AddClaim(new Claim(AgentClaimTypes.IsTeamLead, "false"));
        identity.AddClaim(new Claim(AgentClaimTypes.IsDemo, "false"));
        return new ClaimsPrincipal(identity);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var _ = life.ApplicationStarted.Register(() => started.TrySetResult());
            await started.Task.WaitAsync(stoppingToken);
            await using var scope = scopes.CreateAsyncScope();
            await RunAsync(scope.ServiceProvider, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            /* ignore */
        }
        catch (Exception ex)
        {
            log.LogWarning("Startup warm-up failed: {Type}.", ex.GetType().Name);
        }
    }

    internal async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        await Step("tags", () => services.GetRequiredService<ITagService>().GetAllAsync(ct), ct);
        await Step("custom fields", () => services.GetRequiredService<ICustomFieldDefinitionService>().GetAllAsync(ct), ct);
        await Step("law books", () => services.GetRequiredService<ILawService>().GetBooksAsync(ct), ct);
        await Step("financing", () => services.GetRequiredService<IFinancingCatalogService>().GetAllAsync(ct), ct);
        await Step("food", () => services.GetRequiredService<IFoodCatalogService>().GetAllAsync(ct), ct);
        await Step("settings", () => services.GetRequiredService<ISystemSettingService>().GetAsync(ct), ct);

        foreach (var rank in Ranks)
        {
            var user = Viewer(rank);
            var scope = ViewerScope.From(user);
            var first = ListFirstPagePrefetcher.FirstPage();
            await Step($"people {(int)rank}", () => services.GetRequiredService<IPersonService>()
                .GetPageAsync(ListFirstPagePrefetcher.PeopleQuery(user), scope, ct), ct);
            await Step($"factions {(int)rank}", () => services.GetRequiredService<IFactionService>()
                .GetPageAsync(ListFirstPagePrefetcher.FactionsQuery(), scope, ct), ct);
            await Step($"cases {(int)rank}", () => services.GetRequiredService<ICaseService>()
                .GetPageAsync(ListFirstPagePrefetcher.CasesQuery(), scope, ct), ct);
            await Step($"operations {(int)rank}", () => services.GetRequiredService<IOperationService>()
                .GetPageAsync(ListFirstPagePrefetcher.OperationsQuery(), scope, ct), ct);
            await Step($"groups {(int)rank}", () => services.GetRequiredService<IPersonGroupService>()
                .GetPageAsync(ListFirstPagePrefetcher.GroupsQuery(), scope, ct), ct);
            await Step($"parties {(int)rank}", () => services.GetRequiredService<IPartyService>()
                .GetPageAsync(ListFirstPagePrefetcher.PartiesQuery(), scope, ct), ct);
            await Step($"drug routes {(int)rank}", () => services.GetRequiredService<IDrugRouteService>()
                .GetPageAsync(new(first, ArchiveFilter.Active), scope, ct), ct);
            await Step($"activities {(int)rank}", () => services.GetRequiredService<IAgentActivityService>()
                .GetPageAsync(new(first, null, null, string.Empty, string.Empty), scope, ct), ct);
        }
        log.LogInformation("Startup warm-up finished in {Ms} ms.", clock.ElapsedMilliseconds);
    }

    private async Task Step(string name, Func<Task> run, CancellationToken ct)
    {
        try
        {
            await run();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            log.LogWarning("Warm-up step {Step} failed: {Type}.", name, ex.GetType().Name);
        }
    }
}
