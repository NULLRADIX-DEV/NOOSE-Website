namespace NOOSE_Website.Infrastructure.Threat;

/// <summary>Process-wide in-memory broadcaster; announces a freshly written person score.</summary>
public sealed class PersonScoreBroadcaster
{
    /// <summary>Fired with the person id after its score was written.</summary>
    public event Action<string>? Changed;

    /// <summary>Calls each subscriber separately and ignores their failures.</summary>
    public void Report(string personId)
    {
        if (Changed is not { } changed)
        {
            return;
        }
        foreach (var subscriber in changed.GetInvocationList().Cast<Action<string>>())
        {
            try
            {
                subscriber(personId);
            }
            catch
            {
                /* best effort */
            }
        }
    }
}
