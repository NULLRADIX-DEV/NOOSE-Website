using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Rules for the Administration Division flag, shared by guard and switches.</summary>
/// <remarks>Any ranked agent may join, Trainee included.</remarks>
public static class AdministrationMembershipRules
{
    /// <summary>Lowest rank allowed to hold the flag.</summary>
    public const Rank MinimumRank = Rank.Trainee;

    /// <summary>Flag name with article, as guard and hints write it.</summary>
    public const string Name = "Die Administration Division";

    /// <summary>Column header and switch label.</summary>
    public const string ColumnLabel = "Administration";

    /// <summary>True when the rank may carry the flag, never for no rank.</summary>
    public static bool MayHold(Rank? rank) => rank is { } r && r >= MinimumRank;

    /// <summary>Why a rank cannot carry the flag.</summary>
    public static string HoldHint(string department)
        => $"{department} gibt es nur für freigegebene Agenten mit Dienstgrad.";

    /// <summary>Tooltip of a switch kept off by <see cref="MayHold"/>.</summary>
    public static string Hint => HoldHint(Name);

    /// <summary>Guard for switching the flag on.</summary>
    /// <remarks>Clearing is always allowed.</remarks>
    public static void RequireMayHold(Rank? rank, string department)
    {
        if (!MayHold(rank))
        {
            throw new InvalidOperationException(HoldHint(department));
        }
    }
}
