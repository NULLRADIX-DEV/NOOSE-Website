using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.Tests;

/// <summary>The sibling pages of the internal tests: their addresses and who gets them.</summary>
public static class TestPages
{
    public const string Address = "/tests";

    public const string Mine = "meine";
    public const string Grading = "korrektur";
    public const string Catalog = "katalog";

    private static readonly (string Tab, string Label, Func<ClaimsPrincipal, bool> Open)[] All =
    [
        // who takes none and corrects none still gets a page that says so
        (Mine, "Meine Tests", u => Takes(u) || !u.MayStaffing()),
        // the services answer the Administration and the supervision only
        (Grading, "Zuweisungen & Korrektur", u => u.MayStaffing()),
        (Catalog, "Katalog", u => u.MayStaffing()),
    ];

    public static IReadOnlyList<string> Tabs { get; } = All.Select(p => p.Tab).ToList();

    /// <summary>Mirrors <c>RequireTestTaker</c>: read-only supervision, partners and demo take no tests.</summary>
    public static bool Takes(ClaimsPrincipal user) => user.MayWrite() && user.IsInternalAgent();

    public static string Of(string tab) => tab == Mine ? Address : $"{Address}?tab={tab}";

    /// <summary>The questionnaire of an own assignment, or its result.</summary>
    public static string Take(string assignmentId) => $"{Address}/{Uri.EscapeDataString(assignmentId)}";

    public static string Grade(string assignmentId) => $"{Address}/korrektur/{Uri.EscapeDataString(assignmentId)}";

    public static bool Offered(string tab, ClaimsPrincipal user)
        => !user.IsPartner() && All.Any(p => p.Tab == tab && p.Open(user));

    /// <summary>The page of a <c>?tab=</c> value; without a known one the first page this account can do something on.</summary>
    public static string Known(string? tab, ClaimsPrincipal user)
        => tab is not null && Offered(tab, user) ? tab : Offered(Mine, user) || user.IsPartner() ? Mine : Grading;

    public static IReadOnlyList<SideLink> Pages(string current, ClaimsPrincipal user, IReadOnlyDictionary<string, int>? counts = null)
        => All.Where(p => Offered(p.Tab, user))
            .Select(p => new SideLink(p.Label, Of(p.Tab), // the open part shows its numbers itself
                p.Tab != current && counts is not null && counts.TryGetValue(p.Tab, out var n) ? n : null, p.Tab == current, p.Tab))
            .ToList();

    /// <summary>The same parts, those of the Administration under their heading.</summary>
    public static IReadOnlyList<SideBlock> Blocks(IReadOnlyList<SideLink> pages)
        => new SideBlock[]
            {
                new(null, pages.Where(p => p.Slug == Mine).ToList()),
                new("Administration Division und Führung", pages.Where(p => p.Slug != Mine).ToList()),
            }
            .Where(b => b.Links.Count > 0)
            .ToList();
}
