using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Where the installed phone app opens, by account status.</summary>
public static class AppEntry
{
    /// <summary>The manifest's start URL; a redirect only, never a page.</summary>
    public const string Route = "/app";

    /// <summary>Login-callback targets; everyone else gets the landing page.</summary>
    public static string RouteFor(AgentStatus? status, string? startRoute) => status switch
    {
        AgentStatus.Active => startRoute ?? "/dashboard",
        AgentStatus.Applicant => "/portal",
        AgentStatus.Civilian => "/buerger",
        _ => "/",
    };
}
