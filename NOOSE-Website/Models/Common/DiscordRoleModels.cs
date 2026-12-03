using System.Text.Json.Serialization;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Common;

/// <summary>Discord role ids per entry; one entry may hold several roles, one role may sit in several entries.</summary>
/// <param name="ByRank">Per rank in every unit.</param>
/// <param name="ByDivision">Per unit, every rank in it.</param>
/// <param name="ByDivisionRank">Per rank inside one unit, below the Board; missing in mappings saved before it existed.</param>
/// <param name="ByDepartment">Ranks per department, absent in old mappings.</param>
public sealed record DiscordRoleMapping(
    IReadOnlyList<string> Base,
    IReadOnlyDictionary<Rank, IReadOnlyList<string>> ByRank,
    IReadOnlyDictionary<Division, IReadOnlyList<string>> ByDivision,
    IReadOnlyList<string> Board,
    IReadOnlyList<string> Administration,
    IReadOnlyList<string> Admin,
    IReadOnlyList<string> TeamLead,
    IReadOnlyList<string> Resident,
    IReadOnlyDictionary<Division, IReadOnlyDictionary<Rank, IReadOnlyList<string>>>? ByDivisionRank = null,
    IReadOnlyDictionary<Department, IReadOnlyList<string>>? ByDepartment = null)
{
    /// <summary>Nothing mapped, so the bot assigns and removes nothing.</summary>
    public static DiscordRoleMapping Empty { get; } = new(
        [],
        new Dictionary<Rank, IReadOnlyList<string>>(),
        new Dictionary<Division, IReadOnlyList<string>>(),
        [], [], [], [], [],
        new Dictionary<Division, IReadOnlyDictionary<Rank, IReadOnlyList<string>>>(),
        new Dictionary<Department, IReadOnlyList<string>>());

    /// <summary>Every mapped role id; the bot touches nothing else.</summary>
    [JsonIgnore]
    public IReadOnlySet<string> AllManaged
    {
        get
        {
            var all = new HashSet<string>(StringComparer.Ordinal);
            foreach (var list in Lists())
            {
                all.UnionWith(Ids(list));
            }
            return all;
        }
    }

    /// <summary>Usable ids of one entry; a missing list counts as empty, blank ids are dropped.</summary>
    internal static IEnumerable<string> Ids(IReadOnlyList<string>? list)
        => list is null ? [] : list.Where(id => !string.IsNullOrWhiteSpace(id));

    private IEnumerable<IReadOnlyList<string>?> Lists()
    {
        yield return Base;
        foreach (var list in ByRank?.Values ?? [])
        {
            yield return list;
        }
        foreach (var list in ByDivision?.Values ?? [])
        {
            yield return list;
        }
        foreach (var ranks in ByDivisionRank?.Values ?? [])
        {
            foreach (var list in ranks?.Values ?? [])
            {
                yield return list;
            }
        }
        foreach (var list in ByDepartment?.Values ?? [])
        {
            yield return list;
        }
        yield return Board;
        yield return Administration;
        yield return Admin;
        yield return TeamLead;
        yield return Resident;
    }
}

/// <summary>What one agent should carry (Desired) and which roles the bot may take away from them (Managed).</summary>
public sealed record DiscordRoleTarget(IReadOnlySet<string> Desired, IReadOnlySet<string> Managed);

/// <summary>Roles to put on and to take off a member.</summary>
public sealed record DiscordRoleDiff(IReadOnlyList<string> Add, IReadOnlyList<string> Remove)
{
    public bool IsEmpty => Add.Count == 0 && Remove.Count == 0;
}

/// <summary>Switch, server id and role mapping; the bot token stays in configuration.</summary>
public sealed record DiscordRoleSyncSettings(bool Enabled, string? GuildId, DiscordRoleMapping Mapping);

/// <summary>Dry-run result for one agent; role names, or ids where a name is unknown.</summary>
public sealed record DiscordRolePreviewRow(
    string AgentId, string Codename, IReadOnlyList<string> Add, IReadOnlyList<string> Remove, string? Note);

/// <summary>Agent with a failed sync or not on the server; codename only, never the real name.</summary>
public sealed record DiscordRoleSyncFailure(string AgentId, string Codename, string Error, DateTime? LastSuccessUtc);

/// <summary>What the settings section shows about the sync.</summary>
public sealed record DiscordRoleSyncStatus(
    bool TokenConfigured, bool Enabled, DateTime? LastRunUtc, IReadOnlyList<DiscordRoleSyncFailure> Failures);
