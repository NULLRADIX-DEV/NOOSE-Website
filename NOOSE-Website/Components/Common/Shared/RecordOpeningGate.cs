namespace NOOSE_Website.Components.Common.Shared;

/// <summary>A first open still running, and whether the current id was opened at all.</summary>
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

    /// <summary>Counts opens; a write from an earlier open must not reload under a later one.</summary>
    public int Generation => _generation;

    public bool IsCurrent(int generation) => generation == _generation;

    /// <summary>OpenAsync ran for the current id; its row is written.</summary>
    public void MarkOpened() => _opened = true;

    /// <summary>A load replacing the running open.</summary>
    public void Supersede() => _opening = false;

    public bool NeedsOpen(bool idChanged) => idChanged || (!_opened && !_opening);

    public bool ShouldLoad() => !_opening;

    /// <summary>The open ended, ok or failed; false for a superseded run.</summary>
    public bool Finished(CancellationToken run)
    {
        if (run.IsCancellationRequested) return false;
        _opening = false;
        return true;
    }
}
