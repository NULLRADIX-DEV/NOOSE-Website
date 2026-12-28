using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The search and FIBI on the demo data; the demo account reads only and may not ask the model.</summary>
[Collection(E2ECollection.Name)]
public sealed class AnalysisSearchTests(E2EFixture fixture)
{
    private const string Field = "#suchfeld";
    private const string Rows = "#inhalt .zeilen .zeile[data-id]";
    private const string Lines = "#inhalt .eintrag";
    private const string Talks = "#register .unterhaltungen button";
    private const string Word = "Vagos";

    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeFocusedOptions Focused = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Told = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveValueOptions Kept = new() { Timeout = 15_000 };
    private static readonly LocatorClickOptions Patient = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Soon = new() { Timeout = 15_000 };

    // the notice of the demo mode is no part of the page
    private static Task HideNoticeAsync(IPage page)
        => page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");

    private static Task FitsAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollHeight <= window.innerHeight", null, Soon);

    private static Task AddressAsync(IPage page, string name, string? value)
        => page.WaitForFunctionAsync("([name, value]) => new URLSearchParams(location.search).get(name) === value", new[] { name, value }, Soon);

    private async Task<IPage> StartAsync(bool phone = false)
    {
        var page = phone ? await fixture.NewPhonePageAsync(390, 844) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, "/suche");
        // only the live circuit focuses it
        await Assertions.Expect(page.Locator(Field)).ToBeFocusedAsync(Focused);
        await HideNoticeAsync(page);
        return page;
    }

    private static async Task SearchAsync(IPage page, string text)
    {
        await page.Locator(Field).FillAsync(text);
        await page.Keyboard.PressAsync("Enter");
        await AddressAsync(page, "q", text);
    }

    [E2EFact]
    public async Task Before_a_search_there_is_one_field_and_everything_fits()
    {
        var page = await StartAsync();
        try
        {
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was suchst du?");
            await Assertions.Expect(page.Locator(Lines)).ToHaveCountAsync(3, Counted);
            await Assertions.Expect(page.Locator(Rows)).ToHaveCountAsync(0, Counted);
            await FitsAsync(page);
            await KeepAsync(page, "suche-leer");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Hits_are_rows_and_the_address_keeps_text_and_kind()
    {
        var page = await StartAsync();
        try
        {
            await SearchAsync(page, Word);
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator($"{Rows} .name mark").First).ToContainTextAsync(Word, Told);
            // who only reads picks nothing
            await Assertions.Expect(page.Locator(".wahlpunkt")).ToHaveCountAsync(0, Counted);
            await KeepAsync(page, "suche-treffer");

            await page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "Fraktionen" }).First.ClickAsync(Patient);
            await AddressAsync(page, "kat", "Faction");
            await Assertions.Expect(page.Locator("#inhalt .stand")).ToContainTextAsync("unter Fraktionen", Told);

            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("#inhalt .stand")).ToContainTextAsync("unter Fraktionen", Told);
            await Assertions.Expect(page.Locator(Field)).ToHaveValueAsync(Word, Kept);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Arrows_walk_the_hits_enter_opens_and_back_brings_the_search_again()
    {
        var page = await StartAsync();
        try
        {
            await SearchAsync(page, Word);
            await Assertions.Expect(page.Locator(Rows).Nth(1)).ToBeVisibleAsync(Seen);
            await page.Locator(Field).FocusAsync();

            await page.Keyboard.PressAsync("ArrowDown");
            await Assertions.Expect(page.Locator(Rows).First).ToBeFocusedAsync(Focused);
            await page.Keyboard.PressAsync("ArrowDown");
            await Assertions.Expect(page.Locator(Rows).Nth(1)).ToBeFocusedAsync(Focused);
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator(Field)).ToBeFocusedAsync(Focused);

            await page.Locator($"{Rows}[href]").First.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await page.WaitForFunctionAsync("() => location.pathname !== '/suche'", null, Soon);

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator(Field)).ToHaveValueAsync(Word, Kept);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Nothing_found_is_one_sentence_with_a_way_on()
    {
        var page = await StartAsync();
        try
        {
            await SearchAsync(page, "Qxzwvyk Jqq");
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("gibt es nichts", Told);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Andere Schreibweisen" })).ToBeVisibleAsync(Seen);
            await FitsAsync(page);
            await KeepAsync(page, "suche-nichts");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_watched_search_marks_what_is_new()
    {
        var page = await StartAsync();
        try
        {
            await page.Locator(Lines).Filter(new LocatorFilterOptions { HasText = "Alles zu den Vagos" }).ClickAsync(Patient);

            await Assertions.Expect(page.Locator($"{Rows} .alarm").First).ToContainTextAsync("Neu", Told);
            await Assertions.Expect(page.Locator("#inhalt .stand")).ToContainTextAsync("neu seit deinem letzten Blick", Told);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // ---- FIBI ----

    [E2EFact]
    public async Task A_conversation_scrolls_inside_and_its_records_light_up()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/ki-assistent");
            await Assertions.Expect(page.Locator("#inhalt .frageleiste")).ToContainTextAsync("In deiner Rolle antwortet FIBI nicht.", Told);
            await HideNoticeAsync(page);
            await FitsAsync(page);
            await KeepAsync(page, "fibi-leer");

            await page.Locator(Talks).Filter(new LocatorFilterOptions { HasText = "im Umfeld" }).ClickAsync(Patient);
            await Assertions.Expect(page.Locator("#inhalt .frage")).ToContainTextAsync("im Umfeld", Told);
            await Assertions.Expect(page.Locator("#inhalt .beitrag .eintrag").First).ToBeVisibleAsync(Seen);
            await FitsAsync(page);
            await KeepAsync(page, "fibi-antwort");
            await page.Locator("#inhalt .beitrag .eintrag").Nth(1).HoverAsync();
            await Assertions.Expect(page.Locator("#inhalt .beitrag .eintrag.aktiv")).ToHaveCountAsync(1, Counted);

            await page.Locator(Talks).Filter(new LocatorFilterOptions { HasText = "Wiedervorlagen" }).ClickAsync(Patient);
            await Assertions.Expect(page.Locator("#inhalt .vorhaben")).ToHaveCountAsync(3, Counted);
            // reading is allowed, deciding is not
            await Assertions.Expect(page.Locator("#inhalt .vorhaben button")).ToHaveCountAsync(0, Counted);
            await KeepAsync(page, "fibi-vorschlag");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("", "kontingent")]
    [InlineData("&thema=wochen", "kontingent-wochen")]
    [InlineData("&thema=anfragen", "kontingent-anfragen")]
    public async Task The_quota_fits_one_screen(string topic, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, $"/ki-assistent?tab=kontingent{topic}");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToContainTextAsync("Wie viel darfst du noch fragen?", Told);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToBeVisibleAsync(Seen);
            await HideNoticeAsync(page);
            await FitsAsync(page);
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // the demo account may not ask, so the page is told what a running answer would tell it
    private static Task WorkAsync(IPage page, string picture)
        => page.EvaluateAsync("""
            picture => document.querySelector('#inhalt .fibi').setAttribute('data-szene', JSON.stringify({ kind: 'statistik', data: { bild: picture, takt: 0, namen: ['Person <b>X</b>', 'Fraktion Y'] } }))
            """, picture);

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task At_work_every_step_has_a_picture_of_its_own(bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(390, 844) : await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/ki-assistent");
            await Assertions.Expect(page.Locator("#inhalt .frageleiste")).ToContainTextAsync("In deiner Rolle", Told);
            await HideNoticeAsync(page);
            foreach (var picture in new[] { "denkt", "sucht", "liest", "schreibt" })
            {
                await WorkAsync(page, picture);
                // names are text
                await Assertions.Expect(page.Locator("#labels .lab").First).ToHaveTextAsync("Person <b>X</b>", new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
                await KeepAsync(page, $"{(phone ? "handy-" : "")}fibi-{picture}");
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // ---- phone ----

    [E2EFact]
    public async Task On_a_phone_nothing_scrolls_sideways()
    {
        var page = await StartAsync(phone: true);
        try
        {
            await KeepAsync(page, "handy-suche-leer");
            await SearchAsync(page, Word);
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 390", null, Soon);
            await KeepAsync(page, "handy-suche-treffer");

            await RecordLinks.OpenAsync(page, "/ki-assistent");
            await Assertions.Expect(page.Locator("#inhalt .frageleiste")).ToContainTextAsync("In deiner Rolle", Told);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 390", null, Soon);
            await KeepAsync(page, "handy-fibi");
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
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "analyse");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
