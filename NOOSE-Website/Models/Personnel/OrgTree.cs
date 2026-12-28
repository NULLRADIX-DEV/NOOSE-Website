using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Decorations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.OrgChart;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Personnel;

/// <summary>One agent in the tree and who stands directly above, by place.</summary>
/// <param name="Unit">Place of the unit in <see cref="OrgTree.Units"/>.</param>
/// <param name="Lead">Leads the unit.</param>
public sealed record OrgSpot(Agent Agent, int Unit, bool Lead, IReadOnlyList<int> Above);

/// <summary>One part of the house.</summary>
/// <param name="Over">Place of the part above, -1 for the Board.</param>
public sealed record OrgPart(string Key, string Name, string Short, int Over, int Count, int? Limit)
{
    public bool OverLimit => Limit is { } limit && Count > limit;

    /// <summary>"31 von 40", or only the number where nothing limits it.</summary>
    public string Seats => Limit is { } limit ? $"{Count} von {limit}" : Count == 0 ? "leer" : $"{Count}";
}

/// <summary>Who leads whom: the house as the chart service returned it, turned into lines up to the top.</summary>
/// <remarks>Directly above is the lowest rank that is higher and leads the unit, else the leads of the unit above.</remarks>
public sealed class OrgTree
{
    public const string Board = "board";
    public const string Investigation = "id";
    public const string Rescue = "hrt";
    public const string Pending = "ohne";
    public const string Administration = "administration";
    public const string Taskforces = "taskforces";

    /// <summary>Added to the place of a part, so the drawing tells parts from agents.</summary>
    public const int PartMark = 1000;

    private OrgTree(IReadOnlyList<OrgPart> units, IReadOnlyList<OrgSpot> spots) => (Units, Spots) = (units, spots);

    public IReadOnlyList<OrgPart> Units { get; }

    /// <summary>Every charted agent once, unit by unit, the leads first.</summary>
    public IReadOnlyList<OrgSpot> Spots { get; }

    public int At(string agentId) => Spots.ToList().FindIndex(s => s.Agent.Id == agentId);

    public static OrgTree Of(OrgChartData data)
    {
        var units = new List<OrgPart> { new(Board, DivisionDisplay.BoardName, DivisionDisplay.BoardShort, -1, data.Board.Count, data.Board.Limit) };
        var seats = new List<(Agent Agent, int Unit, bool Lead)>();
        seats.AddRange(data.Board.Agents.Select(a => (a, 0, true)));
        foreach (var column in data.Divisions)
        {
            var at = units.Count;
            units.Add(new(column.Division == Division.Hrt ? Rescue : Investigation, Plain(column.Title), DivisionDisplay.Short(column.Division!.Value), 0, column.Count, column.Limit));
            if (column.Split is not { } split)
            {
                // no departments: every leading rank leads the whole
                seats.AddRange(column.Agents.Select(a => (a, at, a.Rank >= Rank.AssistantSpecialAgentInCharge)));
                continue;
            }
            seats.AddRange(split.Head.SelectMany(t => t.Agents).Select(a => (a, at, true)));
            foreach (var department in split.Departments)
            {
                units.Add(new(department.Department.ToString().ToLowerInvariant(), Plain(department.Title), DepartmentDisplay.Short(department.Department), at, department.Count, null));
                seats.AddRange(department.Ranks.SelectMany(t => t.Agents).Select(a => (a, units.Count - 1, a.Rank >= Rank.AssistantSpecialAgentInCharge)));
            }
            if (split.Unassigned.Count > 0)
            {
                units.Add(new(Pending, "Ohne Department", "Ohne Department", at, split.Unassigned.Sum(t => t.Agents.Count), null));
                seats.AddRange(split.Unassigned.SelectMany(t => t.Agents).Select(a => (a, units.Count - 1, false)));
            }
        }
        return new OrgTree(units, seats.Select((s, i) => new OrgSpot(s.Agent, s.Unit, s.Lead, Above(units, seats, i))).ToList());
    }

    private static string Plain(string title) => title.Split(" (")[0];

    private static IReadOnlyList<int> Above(List<OrgPart> units, List<(Agent Agent, int Unit, bool Lead)> seats, int at)
    {
        var rank = seats[at].Agent.Rank;
        for (var unit = seats[at].Unit; unit >= 0; unit = units[unit].Over)
        {
            var leads = seats.Select((s, i) => (Seat: s, Place: i))
                .Where(s => s.Place != at && s.Seat.Unit == unit && s.Seat.Lead && s.Seat.Agent.Rank > rank)
                .ToList();
            if (leads.Count > 0)
            {
                var next = leads.Min(l => l.Seat.Agent.Rank);
                return leads.Where(l => l.Seat.Agent.Rank == next).Select(l => l.Place).ToList();
            }
        }
        return [];
    }

