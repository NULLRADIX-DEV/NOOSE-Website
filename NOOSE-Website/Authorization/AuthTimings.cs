namespace NOOSE_Website.Authorization;

/// <summary>Re-check intervals for cookie and circuit sign-ins.</summary>
public static class AuthTimings
{
    public static readonly TimeSpan CookieValidation = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan CircuitValidation = TimeSpan.FromSeconds(30);
}
