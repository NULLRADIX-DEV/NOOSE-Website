using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt operation record and its editor on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class OperationRecordTests(E2EFixture fixture)
{
    private const string Loaded = "#inhalt [data-geladen='true']";
    private const string Current = "#register a[aria-current]";
    private const string Raid = "Zugriff Lagerhalle Elysian Island";

    private static readonly string[] Slugs =
    [
        "stammdaten", "einstufung", "zusatzfelder", "einsatztagebuch", "historie", "kommentare", "wiedervorlagen", "agents",
        "beziehungen", "beweisprotokolle", "quellen", "ki-kurzbrief",
    ];

    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    private async Task<(IPage Page, string Path)> OpenAsync(bool phone = false)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, $"/operationen?q={Uri.EscapeDataString(Raid)}");
        var row = page.Locator("#inhalt .zeilen a.zeile").Filter(new LocatorFilterOptions { HasText = Raid }).First;
        var path = await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        Assert.False(string.IsNullOrEmpty(path), $"{Raid}: keine Operation in den Demo-Daten");
        await RecordLinks.OpenAsync(page, path!);
        await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
        return (page, path!);
    }

    private static Task GoToAsync(IPage page, string address)
        => page.EvaluateAsync("address => window.Blazor.navigateTo(address)", address);

    // pictures for the comparison with the mockup
    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "operation");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }

    [E2EFact]
    public async Task The_overview_stands_in_the_template_order()
    {
        var (page, _) = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(Raid);
            var order = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('#inhalt h1, #inhalt .alias, #inhalt .kern, #inhalt .fakten, #inhalt .taten, #inhalt .kapitel[id]')]
                  .map(e => e.id || e.className || e.tagName.toLowerCase())
                """);
            Assert.Equal(
                [
                    "kapitel-ueberblick", "anker", "alias", "kern", "fakten", "taten", "kapitel-ablauf", "kapitel-beteiligte",
                    "kapitel-beweise", "kapitel-ergebnis",
                ],
                order);
            await Assertions.Expect(page.Locator("#inhalt .fakten dt"))
                .ToHaveTextAsync(new[] { "Status", "Beginn", "Ende", "Ort", "Leitung", "Freigabe", "Einstufung", "Geändert" });
            await Assertions.Expect(page.Locator("#kapitel-beweise")).ToContainTextAsync("Protokoll 1");
            await Assertions.Expect(page.Locator("#inhalt .kapitel .knopf")).ToHaveCountAsync(0);
            await KeepAsync(page, "ueberblick");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_side_list_leads_to_the_sections_and_back_returns()
    {
        var (page, path) = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator("#register h2"))
                .ToHaveTextAsync(new[] { "Einsatz", "Ablauf", "Beteiligte", "Beweise", "Akte" });
            await Assertions.Expect(page.Locator(Current)).ToContainTextAsync("Überblick");

            await page.Locator($"#register a[href='{path}?tab=agents']").ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync("Wer ist im Einsatz?",
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator(Current)).ToContainTextAsync("Überblick");

            await GoToAsync(page, $"{path}?tab=gibt-es-nicht");
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("stammdaten", "Worum geht es bei", "Lagerhalle, Elysian Island")]
    [InlineData("einstufung", "eingestuft?", "Verdachtsfall")]
    [InlineData("zusatzfelder", "Was gibt es noch zu Operation", "Noch kein Zusatzfeld ausgefüllt.")]
    [InlineData("einsatztagebuch", "Was wurde wann gemeldet?", "Kräfte in Bereitstellung")]
    [InlineData("historie", "Was ist der Reihe nach passiert?", "Zeige")]
    [InlineData("kommentare", "Was sollten Kollegen wissen?", "Kollegen")]
    [InlineData("wiedervorlagen", "Was steht noch an?", "steht")]
    [InlineData("agents", "Wer ist im Einsatz?", "Ermittlungsleitung")]
    [InlineData("beziehungen", "Um wen geht es?", "Los Santos Vagos")]
    [InlineData("beweisprotokolle", "Was wurde sichergestellt?", "HR-VAG2")]
    [InlineData("quellen", "Worauf stützt sich das?", "stützt")]
    [InlineData("ki-kurzbrief", "Die Operation in einer Minute", "FIBI")]
    public async Task A_section_asks_its_question_and_offers_no_writing(string slug, string question, string content)
    {
        var (page, path) = await OpenAsync();
        try
        {
            await GoToAsync(page, $"{path}?tab={slug}");

            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync(question,
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#inhalt .kapitel")).ToContainTextAsync(content,
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await KeepAsync(page, slug);
            await Assertions.Expect(page.Locator("#inhalt .kapitel .knopf")).ToHaveCountAsync(0);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_editor_pages_ask_their_question(bool phone)
    {
        var (page, path) = await OpenAsync(phone);
        try
        {
            foreach (var (address, question, name) in new[]
            {
                ($"{path}/bearbeiten", "Was hat sich geändert?", "bearbeiten"),
                ("/operationen/neu", "Wie heißt der Einsatz?", "neu"),
            })
            {
                await RecordLinks.OpenAsync(page, address);
                await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync(question,
                    new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
                await Assertions.Expect(page.Locator("#o-title")).ToHaveCountAsync(1);
                if (phone)
                {
                    await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
                }
                await KeepAsync(page, phone ? $"handy-{name}" : name);
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_phone_never_scrolls_sideways()
    {
        var (page, path) = await OpenAsync(phone: true);
        try
        {
            await KeepAsync(page, "handy-ueberblick");
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
            foreach (var slug in Slugs)
            {
                await GoToAsync(page, $"{path}?tab={slug}");
                await Assertions.Expect(page.Locator($"#register a[href='{path}?tab={slug}']"))
                    .ToHaveAttributeAsync("aria-current", "page", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
                await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveCountAsync(1, Counted);
                await KeepAsync(page, $"handy-{slug}");
                await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
