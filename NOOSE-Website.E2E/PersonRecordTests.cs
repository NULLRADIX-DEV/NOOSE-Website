using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt person record on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class PersonRecordTests(E2EFixture fixture)
{
    private const string Loaded = "#inhalt [data-geladen='true']";
    private const string Name = "#inhalt h1";
    private const string Current = "#register a[aria-current]";

    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    // the values of ?tab= the record has had before the rebuild
    private static readonly string[] OldSlugs =
    [
        "steckbrief", "doks", "ueberwachung", "entfuehrungen", "asservate", "oeffentlich", "sachfahndung", "hinweisgeber",
        "anordnungen", "ermittlungen", "einstufung", "gefaehrdung", "fotos", "quellen", "wiedervorlagen",
        "verknuepfungen", "zugehoerigkeit", "kommentare", "zusatzfelder", "historie", "ki-kurzbrief",
    ];

    private static async Task<string> FindAsync(IPage page, string name)
    {
        await RecordLinks.OpenAsync(page, $"/personen?q={Uri.EscapeDataString(name)}");
        var row = page.Locator("#inhalt .zeilen a.zeile").Filter(new LocatorFilterOptions { HasText = name }).First;
        var path = await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        Assert.False(string.IsNullOrEmpty(path), $"{name}: keine Akte in den Demo-Daten");
        return path!;
    }

    private async Task<(IPage Page, string Path)> OpenAsync(bool phone = false, string name = "Vinnie Moretti")
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        var path = await FindAsync(page, name);
        await RecordLinks.OpenAsync(page, path);
        await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
        return (page, path);
    }

    private static Task GoToAsync(IPage page, string address)
        => page.EvaluateAsync("address => window.Blazor.navigateTo(address)", address);

    [E2EFact]
    public async Task The_overview_stands_in_the_template_order()
    {
        var (page, _) = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator(Name)).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator(Name)).ToContainTextAsync("Vinnie Moretti");

            var order = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('#inhalt h1, #inhalt .alias, #inhalt .kern, #inhalt .fakten, #inhalt .taten, #inhalt .kapitel[id]')]
                  .map(e => e.id || e.className || e.tagName.toLowerCase())
                """);
            Assert.Equal(
                [
                    "kapitel-ueberblick", "anker", "alias", "kern", "fakten", "taten", "kapitel-steckbrief", "kapitel-gefahr",
                    "kapitel-umfeld", "kapitel-orte", "kapitel-verlauf", "kapitel-unterlagen",
                ],
                order);
            Assert.InRange(await page.Locator("#inhalt .fakten > div").CountAsync(), 1, 6);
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
            await Assertions.Expect(page.Locator("#register h2")).ToHaveTextAsync(
                new[] { "Steckbrief", "Gefahr", "Umfeld", "Orte", "Verlauf", "Unterlagen" });
            await Assertions.Expect(page.Locator(Current)).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator(Current)).ToContainTextAsync("Überblick");

            await page.Locator($"#register a[href='{path}?tab=fotos']").ClickAsync();
            await page.WaitForURLAsync(u => u.Contains("tab=fotos", StringComparison.Ordinal),
                new PageWaitForURLOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync("Welche Bilder gibt es von Vinnie?");
            await Assertions.Expect(page.Locator(Current)).ToContainTextAsync("Fotos");

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator(Current)).ToContainTextAsync("Überblick");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_section_opens_at_its_beginning()
    {
        var (page, path) = await OpenAsync();
        try
        {
            await page.EvaluateAsync("() => window.scrollTo({ top: 1500, behavior: 'instant' })");
            await page.WaitForFunctionAsync("() => window.scrollY > 400", null, Wait);

            await page.Locator($"#register a[href='{path}?tab=fotos']").ClickAsync();

            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveCountAsync(1, Counted);
            await page.WaitForFunctionAsync(
                "() => window.scrollY < 5 && document.querySelector('#inhalt h1').getBoundingClientRect().top >= 0", null, Wait);

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            await page.WaitForFunctionAsync("() => window.scrollY < 5", null, Wait);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Record_to_record_navigation_shows_the_new_person_and_picture()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            var first = await FindAsync(page, "Carlos Rodriguez");
            var second = await FindAsync(page, "Vinnie Moretti");
            await RecordLinks.OpenAsync(page, first);
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            var picture = await page.Locator("#kapitel-ueberblick").GetAttributeAsync("data-szene");

            await GoToAsync(page, second);

            await Assertions.Expect(page.Locator(Name)).ToContainTextAsync("Vinnie Moretti",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            Assert.NotEqual(picture, await page.Locator("#kapitel-ueberblick").GetAttributeAsync("data-szene"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // the demo account may not upload, so the page gets a photo of its own
    [E2EFact]
    public async Task A_photo_opens_full_screen()
    {
        var (page, _) = await OpenAsync();
        try
        {
            await page.EvaluateAsync("""
                () => {
                  const photo = document.createElement('button');
                  photo.type = 'button';
                  photo.id = 'probe';
                  photo.textContent = 'Probe';
                  photo.setAttribute('data-gross', 'true');
                  photo.setAttribute('data-szene', JSON.stringify({ kind: 'vorschau', data: { url: '/favicon.png', title: 'Probe' } }));
                  document.querySelector('#kapitel-ueberblick').prepend(photo);
                }
                """);

            await page.Locator("#probe").ClickAsync();

            await Assertions.Expect(page.Locator("#gross")).ToHaveAttributeAsync("open", new Regex(".*"));
            await Assertions.Expect(page.Locator("#gross-titel")).ToHaveTextAsync("Probe");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Every_old_address_opens_its_section()
    {
        var (page, path) = await OpenAsync();
        try
        {
            foreach (var slug in OldSlugs)
            {
                await GoToAsync(page, $"{path}?tab={slug}");
                await Assertions.Expect(page.Locator($"#register a[href='{path}?tab={slug}']"))
                    .ToHaveAttributeAsync("aria-current", "page", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
                await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveCountAsync(1, Counted);
            }

            await GoToAsync(page, $"{path}?tab=gibt-es-nicht");
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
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
            foreach (var slug in new[] { "", "steckbrief", "historie", "verknuepfungen" })
            {
                if (slug.Length > 0)
                {
                    await GoToAsync(page, $"{path}?tab={slug}");
                    await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveCountAsync(1, Counted);
                }
                await page.WaitForTimeoutAsync(1500);

                await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
