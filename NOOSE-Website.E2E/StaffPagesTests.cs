using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The personnel area on the demo data: board, lists, chart, ranking and a file with all its sections; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class StaffPagesTests(E2EFixture fixture)
{
    private const string Rows = "#inhalt .zeilen a.zeile";
    private const string Trainee = "/personal/demo-agent-specht";

    // top edge of the tool bar at 900 px
    private const int FirstScreen = 848;

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };

    [E2EFact]
    public async Task The_board_fits_the_window_and_scrolls_its_columns_inside()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personal");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wer gehört dazu?", Said);
            await Assertions.Expect(page.Locator("#inhalt .brett.breit section").First).ToBeVisibleAsync(Seen);
            await StillAsync(page);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), "Die Seite scrollt seitlich.");
            await UnfocusedAsync(page);
            await KeepAsync(page, "board");

            await page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "Abteilung" }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .brett h2").Filter(new LocatorFilterOptions { HasText = "HRT" })).ToContainTextAsync("von 9", Holds);
            await KeepAsync(page, "board-abteilung");

            await page.Locator("#personal-suche").FillAsync("Eule");
            await Assertions.Expect(page.Locator("#inhalt .brett li")).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#inhalt .stand")).ToContainTextAsync("Einer von", Holds);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_same_agents_stand_in_a_list()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personal");
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Als Liste zeigen" }).ClickAsync();
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wer gehört dazu?", Said);
            await KeepAsync(page, "liste");

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Als Board zeigen" }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .brett.breit")).ToBeVisibleAsync(Seen);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("partner", "Wer arbeitet von außen mit?", "Elster")]
    [InlineData("inaktiv", "Von wem hören wir nichts?", "Marder")]
    [InlineData("gekuendigt", "Wer musste gehen?", "Möwe")]
    public async Task A_sibling_page_lists_its_people(string tab, string question, string name)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, $"/personal?tab={tab}");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(question, Said);
            await Assertions.Expect(page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = name })).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator($"#register a[href='/personal?tab={tab}'][aria-current='page']")).ToHaveCountAsync(1, Counted);
            await UnfocusedAsync(page);
            await KeepAsync(page, tab);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_silent_agent_has_a_page_with_what_was_last_heard()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personal?tab=inaktiv");
            await page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = "Marder" }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Marder", Said);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("still", Holds);
            await StillAsync(page);
            await KeepAsync(page, "inaktiv-agent");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_house_lights_the_line_up_to_the_top()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personal?tab=organigramm");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wer führt wen?", Said);
            await Assertions.Expect(page.Locator("#inhalt .hausplan .eintrag").First).ToBeVisibleAsync(Seen);
            await StillAsync(page);
            await FitsAsync(page, "#inhalt .hausplan .namen");
            await KeepAsync(page, "organigramm");

            await page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "HRT" }).ClickAsync();
            await page.WaitForURLAsync(u => u.Contains("teil=hrt", StringComparison.Ordinal), new PageWaitForURLOptions { Timeout = 15_000 });
            await page.Locator("#inhalt .hausplan .eintrag").Filter(new LocatorFilterOptions { HasText = "Dachs" }).HoverAsync();
            await Assertions.Expect(page.Locator("#labels .lab").Filter(new LocatorFilterOptions { HasText = "Wolf" })).ToHaveCountAsync(1, Counted);
            await KeepAsync(page, "organigramm-linie");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_ranking_shows_every_place_of_its_page()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personal?tab=bestenliste");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wer liegt vorn?", Said);
            await Assertions.Expect(page.Locator("#inhalt #thema .eintrag").First).ToBeVisibleAsync(Seen);
            Assert.True(await page.EvaluateAsync<bool>("() => [...document.querySelectorAll('#inhalt #thema .eintrag')].every(e => e.offsetHeight > 0)"), "Ein Platz fehlt.");
            await StillAsync(page);
            await KeepAsync(page, "bestenliste");

            await page.Locator("#inhalt #thema .eintrag").Nth(1).HoverAsync();
            await KeepAsync(page, "bestenliste-rennen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_file_says_who_it_is_and_what_is_due()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, Trainee);
            await Assertions.Expect(page.Locator("#inhalt [data-geladen='true']")).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Specht", Said);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("Trainee in der Investigation Division", Holds);
            var topics = page.Locator("#inhalt .sichten");
            foreach (var topic in new[] { "Zuletzt passiert", "Zu tun", "Ausbildung", "Ehrungen", "Eckdaten" })
            {
                await Assertions.Expect(topics).ToContainTextAsync(topic, Holds);
            }
            await StillAsync(page);
            await UnfocusedAsync(page);
            await KeepAsync(page, "akte");

            await topics.Locator("button").Filter(new LocatorFilterOptions { HasText = "Zu tun" }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt")).ToContainTextAsync("Die Probezeit endet", Holds);
            await StillAsync(page);
            await KeepAsync(page, "akte-zu-tun");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_dismissed_agent_is_told_as_such()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personal/demo-agent-moewe");
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("nicht mehr dabei", Holds);
            await Assertions.Expect(page.Locator("#inhalt .alarm").First).ToContainTextAsync("Gekündigt", Holds);
            await StillAsync(page);
            await KeepAsync(page, "akte-gekuendigt");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("verlauf", "Wie ging es bisher?", true)]
    [InlineData("befoerderungen", "Wie geht es weiter?", true)]
    [InlineData("module", "Was kann Specht schon?", false)]
    [InlineData("tests", "Wie liefen die Tests?", true)]
    [InlineData("beurteilungen", "Wie macht sich Specht?", false)]
    [InlineData("vermerke", "Was steht in der Akte?", false)]
    [InlineData("auszeichnungen", "Wofür gab es eine Ehrung?", true)]
    [InlineData("abzeichen", "Was ist geschafft?", true)]
    [InlineData("sicherheitsfreigaben", "Was darf Specht lesen?", true)]
    [InlineData("administration", "Was hat die Administration dazu?", true)]
    [InlineData("schusswaffengebrauch", "Wann fiel ein Schuss?", true)]
    [InlineData("entfuehrungen", "Wer hat Specht mitgenommen?", true)]
    [InlineData("finanzierung", "Was ist noch im Budget?", true)]
    [InlineData("verpflegung", "Was steht diese Woche noch zu?", true)]
    [InlineData("ki-kontingent", "Wie viel FIBI ist noch übrig?", true)]
    [InlineData("dienstaufsicht", "Wie steht es um den Dienst?", true)]
    [InlineData("kommentare", "Was sollten Kollegen wissen?", true)]
    public async Task A_section_is_a_page_with_its_question(string tab, string question, bool still)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, $"{Trainee}?tab={tab}");
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync(question, Said);
            await Assertions.Expect(page.Locator($"#register a[href='{Trainee}?tab={tab}'][aria-current='page']")).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#inhalt [role=alert]")).ToHaveCountAsync(0, Counted);
            if (still)
            {
                await StillAsync(page);
            }
            await UnfocusedAsync(page);
            await KeepAsync(page, $"akte-{tab}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_unknown_address_gives_the_first_page()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, $"{Trainee}?tab=gibt-es-nicht");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Specht", Said);

            await RecordLinks.OpenAsync(page, "/personal?tab=gibt-es-nicht");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wer gehört dazu?", Said);

            // the old addresses still lead here
            await RecordLinks.OpenAsync(page, "/organigramm");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wer führt wen?", Said);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/personal", "board")]
    [InlineData("/personal?tab=partner", "partner")]
    [InlineData("/personal?tab=inaktiv", "inaktiv")]
    [InlineData("/personal?tab=gekuendigt", "gekuendigt")]
    [InlineData("/personal?tab=organigramm", "organigramm")]
    [InlineData("/personal?tab=bestenliste", "bestenliste")]
    [InlineData(Trainee, "akte")]
    [InlineData(Trainee + "?tab=module", "akte-module")]
    [InlineData(Trainee + "?tab=dienstaufsicht", "akte-dienstaufsicht")]
    [InlineData(Trainee + "?tab=administration", "akte-administration")]
    public async Task A_phone_never_scrolls_sideways(string path, string picture)
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, path);
            await Assertions.Expect(page.Locator("#inhalt h1").First).ToBeVisibleAsync(Seen);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, new PageWaitForFunctionOptions { Timeout = 15_000 });
            await KeepAsync(page, $"handy-{picture}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_phone_picks_the_column_of_the_board()
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, "/personal");
            const string shown = "() => [...document.querySelectorAll('#inhalt .brett section')].filter(s => s.offsetHeight > 0).length === 1";
            await page.WaitForFunctionAsync(shown, null, new PageWaitForFunctionOptions { Timeout = 15_000 });

            await page.Locator("#personal-spalte").SelectOptionAsync("rang-Trainee");
            await Assertions.Expect(page.Locator("#inhalt .brett section[data-auf] h2")).ToContainTextAsync("Trainee", Holds);
            await page.WaitForFunctionAsync(shown, null, new PageWaitForFunctionOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // the router gives the heading to screen readers, controls stay alone
    private static async Task UnfocusedAsync(IPage page)
        => Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement?.closest('#inhalt :is(input, textarea, select, button, a, [contenteditable])')"), "Die Seite nimmt sich den Fokus.");

    // the page itself never scrolls
    private static Task StillAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollHeight <= window.innerHeight", null,
            new PageWaitForFunctionOptions { Timeout = 15_000 });

    // nothing of it lies below the first screen
    private static Task FitsAsync(IPage page, string selector)
        => page.WaitForFunctionAsync(
            "([selector, limit]) => { const e = document.querySelector(selector); return !!e && e.getBoundingClientRect().bottom + window.scrollY <= limit; }",
            new object[] { selector, FirstScreen }, new PageWaitForFunctionOptions { Timeout = 15_000 });

    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "personal");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
