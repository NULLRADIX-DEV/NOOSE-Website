namespace NOOSE_Website.Infrastructure;

/// <summary>Spreads worker start-up so a deploy does not wake them all at once.</summary>
public static class WorkerStagger
{
    private const int MinSeconds = 300;
    private const int SpreadSeconds = 301;

    /// <summary>The base delay plus a name-derived 5 to 10 minutes; stable across restarts.</summary>
    public static TimeSpan FirstDelay(string workerName, TimeSpan baseDelay)
    {
        // FNV-1a hash
        var hash = 2166136261u;
        foreach (var c in workerName)
        {
            hash = (hash ^ c) * 16777619u;
        }
        return baseDelay + TimeSpan.FromSeconds(MinSeconds + hash % SpreadSeconds);
    }
}
