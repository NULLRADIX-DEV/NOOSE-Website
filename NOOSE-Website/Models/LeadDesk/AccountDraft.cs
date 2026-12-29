using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>What one save writes; each goes through its own service call.</summary>
public enum AccountStepKind
{
    Rank,
    Division,
    Department,
    Administration,
    TeamLead,
    Admin,
    Unit,
}

/// <summary>One change about to be saved, in one sentence.</summary>
/// <param name="Weighty">Opens or closes a lot; stands out before saving.</param>
public sealed record AccountStep(AccountStepKind Kind, string Text, bool Weighty);

/// <summary>What saving came to: words when something was refused, and the account as it is now.</summary>
public sealed record AccountOutcome(string? Problem, Agent Fresh);

/// <summary>Rank and rights of an account as the sheet holds them.</summary>
public sealed record AccountDraft
{
    public Rank? Rank { get; init; }

    public Division Home { get; init; }

    public Department? Department { get; init; }

    public bool Administration { get; init; }

    public bool TeamLead { get; init; }

    public bool Admin { get; init; }

    public string? UnitId { get; init; }

    public bool UnitLead { get; init; }

    public static AccountDraft Of(Agent agent) => new()
    {
        Rank = agent.Rank,
        Home = AccountRights.Home(agent),
        Department = agent.Department,
        Administration = agent.IsHRB,
        TeamLead = agent.IsTeamLead,
        Admin = agent.IsAdmin,
        UnitId = agent.PartnerUnitId,
        UnitLead = agent.IsPartnerUnitLead,
    };

    /// <summary>The draft with another rank; what that rank may not hold goes, as the service does it.</summary>
    public AccountDraft With(Rank rank) => this with
    {
        Rank = rank,
        Home = DivisionRules.MayHold(Home, rank) ? Home : Division.Id,
        Department = DepartmentRules.Normalize(rank, Department),
    };

    /// <summary>What is still missing, in words.</summary>
    /// <param name="mayDepartment">Only the Administration picks a department.</param>
    public string? Missing(Agent agent, bool mayDepartment)
        => agent.PartnerAgency is not null ? (UnitId is null && UnitLead ? "Wähle zuerst die Einheit." : null)
            : !mayDepartment || Department is not null ? null
            : agent.Rank != Rank && DepartmentRules.IsEntry(agent.Rank, Rank) ? "Zu diesem Dienstgrad gehört ein Department."
            : agent.Department is not null && DepartmentRules.IsRequired(Rank) ? "Zu diesem Dienstgrad gehört ein Department." : null;

    /// <summary>The changes in the order they are written.</summary>
    public IReadOnlyList<AccountStep> Steps(Agent agent, IReadOnlyList<PartnerUnitView> units)
    {
        var steps = new List<AccountStep>();
        if (agent.PartnerAgency is not null)
        {
            if (UnitId is { } unitId && (unitId != agent.PartnerUnitId || UnitLead != agent.IsPartnerUnitLead))
            {
                var unit = units.FirstOrDefault(u => u.Id == unitId)?.Name ?? "die Einheit";
                steps.Add(new(AccountStepKind.Unit, UnitLead ? $"Leitet danach {unit}." : $"Gehört danach zu {unit}, ohne Leitung.", false));
            }
            return steps;
        }
        var ranked = Rank is { } wanted && wanted != agent.Rank;
        if (ranked)
        {
            steps.Add(RankStep(agent.Rank, Rank!.Value, Home));
        }
        // a lower rank already moved it
        var home = ranked ? DivisionRules.Normalize(Rank, AccountRights.Home(agent)) : AccountRights.Home(agent);
        if (Home != home)
        {
            steps.Add(new(AccountStepKind.Division, $"Wechselt in die Abteilung {DivisionDisplay.Short(Home)}.", false));
        }
        var department = ranked ? DepartmentRules.Normalize(Rank, agent.Department) : agent.Department;
        // a department picked with a rank travels with it
        if (Department != department && !(ranked && Department is not null))
        {
            steps.Add(new(AccountStepKind.Department, Department is { } picked ? $"Gehört danach zum Department {DepartmentDisplay.Short(picked)}." : "Verliert das Department.", false));
        }
        if (Administration != agent.IsHRB)
        {
            steps.Add(new(AccountStepKind.Administration, Administration
                ? "Kommt in die Administration Division und liest dort Personalakten, Bewerbungen und Tickets."
                : "Verlässt die Administration Division.", Administration));
        }
        if (TeamLead != agent.IsTeamLead)
        {
            steps.Add(new(AccountStepKind.TeamLead, TeamLead
                ? "Wird Teamleitung: liest alles mit, schreibt ohne Admin-Rechte nichts mehr und verschwindet aus allen Listen."
                : "Ist keine Teamleitung mehr und steht wieder in den Listen.", true));
        }
        if (Admin != agent.IsAdmin)
        {
            steps.Add(new(AccountStepKind.Admin, Admin
                ? "Bekommt Admin-Rechte und darf danach alles, auch anderen Rechte geben."
                : "Verliert die Admin-Rechte.", true));
        }
        return steps;
    }

    private static AccountStep RankStep(Rank? from, Rank to, Division home)
    {
        var name = RankDisplay.Name(to, home);
        var (before, after) = (from >= RankRules.LeadershipFloor, to >= RankRules.LeadershipFloor);
        return (before, after) switch
        {
            (false, true) => new(AccountStepKind.Rank, $"Wird {name} und gehört damit zur Führung: {(DivisionRules.IsBoard(to) ? "liest alle eingestuften Akten und " : string.Empty)}verwaltet Konten.", true),
            (true, false) => new(AccountStepKind.Rank, $"Wird {name} und verliert damit alle Rechte der Führung.", true),
            _ => new(AccountStepKind.Rank, $"Wird {name}.", PromotionRules.IsDemotion(from, to)),
        };
    }
}
