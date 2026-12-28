namespace NOOSE_Website.Infrastructure.Meetings;

/// <summary>Process-wide in-memory broadcaster for open meeting pages; it names the meeting only, every page reads again with its own rights.</summary>
public sealed class MeetingBroadcaster
{
    /// <summary>Fired with the meeting and the page that changed it.</summary>
    public event Action<string, object?>? Changed;

    public void Report(string meetingId, object? sender) => Changed?.Invoke(meetingId, sender);
}
