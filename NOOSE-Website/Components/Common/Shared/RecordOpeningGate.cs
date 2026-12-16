namespace NOOSE_Website.Components.Common.Shared;

/// <summary>
/// Marks a first open that is still running. A version change meanwhile must not start a load: that would cancel
/// the open and could drop its access-log row, so the open picks up the new version itself.
/// </summary>
public sealed class RecordOpeningGate
{
    private bool _opening;

    public void StartOpen() => _opening = true;

    /// <summary>A load that replaces the running open.</summary>
    public void Supersede() => _opening = false;

    public bool ShouldLoad(bool versionChanged) => versionChanged && !_opening;

    /// <summary>The open ended, ok or failed. False for a superseded run: the newer one owns the gate.</summary>
    public bool Finished(CancellationToken run)
    {
        if (run.IsCancellationRequested) return false;
        _opening = false;
        return true;
    }
}
