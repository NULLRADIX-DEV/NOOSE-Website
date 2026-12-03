using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Rank thresholds and role predicates shared by the guards.</summary>
public static class RankRules
{
    /// <summary>First rank counted as leadership.</summary>
    public const Rank LeadershipFloor = Rank.DeputySectionChief;

    /// <summary>First rank leading a department.</summary>
    public const Rank DepartmentLeadFloor = Rank.AssistantSpecialAgentInCharge;

    /// <summary>Section Chief or Deputy Section Chief: runs a division.</summary>
    public static bool IsDivisionLead(Rank? rank) => rank is Rank.DeputySectionChief or Rank.SectionChief;

    /// <summary>The two ranks running a department.</summary>
    public static bool IsDepartmentLead(Rank? rank) => rank is Rank.AssistantSpecialAgentInCharge or Rank.SpecialAgentInCharge;
}
