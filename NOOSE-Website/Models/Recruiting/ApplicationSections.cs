using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>The sections of one application, those to decide on below its head; the slugs are the values of <c>?tab=</c>.</summary>
public static class ApplicationSections
{
    public const string ListAddress = "/bewerbungen";

    public const string Letter = "anschreiben";
    public const string References = "referenzen";
    public const string Answers = "auskuenfte";
    public const string Details = "angaben";
    public const string Check = "pruefung";
    public const string Test = "test";
    public const string Rating = "bewertung";
    public const string Messages = "nachrichten";
    public const string Decision = "entscheidung";
    public const string Ban = "sperre";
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
            Section(Letter, "Anschreiben", Whole, $"Was schreibt {name}?", Whole),
            Section(References, "Referenzen", Whole, $"Wer kennt {name}?", Whole),
            Section(Answers, "Eigene Auskünfte", Whole, $"Was gibt {name} selbst an?", Whole),
            Section(Test, "Test", Whole, "Was kam im Test heraus?", Whole),
            Section(Decision, "Entscheidung", Whole, $"Nehmen wir {name}?", Whole),
            Section(Ban, "Bewerbungssperre", Whole, $"Darf sich {name} wieder bewerben?", Whole),
            Section(Check, "Sicherheitsüberprüfung", "Dazu", $"Können wir {name} vertrauen?"),
            Section(Details, "Angaben", "Dazu", $"Wer ist {name}?"),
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
