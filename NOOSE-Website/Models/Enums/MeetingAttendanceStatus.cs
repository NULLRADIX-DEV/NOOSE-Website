namespace NOOSE_Website.Models.Enums;

/// <summary>Attendance state of one agent at one meeting.</summary>
public enum MeetingAttendanceStatus
{
    /// <summary>Not decided yet; only before attendance is closed.</summary>
    Open = 0,
    /// <summary>Marked present by leadership.</summary>
    Present = 1,
    /// <summary>Excused by a date range or a per-meeting sign-off.</summary>
    SignedOff = 2,
    /// <summary>Neither present nor excused.</summary>
    Missing = 3,
}

/// <summary>Display labels.</summary>
public static class MeetingAttendanceStatusDisplay
{
    public static string Name(MeetingAttendanceStatus status) => status switch
    {
        MeetingAttendanceStatus.Open => "Offen",
        MeetingAttendanceStatus.Present => "Anwesend",
        MeetingAttendanceStatus.SignedOff => "Abgemeldet",
        MeetingAttendanceStatus.Missing => "Fehlend",
        _ => "—",
    };

    public static readonly IReadOnlyList<MeetingAttendanceStatus> All = new[]
    {
        MeetingAttendanceStatus.Open,
        MeetingAttendanceStatus.Present,
        MeetingAttendanceStatus.SignedOff,
        MeetingAttendanceStatus.Missing,
    };
}
