using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.Personnel;

/// <summary>The sibling pages of the personnel area: their addresses and who gets them.</summary>
public static class StaffPages
{
    public const string Address = "/personal";

    public const string Agents = "agenten";
    public const string Partners = "partner";
    public const string Inactive = "inaktiv";
    public const string Dismissed = "gekuendigt";
    public const string Chart = "organigramm";
    public const string Ranking = "bestenliste";

    private static readonly (string Tab, string Label, Func<ClaimsPrincipal, bool> Open)[] All =
    [
        (Agents, "Agenten", _ => true),
        (Partners, "Partner", _ => true),
        // the radar answers leadership only
        (Inactive, "Inaktiv", u => u.IsLeadership()),
        (Dismissed, "Gekündigt", u => u.MayPersonnelRead()),
        (Chart, "Organigramm", _ => true),
        (Ranking, "Bestenliste", u => u.IsInternalAgent()),
    ];

    public static IReadOnlyList<string> Tabs { get; } = All.Select(p => p.Tab).ToList();

    public static string Of(string tab) => tab == Agents ? Address : $"{Address}?tab={tab}";

    /// <summary>One silent agent with the action due.</summary>
    public static string Silent(string agentId) => $"{Of(Inactive)}&eintrag={Uri.EscapeDataString(agentId)}";

    public static string File(string agentId) => $"{Address}/{Uri.EscapeDataString(agentId)}";

    /// <summary>The area belongs to the house; a partner gets no page of it.</summary>
    public static bool Offered(string tab, ClaimsPrincipal user)
        => !user.IsPartner() && All.Any(p => p.Tab == tab && p.Open(user));

    /// <summary>The page of a <c>?tab=</c> value; unknown or forbidden ones give the agents.</summary>
    public static string Known(string? tab, ClaimsPrincipal user) => tab is not null && Offered(tab, user) ? tab : Agents;

    public static IReadOnlyList<SideLink> Pages(string current, ClaimsPrincipal user, IReadOnlyDictionary<string, int>? counts = null)
        => All.Where(p => Offered(p.Tab, user))
            .Select(p => new SideLink(p.Label, Of(p.Tab), counts is not null && counts.TryGetValue(p.Tab, out var n) ? n : null, p.Tab == current, p.Tab))
            .ToList();
}
