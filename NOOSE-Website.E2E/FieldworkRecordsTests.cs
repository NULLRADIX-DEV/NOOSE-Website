using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt wanted desk, tips, informants, abductions and firearm reports on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class FieldworkRecordsTests(E2EFixture fixture)
{
    private const string Rows = "#inhalt .zeilen a.zeile";

    // top edge of the tool bar at 900 px
    private const int FirstScreen = 848;

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };

    [E2ETheory]
    [InlineData("/fahndung", "Wen suchen wir gerade?", "fahndung")]
    [InlineData("/fahndung?tab=oeffentlich", "Was steht draußen?", "ausschreibungen")]
    [InlineData("/fahndung?tab=organisationen", "Welche Gruppen zeigen wir?", "profile")]
    [InlineData("/fahndung?tab=einsprueche", "Wer widerspricht uns?", "einsprueche")]
    [InlineData("/fahndung?tab=observationen", "Wen haben wir im Auge?", "observationen")]
    [InlineData("/fahndung?tab=doks", "Was wurde gesagt?", "doks")]
    [InlineData("/hinweise", "Was ist neu gemeldet?", "hinweise")]
    [InlineData("/hinweise?tab=bearbeitung", "Was ist in Arbeit?", "hinweise-arbeit")]
    [InlineData("/hinweise?tab=erledigt", "Was wurde entschieden?", "hinweise-erledigt")]
    [InlineData("/informanten", "Wer berichtet uns?", "informanten")]
    [InlineData("/entfuehrungen", "Wer wurde entführt?", "entfuehrungen")]
    [InlineData("/entfuehrungen?tab=kompromittiert", "Welche Akten sind verbrannt?", "kompromittiert")]
    [InlineData("/schusswaffengebrauch", "Wer hat geschossen?", "schusswaffen")]
    public async Task A_list_asks_its_question(string address, string question, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(question, Said);
            await Assertions.Expect(page.Locator("#inhalt .zeilen li").First).ToBeVisibleAsync(Seen);
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_tip_is_read_on_one_screen_and_leads_through_its_sections()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            var path = await FirstAsync(page, "/hinweise");
            await Assertions.Expect(page.Locator("#inhalt .fakten dt").First).ToHaveTextAsync("Bearbeiter", Said);
            await FitsAsync(page, "#inhalt .fakten");
            await KeepAsync(page, "hinweis");

            await SectionAsync(page, path, "nachrichten", "Was schreiben wir dem Melder?", "hinweis-nachrichten");
            // nothing but the talk scrolls, and the house never signs with a codename
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight <= innerHeight + 1"), "Die Seite rollt.");
            Assert.DoesNotContain(await page.Locator("#inhalt .rede.eigen .wer b").AllInnerTextsAsync(), name => name != "FIB");
            await SectionAsync(page, path, "notizen", "Was sollten Kollegen wissen?", "hinweis-notizen");
            await SectionAsync(page, path, "melder", "Wer hat es gemeldet?", "hinweis-melder");
            await SectionAsync(page, path, "verknuepfungen", "Womit hängt es zusammen?", "hinweis-verknuepfungen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_informant_leads_from_the_overview_to_the_meetings()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            var path = await FirstAsync(page, "/informanten");
            await Assertions.Expect(page.Locator("#inhalt .fakten dt").First).ToHaveTextAsync("Status", Said);
            await KeepAsync(page, "informant");

            await SectionAsync(page, path, "treffen", "Was wurde besprochen?", "informant-treffen");
            await SectionAsync(page, path, "profil", "Was wissen wir über die Quelle?", "informant-stammdaten");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_abduction_shows_what_happened_and_what_it_cost()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            var path = await FirstAsync(page, "/entfuehrungen");
            await Assertions.Expect(page.Locator("#inhalt .fakten dt").First).ToHaveTextAsync("Ausgang", Said);
            await KeepAsync(page, "entfuehrung");

            await SectionAsync(page, path, "stammdaten", "Was steht im Vermerk?", "entfuehrung-stammdaten");
            await SectionAsync(page, path, "kompromittiert", "Welche Akten sind betroffen?", "entfuehrung-akten");

            await RecordLinks.OpenAsync(page, "/entfuehrungen?tab=kompromittiert");
            await page.Locator(Rows).First.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync("Was ist verraten?", Said);
            await FitsAsync(page, "#inhalt .kapitel .taten");
            await KeepAsync(page, "kompromittiert-eintrag");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_report_opens_in_a_sheet_over_its_list()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/schusswaffengebrauch");
            await page.Locator(Rows).First.ClickAsync();
            await Assertions.Expect(page.Locator(".mud-dialog h2")).ToHaveTextAsync("Warum wurde geschossen?", Said);
            await KeepAsync(page, "schusswaffen-meldung");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_objection_is_read_on_one_screen()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/fahndung?tab=einsprueche");
            await page.Locator(Rows).First.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .fakten dt").First).ToHaveTextAsync("Stand", Said);
            await FitsAsync(page, "#inhalt .fakten");
            await KeepAsync(page, "einspruch");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/fahndung")]
    [InlineData("/hinweise")]
    [InlineData("/informanten")]
    [InlineData("/entfuehrungen")]
    [InlineData("/schusswaffengebrauch")]
    public async Task A_phone_never_scrolls_sideways(string list)
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, list);
            await NarrowAsync(page);
            await KeepAsync(page, $"handy-{list.Trim('/')}");

            // the wanted rows lead to the person, the report rows open a sheet
            if (list is not ("/fahndung" or "/schusswaffengebrauch"))
            {
                await FirstAsync(page, list);
                await NarrowAsync(page);
                await KeepAsync(page, $"handy-{list.Trim('/')}-akte");
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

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
        await Assertions.Expect(page.Locator("#inhalt h1")).Not.ToHaveTextAsync(" ", new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
        return path!;
    }

    private static async Task SectionAsync(IPage page, string path, string tab, string question, string picture)
    {
        await RecordLinks.OpenAsync(page, $"{path}?tab={tab}");
        await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync(question, Holds);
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
