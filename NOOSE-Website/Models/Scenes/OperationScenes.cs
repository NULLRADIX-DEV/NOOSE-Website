using System.Globalization;
using System.Text;

namespace NOOSE_Website.Models.Scenes;

/// <summary>The figure an operation type draws; types are free text, so word stems decide.</summary>
public static class OperationScenes
{
    private const string Other = "lupe";

    // the first figure with a stem in the type wins
    private static readonly (string Figure, string[] Stems)[] Figures =
    [
        ("tuer", Folded("Razzia", "Durchsuchung", "Zugriff", "Festnahme", "Stürmung")),
        ("schild", Folded("Geisel", "Schutz", "Personenschutz", "Bewachung", "Sicherung")),
        ("maske", Folded("Infiltration", "Undercover", "verdeckt", "Einschleusung")),
        ("auge", Folded("Observation", "Überwachung", "Aufklärung", "Beschattung")),
        ("wagen", Folded("Verfolgung", "Transport", "Konvoi", "Fahndung", "Kontrolle")),
    ];

    public static Scene For(string? type)
    {
        var text = Fold(type ?? string.Empty);
        foreach (var (figure, stems) in Figures)
        {
            if (stems.Any(s => text.Contains(s, StringComparison.Ordinal)))
            {
                return Scenes.Figure(figure);
            }
        }
        return Scenes.Figure(Other);
    }

    private static string[] Folded(params string[] stems) => stems.Select(Fold).ToArray();

    // lower case; "ü", "ue" and "u" read the same
    private static string Fold(string text)
    {
        var letters = new StringBuilder(text.Length);
        foreach (var c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (char.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                letters.Append(c);
            }
        }
        return letters.ToString().Replace("ae", "a").Replace("oe", "o").Replace("ue", "u");
    }
}
