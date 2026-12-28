using System.Globalization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Decorations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Personnel;

/// <summary>Which part of the house the list shows.</summary>
public enum StaffSlice
{
    All,
    Administration,
    DepartmentOpen,
    NotActive,
}

/// <summary>Filter of the agent list.</summary>
public sealed record StaffFilter(StaffSlice Slice = StaffSlice.All);

/// <summary>Filter of the partner list; a unit only narrows its own agency.</summary>
public sealed record PartnerFilter(PartnerAgency? Agency = null, string? UnitId = null);

/// <summary>Filter of the dismissed; there is nothing to narrow but the search.</summary>
public sealed record DismissedFilter;

/// <summary>Rows, orders and board cards of the personnel area; only of the accounts the service returned.</summary>
/// <remarks>A real name passes through <see cref="RealNameScope"/> and nowhere else.</remarks>
public static class StaffRows
{
    public const string ByRank = "dienstgrad";
    public const string ByName = "codename";
    public const string ByBadge = "dienstnummer";
    public const string ByRealName = "klarname";
    public const string ByUnit = "abteilung";
    public const string ByDepartment = "department";
    public const string ByStatus = "status";

    private const int PlaceLimit = 70;

    /// <summary>The house without partners and without those who left.</summary>
    public static bool InHouse(Agent agent) => agent.PartnerAgency is null && agent.Status != AgentStatus.Terminated;

    public static bool IsPartner(Agent agent) => agent.PartnerAgency is not null && agent.Status != AgentStatus.Terminated;

    public static bool IsDismissed(Agent agent) => agent.Status == AgentStatus.Terminated;

