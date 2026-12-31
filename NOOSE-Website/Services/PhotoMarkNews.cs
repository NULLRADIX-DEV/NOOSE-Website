namespace NOOSE_Website.Services;

/// <summary>Tells the page of this circuit that the full view stored marks.</summary>
public sealed class PhotoMarkNews
{
    public event Action? Saved;

    public void Report() => Saved?.Invoke();
}
