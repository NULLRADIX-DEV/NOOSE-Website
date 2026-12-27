using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt faction list, record and editor on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class FactionPagesTests(E2EFixture fixture)
{
    private const string Route = "/fraktionen";
    private const string Rows = "#inhalt .zeilen a.zeile";
    private const string Loaded = "#inhalt [data-geladen='true']";
    private const string Current = "#register a[aria-current]";
    private const string Gang = "Los Santos Vagos";

    private static readonly string[] Slugs =
    [
        "stammdaten", "einstufung", "gefaehrdung", "zusatzfelder", "oeffentlich", "mitglieder", "agents", "bestaende",
        "beziehungen", "doks", "aktivitaeten", "informanten", "entfuehrungen", "asservate-mitglieder", "fotos", "quellen",
        "historie", "kommentare", "wiedervorlagen", "ki-kurzbrief",
    ];

    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    private async Task<IPage> ListAsync(string route, bool phone = false)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, route);
        await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
        return page;
    }

    private async Task<(IPage Page, string Path)> OpenAsync(bool phone = false)
    {
        var page = await ListAsync($"{Route}?q={Uri.EscapeDataString(Gang)}", phone);
        var row = page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = Gang }).First;
        var path = await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        Assert.False(string.IsNullOrEmpty(path), $"{Gang}: keine Fraktion in den Demo-Daten");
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
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "organisation");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }

    [E2EFact]
    public async Task The_list_names_its_sibling_pages_above_the_filters()
    {
        var page = await ListAsync(Route);
        try
        {
            await Assertions.Expect(page.Locator("#register .seiten a span"))
                .ToHaveTextAsync(new[] { "Fraktionen", "Personengruppen", "Parteien" });
            await Assertions.Expect(page.Locator("#register .wahl h2")).ToHaveTextAsync(new[] { "Zeigen", "Ordnen" });
            await Assertions.Expect(page.Locator("#inhalt .knopf")).ToHaveCountAsync(0);
            await page.Locator(Rows).Nth(1).HoverAsync();
            await Assertions.Expect(page.Locator(Rows).Nth(1)).ToHaveClassAsync(new Regex("aktiv"));
            await KeepAsync(page, "fraktionen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_preset_has_its_address_and_survives_going_back()
    {
        var page = await ListAsync(Route);
        try
        {
            var preset = page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "Nur Badfraks" });
            await preset.ClickAsync();
            await page.WaitForURLAsync(u => u.Contains("badfrak=1"), new PageWaitForURLOptions { Timeout = 15_000 });

            await page.Locator(Rows).First.ClickAsync();
            await page.WaitForURLAsync(u => new Uri(u).AbsolutePath != Route, new PageWaitForURLOptions { Timeout = 15_000 });
            await page.GoBackAsync();

            await Assertions.Expect(preset).ToHaveAttributeAsync("aria-pressed", "true",
                new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_overview_stands_in_the_template_order()
    {
        var (page, _) = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(Gang);
            var order = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('#inhalt h1, #inhalt .alias, #inhalt .kern, #inhalt .fakten, #inhalt .taten, #inhalt .kapitel[id]')]
                  .map(e => e.id || e.className || e.tagName.toLowerCase())
                """);
            Assert.Equal(
                [
                    "kapitel-ueberblick", "anker", "alias", "kern", "fakten", "taten", "kapitel-mitglieder", "kapitel-beziehungen",
                    "kapitel-unterlagen", "kapitel-verlauf", "kapitel-profil",
                ],
                order);
            await Assertions.Expect(page.Locator("#inhalt .fakten dt").First).ToHaveTextAsync("Gefährdung");
            await Assertions.Expect(page.Locator("#kapitel-mitglieder")).ToContainTextAsync("Carlos Rodriguez");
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
                .ToHaveTextAsync(new[] { "Akte", "Struktur", "Ermittlung", "Anhänge", "Verlauf", "Analyse" });
            await page.Locator($"#register a[href='{path}?tab=mitglieder']").ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync("Wer gehört dazu?",
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });

            await page.Locator("#mitglied-suche").FillAsync("Hector");
            await Assertions.Expect(page.Locator("#inhalt .eintrag")).ToHaveCountAsync(1, Counted);

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator(Current)).ToContainTextAsync("Überblick");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("stammdaten", "Was ist", "Stand der Akte")]
    [InlineData("einstufung", "eingestuft?", "Verdachtsfall")]
    [InlineData("gefaehrdung", "Wie gefährlich ist", "von 100")]
    [InlineData("zusatzfelder", "Was gibt es noch zu", "FIB")]
    [InlineData("oeffentlich", "Was weiß die Öffentlichkeit?", "Snapshot")]
    [InlineData("mitglieder", "Wer gehört dazu?", "Carlos Rodriguez")]
    [InlineData("agents", "Wer kümmert sich darum?", "Ermittlungsleitung")]
    [InlineData("bestaende", "Was haben sie?", "Combat Pistol")]
    [InlineData("beziehungen", "Mit wem im Streit", "Ballas")]
    [InlineData("doks", "Was wurde gesagt?", "Verhör")]
    [InlineData("aktivitaeten", "Wann waren wir da?", "Razzia")]
    [InlineData("informanten", "Wer redet mit uns?", "Informanten-Akte")]
    [InlineData("entfuehrungen", "Wen haben sie mitgenommen?", "Entführung")]
    [InlineData("asservate-mitglieder", "Was wurde den Mitgliedern abgenommen?", "Mitgliedern")]
    [InlineData("fotos", "Wie sieht", "Fotos")]
    [InlineData("quellen", "Worauf stützt sich das?", "stützt")]
    [InlineData("historie", "Was ist der Reihe nach passiert?", "Zeige")]
    [InlineData("kommentare", "Was sollten Kollegen wissen?", "Kollegen")]
    [InlineData("wiedervorlagen", "Was steht noch an?", "steht")]
    [InlineData("ki-kurzbrief", "Die Fraktion in einer Minute", "FIBI")]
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
                ($"{Route}/neu", "Wie heißt die Fraktion?", "neu"),
            })
            {
                await RecordLinks.OpenAsync(page, address);
                await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync(question,
                    new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
                await Assertions.Expect(page.Locator("#f-name")).ToHaveCountAsync(1);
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
            await RecordLinks.OpenAsync(page, Route);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
            await KeepAsync(page, "handy-fraktionen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
