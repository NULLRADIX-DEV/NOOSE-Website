using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>The sections behind the overview of one application; the slugs are the values of <c>?tab=</c>.</summary>
public static class ApplicationSections
{
    public const string ListAddress = "/bewerbungen";

    public const string Letter = "anschreiben";
    public const string Details = "angaben";
    public const string Check = "pruefung";
    public const string Test = "test";
    public const string Rating = "bewertung";
    public const string Messages = "nachrichten";
    public const string Decision = "entscheidung";
    public const string Sources = "quellen";
    public const string Links = "verknuepfungen";

    public static string Address(string id, string slug = "") => slug.Length == 0 ? $"{ListAddress}/{id}" : $"{ListAddress}/{id}?tab={slug}";

    /// <summary>The sections in the order of the side list; none for someone outside recruiting.</summary>
    /// <param name="kind">Null while the application still loads.</param>
    public static IReadOnlyList<SectionLink> For(ApplicationViewer viewer, string id, BewerbungKind? kind = null, string name = "der Bewerber")
    {
        if (!viewer.Staff)
        {
            return [];
        }
        var oral = kind == BewerbungKind.Muendlich;
        var all = new List<SectionLink>
        {
            Section(Letter, "Anschreiben", "Bewerbung", $"Was schreibt {name}?"),
            Section(Details, "Angaben", "Bewerbung", $"Wer ist {name}?"),
            Section(Check, "Sicherheitsüberprüfung", "Verfahren", $"Können wir {name} vertrauen?"),
            Section(Test, "Test", "Verfahren", "Was kam im Test heraus?"),
            Section(Rating, "Bewertung", "Verfahren", $"Wie wirkt {name} auf uns?"),
            Section(Messages, "Nachrichten", "Verfahren", "Was wurde besprochen?"),
            Section(Decision, "Entscheidung", "Verfahren", $"Nehmen wir {name}?"),
            Section(Sources, "Unterlagen", "Akte", "Worauf stützen wir uns?"),
            Section(Links, "Verknüpfungen", "Akte", "Womit hängt das zusammen?"),
        };
        // letter-free and without a test
        return oral ? all.Where(s => s.Slug is not (Letter or Test)).ToList() : all;

        SectionLink Section(string slug, string label, string group, string question) => new(slug, label, group, question, Address(id, slug));
    }
}
