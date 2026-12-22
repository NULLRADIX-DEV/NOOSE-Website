namespace NOOSE_Website.Services;

/// <summary>The location of the current navigation, resolved once and shared by everything that shows it.</summary>
public interface ICurrentLocation
{
    /// <summary>Location of the latest resolved path; default until the first resolution.</summary>
    NavLocation Current { get; }

    /// <summary>The path <see cref="Current"/> was resolved for; null until then.</summary>
    string? ResolvedPath { get; }

    /// <summary>Address path without query and fragment, trimmed of slashes.</summary>
    string Path { get; }

    /// <summary>Raised after a new path has been resolved.</summary>
    event Action? Changed;

    /// <summary>Starts following navigation for this viewer and completes once the current path is resolved.</summary>
    /// <param name="scope">What the viewer may see now.</param>
    /// <param name="renew">Asked again before each later path.</param>
    Task InitializeAsync(ViewerScope scope, Func<ViewerScope>? renew = null);
}
