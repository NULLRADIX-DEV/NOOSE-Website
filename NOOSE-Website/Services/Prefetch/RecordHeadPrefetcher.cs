using System.Security.Claims;
using System.Text.RegularExpressions;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;

namespace NOOSE_Website.Services.Prefetch;

/// <summary>Warms a record's head through its service as the viewer; the log row stays with the open.</summary>
public sealed partial class RecordHeadPrefetcher(
    IPersonService people, IFactionService factions, ICaseService cases, IOperationService operations,
    IPersonGroupService groups, IPartyService parties, ITaskforceService taskforces, IDrugRouteService drugRoutes,
    ILogger<RecordHeadPrefetcher> log) : IPrefetcher
{
    private static readonly Dictionary<string, string> Types = new(StringComparer.Ordinal)
    {
        ["personen"] = nameof(Person),
        ["fraktionen"] = nameof(Faction),
        ["vorgaenge"] = nameof(Case),
        ["operationen"] = nameof(Operation),
        ["personengruppen"] = nameof(PersonGroup),
        ["parteien"] = nameof(Party),
        ["taskforces"] = nameof(Taskforce),
        ["drogenrouten"] = nameof(DrugRoute),
    };

    /// <summary>Cache key of one record's head.</summary>
    public static string KeyFor(string entityType, string id) => "head\n" + entityType + "\n" + id;

    [GeneratedRegex(@"^/([a-z]+)/([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex DetailRoute();

    public bool Matches(string relativePath) => Parse(relativePath) is not null;

    public Task WarmAsync(string relativePath, ClaimsPrincipal user, PrefetchCache cache, CancellationToken ct)
    {
        if (Parse(relativePath) is not var (entityType, id))
        {
            return Task.CompletedTask;
        }
        try
        {
            var scope = ViewerScope.From(user);
            var key = KeyFor(entityType, id);
            switch (entityType)
            {
                case nameof(Person): cache.Put(key, scope, () => people.GetHeadAsync(id, scope, ct)); break;
                case nameof(Faction): cache.Put(key, scope, () => factions.GetHeadAsync(id, scope, ct)); break;
                case nameof(Case): cache.Put(key, scope, () => cases.GetHeadAsync(id, scope, ct)); break;
                case nameof(Operation): cache.Put(key, scope, () => operations.GetHeadAsync(id, scope, ct)); break;
                case nameof(PersonGroup): cache.Put(key, scope, () => groups.GetHeadAsync(id, scope, ct)); break;
                case nameof(Party): cache.Put(key, scope, () => parties.GetHeadAsync(id, scope, ct)); break;
                case nameof(Taskforce): cache.Put(key, scope, () => taskforces.GetHeadAsync(id, scope, ct)); break;
                default: cache.Put(key, scope, () => drugRoutes.GetHeadAsync(id, scope, ct)); break;
            }
        }
        catch (Exception ex)
        {
            log.LogDebug(ex, "Head prefetch for {Path} failed.", relativePath);
        }
        return Task.CompletedTask;
    }

    private static (string EntityType, string Id)? Parse(string path)
    {
        var match = DetailRoute().Match(path);
        return match.Success && Types.TryGetValue(match.Groups[1].Value, out var type)
            ? (type, match.Groups[2].Value)
            : null;
    }
}
