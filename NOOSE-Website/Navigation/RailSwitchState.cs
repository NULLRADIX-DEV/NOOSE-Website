namespace NOOSE_Website.Navigation;

/// <summary>Remembers whether the user switched sections, so the first paint stays still.</summary>
public sealed class RailSwitchState
{
    private string? _key;
    private bool _seen;
    private int _index = -1;

    /// <summary>True once the shown section changed after its first paint.</summary>
    public bool Switched { get; private set; }

    /// <summary>True when the last switch moved to an earlier section.</summary>
    public bool Backwards { get; private set; }

    /// <summary>Takes the resolved section key; a different key after the first counts as a switch.</summary>
    public void Observe(string? key, int index = -1)
    {
        if (key is null)
        {
            return;
        }

        if (_seen && !string.Equals(_key, key, StringComparison.Ordinal))
        {
            Switched = true;
            Backwards = index >= 0 && _index >= 0 && index < _index;
        }

        _key = key;
        _index = index;
        _seen = true;
    }
}
