using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Process pages, test builder and blind correction on the demo data, seen by the demo reader.</summary>
[Collection(E2ECollection.Name)]
public sealed class ApplicationProcessPagesTests(E2EFixture fixture)
{
    private const string Loaded = "#inhalt [data-geladen='true']";
    private const string Questions = "#inhalt .fragenliste .frage";
    private const string Entries = "#inhalt .eintraege .eintrag";
    private const string Queue = "/bewerbungen/korrektur";

    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveTextOptions Worded = new() { Timeout = 15_000 };

    private static readonly (string Tab, string Question, string Shows)[] Sections =
    [
        ("sperren", "Wer darf sich nicht bewerben?", "Rosa Winter"),
        ("vorlagen", "Was schreiben wir immer wieder?", "Eingangsbestätigung"),
        ("tests", "Was müssen Bewerber wissen?", "Eignungstest Agent"),
        ("stellen", "Welche Stellen schreiben wir aus?", "Ausbildung zum Special Agent"),
        ("bewertung", "Wonach bewerten wir?", "Auftreten"),
        ("automatik", "Was passiert von selbst?", "Mündliche Bewerbungen annehmen"),
    ];

    private async Task<IPage> OpenAsync(string route, bool phone = false)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, route);
        return page;
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "bewerbung");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }

    private static async Task ShowsPoolAsync(IPage page)
    {
        await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Eignungstest Agent", Worded);
        await Assertions.Expect(page.Locator(Questions).Filter(new LocatorFilterOptions { HasText = "Geisellage" }).First)
            .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
    }

    private static async Task ShowsAsync(IPage page, string question, string shows)
    {
        await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(question, Worded);
        await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
        await Assertions.Expect(page.Locator(Entries).Filter(new LocatorFilterOptions { HasText = shows }).First)
            .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
    }

    private static async Task NothingToWriteAsync(IPage page)
    {
        await Assertions.Expect(page.Locator("#inhalt .knopf")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("#inhalt details.menu")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("#inhalt .noten button")).ToHaveCountAsync(0);
    }

    private static async Task<string> FirstAddressAsync(IPage page, string shows)
    {
        var entry = page.Locator(Entries).Filter(new LocatorFilterOptions { HasText = shows }).First;
        var path = await entry.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        Assert.False(string.IsNullOrEmpty(path), $"{shows}: kein Eintrag mit Adresse");
        return path!;
    }

    [E2EFact]
    public async Task Every_section_is_filled_and_offers_the_reader_no_write_action()
    {
        var page = await OpenAsync("/bewerbungen");
        try
        {
            foreach (var (tab, question, shows) in Sections)
            {
                await RecordLinks.OpenAsync(page, $"/bewerbungen?tab={tab}");
                await ShowsAsync(page, question, shows);
                await NothingToWriteAsync(page);
                await KeepAsync(page, $"verfahren-{tab}");
            }
            await Assertions.Expect(page.Locator("#register a").Filter(new LocatorFilterOptions { HasText = "Korrektur" }))
                .ToHaveCountAsync(1, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_posting_opens_with_its_lists_and_the_reader_cannot_save(bool phone)
    {
        var page = await OpenAsync("/bewerbungen?tab=stellen", phone);
        try
        {
            await ShowsAsync(page, "Welche Stellen schreiben wir aus?", "Ausbildung zum Special Agent");
            await KeepAsync(page, phone ? "stellen-handy" : "stellen");
            await page.GotoAsync(await FirstAddressAsync(page, "Ausbildung zum Special Agent"));

            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Stelle bearbeiten", Worded);
            await Assertions.Expect(page.Locator("#s-titel")).ToHaveValueAsync("Ausbildung zum Special Agent",
                new LocatorAssertionsToHaveValueOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#s-auswahl")).ToHaveValueAsync(new System.Text.RegularExpressions.Regex("Eignungstest"));
            await Assertions.Expect(page.Locator("#s-titel")).ToBeDisabledAsync();
            await NothingToWriteAsync(page);
            var measured = await OverflowProbe.MeasureAsync(page);
            Assert.True(measured.Fits, $"{measured.ScrollWidth}px: {string.Join("; ", measured.Offenders)}");
            await KeepAsync(page, phone ? "stelle-bearbeiten-handy" : "stelle-bearbeiten");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_test_shows_its_pool_and_leads_back()
    {
        var page = await OpenAsync("/bewerbungen?tab=tests");
        try
        {
            await ShowsAsync(page, "Was müssen Bewerber wissen?", "Eignungstest Agent");
            await page.GotoAsync(await FirstAddressAsync(page, "Eignungstest Agent"));

            await ShowsPoolAsync(page);
            await Assertions.Expect(page.Locator(Questions)).ToHaveCountAsync(5, Counted);
            await NothingToWriteAsync(page);
            await KeepAsync(page, "testbau");

            await page.Locator("#q").FillAsync("Geisellage");
            await Assertions.Expect(page.Locator(Questions)).ToHaveCountAsync(1, Counted);

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was müssen Bewerber wissen?", Worded);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_blind_correction_names_nobody()
    {
        var page = await OpenAsync(Queue);
        try
        {
            await ShowsAsync(page, "Welche Abgabe korrigierst du?", "Abgabe ");
            await AssertNamesNobodyAsync(page);
            await KeepAsync(page, "korrektur-abgaben");

            await page.GotoAsync(await FirstAddressAsync(page, "Abgabe "));
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wie viele Punkte gibt es dafür?", Worded);
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            await AssertNamesNobodyAsync(page);
            await NothingToWriteAsync(page);
            await KeepAsync(page, "korrektur");

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Welche Abgabe korrigierst du?", Worded);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task AssertNamesNobodyAsync(IPage page)
    {
        var markup = await page.EvaluateAsync<string>(
            "() => [document.title, ...['#inhalt', '#register', '#buehne'].map(s => document.querySelector(s)?.outerHTML ?? '')].join('')");
        foreach (var secret in new[] { "Nora Bell", "n.bell", "demo-bewerber", "FIB-B-" })
        {
            Assert.DoesNotContain(secret, markup, StringComparison.Ordinal);
        }
        await Assertions.Expect(page.Locator($"#inhalt a[href^='/bewerbungen/']:not([href^='{Queue}'])")).ToHaveCountAsync(0);
    }

    [E2EFact]
    public async Task A_template_opens_on_its_own_page()
    {
        var page = await OpenAsync("/bewerbungen?tab=vorlagen");
        try
        {
            await ShowsAsync(page, "Was schreiben wir immer wieder?", "Eingangsbestätigung");
            await page.GotoAsync(await FirstAddressAsync(page, "Eingangsbestätigung"));

            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Vorlage bearbeiten", Worded);
            await Assertions.Expect(page.Locator("#v-name")).ToHaveValueAsync("Eingangsbestätigung");
            await Assertions.Expect(page.Locator("#inhalt .knopf")).ToHaveCountAsync(0);
            await KeepAsync(page, "vorlage");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_process_pages_fit_a_375px_phone()
    {
        var page = await OpenAsync("/bewerbungen", phone: true);
        try
        {
            foreach (var (tab, question, shows) in Sections)
            {
                await RecordLinks.OpenAsync(page, $"/bewerbungen?tab={tab}");
                await ShowsAsync(page, question, shows);
                await AssertFitsAsync(page, $"handy-verfahren-{tab}");
                if (tab == "tests")
                {
                    await RecordLinks.OpenAsync(page, await FirstAddressAsync(page, shows));
                    await ShowsPoolAsync(page);
                    await AssertFitsAsync(page, "handy-testbau");
                }
            }
            await RecordLinks.OpenAsync(page, Queue);
            await ShowsAsync(page, "Welche Abgabe korrigierst du?", "Abgabe ");
            await RecordLinks.OpenAsync(page, await FirstAddressAsync(page, "Abgabe "));
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            await AssertFitsAsync(page, "handy-korrektur");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task AssertFitsAsync(IPage page, string name)
    {
        await KeepAsync(page, name);
        var overflow = await OverflowProbe.MeasureAsync(page);
        Assert.True(overflow.Fits, $"{name}: {string.Join("; ", overflow.Offenders)}");
    }
}
