namespace NOOSE_Website.E2E;

/// <summary>The rebuilt party list, record and editor on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class PartyPagesTests(E2EFixture fixture)
{
    private const string Name = "Liste Vinewood Zukunft";

    private static readonly OrgPagesWalk Walk = new("/parteien", Name, "Welche Partei?", "Wie heißt die Partei?",
        "partei",
        [
            ("stammdaten", "Was ist", "Stand der Akte"),
            ("einstufung", "eingestuft?", "Verdachtsfall"),
            ("zusatzfelder", "Was gibt es noch zu", "Noch kein Zusatzfeld ausgefüllt."),
            ("mitglieder", "Wer gehört dazu?", "Solomon Richards"),
            ("agents", "Wer kümmert sich darum?", "Ermittlungsleitung"),
            ("beziehungen", "Mit wem im Streit", "Syndikat"),
            ("doks", "Was wurde gesagt?", "Spendenabend"),
            ("fotos", "Wie sieht", "Fotos"),
            ("quellen", "Worauf stützt sich das?", "Spendenliste"),
            ("historie", "Was ist der Reihe nach passiert?", "Zeige"),
            ("kommentare", "Was sollten Kollegen wissen?", "Nachtclub"),
            ("wiedervorlagen", "Was steht noch an?", "steht"),
            ("ki-kurzbrief", "Die Partei in einer Minute", "FIBI"),
        ]);

    [E2EFact]
    public Task The_list_names_its_sibling_pages_and_keeps_the_preset() => Walk.ListAsync(fixture);

    [E2EFact]
    public Task The_record_leads_through_its_overview_and_sections() => Walk.RecordAsync(fixture);

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_editor_pages_ask_their_question(bool phone) => Walk.EditorAsync(fixture, phone);

    [E2EFact]
    public Task A_phone_never_scrolls_sideways() => Walk.PhoneAsync(fixture);
}
