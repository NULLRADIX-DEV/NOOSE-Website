namespace NOOSE_Website.Components.Common.Shared;

/// <summary>
/// Marks a first open that is still running, and whether the current id was opened at all. A version change
/// meanwhile must not start a load: that would cancel the open and could drop its access-log row, so the open
/// picks up the new version itself. An id whose open wrote no row (unknown version) is not opened: content may
/// only show through an open, never through a plain load.
/// </summary>
public sealed class RecordOpeningGate
{
    private bool _opening;
    private bool _opened;
    private int _generation;

    /// <summary>An open begins; no row exists yet for this attempt.</summary>
    public void StartOpen()
    {
        _opening = true;
        _opened = false;
        _generation++;
    }

    /// <summary>Counts the opens; a write started under one open must not reload under a later one.</summary>
    public int Generation => _generation;

    public bool IsCurrent(int generation) => generation == _generation;

    /// <summary>OpenAsync ran for the current id, so its row is written.</summary>
    public void MarkOpened() => _opened = true;

    /// <summary>A load that replaces the running open.</summary>
    public void Supersede() => _opening = false;

    public bool NeedsOpen(bool idChanged) => idChanged || (!_opened && !_opening);

    public bool ShouldLoad() => !_opening;

    /// <summary>The open ended, ok or failed. False for a superseded run: the newer one owns the gate.</summary>
    public bool Finished(CancellationToken run)
    {
        if (run.IsCancellationRequested) return false;
        _opening = false;
        return true;
    }
}
