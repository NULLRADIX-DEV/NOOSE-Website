using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>Filter of the accounts; agency and unit only on the partner page.</summary>
public sealed record AccountFilter(bool DepartmentOpen = false, bool Administration = false, PartnerAgency? Agency = null, string? UnitId = null);

/// <summary>Rows of the account pages; only of the accounts the service returned.</summary>
public static class AccountRows
{
    public const string Address = "/admin/agenten";

    public const string Active = "aktiv";
    public const string Blocked = "gesperrt";
    public const string TeamLeads = "teamleitung";
    public const string Partners = "partner";
    public const string Dismissed = "gekuendigt";

    public const string ByReach = "rechte";

    /// <summary>One account with all its actions.</summary>
    public static string Of(string agentId) => $"{Address}?konto={Uri.EscapeDataString(agentId)}";

    /// <summary>The accounts of one page.</summary>
    public static IReadOnlyList<Agent> On(string tab, IEnumerable<Agent> agents) => tab switch
    {
        Blocked => agents.Where(a => a.Status == AgentStatus.Blocked).ToList(),
        TeamLeads => agents.Where(a => a.Status == AgentStatus.Active && a.IsTeamLead).ToList(),
        Partners => agents.Where(a => a.Status == AgentStatus.Active && a.PartnerAgency is not null).ToList(),
        Dismissed => agents.Where(a => a.Status == AgentStatus.Terminated).ToList(),
        _ => agents.Where(AgentSelection.IsSelectable).ToList(),
    };

    /// <summary>The page an account stands on.</summary>
    public static string TabOf(Agent agent)
        => agent.Status == AgentStatus.Blocked ? Blocked
            : agent.Status == AgentStatus.Terminated ? Dismissed
            : agent.IsTeamLead ? TeamLeads
            : agent.PartnerAgency is not null ? Partners : Active;

    public static string Question(string tab) => tab switch
    {
        Blocked => "Wer ist ausgesperrt?",
        TeamLeads => "Wer schaut nur zu?",
        Partners => "Wer liest von außen mit?",
        Dismissed => "Wer ist gegangen?",
        _ => "Wer darf was?",
    };

    /// <summary>One sentence about the page.</summary>
    public static string Sentence(string tab, IReadOnlyList<Agent> rows)
    {
        var n = rows.Count;
        switch (tab)
        {
            case Blocked:
                return n == 0 ? "Niemand ist gesperrt." : $"{NumberWords.Start(NumberWords.Count(n, "ein Konto", "Konten"))} {NumberWords.Verb(n, "kommt", "kommen")} gerade nicht herein.";
            case TeamLeads:
                return "Die Teamleitung liest alles und steht sonst in keiner Liste. Ändern kann sie nur mit Admin-Rechten etwas.";
            case Partners:
                return n == 0 ? "Noch liest niemand von außen mit." : $"{NumberWords.Start(NumberWords.Count(n, "ein Konto", "Konten"))} {NumberWords.Verb(n, "liest", "lesen")} nur, was freigegeben ist.";
            case Dismissed:
                return "Die Akten bleiben, der Zugang ist zu. Zurücknehmen geht in der Personalakte.";
            default:
                var admins = rows.Count(a => a.IsAdmin);
                var open = rows.Count(DepartmentRules.IsPending);
                var parts = new List<string> { $"{NumberWords.Start(NumberWords.Count(n, "ein Agent", "Agenten"))} im Dienst" };
                if (admins > 0)
                {
                    parts.Add(admins == 1 ? "einer davon ist Admin" : $"{NumberWords.Of(admins)} davon sind Admins");
                }
                if (open > 0)
                {
                    parts.Add($"bei {(open == 1 ? "einem" : NumberWords.Of(open))} fehlt das Department");
                }
                return $"{string.Join(", ", parts)}.";
        }
    }