    /// <summary>Search over codename, badge number and, where the viewer may see it, the real name.</summary>
    public static bool Found(Agent agent, string? search, RealNameScope realNames)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return true;
        }
        var text = search.Trim();
        return new[] { agent.Codename, agent.BadgeNumber, realNames.Of(agent) }
            .Any(v => v?.Contains(text, StringComparison.OrdinalIgnoreCase) == true);
    }

    // ---------- agents ----------

    public static IReadOnlyList<FilterPreset<StaffFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        new("administration", "Administration", new(StaffSlice.Administration)),
        new("offen", DepartmentRules.PendingLabel, new(StaffSlice.DepartmentOpen)),
        new("nicht-aktiv", "Nicht aktiv", new(StaffSlice.NotActive)),
    ];

    /// <summary>The orders on offer; the real name only for who sees real names everywhere.</summary>
    public static IReadOnlyList<ListPreset> Orders(bool realNames)
    {
        List<ListPreset> orders =
        [
            new(ByRank, "Nach Dienstgrad"), new(ByName, "Nach Codename"), new(ByBadge, "Nach Dienstnummer"),
            new(ByUnit, "Nach Abteilung"), new(ByDepartment, "Nach Department"), new(ByStatus, "Nach Status"),
        ];
        if (realNames)
        {
            orders.Insert(3, new(ByRealName, "Nach Klarname"));
        }
        return orders;
    }

    public static bool Matches(Agent agent, StaffFilter filter) => InHouse(agent) && filter.Slice switch
    {
        StaffSlice.Administration => agent.IsHRB,
        StaffSlice.DepartmentOpen => DepartmentRules.IsPending(agent),
        StaffSlice.NotActive => agent.Status != AgentStatus.Active,
        _ => true,
    };

    public static IReadOnlyList<Agent> Ordered(IEnumerable<Agent> agents, string order, RealNameScope realNames)
    {
        var words = StringComparer.CurrentCultureIgnoreCase;
        var ordered = order switch
        {
            ByName => agents.OrderBy(a => a.Codename, words),
            ByBadge => agents.OrderBy(a => BadgeNumbers.SortKey(a.BadgeNumber)),
            // without a name last
            ByRealName => agents.OrderBy(a => realNames.Of(a) is null).ThenBy(a => realNames.Of(a), words),
            ByUnit => agents.OrderBy(a => StaffWords.Unit(a) is null).ThenBy(a => StaffWords.Unit(a), words).ThenByDescending(a => a.Rank),
            ByDepartment => agents.OrderBy(a => StaffWords.Department(a) is null).ThenBy(a => StaffWords.Department(a), words).ThenByDescending(a => a.Rank),
            ByStatus => agents.OrderByDescending(a => a.Status != AgentStatus.Active).ThenByDescending(a => a.Rank),
            _ => agents.OrderByDescending(a => a.Rank),
        };
        return ordered.ThenBy(a => a.Codename, words).ToList();
    }

    public static RowView View(Agent agent, string order, RealNameScope realNames, IReadOnlyList<DecorationPlaqueView>? plaques)
    {
        var rank = StaffWords.Rank(agent);
        var place = string.Join(", ", new[] { rank ?? "Ohne Dienstgrad", StaffWords.Unit(agent), StaffWords.Department(agent) }.OfType<string>());
        var facts = new List<(string Label, string Value)>();
        Add(facts, "Klarname", realNames.Of(agent));
        Add(facts, "Dabei", agent.ReleasedAt is { } released ? $"seit {Date(MonthWords.Local(released))}" : null);
        Add(facts, "Ehrenzeichen", StaffWords.Honours(plaques));
        var preview = new PreviewView(place, agent.IsHRB ? "Gehört zur Administration Division." : null, facts);
        return new RowView(agent.Id, StaffPages.File(agent.Id), StaffWords.Name(agent), agent.BadgeNumber, place, null, State(agent),
            agent.Status == AgentStatus.Blocked, Group(agent, order), StaffWords.Picture(agent), preview);
    }

    // active needs no word
    private static string? State(Agent agent) => agent.Status == AgentStatus.Active ? null : AgentStatusDisplay.Name(agent.Status);

    private static string? Group(Agent agent, string order) => order switch
    {
        ByRank => agent.Rank is null ? "Ohne Dienstgrad" : RankDisplay.Name(agent.Rank),
        ByUnit => StaffWords.Unit(agent) ?? "Ohne Abteilung",
        ByDepartment => StaffWords.Department(agent) ?? "Ohne Department",
        ByStatus => AgentStatusDisplay.Name(agent.Status),
        _ => null,
    };

    // ---------- partners ----------

    public static IReadOnlyList<FilterPreset<PartnerFilter>> PartnerPresets { get; } =
    [
        new("alle", "Alle", new()),
        .. PartnerAgencyDisplay.All.Select(a => new FilterPreset<PartnerFilter>(a.ToString(), PartnerAgencyDisplay.Name(a), new(a))),
    ];

    public static IReadOnlyList<ListPreset> PartnerOrders { get; } =
        [new(ByName, "Nach Codename"), new("behoerde", "Nach Behörde"), new(ByStatus, "Nach Status")];

    public static bool Matches(Agent agent, PartnerFilter filter)
        => IsPartner(agent) && (filter.Agency is null || agent.PartnerAgency == filter.Agency)
            && (filter.UnitId is null || agent.PartnerUnitId == filter.UnitId);

    public static IReadOnlyList<Agent> OrderedPartners(IEnumerable<Agent> agents, string order)
        => (order switch
        {
            "behoerde" => agents.OrderBy(a => a.PartnerAgency).ThenBy(StaffWords.Partner, StringComparer.CurrentCultureIgnoreCase),
            ByStatus => agents.OrderByDescending(a => a.Status != AgentStatus.Active),
            _ => agents.OrderBy(a => 0),
        }).ThenBy(a => a.Codename, StringComparer.CurrentCultureIgnoreCase).ToList();

    public static RowView PartnerView(Agent agent, string order, RealNameScope realNames)
    {
        var place = StaffWords.Partner(agent) + (agent.IsPartnerUnitLead ? ", Leitung" : string.Empty);
        var facts = new List<(string Label, string Value)>();
        Add(facts, "Klarname", realNames.Of(agent));
        Add(facts, "Dabei", agent.ReleasedAt is { } released ? $"seit {Date(MonthWords.Local(released))}" : null);
        return new RowView(agent.Id, StaffPages.File(agent.Id), StaffWords.Name(agent), null, place, null, State(agent),
            agent.Status == AgentStatus.Blocked, order == "behoerde" ? PartnerAgencyDisplay.LongName(agent.PartnerAgency) : null,
            StaffWords.Picture(agent, place), new PreviewView(PartnerAgencyDisplay.LongName(agent.PartnerAgency),
                agent.IsPartnerUnitLead ? "Leitet die Einheit." : null, facts));
    }

    // ---------- dismissed ----------

    public static IReadOnlyList<ListPreset> DismissedOrders { get; } = [new("neu", "Die letzten zuerst"), new(ByName, "Nach Codename")];

    public static IReadOnlyList<Agent> OrderedDismissed(IEnumerable<Agent> agents, string order)
        => (order == ByName ? agents.OrderBy(a => a.Codename, StringComparer.CurrentCultureIgnoreCase)
            : agents.OrderByDescending(a => a.TerminatedAt)).ThenBy(a => a.Id, StringComparer.Ordinal).ToList();

    /// <param name="reason">The reason as this viewer reads it, mentions as names.</param>
    public static RowView DismissedView(Agent agent, string order, RealNameScope realNames, string? reason)
    {
        var last = agent.PartnerAgency is null ? StaffWords.Rank(agent) : StaffWords.Partner(agent);
        var facts = new List<(string Label, string Value)>();
        Add(facts, "Gekündigt", agent.TerminatedAt is { } at ? MonthWords.Moment(at) : null);
        Add(facts, "Durch", agent.TerminatedByName);
        Add(facts, "Klarname", realNames.Of(agent));
        return new RowView(agent.Id, StaffPages.File(agent.Id), StaffWords.Name(agent), last ?? "Ohne Dienstgrad",
            string.IsNullOrWhiteSpace(reason) ? "Ohne Begründung" : Cut(reason, PlaceLimit), null,
            agent.TerminatedAt is { } day ? MonthWords.Day(day) : null, false,
            order == ByName || agent.TerminatedAt is not { } month ? null : MonthWords.Month(month), StaffWords.Picture(agent),
            new PreviewView(string.IsNullOrWhiteSpace(reason) ? null : Cut(reason, 240), null, facts) { Agents = NamedAgent.Of(agent.TerminatedById, agent.TerminatedByName) });
    }

    // ---------- board ----------

    /// <summary>Columns of the board with the agents the search leaves over; empty ones only without a search.</summary>
    public static IReadOnlyList<BoardColumn<Agent>> Columns(IReadOnlyList<PersonnelBoardColumn> columns, IReadOnlyCollection<Agent> shown,
        PersonnelBoardGrouping grouping, bool searching)
    {
        var cards = PersonnelBoard.Sort(shown).ToLookup(a => PersonnelBoard.ColumnOf(a, grouping), StringComparer.Ordinal);
        return columns.Where(c => !searching || cards[c.Key].Any())
            .Select(c => new BoardColumn<Agent>(c.Key, c.Title, cards[c.Key].ToList()))
            .ToList();
    }

    /// <summary>The number behind a column head: seats against their limit, or the hits of a search.</summary>
    public static BoardCount Count(PersonnelBoardColumn column, int shown, bool searching)
        => searching ? new($"{shown} von {column.Count}")
            : column.Limit is { } limit ? new($"{column.Count} von {limit}", column.OverLimit)
            : new(column.Count.ToString(CultureInfo.InvariantCulture));

    public static BoardCardView Card(Agent agent, PersonnelBoardGrouping grouping, RealNameScope realNames, bool movable,
        IReadOnlyList<DecorationPlaqueView>? plaques)
    {
        // the column already says what it groups by
        var lines = new[]
        {
            Line(string.IsNullOrWhiteSpace(agent.BadgeNumber) ? null : $"Nr. {agent.BadgeNumber}", realNames.Of(agent)),
            Line(grouping == PersonnelBoardGrouping.Rank ? null : StaffWords.Rank(agent),
                grouping == PersonnelBoardGrouping.Division ? null : StaffWords.Unit(agent),
                grouping != PersonnelBoardGrouping.Department && agent.Department is { } department ? DepartmentDisplay.Short(department) : null,
                agent.IsHRB ? AdministrationMembershipRules.ColumnLabel : null),
            StaffWords.Honours(plaques),
        }.OfType<string>().ToList();
        var hint = agent.Status != AgentStatus.Active ? AgentStatusDisplay.Name(agent.Status)
            : DepartmentRules.IsPending(agent) && grouping != PersonnelBoardGrouping.Department ? DepartmentRules.PendingLabel : null;
        return new BoardCardView(agent.Id, StaffWords.Name(agent), lines, StaffPages.File(agent.Id), movable, hint);
    }

    /// <summary>How many belong to the house, told from what is shown.</summary>
    public static string Sentence(int shown, int all, int pending)
    {
        if (all == 0)
        {
            return "Noch gehört niemand dazu.";
        }
        if (shown != all)
        {
            return shown == 0 ? "Dazu gibt es keinen Agenten."
                : $"{NumberWords.Part(shown, all, all == 1 ? "Agent" : "Agenten", "einer")} {NumberWords.Verb(shown, "passt", "passen")} dazu.";
        }
        var house = NumberWords.Start(NumberWords.Count(all, "ein Agent", "Agenten"));
        return pending == 0 ? $"{house} {NumberWords.Verb(all, "gehört", "gehören")} dazu."
            : $"{house} {NumberWords.Verb(all, "gehört", "gehören")} dazu, bei {(pending == 1 ? "einem" : NumberWords.Of(pending))} fehlt das Department.";
    }

    private static void Add(List<(string, string)> facts, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value) && facts.Count < PreviewView.FactLimit)
        {
            facts.Add((label, value));
        }
    }

    private static string? Line(params string?[] parts)
    {
        var filled = parts.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        return filled.Count == 0 ? null : string.Join(", ", filled);
    }

    private static string Cut(string text, int limit) => text.Length <= limit ? text : text[..limit].TrimEnd() + "…";

    public static string Date(DateTime local) => local.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
