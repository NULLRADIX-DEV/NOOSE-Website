using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Models.Own;

/// <summary>What decides which parts of the own profile exist.</summary>
/// <param name="Requests">There are requests of one's own.</param>
/// <param name="Listed">The public list of staff may name this account.</param>
/// <param name="Counted">The account counts in the usage statistics.</param>
public sealed record ProfileViewer(bool Partner, bool Requests, bool Calendar, bool Listed, bool Counted)
{
    public static ProfileViewer Of(ClaimsPrincipal user, bool requests)
        => new(user.IsPartner(), requests, CalendarFeedRules.MayHold(user), !user.IsPartner() && !user.IsTeamLead(), UsageRules.IsCounted(user));
}

/// <summary>The parts of the own profile: who gets them, their addresses and their questions.</summary>
public static class ProfileSections
{
    public const string Address = "/profil";

    public const string Master = "stammdaten";
    public const string Work = "leistung";
    public const string Requests = "antraege";
    public const string Notices = "benachrichtigungen";
    public const string Snippets = "textbausteine";
    public const string Calendar = "kalender";
    public const string Phone = "handy-app";
    public const string Roster = "mitarbeiterliste";
    public const string Usage = "nutzung";

    private const string Me = "Ich";
    private const string Settings = "Einstellungen";

    private static readonly SectionDefinition<ProfileViewer>[] All =
    [
        new(Master, "Stammdaten", Me, _ => true, v => v.Partner ? "Wer sind Sie?" : "Wer bist du?"),
        new(Work, "Leistung und Ehrungen", Me, v => !v.Partner, _ => "Was hast du geschafft?"),
        new(Requests, "Hochstufungen", Me, v => v.Requests, v => v.Partner ? "Was wurde aus Ihren Anträgen?" : "Was wurde aus deinen Anträgen?"),
        new(Notices, "Benachrichtigungen", Settings, _ => true, v => v.Partner ? "Was soll Sie erreichen?" : "Was soll dich erreichen?"),
        new(Snippets, "Textbausteine", Settings, _ => true, v => v.Partner ? "Was schreiben Sie immer wieder?" : "Was schreibst du immer wieder?"),
        new(Calendar, "Kalender-Abo", Settings, v => v.Calendar, _ => "Soll dein Kalender aufs Handy?"),
        new(Phone, "Handy-App", Settings, _ => true, _ => "Das FIB in der Hosentasche?"),
        new(Roster, "Mitarbeiterliste", Settings, v => v.Listed, _ => "Dürfen Bürger dich sehen?"),
        new(Usage, "Meine Nutzung", Settings, v => v.Counted, _ => "Dürfen wir mitzählen?"),
    ];

    /// <summary>Every slug, whoever gets it.</summary>
    public static IReadOnlyList<string> Slugs { get; } = All.Select(s => s.Slug).ToList();

    public static string Of(string slug) => slug == Master ? Address : $"{Address}?tab={slug}";

    public static IReadOnlyList<SectionLink> For(ProfileViewer viewer)
        => All.Where(s => s.Visible(viewer)).Select(s => new SectionLink(s.Slug, s.Name, s.Group, s.Question(viewer), Of(s.Slug))).ToList();

    /// <summary>The open part; the old anchor of the notifications still counts, anything unknown gives the first one.</summary>
    /// <param name="address">The whole address, for its anchor.</param>
    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab, string? address)
    {
        var wanted = tab ?? (address?.EndsWith($"#{Notices}", StringComparison.Ordinal) == true ? Notices : null);
        return links.FirstOrDefault(l => l.Slug == wanted) ?? links[0];
    }
}
