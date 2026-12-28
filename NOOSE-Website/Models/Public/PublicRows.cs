using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Models.Public;

/// <summary>Published snapshots as the rows and sentences of the public pages; nothing here reads a record.</summary>
public static class PublicRows
{
    // most warnings the start page names before it points at the list
    private const int WarningPreview = 2;

    /// <summary>The day in the visitor's words.</summary>
    public static string Day(DateTime utc) => utc.ToLocalTime().ToString("dd.MM.yyyy");

    /// <summary>One number, prefixed when it is a ceiling.</summary>
    public static string Bounty(PublicBounty bounty) => $"{(bounty.IsCap ? "bis " : string.Empty)}{bounty.Total:N0}\u00a0$";

    /// <summary>A notice in a list; it leads to its own page.</summary>
    public static EntryView Notice(PublicWantedCard card, PublicBounty? bounty)
        => new(card.DisplayName, bounty is null ? null : Bounty(bounty), Sub(card), Hints(card.Hints),
            $"/gesucht/{card.CaseNumber}", Scene: PublicScenes.Notice(card.Kind, card.CaseNumber, card.DisplayName, card.HasPhoto));

    /// <summary>A closed notice; it has no page any more, so it leads nowhere.</summary>
    public static EntryView Closed(PublicWantedArchiveCard card)
        => new(card.DisplayName, Day(card.CapturedAt), $"{ClosedWord(card.Kind)}, {card.CaseNumber}",
            Scene: PublicScenes.Notice(card.Kind, card.CaseNumber, card.DisplayName, card.HasPhoto));

    /// <summary>A vehicle is not caught, it is seized.</summary>
    public static string ClosedWord(PublicWantedKind kind) => WantedKinds.IsItem(kind) ? "Sichergestellt" : "Gefasst";

    /// <summary>A press release in a list.</summary>
    public static EntryView Release(PublicPressCard card)
        => new(card.Title, card.PublishedAt is { } at ? Day(at) : null, card.Teaser, Href: $"/presse/{card.CaseNumber}",
            Scene: PublicScenes.Page("Pressemitteilung", card.Title, card.CaseNumber, card.Teaser, $"/presse/{card.CaseNumber}"));

    /// <summary>A monthly report in a list; the sheet beside it shows how it begins.</summary>
    public static EntryView Report(PublicReportCard card, string? html)
    {
        var href = $"/berichte/{ReportPeriod.Format(card.Year, card.Month)}";
        var period = ReportPeriod.Label(card.Year, card.Month);
        return new(card.Title, period, card.PublishedAt is { } at ? $"Veröffentlicht am {Day(at)}" : null, Href: href,
            Scene: PublicScenes.Page("Lagebericht", card.Title, period, html, href));
    }

    /// <summary>The warnings of a notice as one line, or null.</summary>
    public static string? Hints(IReadOnlyList<PublicWantedHint> hints)
        => hints.Count == 0 ? null : string.Join(", ", hints.Select(h => h.Label));

    /// <summary>What a visitor has to know first: the situation, marked above its lowest level, then the newest warnings.</summary>
    public static IReadOnlyList<UrgentView> Urgent(PublicSituationState? situation, IReadOnlyList<PublicWarningCard> warnings)
    {
        var found = new List<UrgentView>();
        if (situation is not null)
        {
            found.Add(new($"Gefahrenlage: {PublicSituationLevelDisplay.Name(situation.Level)}",
                situation.Since is { } since ? $"Seit dem {Day(since)}" : "Die Einschätzung des FIB", "/lage",
                situation.Level != PublicSituationLevel.Niedrig));
        }
        found.AddRange(warnings.Take(WarningPreview).Select(w =>
            new UrgentView(w.Title, w.ValidUntil is { } until ? $"Warnung bis zum {Day(until)}" : "Warnung", "/warnungen", true)));
        if (warnings.Count > WarningPreview)
        {
            found.Add(new($"Alle {warnings.Count} Warnungen", "Aktuell gültig", "/warnungen", false));
        }
        return found;
    }

    private static string Sub(PublicWantedCard card)
    {
        var parts = new List<string> { PublicWantedKindDisplay.Name(card.Kind) };
        if (card.HazardLevel != HazardLevel.No)
        {
            parts.Add($"Gefahr {HazardLevelLogic.Name(card.HazardLevel).ToLowerInvariant()}");
        }
        if (!string.IsNullOrWhiteSpace(card.AliasText))
        {
            parts.Add($"{(WantedKinds.IsItem(card.Kind) ? "auch" : "alias")} {card.AliasText}");
        }
        return string.Join(", ", parts);
    }
}
