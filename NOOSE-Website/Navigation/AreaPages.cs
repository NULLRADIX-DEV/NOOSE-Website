using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.LeadDesk;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Navigation;

/// <summary>One sibling page of an area.</summary>
/// <param name="Open">Who gets it; null means every agent of the house.</param>
/// <param name="Elsewhere">Address of a page that lives in another area.</param>
public sealed record AreaPage(string Tab, string Label, Func<ClaimsPrincipal, bool>? Open = null, string? Elsewhere = null);

/// <summary>The sibling pages of cash, requests, absences, accounts and tickets: their addresses and who gets them.</summary>
/// <remarks>The same answers as <see cref="SectionPolicies"/>, a test holds both together.</remarks>
public sealed class AreaPages(string address, string first, IReadOnlyList<AreaPage> pages)
{
    public const string BlackCash = "schwarzgeld";
    public const string GreenCash = "gruengeld";
    public const string Bounties = "kopfgeld";
    public const string Templates = "vorlagen";
    public const string Mine = "meine";
    public const string Everyone = "alle";
    public const string Catalog = "katalog";
    public const string Budgets = "budgets";
    public const string Limits = "limits";
    public const string Statistics = "statistik";
    public const string Trash = "papierkorb";
    public const string Team = "team";
    public const string Filed = "uebersicht";
    public const string Attendance = "anwesenheit";

    // read-only supervision reads along
    private static readonly Func<ClaimsPrincipal, bool> Leadership = u => u.MayClassifiedRead();

    // the Administration reads the desk too
    private static readonly Func<ClaimsPrincipal, bool> TicketDesk = u => u.MayTicketRead();

    // supervision has neither budget nor limit
    private static readonly Func<ClaimsPrincipal, bool> Requesters = u => !u.IsTeamLead();

    public static AreaPages Cash { get; } = new("/kasse", GreenCash,
    [
        new(BlackCash, "Schwarzgeld"),
        new(GreenCash, "Grüngeld"),
        new(Bounties, "Kopfgeld"),
        new(Templates, "Vorlagen", Leadership),
        new(Statistics, "Statistik", Leadership, "/statistik?tab=kasse"),
        new(Trash, "Papierkorb", Leadership, "/papierkorb?tab=kasse-buchungen"),
    ]);

    public static AreaPages Financing { get; } = new("/finanzierungen", Mine,
    [
        new(Mine, "Meine Anträge", Requesters),
        new(Everyone, "Alle Anträge", Leadership),
        new(Catalog, "Katalog"),
        new(Budgets, "Budgets", Leadership),
        new(Statistics, "Statistik", Leadership, "/statistik?tab=finanzierung"),
        new(Trash, "Papierkorb", Leadership, "/papierkorb?tab=finanzierungen"),
    ]);

    public static AreaPages Food { get; } = new("/verpflegung", Mine,
    [
        new(Mine, "Meine Anforderungen", Requesters),
        new(Everyone, "Alle Anforderungen", Leadership),
        new(Catalog, "Katalog"),
        new(Limits, "Wochenlimits", Leadership),
        new(Statistics, "Statistik", Leadership, "/statistik?tab=verpflegung"),
        new(Trash, "Papierkorb", Leadership, "/papierkorb?tab=verpflegung"),
    ]);

    public static AreaPages Absences { get; } = new("/abmeldungen", Team,
    [
        new(Team, "Wer fehlt"),
        new(Mine, "Meine Abmeldungen"),
        new(Filed, "Zur Kenntnis", Leadership),
        new(Attendance, "Anwesenheit", Leadership),
        new(Trash, "Papierkorb", Leadership, "/papierkorb?tab=abmeldungen"),
    ]);

    public static AreaPages Accounts { get; } = new(AccountRows.Address, AccountRows.Active,
    [
        new(AccountRows.Active, "Im Dienst", Leadership),
        new(AccountRows.Blocked, "Gesperrt", Leadership),
        new(AccountRows.TeamLeads, "Teamleitung", Leadership),
        new(AccountRows.Partners, "Partner", Leadership),
        new(AccountRows.Dismissed, "Gekündigt", Leadership),
    ]);

    public static AreaPages Tickets { get; } = new("/tickets", TicketTabs.Waiting,
    [
        new(TicketTabs.Waiting, "Alles Laufende", TicketDesk),
        new(TicketTabs.Open, "Offen", TicketDesk),
        new(TicketTabs.Working, "In Bearbeitung", TicketDesk),
        new(TicketTabs.Citizen, "Wartet auf Bürger", TicketDesk),
        new(TicketTabs.Closed, "Geschlossen", TicketDesk),
        new(TicketTabs.Attached, "Beteiligt"),
    ]);

    public string Address { get; } = address;

    public IReadOnlyList<string> Tabs { get; } = pages.Select(p => p.Tab).ToList();

    /// <summary>The address of a page inside this area; the first one needs no value.</summary>
    public string Of(string tab) => tab == first ? Address : $"{Address}?tab={tab}";

    /// <summary>These areas belong to the house; a partner gets no page of them.</summary>
    public bool Offered(string tab, ClaimsPrincipal user) => Page(tab, user) is not null;

    /// <summary>The page of a <c>?tab=</c> value; unknown or forbidden ones give the first the viewer gets.</summary>
    public string Known(string? tab, ClaimsPrincipal user)
        => tab is not null && Page(tab, user) is { Elsewhere: null } ? tab
            : Page(first, user) is not null ? first
            : pages.First(p => p.Elsewhere is null && Allows(p, user)).Tab;

    /// <summary>Where a page of another area opens; null for the pages of this one.</summary>
    public string? Elsewhere(string? tab, ClaimsPrincipal user) => tab is null ? null : Page(tab, user)?.Elsewhere;

    /// <summary>The side list as this viewer gets it.</summary>
    public IReadOnlyList<SideLink> Links(string current, ClaimsPrincipal user)
        => user.IsPartner() ? []
            : pages.Where(p => Allows(p, user)).Select(p => new SideLink(p.Label, p.Elsewhere ?? Of(p.Tab), null, p.Tab == current, p.Tab)).ToList();

    private AreaPage? Page(string tab, ClaimsPrincipal user) => user.IsPartner() ? null : pages.FirstOrDefault(p => p.Tab == tab && Allows(p, user));

    private static bool Allows(AreaPage page, ClaimsPrincipal user) => page.Open is null || page.Open(user);
}
