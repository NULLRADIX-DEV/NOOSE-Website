namespace NOOSE_Website.Navigation;

/// <summary>Where a nav group is in its fold.</summary>
public enum FoldPhase
{
    Closed,
    Open,
    Closing,
}

/// <summary>Tracks which nav groups are open or still folding shut.</summary>
public sealed class NavFoldState
{
    private readonly Dictionary<string, FoldPhase> _phases = new(StringComparer.Ordinal);
    private readonly HashSet<string> _animateIn = new(StringComparer.Ordinal);

    /// <summary>Groups that stay in the markup, open or closing.</summary>
    public IEnumerable<string> Rendered => _phases.Keys;

    /// <summary>Counts every state change, for change detection.</summary>
    public int Version { get; private set; }

    public FoldPhase Phase(string group) => _phases.GetValueOrDefault(group, FoldPhase.Closed);

    /// <summary>True for a group the user just opened, so it plays its opening fold.</summary>
    public bool AnimatesIn(string group) => _animateIn.Contains(group);

    /// <summary>Opens a group without a fold, for remembered and visited groups.</summary>
    public void Open(string group)
    {
        _phases[group] = FoldPhase.Open;
        _animateIn.Remove(group);
        Version++;
    }

    public void Toggle(string group)
    {
        Version++;
        switch (Phase(group))
        {
            case FoldPhase.Open:
                _phases[group] = FoldPhase.Closing;
                _animateIn.Remove(group);
                break;
            default:
                _phases[group] = FoldPhase.Open;
                _animateIn.Add(group);
                break;
        }
    }

    /// <summary>Ends the opening fold, so a remounted group shows at rest.</summary>
    public void Played(string group) => _animateIn.Remove(group);

    /// <summary>Drops a closing group from the markup; false when nothing was closing.</summary>
    public bool Settle(string group)
    {
        if (Phase(group) != FoldPhase.Closing)
        {
            return false;
        }

        _phases.Remove(group);
        Version++;
        return true;
    }
}
