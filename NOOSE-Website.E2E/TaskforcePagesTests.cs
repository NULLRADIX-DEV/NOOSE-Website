using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt taskforce list, record, chat and editor on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class TaskforcePagesTests(E2EFixture fixture)
{
    private const string Name = "Taskforce Hafen";

    private static readonly OrgPagesWalk Walk = new("/taskforces", Name, "Welche Taskforce?", "Wie heißt die Taskforce?",
        "taskforce",
        [
            ("stammdaten", "Wozu gibt es sie?", "Waffenschmuggel"),
            ("zusatzfelder", "Was gibt es noch dazu?", "dazu"),
            ("agents", "Wer gehört dazu?", "Habicht"),
            ("ermittlungen", "Woran wird ermittelt?", "Überfall auf das Zolllager"),
            ("beziehungen", "Um wen geht es?", "Ricardo Mendez"),
            ("chat", "Was wird besprochen?", "Lagebesprechung"),
            ("quellen", "Worauf stützt sich das?", "Schichtplan Terminal Nord"),
            ("historie", "Was ist der Reihe nach passiert?", "Zeige"),
            ("kommentare", "Was sollten Kollegen wissen?", "Schichten"),
            ("wiedervorlagen", "Was steht noch an?", "Zwischenstand"),
            ("ki-kurzbrief", "Die Taskforce in einer Minute", "FIBI"),
        ])
    {
        Siblings = null,
        Topics = ["Zuletzt passiert", "Zu tun", "Ermittlungen", "Beziehungen", "Agenten", "Eckdaten"],
        FirstFact = "Status",
        Groups = ["Akte", "Struktur", "Kommunikation", "Anhänge", "Verlauf"],
        Folder = "vorgang",
        Urgent = "Zwischenstand",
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

    [E2ETheory]
    [InlineData(1440, 500)]
    [InlineData(375, 560)]
    public async Task The_chat_opens_at_its_newest_message(int width, int height)
    {
        var page = width < 600 ? await fixture.NewPhonePageAsync(width, height) : await fixture.NewPageAsync(width, height);
        try
        {
            await RecordLinks.OpenAsync(page, $"/taskforces?q={Uri.EscapeDataString(Name)}");
            var path = await page.Locator("#inhalt .zeilen a.zeile").First
                .GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            Assert.False(string.IsNullOrEmpty(path), $"{Name}: nicht in den Demo-Daten");

            await RecordLinks.OpenAsync(page, $"{path}?tab=chat");
            var newest = page.Locator("#inhalt .eintraege .eintrag").Last;
            await Assertions.Expect(newest).ToContainTextAsync("Observation um drei Tage",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await Assertions.Expect(newest).ToBeInViewportAsync(new LocatorAssertionsToBeInViewportOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
