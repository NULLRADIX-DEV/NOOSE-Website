namespace NOOSE_Website.Models.Enums;

/// <summary>How sure the bureau is that a person belongs to a faction.</summary>
public enum FactionMemberStatus
{
    Confirmed = 0,
    Suspected = 1,
}

/// <summary>Display labels.</summary>
public static class FactionMemberStatusDisplay
{
    public static string Name(FactionMemberStatus status) => status switch
    {
        FactionMemberStatus.Confirmed => "Bestätigtes Mitglied",
        FactionMemberStatus.Suspected => "Verdacht",
        _ => "—",
    };

    public static readonly IReadOnlyList<FactionMemberStatus> All =
        new[] { FactionMemberStatus.Confirmed, FactionMemberStatus.Suspected };
}
