using System.Security.Claims;
using System.Text.Json;
using NOOSE_Website.Authorization;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Services.Prefetch;

/// <summary>Warms a list's first page in its default view, through the list service as the viewer.</summary>
public sealed class ListFirstPagePrefetcher(
    IPersonService people, IFactionService factions, ICaseService cases, IOperationService operations,
    IPersonGroupService groups, IPartyService parties, IRouteAccessService routeAccess,
    ILogger<ListFirstPagePrefetcher> log) : IPrefetcher
{
    public const string People = "/personen";
    public const string Factions = "/fraktionen";
    public const string Cases = "/vorgaenge";
    public const string Operations = "/operationen";
    public const string Groups = "/personengruppen";
    public const string Parties = "/parteien";

    /// <summary>The grid's default rows per page.</summary>
    public const int FirstPageSize = ListDefaults.RowsPerPage;

    private static readonly HashSet<string> Routes = new([People, Factions, Cases, Operations, Groups, Parties],
        StringComparer.Ordinal);

    /// <summary>Cache key of one list request; another filter, sort or page gives another key.</summary>
    public static string KeyFor<TQuery>(string route, TQuery query) => route + "\n" + JsonSerializer.Serialize(query);

    /// <summary>First page, default sort, no search.</summary>
    public static ListRequest FirstPage(params ListSort[] sorts) => new(0, FirstPageSize, sorts, string.Empty);

    /// <summary>The people list as it opens: its own page size and order.</summary>
    public static PersonListQuery PeopleQuery(ClaimsPrincipal user)
        => new PersonListFilter().Query(PersonListOrders.FirstRequest(), user.GetAgentId());

    /// <summary>The faction list as it opens.</summary>
    public static FactionListQuery FactionsQuery() => new FactionListFilter().Query(FactionListOrders.FirstRequest());

    /// <summary>The case list as it opens.</summary>
    public static CaseListQuery CasesQuery() => new CaseListFilter().Query(CaseListOrders.FirstRequest());

    /// <summary>The operation list as it opens.</summary>
    public static OperationListQuery OperationsQuery()
        => new OperationListFilter().Query(OperationListOrders.FirstRequest(), null);

    /// <summary>The person group list as it opens.</summary>
    public static GroupListQuery GroupsQuery() => new GroupListFilter().Query(OrgListOrders.FirstRequest());

    /// <summary>The party list as it opens.</summary>
    public static PartyListQuery PartiesQuery() => new PartyListFilter().Query(OrgListOrders.FirstRequest());

    public bool Matches(string relativePath) => Routes.Contains(relativePath);

    public async Task WarmAsync(string relativePath, ClaimsPrincipal user, PrefetchCache cache, CancellationToken ct)
    {
        if (!Matches(relativePath))
        {
            return;
        }
        try
        {
            if (!(await routeAccess.OpenableAsync(user, [relativePath], ct)).Contains(relativePath))
            {
                return;
            }
            var scope = ViewerScope.From(user);
            await (relativePath switch
            {
                People => Warm(cache, People, PeopleQuery(user), scope, people.GetPageAsync, ct),
                Factions => Warm(cache, Factions, FactionsQuery(), scope, factions.GetPageAsync, ct),
                Cases => Warm(cache, Cases, CasesQuery(), scope, cases.GetPageAsync, ct),
                Operations => Warm(cache, Operations, OperationsQuery(), scope, operations.GetPageAsync, ct),
                Groups => Warm(cache, Groups, GroupsQuery(), scope, groups.GetPageAsync, ct),
                _ => Warm(cache, Parties, PartiesQuery(), scope, parties.GetPageAsync, ct),
            });
        }
        catch (Exception ex)
        {
            log.LogDebug(ex, "List prefetch for {Route} failed.", relativePath);
        }
    }

    private static Task Warm<TQuery, TRow>(PrefetchCache cache, string route, TQuery query, ViewerScope scope,
        Func<TQuery, ViewerScope, CancellationToken, Task<ListPage<TRow>>> load, CancellationToken ct)
    {
        Task<ListPage<TRow>>? started = null;
        cache.Put(KeyFor(route, query), scope, () =>
        {
            var task = load(query, scope, ct);
            started = task;
            return task;
        });
        return started ?? Task.CompletedTask;
    }
}
