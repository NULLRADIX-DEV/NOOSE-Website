using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt evidence room and warrants on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class FieldworkPagesTests(E2EFixture fixture)
{
    private const string Item = "Combat Pistol";
    private const string Warrant = "Wohnung Ricardo Mendez";
    private const string Rows = "#inhalt .zeilen a.zeile";

    // top edge of the tool bar at 900 px
    private const int FirstScreen = 848;

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };

    [E2EFact]
    public async Task The_room_has_a_page_for_the_stock_and_one_for_the_ledger()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/asservatenkammer?ansicht=liste");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was liegt in der Kammer?", Said);
            await Assertions.Expect(page.Locator("#register .seiten a span"))
                .ToHaveTextAsync(new[] { "Bestand", "Ein- und Auslagerungen" });
            await Assertions.Expect(page.Locator("#inhalt .liste-kopf ~ .stand")).ToContainTextAsync("Kasse", Holds);
            await Assertions.Expect(page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = Item }).First).ToBeVisibleAsync(Seen);
            await KeepAsync(page, "bestand");

            await page.Locator("#register .seiten a").Last.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was wurde bewegt?", Said);
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#inhalt .zeilen .trenner").First).ToBeVisibleAsync(Seen);
            await KeepAsync(page, "bewegungen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_item_fits_one_screen_and_leads_through_its_sections()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            var path = await FirstAsync(page, $"/asservatenkammer?ansicht=liste&q={Uri.EscapeDataString(Item)}");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(Item, Said);
            await Assertions.Expect(page.Locator("#inhalt .fakten dt").First).ToHaveTextAsync("Bestand", Said);
            await FitsAsync(page, "#inhalt #kapitel-ueberblick .fakten");
            await KeepAsync(page, "gegenstand");

            await SectionAsync(page, path, "eintraege", "Wohin ist es gegangen?", "eingelagert", "gegenstand-bewegungen");
            await SectionAsync(page, path, "kommentare", "Was sollten Kollegen wissen?", "Notizen", "gegenstand-notizen");
            await SectionAsync(page, path, "historie", "Was ist der Reihe nach passiert?", string.Empty, "gegenstand-zeitstrahl", content: false);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_entry_says_what_moved()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            var path = await FirstAsync(page, "/asservatenkammer?tab=eintraege");
            await Assertions.Expect(page.Locator("#inhalt .fakten dt").First).ToHaveTextAsync("Besitzer", Said);
            await FitsAsync(page, "#inhalt #kapitel-ueberblick .taten");
            await KeepAsync(page, "eintrag");

            await SectionAsync(page, path, "gegenstaende", "Was ist dabei?", "Stück", "eintrag-gegenstaende");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_item_editor_fits_one_screen()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/asservatenkammer/item/neu");
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync("Was für ein Gegenstand?", Said);
            await Assertions.Expect(page.Locator("#i-name")).Not.ToBeFocusedAsync();
            await FitsAsync(page, "#inhalt .kapitel .taten:last-child");
            await KeepAsync(page, "gegenstand-neu");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_warrants_show_the_waiting_ones_first()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/anordnungen");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was wartet auf eine Unterschrift?", Said);
            await Assertions.Expect(page.Locator("#inhalt .zeilen .trenner h2").First).ToHaveTextAsync("Wartet auf Unterschrift", Said);
            await KeepAsync(page, "anordnungen");

            await RecordLinks.OpenAsync(page, "/anordnungen/neu");
            await Assertions.Expect(page.Locator("#inhalt .lead")).ToContainTextAsync("Anordnungen beantragen nur", Holds);
            await KeepAsync(page, "anordnung-neu");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_warrant_leads_from_its_overview_to_the_paper()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            var path = await FirstAsync(page, $"/anordnungen?q={Uri.EscapeDataString(Warrant)}");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Durchsuchung", Said);
            await Assertions.Expect(page.Locator("#inhalt .fakten dt").First).ToHaveTextAsync("Status", Said);
            await FitsAsync(page, "#inhalt #kapitel-ueberblick .taten");
            await KeepAsync(page, "anordnung");

            await SectionAsync(page, path, "anordnung", "Was wurde angeordnet?", "Wohnung Ricardo Mendez", "anordnung-papier");
            await SectionAsync(page, path, "verlauf", "Was ist der Reihe nach passiert?", "Beantragt von", "anordnung-verlauf");
            await SectionAsync(page, path, "verknuepfungen", "Womit hängt sie zusammen?", string.Empty, "anordnung-verknuepfungen",
                content: false);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/asservatenkammer")]
    [InlineData("/asservatenkammer?tab=eintraege")]
    [InlineData("/anordnungen")]
    public async Task A_phone_never_scrolls_sideways(string list)
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, list);
            await NarrowAsync(page);
            await KeepAsync(page, $"handy-{Name(list)}");

            await FirstAsync(page, list);
            await NarrowAsync(page);
            await KeepAsync(page, $"handy-{Name(list)}-akte");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static string Name(string list) => list.Trim('/').Replace("?tab=", "-", StringComparison.Ordinal);

    private static Task NarrowAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null,
            new PageWaitForFunctionOptions { Timeout = 15_000 });

    // nothing of it lies below the first screen
    private static Task FitsAsync(IPage page, string selector)
        => page.WaitForFunctionAsync(
            "([selector, limit]) => { const e = document.querySelector(selector); return !!e && e.getBoundingClientRect().bottom + window.scrollY <= limit; }",
            new object[] { selector, FirstScreen }, new PageWaitForFunctionOptions { Timeout = 15_000 });

    private static async Task<string> FirstAsync(IPage page, string list)
    {
        await RecordLinks.OpenAsync(page, list);
        var path = await page.Locator(Rows).First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        Assert.False(string.IsNullOrEmpty(path), $"{list}: nichts in den Demo-Daten");
        await RecordLinks.OpenAsync(page, path!);
        await Assertions.Expect(page.Locator("#inhalt [data-geladen='true']"))
            .ToHaveCountAsync(1, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
        return path!;
    }

    private static async Task SectionAsync(IPage page, string path, string tab, string question, string words, string picture,
        bool content = true)
    {
        await RecordLinks.OpenAsync(page, $"{path}?tab={tab}");
        await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync(question, Holds);
        // a writer's button is not there for who only reads
        if (content)
        {
            await Assertions.Expect(page.Locator("#inhalt .kapitel")).ToContainTextAsync(words, Holds);
        }
        await KeepAsync(page, picture);
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "feld");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
