namespace NOOSE_Website.Models.Enums;

/// <summary>What a posting offers.</summary>
public enum JobPostingKind
{
    Training = 0,
    Rehire = 1,
    Position = 2,
    Leadership = 3,
}

/// <summary>Whom a posting is meant for.</summary>
[Flags]
public enum JobAudience
{
    None = 0,
    External = 1,
    Former = 2,
    Agents = 4,
}

/// <summary>Only a published posting is shown.</summary>
public enum JobPostingStatus
{
    Draft = 0,
    Published = 1,
    Closed = 2,
}
