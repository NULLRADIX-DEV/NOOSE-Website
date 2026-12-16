namespace NOOSE_Website.Infrastructure.Threat;

/// <summary>Process-wide in-memory broadcaster; announces a freshly written person score.</summary>
public sealed class PersonScoreBroadcaster
{
    /// <summary>Fired with the person id after its score was written.</summary>
    public event Action<string>? Changed;

    public void Report(string personId) => Changed?.Invoke(personId);
}
