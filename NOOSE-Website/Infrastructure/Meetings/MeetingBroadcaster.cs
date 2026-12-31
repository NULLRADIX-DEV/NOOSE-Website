namespace NOOSE_Website.Infrastructure.Meetings;

/// <summary>Tells open meeting pages to read again; it names only the meeting, rights stay per viewer.</summary>
public sealed class MeetingBroadcaster
{
    /// <summary>Fired with the meeting and the page that changed it.</summary>
    public event Action<string, object?>? Changed;

    public void Report(string meetingId, object? sender) => Changed?.Invoke(meetingId, sender);
}