    /// <summary>Search over codename, badge number, Discord name and, where the viewer may see it, the real name.</summary>
    public static bool Found(Agent agent, string? search, RealNameScope realNames)
        => StaffRows.Found(agent, search, realNames)
            || (agent.DiscordUsername ?? agent.DiscordId).Contains(search?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<FilterPreset<AccountFilter>> Presets(string tab) => tab switch
    {
        Active =>
        [
            new("alle", "Alle", new()),
            new("offen", DepartmentRules.PendingLabel, new(DepartmentOpen: true)),
            new("administration", AdministrationMembershipRules.ColumnLabel, new(Administration: true)),
        ],
        Partners =>
        [
            new("alle", "Alle", new()),
            .. PartnerAgencyDisplay.All.Select(a => new FilterPreset<AccountFilter>(a.ToString(), PartnerAgencyDisplay.Name(a), new(Agency: a))),
        ],
        _ => [new("alle", "Alle", new())],
    };

    public static bool Matches(Agent agent, AccountFilter filter)
        => (!filter.DepartmentOpen || DepartmentRules.IsPending(agent)) && (!filter.Administration || agent.IsHRB)
            && (filter.Agency is null || agent.PartnerAgency == filter.Agency) && (filter.UnitId is null || agent.PartnerUnitId == filter.UnitId);

    public static IReadOnlyList<ListPreset> Orders(string tab) => tab switch
    {
        Partners => [new(StaffRows.ByName, "Nach Codename"), new("behoerde", "Nach Behörde")],
        Dismissed => [new("neu", "Die letzten zuerst"), new(StaffRows.ByName, "Nach Codename"), new(StaffRows.ByRank, "Nach Dienstgrad")],
        _ =>
        [
            new(StaffRows.ByRank, "Nach Dienstgrad"), new(ByReach, "Nach Rechten"), new(StaffRows.ByName, "Nach Codename"),
            new(StaffRows.ByUnit, "Nach Abteilung"), new(StaffRows.ByDepartment, "Nach Department"),
        ],
    };

    public static IReadOnlyList<Agent> Ordered(IEnumerable<Agent> agents, string order)
    {
        var words = StringComparer.CurrentCultureIgnoreCase;
        return (order switch
        {
            "neu" => agents.OrderByDescending(a => a.TerminatedAt),
            "behoerde" => agents.OrderBy(a => a.PartnerAgency).ThenBy(StaffWords.Partner, words),
            ByReach => agents.OrderByDescending(AccountWords.Reach).ThenByDescending(a => a.Rank),
            StaffRows.ByName => agents.OrderBy(a => 0),
            StaffRows.ByUnit => agents.OrderBy(a => StaffWords.Unit(a) is null).ThenBy(a => StaffWords.Unit(a), words).ThenByDescending(a => a.Rank),
            StaffRows.ByDepartment => agents.OrderBy(a => StaffWords.Department(a) is null).ThenBy(a => StaffWords.Department(a), words).ThenByDescending(a => a.Rank),
            _ => agents.OrderByDescending(a => a.Rank),
        }).ThenBy(a => a.Codename, words).ToList();
    }

    /// <param name="clearances">Single clearances in words, where the viewer reads them.</param>
    /// <param name="reason">Why the account is closed, mentions as names.</param>
    public static RowView View(Agent agent, string order, RealNameScope realNames, string? clearances, string? reason)
    {
        var partner = agent.PartnerAgency is not null;
        var place = partner ? StaffWords.Partner(agent) + (agent.IsPartnerUnitLead ? ", Leitung" : string.Empty)
            : string.Join(", ", new[] { StaffWords.Rank(agent) ?? "Ohne Dienstgrad", StaffWords.Unit(agent), StaffWords.Department(agent),
                agent.IsHRB ? AdministrationMembershipRules.ColumnLabel : null }.OfType<string>());
        var facts = new (string Label, string? Value)[]
            {
                ("Klarname", realNames.Of(agent)), ("Discord", agent.DiscordUsername ?? agent.DiscordId), ("Freigaben", clearances),
            }
            .Where(f => !string.IsNullOrWhiteSpace(f.Value)).Select(f => (f.Label, f.Value!)).ToList();
        var status = agent.Status switch
        {
            AgentStatus.Active when agent.IsTeamLead => "Teamleitung",
            AgentStatus.Active => null,
            AgentStatus.Terminated when agent.TerminatedAt is { } at => $"Gekündigt {MonthWords.Day(at)}",
            _ => AgentStatusDisplay.Name(agent.Status),
        };
        var group = order switch
        {
            StaffRows.ByRank => agent.Rank is null ? "Ohne Dienstgrad" : RankDisplay.Name(agent.Rank),
            ByReach => AccountWords.Level(agent).Word,
            StaffRows.ByUnit => StaffWords.Unit(agent) ?? "Ohne Abteilung",
            StaffRows.ByDepartment => StaffWords.Department(agent) ?? "Ohne Department",
            "behoerde" => PartnerAgencyDisplay.LongName(agent.PartnerAgency),
            _ => null,
        };
        return new RowView(agent.Id, Of(agent.Id), StaffWords.Name(agent), agent.BadgeNumber, place, AccountWords.Level(agent), status,
            agent.Status == AgentStatus.Blocked, group, StaffWords.Picture(agent, place),
            new PreviewView(AccountWords.Sentence(agent), AccountWords.Ended(agent, reason), facts, AccountWords.Told(agent)))
        {
            Short = AccountWords.Sentence(agent),
        };
    }

    /// <summary>Facts of one account beside its sentence.</summary>
    public static IReadOnlyList<FactView> Facts(Agent agent, RealNameScope realNames, string? clearances)
    {
        var partner = agent.PartnerAgency is not null;
        return new (string Label, string? Value)[]
            {
                (partner ? "Einheit" : "Dienstgrad", partner ? StaffWords.Partner(agent) : StaffWords.Rank(agent)),
                ("Abteilung", StaffWords.Unit(agent)),
                ("Department", StaffWords.Department(agent)),
                ("Klarname", realNames.Of(agent)),
                ("Dienstnummer", agent.BadgeNumber),
                ("Discord", agent.DiscordUsername ?? agent.DiscordId),
                ("Freigaben", clearances),
            }
            .Where(f => !string.IsNullOrWhiteSpace(f.Value)).Select(f => new FactView(f.Label, f.Value)).ToList();
    }
}
