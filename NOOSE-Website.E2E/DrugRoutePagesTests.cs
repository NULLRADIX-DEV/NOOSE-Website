using System.Text.RegularExpressions;
using Microsoft.Playwright;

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
        FirstFact = "Kategorie",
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

    [E2EFact]
    public async Task The_list_stands_under_its_categories_and_shows_one_of_them()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/drogenrouten");
            await Assertions.Expect(page.Locator("#inhalt .trenner h2")).ToHaveTextAsync(
                new[] { new Regex("Drogen"), new Regex("Schwarzgeld"), new Regex("Ohne Kategorie") }, new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            await KeepAsync(page, "route-kategorien");

            await page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "Schwarzgeld" }).ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.Contains("kategorie=", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt .zeilen a.zeile")).ToHaveCountAsync(1, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
            await KeepAsync(page, "route-eine-kategorie");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_settings_name_the_categories_and_a_reader_changes_nothing(bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/einstellungen?tab=routen-kategorien");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wofür gibt es Routen?",
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#inhalt .eintrag .t")).ToHaveTextAsync(new[] { "Drogen", "Schwarzgeld", "Waffen" },
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#inhalt .knopf")).ToHaveCountAsync(0);
            if (phone)
            {
                await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, new PageWaitForFunctionOptions { Timeout = 15_000 });
            }
            await KeepAsync(page, phone ? "handy-route-einstellungen" : "route-einstellungen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "vorgang");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
