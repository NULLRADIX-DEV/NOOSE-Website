using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt investigation list and record on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class InvestigationPagesTests(E2EFixture fixture)
{
    private const string Name = "Überfall auf das Zolllager";

    private static readonly OrgPagesWalk Walk = new("/ermittlungen", Name, "Welche Ermittlung?", "Wie heißt die Ermittlung?",
        "ermittlung",
        [
            ("uebersicht", "Worum geht es?", "IR-9-2026-014"),
            ("tatvorwurf", "Was wird vorgeworfen?", "Schwerer Raub"),
            ("tathergang", "Was ist passiert?", "Zolllager"),
            ("anordnungen", "Was wurde angeordnet?", "Lagerhalle 4"),
            ("verknuepfungen", "Welche Akten hängen damit zusammen?", "Containerhafen"),
            ("beteiligte", "Wer darf was?", "Habicht"),
            ("personen", "Wer ist beteiligt?", "Rosa Delgado"),
            ("beweismittel", "Was ist sichergestellt?", "Torschloss"),
            ("vernehmungen", "Wer hat was gesagt?", "Rosa Delgado"),
            ("aufgaben", "Was ist noch zu tun?", "Funkzellendaten"),
            ("notizen", "Was sollten Kollegen wissen?", "Hafenverwaltung"),
            ("verlauf", "Was ist der Reihe nach passiert?", "Angelegt"),
        ])
    {
        Siblings = ["Ermittlungen", "Infiltrationen"],
        Topics = ["Zuletzt passiert", "Zu tun", "Tatvorwurf", "Personen", "Beweismittel", "Vernehmungen", "Eckdaten"],
        FirstFact = "Status",
        Groups = ["Akte", "Struktur", "Ermittlung", "Verlauf"],
        HoverRow = 0,
        Folder = "vorgang",
        Urgent = "Aufgabe",
    };

    private static readonly LocatorAssertionsToHaveAttributeOptions Marked = new() { Timeout = 15_000 };

    [E2EFact]
    public Task The_list_keeps_the_order() => Walk.ListAsync(fixture);

    [E2EFact]
    public Task The_record_leads_through_its_overview_and_sections() => Walk.RecordAsync(fixture);

    [E2EFact]
    public Task A_phone_never_scrolls_sideways() => Walk.PhoneAsync(fixture);

    [E2EFact]
    public async Task A_reference_marks_its_entry_and_folds_it_out()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, $"/ermittlungen?q={Uri.EscapeDataString(Name)}");
            var row = page.Locator("#inhalt .zeilen a.zeile").First;
            var path = await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            Assert.False(string.IsNullOrEmpty(path), $"{Name}: nicht in den Demo-Daten");

            await RecordLinks.OpenAsync(page, $"{path}?tab=vernehmungen");
            var entry = page.Locator("#inhalt li[id^='eintrag-']").Filter(new LocatorFilterOptions { HasText = "Rosa Delgado" }).First;
            var id = await entry.GetAttributeAsync("id", new LocatorGetAttributeOptions { Timeout = 15_000 });
            Assert.False(string.IsNullOrEmpty(id));
            var button = page.Locator($"#{id} > button.eintrag");
            await Assertions.Expect(button).ToHaveAttributeAsync("aria-expanded", "false", Marked);

            await RecordLinks.OpenAsync(page, $"{path}?tab=vernehmungen&eintrag={id!["eintrag-".Length..]}");
            await Assertions.Expect(button).ToHaveAttributeAsync("aria-current", "true", Marked);
            await Assertions.Expect(button).ToHaveAttributeAsync("aria-expanded", "true", Marked);
            await Assertions.Expect(page.Locator($"#{id}")).ToContainTextAsync("Wo standen Sie?",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator($"#{id} .wortwechsel")).ToHaveCountAsync(6, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
            await KeepAsync(page, "ermittlung-vernehmung");
            await page.Locator($"#{id} [data-sprung]").Nth(3).ClickAsync();
            await Assertions.Expect(page.Locator($"#{id} .wortwechsel").Nth(3)).ToBeInViewportAsync(new LocatorAssertionsToBeInViewportOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator($"#{id} [data-sprung]").Nth(3)).ToHaveAttributeAsync("aria-current", "true", Marked);
            await KeepAsync(page, "ermittlung-vernehmung-frage-4");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/ermittlungen/neu", "Du darfst an keiner Taskforce", "neu")]
    [InlineData("/ermittlungen/import", "Du darfst an keiner Taskforce", "einlesen")]
    public async Task A_reader_is_told_why_nothing_can_be_created(string address, string words, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator("#inhalt .lead")).ToContainTextAsync(words,
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await KeepAsync(page, $"ermittlung-{picture}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "vorgang");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
