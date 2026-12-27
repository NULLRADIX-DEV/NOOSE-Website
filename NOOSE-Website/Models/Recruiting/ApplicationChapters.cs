using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>Chapters and sections of one application.</summary>
public static class ApplicationChapters
{
    public const string Overview = "ueberblick";
    public const string Details = "angaben";
    public const string Check = "pruefung";
    public const string Test = "test";
    public const string Rating = "bewertung";
    public const string Messages = "nachrichten";
    public const string Decision = "entscheidung";

    public const int CheckNumber = 2;
    public const int TestNumber = 3;
    public const int MessagesNumber = 5;
    public const int DecisionNumber = 6;

    /// <summary>Sections with their own address under ?tab=.</summary>
    public const string Sources = "quellen";

    public const string Links = "verknuepfungen";

    private static readonly IReadOnlyList<(string Key, string Name)> All =
    [
        (Overview, "Überblick"), (Details, "Angaben"), (Check, "Prüfung"), (Test, "Test"), (Rating, "Bewertung"),
        (Messages, "Nachrichten"), (Decision, "Entscheidung"),
    ];

    /// <summary>The chapters in page order; none for someone outside recruiting.</summary>
    public static IReadOnlyList<(string Key, string Name)> For(ApplicationViewer viewer) => viewer.Staff ? All : [];

    /// <summary>The sections behind the chapters.</summary>
    public static IReadOnlyList<SectionLink> SectionsFor(ApplicationViewer viewer, string id) => viewer.Staff
        ?
        [
            new(Sources, "Unterlagen", "Akte", "Worauf stützen wir uns?", $"/bewerbungen/{id}?tab={Sources}"),
            new(Links, "Verknüpfungen", "Akte", "Womit hängt das zusammen?", $"/bewerbungen/{id}?tab={Links}"),
        ]
        : [];
}