    /// <summary>The way up from one agent, step by step, each step with everyone on it.</summary>
    public IReadOnlyList<IReadOnlyList<int>> Way(int at)
    {
        var steps = new List<IReadOnlyList<int>>();
        var seen = new HashSet<int> { at };
        IReadOnlyList<int> level = at >= 0 && at < Spots.Count ? Spots[at].Above : [];
        while (level.Count > 0)
        {
            steps.Add(level);
            seen.UnionWith(level);
            level = level.SelectMany(p => Spots[p].Above).Distinct().Where(p => !seen.Contains(p)).ToList();
        }
        return steps;
    }

    /// <summary>For the drawing: codenames, ranks and lines, never a real name.</summary>
    public object ToData() => new
    {
        teile = Units.Select(u => new object[] { u.Short, u.Over, u.Seats }).ToArray(),
        leute = Spots.Select(s => new object[] { StaffWords.Name(s.Agent), RankWord(s.Agent), s.Unit, s.Lead ? 1 : 0, s.Above }).ToArray(),
    };

    private static string RankWord(Agent agent) => StaffWords.Rank(agent) ?? string.Empty;
}

/// <summary>One look at the chart: a part of the house with its lines.</summary>
/// <param name="Lines">Line and the place it lights, -1 for none.</param>
public sealed record OrgLook(string Key, string Name, string Sentence, IReadOnlyList<(int Place, EntryView Entry, PreviewView? Preview)> Lines, string Empty, Scene Scene)
{
    /// <summary>Place of the part in the tree; -1 for the whole house and for what runs across it.</summary>
    public int Unit { get; init; } = -1;

    /// <summary>"geführt von Luchs und Habicht"; null where nobody leads.</summary>
    public string? Led { get; init; }

    /// <summary>Runs across all parts and stands beside the tree as a list.</summary>
    public bool Across => Unit < 0 && Key != OrgLooks.Whole;

    /// <summary>Linked names below a line, where it has some.</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<(string Name, string Href, string? Role)>> Members { get; init; }
        = new Dictionary<int, IReadOnlyList<(string, string, string?)>>();
}

/// <summary>The chart as looks: each part of the house, the Administration across all of them, and the taskforces.</summary>
public static class OrgLooks
{
    public const string Whole = "haus";

    public static IReadOnlyList<OrgLook> Of(OrgChartData data, OrgTree tree, RealNameScope realNames,
        IReadOnlyDictionary<string, IReadOnlyList<DecorationPlaqueView>> plaques, bool leadership)
    {
        (int, EntryView, PreviewView?) Line(int place, string? note = null)
        {
            var agent = tree.Spots[place].Agent;
            var way = tree.Way(place);
            var facts = new List<(string Label, string Value)>();
            if (realNames.Of(agent) is { } real)
            {
                facts.Add(("Klarname", real));
            }
            if (StaffWords.Honours(plaques.GetValueOrDefault(agent.Id)) is { } honours)
            {
                facts.Add(("Ehrenzeichen", honours));
            }
            var preview = new PreviewView(way.Count == 0 ? "Darüber steht niemand mehr." : $"Darüber: {NumberWords.Join(way[0].Select(p => StaffWords.Name(tree.Spots[p].Agent)).ToList())}.",
                agent.IsHRB ? "Gehört zur Administration Division." : null, facts)
            {
                Agents = way.Count == 0 ? [] : way[0].Select(p => new NamedAgent(tree.Spots[p].Agent.Id, StaffWords.Name(tree.Spots[p].Agent))).ToList(),
            };
            return (place, new EntryView(StaffWords.Name(agent), null, note ?? StaffWords.Rank(agent), Href: StaffPages.File(agent.Id), Scene: StaffScenes.Tree(place)), preview);
        }

        var looks = tree.Units.Select((unit, u) =>
        {
            var places = tree.Spots.Select((s, i) => (Spot: s, Place: i)).Where(s => s.Spot.Unit == u).ToList();
            var leads = places.Where(p => p.Spot.Lead).Select(p => StaffWords.Name(p.Spot.Agent)).Take(3).ToList();
            var seats = unit.Limit is { } limit ? $"{unit.Count} von {limit} Plätzen besetzt{(unit.OverLimit ? ", das ist über dem Limit" : string.Empty)}"
                : NumberWords.Start(NumberWords.Count(unit.Count, "ein Agent", "Agenten"));
            // the Board leads itself
            var led = u == 0 || leads.Count == 0 ? null : $"geführt von {NumberWords.Join(leads)}";
            // the Board stands on top of everything, so it lights up instead of opening
            return new OrgLook(unit.Key, unit.Short, $"{unit.Name}: {seats}{(led is null ? string.Empty : $", {led}")}.",
                places.Select(p => Line(p.Place)).ToList(), "Hier ist noch niemand.", StaffScenes.Tree(-1, u == 0 ? places.Select(p => p.Place).ToList() : null, u))
            { Unit = u, Led = led };
        }).ToList();
        looks.Insert(0, new OrgLook(Whole, "Ganzes Haus", Sentence(data), [], string.Empty, StaffScenes.Tree(-1)));

        var cross = data.Administration.Select(a => tree.At(a.Id)).Where(p => p >= 0).ToList();
        if (data.Administration.Count > 0)
        {
            looks.Add(new OrgLook(OrgTree.Administration, "Administration", $"Administration Division: {NumberWords.Count(data.Administration.Count, "ein Agent", "Agenten")} quer durch alle Abteilungen.",
                cross.Select(p => Line(p, $"{StaffWords.Rank(tree.Spots[p].Agent)}, {StaffWords.Unit(tree.Spots[p].Agent)}")).ToList(), "Niemand.", StaffScenes.Tree(-1, cross)));
        }

        looks.Add(TaskforceLook(data.Taskforces, tree, leadership));
        return looks;
    }

