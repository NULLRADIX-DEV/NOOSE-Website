namespace NOOSE_Website.E2E;

/// <summary>The rebuilt drug route list, record and editor on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class DrugRoutePagesTests(E2EFixture fixture)
{
    private const string Name = "Rancho-Route";

    private static readonly OrgPagesWalk Walk = new("/drogenrouten", Name, "Welche Route?", "Wie heißt die Route?",
        "route",
        [
            ("uebersicht", "Was ist Rancho-Route?", "Kokain"),
            ("einstufung", "Wie ist die Route eingestuft?", "eingestuft"),
            ("stationen", "Welchen Weg nimmt die Ware?", "Steg in Paleto Bay"),
            ("aktivitaet", "Was ist auf der Route los?", "Sichtungen"),
            ("personen", "Wer gehört dazu?", "Hector Rodriguez"),
            ("verknuepfungen", "Womit hängt die Route zusammen?", "Waffenschmuggel"),
            ("historie", "Was ist der Reihe nach passiert?", "Zeige"),
            ("kommentare", "Was sollten Kollegen wissen?", "Steg"),
        ])
    {
        Siblings = null,
        Topics = ["Zuletzt passiert", "Zu tun", "Weg", "Sichtungen", "Umfeld", "Eckdaten"],
        FirstFact = "Ware",
        Groups = ["Akte", "Route", "Struktur", "Verlauf"],
        HoverRow = 0,
        Folder = "vorgang",
        Urgent = "Aufgabe",
    };

    [E2EFact]
    public Task The_list_keeps_the_order() => Walk.ListAsync(fixture);

    [E2EFact]
    public Task The_record_leads_through_its_overview_and_sections() => Walk.RecordAsync(fixture);

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_editor_pages_ask_their_question(bool phone) => Walk.EditorAsync(fixture, phone);

    [E2EFact]
    public Task A_phone_never_scrolls_sideways() => Walk.PhoneAsync(fixture);
}
