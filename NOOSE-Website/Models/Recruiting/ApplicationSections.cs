using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>The sections of one application, most of them below its head; the slugs are the values of <c>?tab=</c>.</summary>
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

    private const string Whole = "Bewerbung";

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
            Section(Details, "Angaben", Whole, $"Wer ist {name}?", Whole),
            Section(Letter, "Anschreiben", Whole, $"Was schreibt {name}?", Whole),
            Section(Check, "Sicherheitsüberprüfung", Whole, $"Können wir {name} vertrauen?", Whole),
            Section(Test, "Test", Whole, "Was kam im Test heraus?", Whole),
            Section(Decision, "Entscheidung", Whole, $"Nehmen wir {name}?", Whole),
            // a talk fills its page
            Section(Messages, "Nachrichten", "Dazu", "Was wurde besprochen?"),
            Section(Rating, "Bewertung", "Dazu", $"Wie wirkt {name} auf uns?"),
            Section(Sources, "Unterlagen", "Dazu", "Worauf stützen wir uns?"),
            Section(Links, "Verknüpfungen", "Dazu", "Womit hängt das zusammen?"),
        };
        return oral ? all.Where(s => s.Slug is not (Letter or Test)).ToList() : all;

        SectionLink Section(string slug, string label, string group, string question, string? page = null)
            => new(slug, label, group, question, Address(id, slug)) { Page = page };
    }
}