    private static OrgLook TaskforceLook(IReadOnlyList<TaskforceStaffing> staffings, OrgTree tree, bool leadership)
    {
        // more places than agents, so no line shares one
        var lines = staffings.Select((t, i) =>
        {
            var lit = t.Members.Select(m => tree.At(m.AgentId)).Where(p => p >= 0).ToList();
            var leads = t.Members.Where(m => TaskforceRoleDisplay.IsLead(m.Role)).Select(m => StaffWords.Name(m.Agent!)).ToList();
            var words = string.Join(", ", new[]
            {
                TaskforceScopeDisplay.Name(t.Taskforce.Scope), NumberWords.Count(t.Members.Count, "ein Agent", "Agenten"),
                leads.Count == 0 ? null : $"geführt von {NumberWords.Join(leads)}",
            }.OfType<string>());
            var entry = new EntryView(t.Taskforce.Name, null, words, Href: $"/taskforces/{t.Taskforce.Id}", Scene: StaffScenes.Tree(-1, lit));
            return (Place: tree.Spots.Count + i, Entry: entry, Preview: (PreviewView?)null);
        }).ToList();
        var members = staffings.Select((t, i) => (Place: tree.Spots.Count + i, People: (IReadOnlyList<(string, string, string?)>)t.Members
                .Select(m => (StaffWords.Name(m.Agent!), StaffPages.File(m.AgentId), TaskforceRoleDisplay.IsLead(m.Role) ? TaskforceRoleDisplay.Name(m.Role) : null)).ToList()))
            .ToDictionary(m => m.Place, m => m.People);
        var empty = leadership ? "Keine genehmigten Taskforces vorhanden." : "Dir sind keine genehmigten Taskforces zugeteilt.";
        return new OrgLook(OrgTree.Taskforces, "Taskforces", staffings.Count == 0 ? empty
                : $"{NumberWords.Start(NumberWords.Count(staffings.Count, "eine genehmigte Taskforce", "genehmigte Taskforces"))}, quer durch die Abteilungen.",
            lines, string.Empty, StaffScenes.Tree(-1)) { Members = members };
    }

    /// <summary>The look of a <c>?teil=</c> value, else the first.</summary>
    public static OrgLook Find(IReadOnlyList<OrgLook> looks, string? key) => looks.FirstOrDefault(l => l.Key == key) ?? looks[0];

    /// <summary>The house in one sentence.</summary>
    public static string Sentence(OrgChartData data)
        => data.HasAgents ? $"{NumberWords.Start(NumberWords.Count(data.Agents.Count(), "ein Agent", "Agenten"))} im Dienst. Zeig auf einen Namen, und die Linie führt bis ganz nach oben."
            : "Noch ist kein aktiver Agent erfasst.";
}
