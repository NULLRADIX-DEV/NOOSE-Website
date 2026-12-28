using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Leads;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Analysis;

/// <summary>Sentences and drawings of the leads; only what the service returned.</summary>
public static class LeadViews
{
    /// <summary>Findings on one screen.</summary>
    public const int PageSize = 5;

    // the surest double
    private const double TopScore = 6;

    /// <summary>What the page says first.</summary>
    public static string Sentence(IReadOnlyList<LeadGroup> groups)
    {
        var parts = groups.Where(g => g.Leads.Count > 0).Select(g => Part(g.Kind, g.Leads.Count)).ToList();
        return parts.Count == 0 ? "Gerade gibt es keine neue Spur." : $"{NumberWords.Start(NumberWords.Join(parts))}.";
    }

    private static string Part(LeadKind kind, int count) => kind switch
    {
        LeadKind.LinkPrediction => NumberWords.Count(count, "ein Paar kennt sich vielleicht", "Paare kennen sich vielleicht"),
        LeadKind.NewConflict => NumberWords.Count(count, "ein Konflikt ist neu", "Konflikte sind neu"),
        LeadKind.StaleHighClassification => NumberWords.Count(count, "eine Einstufung ist veraltet", "Einstufungen sind veraltet"),
        _ => NumberWords.Count(count, "eine Akte gibt es vielleicht doppelt", "Akten gibt es vielleicht doppelt"),
    };

    public static string Name(LeadKind kind) => kind switch
    {
        LeadKind.LinkPrediction => "Verbindungen",
        LeadKind.NewConflict => "Konflikte",
        LeadKind.StaleHighClassification => "Veraltete Einstufungen",
        _ => "Dubletten",
    };

    /// <summary>The word between the two names.</summary>
    public static string Between(LeadKind kind) => kind == LeadKind.NewConflict ? "gegen" : "und";

    /// <summary>The name without its case number; two records that may be one keep it.</summary>
    public static string Short(Lead lead, string name)
        => lead.Kind != LeadKind.Duplicate && name.EndsWith(')') && name.LastIndexOf(" (", StringComparison.Ordinal) is > 0 and var at
            && name[at..].Contains('-') && !name[(at + 2)..].Contains(' ')
            ? name[..at]
            : name;

    /// <summary>Why this is a lead; the names already stand above.</summary>
    public static string Reason(Lead lead) => lead.Kind switch
    {
        LeadKind.LinkPrediction => $"{NumberWords.Start(NumberWords.Count(lead.Score, "ein gemeinsamer Kontakt", "gemeinsame Kontakte"))}, aber nicht verknüpft.",
        LeadKind.NewConflict => "Der Konflikt wurde gerade erst eingetragen.",
        LeadKind.StaleHighClassification => $"Hoch eingestuft, aber seit {NumberWords.Digits(lead.Score)} Tagen nicht angefasst.",
        _ => Plain(lead.Detail),
    };

    /// <summary>The service's own words for the short version below the drawing.</summary>
    public static PreviewView Preview(Lead lead) => new(Plain(lead.Detail), null, [("Art", Name(lead.Kind))]);

    public static Scene Draw(Lead lead) => lead.Kind switch
    {
        LeadKind.LinkPrediction => AnalysisScenes.LooseEnds(lead.Score),
        LeadKind.NewConflict => AnalysisScenes.Clash,
        LeadKind.StaleHighClassification => AnalysisScenes.Faded,
        _ => AnalysisScenes.Doubles(lead.Score / TopScore),
    };

    private static string Plain(string text)
        => text.Replace(" ⚔ ", " gegen ", StringComparison.Ordinal).Replace(" – ", ", ", StringComparison.Ordinal).Replace(" · ", ", ", StringComparison.Ordinal);
}
