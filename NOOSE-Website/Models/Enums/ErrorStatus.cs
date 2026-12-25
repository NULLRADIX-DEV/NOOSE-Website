namespace NOOSE_Website.Models.Enums;

/// <summary>Where an unexpected error stands.</summary>
public enum ErrorStatus
{
    /// <summary>Nobody dealt with it yet.</summary>
    Open = 0,
    /// <summary>Fixed; a newer build may bring it back.</summary>
    Done = 1,
    /// <summary>Stays closed whatever happens.</summary>
    Ignored = 2,
}

/// <summary>Display labels per error status.</summary>
public static class ErrorStatusDisplay
{
    public static string Name(ErrorStatus status) => status switch
    {
        ErrorStatus.Open => "Offen",
        ErrorStatus.Done => "Erledigt",
        ErrorStatus.Ignored => "Ignoriert",
        _ => "—",
    };
}
