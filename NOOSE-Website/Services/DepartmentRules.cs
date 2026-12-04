using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Department membership from Special Agent up, optional for the Board, shared by guards and pickers.</summary>
/// <remarks>Legacy agents stay pending until someone sets a department.</remarks>
public static class DepartmentRules
{
    /// <summary>Lowest rank with a department.</summary>
    public const Rank MinimumRank = Rank.SpecialAgent;

    /// <summary>Chip text for an agent still missing a department.</summary>
    public const string PendingLabel = "Department offen";

    /// <summary>Message of <see cref="RequireForRank"/>.</summary>
    public const string RequiredMessage = "Ab Special Agent muss ein Department gewählt werden, nur das Board braucht keins.";

    /// <summary>Helper text of the department pickers.</summary>
    public const string Hint = "Ab Special Agent gehört jeder Agent zu einem Department, das Board braucht keins.";

    /// <summary>True when the rank may belong to a department.</summary>
    public static bool MayHold(Rank? rank) => rank is { } r && r >= MinimumRank;

    /// <summary>True when the rank must belong to a department.</summary>
    public static bool IsRequired(Rank? rank) => MayHold(rank) && !DivisionRules.IsBoard(rank);

    /// <summary>Department the rank may hold, null below Special Agent.</summary>
    public static Department? Normalize(Rank? rank, Department? requested)
        => MayHold(rank) ? requested : null;

    /// <summary>True for an active internal agent still missing a department.</summary>
    public static bool IsPending(Agent agent)
        => agent.PartnerAgency is null && agent.Status == AgentStatus.Active
           && IsRequired(agent.Rank) && agent.Department is null;

    /// <summary>True when a rank write moves an agent into a rank that needs a department.</summary>
    public static bool IsEntry(Rank? before, Rank? after) => !IsRequired(before) && IsRequired(after);

    /// <summary>Guard for a department rank without any department.</summary>
    /// <remarks>Callers gate it with <see cref="IsEntry"/>.</remarks>
    public static void RequireForRank(Rank? newRank, Department? stored, Department? requested)
    {
        if (IsRequired(newRank) && stored is null && requested is null)
        {
            throw new InvalidOperationException(RequiredMessage);
        }
    }

    /// <summary>Short label for audit lines and chips.</summary>
    public static string Label(Department? department)
        => department is { } d ? DepartmentDisplay.Short(d) : "—";
}
