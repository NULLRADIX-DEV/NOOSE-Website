namespace NOOSE_Website.Navigation;

/// <summary>Remembers whether the user switched sections, so the first paint stays still.</summary>
public sealed class RailSwitchState
{
    private string? _key;
    private bool _seen;

    /// <summary>True once the shown section changed after its first paint.</summary>
    public bool Switched { get; private set; }

    /// <summary>Takes the resolved section key; a different key after the first counts as a switch.</summary>
    public void Observe(string? key)
    {
        if (key is null)
        {
            return;
        }

        if (_seen && !string.Equals(_key, key, StringComparison.Ordinal))
        {
            Switched = true;
        }

        _key = key;
        _seen = true;
    }
}
