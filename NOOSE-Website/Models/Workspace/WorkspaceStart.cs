using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Models.Workspace;

/// <summary>The start of the workspace: what waits, the pressing first; what is done is only named.</summary>
public static class WorkspaceStart
{
    /// <summary>Sections with open items; the order of the workspace inside both halves.</summary>
    public static IReadOnlyList<AdministrationOverviewCard> Waiting(IReadOnlyList<AdministrationOverviewCard> cards)
        => cards.Where(c => c.Open > 0).OrderByDescending(c => c.Urgent > 0).ToList();

    public static IReadOnlyList<AdministrationOverviewCard> Done(IReadOnlyList<AdministrationOverviewCard> cards)
        => cards.Where(c => c.Open == 0).ToList();

    public static string Sentence(IReadOnlyList<AdministrationOverviewCard> cards)
    {
        var (open, urgent) = (cards.Sum(c => c.Open), cards.Sum(c => c.Urgent));
        if (open == 0)
        {
            return "Nichts. Alles ist erledigt.";
        }
        var waiting = open == 1 ? "Eine Sache wartet" : $"{NumberWords.Start(NumberWords.Of(open))} Sachen warten";
        return urgent == 0 ? $"{waiting}, nichts davon drängt."
            : open == 1 ? $"{waiting}, und sie drängt."
            : $"{waiting}, {(urgent == 1 ? "eine davon drängt" : $"{NumberWords.Of(urgent)} davon drängen")}.";
    }

    /// <summary>One line per section: how many, which section, what about them.</summary>
    public static IReadOnlyList<EntryView> Entries(IReadOnlyList<AdministrationOverviewCard> waiting)
        => waiting.Select((c, i) => new EntryView(c.Title, NumberWords.Digits(c.Open), Note(c), Href: AdministrationSections.Route(c.Slug),
                Urgent: c.Urgent > 0, Scene: WorkspaceScenes.Pigeonholes(waiting.Select(w => w.Open).ToList(), i)))
            .ToList();

    // the service parts its words with a dot
    private static string? Note(AdministrationOverviewCard card) => card.Note?.Replace(" · ", ", ", StringComparison.Ordinal);
}
