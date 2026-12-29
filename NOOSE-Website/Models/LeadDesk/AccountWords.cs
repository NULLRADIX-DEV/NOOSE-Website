using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>How far an account reaches.</summary>
public enum AccountReach
{
    None,
    Reads,
    Writes,
    Leads,
    Admin,
}

/// <summary>What an account may do, in plain words; asked of the same rules that guard the pages.</summary>
public static class AccountWords
{
    /// <summary>The account as the rules see it once it signs in; without single clearances.</summary>
    public static ClaimsPrincipal AsPrincipal(Agent agent)
        => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, agent.Id), .. AgentAccessClaims.Of(agent, [])], "konto"));

    public static AccountReach Reach(Agent agent)
    {
        if (agent.Status != AgentStatus.Active)
        {
            return AccountReach.None;
        }
        var user = AsPrincipal(agent);
        return !user.MayWrite() ? AccountReach.Reads
            : user.IsAdmin() ? AccountReach.Admin
            : user.IsLeadership() ? AccountReach.Leads
            : AccountReach.Writes;
    }

    /// <summary>Four bars from locked out to admin.</summary>
    public static LevelView Level(Agent agent) => Reach(agent) switch
    {
        AccountReach.Admin => new("Admin", 4),
        AccountReach.Leads => new("Führung", 3),
        AccountReach.Writes => new("Schreibt mit", 2),
        AccountReach.Reads => new("Liest mit", 1),
        _ => new("Kein Zugang", 0),
    };

    /// <summary>The one sentence about an account.</summary>
    public static string Sentence(Agent agent) => agent.Status switch
    {
        AgentStatus.Blocked => "Gesperrt, eine Anmeldung wird abgewiesen.",
        AgentStatus.Terminated => "Gekündigt, die Akte bleibt und der Zugang ist zu.",
        AgentStatus.Pending => "Wartet auf die Freischaltung.",
        _ when agent.PartnerAgency is not null => $"Liest von außen mit, nur was für {PartnerAgencyDisplay.Name(agent.PartnerAgency)} freigegeben ist.",
        _ => Reach(agent) switch
        {
            AccountReach.Admin => "Darf alles, auch das System ändern.",
            AccountReach.Leads => ClearanceScope.From(AsPrincipal(agent)).SeesAll
                ? "Führt mit und liest auch eingestufte Akten."
                : "Führt mit und liest eingestufte Akten nur mit Freigabe.",
            AccountReach.Reads => "Liest alles mit und schreibt nichts.",
            _ => "Schreibt in Akten und liest, was die eigenen Freigaben öffnen.",
        },
    };

    /// <summary>The rights one by one: the matter and what the account may do there.</summary>
    public static IReadOnlyList<(string Matter, string Answer)> Rights(Agent agent)
    {
        if (agent.Status != AgentStatus.Active)
        {
            return [("Zugang", "Keine Anmeldung möglich")];
        }
        var user = AsPrincipal(agent);
        if (user.IsPartner())
        {
            return
            [
                ("Akten", "Lesen, was für die Behörde oder das Konto freigegeben ist"),
                ("Schreiben", "In der eigenen Taskforce mitreden, Dokumente anlegen"),
                ("Einheit", agent.IsPartnerUnitLead ? "Leitet sie" : "Gehört dazu"),
            ];
        }
        if (user.IsOnlyReader())
        {
            return [("Akten", "Alle lesen, keine ändern"), ("Klarnamen", "Bleiben verdeckt"), ("Listen", "Steht in keiner, nur hier")];
        }
        var standing = PromotionStanding.Of(user);
        var rights = new List<(string, string)>
        {
            ("Akten", ClearanceScope.From(user).SeesAll ? "Alle lesen und ändern, auch eingestufte" : "Lesen und ändern, eingestufte nur mit Freigabe"),
            ("Einstufen", user.MayHighestClassification() ? "Bis „Gesichert staatsgefährdend“" : "Die höchste Stufe nur beantragen"),
            ("Befördern", standing.SeesAll ? "Alle Agenten"
                : standing.MayDecideAny ? $"In der eigenen Abteilung, unter {RankDisplay.DefaultName(PromotionRules.SectionChiefCeiling)}" : "Niemanden"),
            ("Geld", user.MayKassenWithdraw() ? "Einzahlen und auszahlen" : "Nur einzahlen"),
        };
        if (user.IsLeadership())
        {
            rights.Add(("Konten", "Freischalten, ändern und sperren"));
        }
        if (user.IsAdministrationMember())
        {
            rights.Add(("Personal", "Departments, Bewerbungen und Tests betreuen"));
        }
        if (user.IsAdmin())
        {
            rights.Add(("System", "Einstellungen und Admin-Rechte"));
        }
        return rights;
    }

    /// <summary>The same as running text for the preview.</summary>
    public static string Told(Agent agent) => string.Join(" ", Rights(agent).Select(r => $"{r.Matter}: {r.Answer}."));

    /// <summary>Single clearances beyond the rank; everyone holds FAP and the department has its own place.</summary>
    public static IReadOnlyList<ClearanceHoldingView> Programs(IReadOnlyList<ClearanceHoldingView>? held)
        => held?.Where(h => h.Level is DocumentClassification.Leadership or DocumentClassification.Tru or DocumentClassification.Hrb).ToList() ?? [];

    /// <summary>Clearances with their end, "RAP bis 12.11.2026 23:59".</summary>
    public static string? Clearances(IReadOnlyList<ClearanceHoldingView>? held)
    {
        var words = Programs(held).Select(h => DocumentClassificationDisplay.ChipLabel(h.Level)
            + (h.Granted is null ? string.Empty : h.ValidUntil is { } end ? $" bis {MeetingTime.Text(end)}" : " einzeln vergeben")).ToList();
        return words.Count == 0 ? null : string.Join(", ", words);
    }

    /// <summary>Why the account is closed, with who and when.</summary>
    public static string? Ended(Agent agent, string? reason) => agent.Status switch
    {
        AgentStatus.Blocked => string.IsNullOrWhiteSpace(reason) ? null : $"Grund: {reason}",
        AgentStatus.Terminated => string.Join(" ", new[]
        {
            agent.TerminatedAt is { } at ? $"Gekündigt am {StaffRows.Date(at.ToLocalTime())}{(string.IsNullOrWhiteSpace(agent.TerminatedByName) ? string.Empty : $" durch {agent.TerminatedByName}")}." : null,
            string.IsNullOrWhiteSpace(reason) ? null : $"Grund: {reason}",
        }.OfType<string>()),
        _ => null,
    };
}
