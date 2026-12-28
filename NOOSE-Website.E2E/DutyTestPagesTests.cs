using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Internal tests, the radio plan, the own follow-ups and the followed records on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class DutyTestPagesTests(E2EFixture fixture)
{
    private const string Rows = "#inhalt .zeilen .zeile[data-id]";

    // top edge of the tool bar at 900 px
    private const int FirstScreen = 848;

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };

    [E2EFact]
    public async Task The_own_tests_fit_one_screen()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests");
            await Assertions.Expect(page.Locator("#inhalt .eigene-tests[data-geladen=true] h1")).ToHaveTextAsync("Was steht an?", Said);
            // the demo account takes no tests
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("liest nur mit", Holds);
            await FitsAsync(page, "#inhalt .taten");
            await StillAsync(page);
            await UnfocusedAsync(page);
            await KeepAsync(page, "tests");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task What_waits_for_points_stands_first()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests?tab=korrektur");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was wartet auf Punkte?", Said);
            await Assertions.Expect(Row(page, "Specht")).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#inhalt .stand")).ToContainTextAsync("warten auf Punkte", Holds);
            await Assertions.Expect(page.Locator("#inhalt .zeilen .menu")).ToHaveCountAsync(0);
            await UnfocusedAsync(page);
            await KeepAsync(page, "tests-korrektur");

            await page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "Noch offen" }).ClickAsync();
            await Assertions.Expect(Row(page, "Reiher")).ToHaveCountAsync(1, Counted);
            await KeepAsync(page, "tests-offen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_hand_in_is_read_one_answer_at_a_time()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests?tab=korrektur");
            await OpenRowAsync(page, "Specht");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Specht", Said);
            await Assertions.Expect(page.Locator("#inhalt .knapp .eintrag")).ToHaveCountAsync(1, Counted);
            await FitsAsync(page, "#inhalt .taten");
            await StillAsync(page);
            await KeepAsync(page, "test-abgabe");

            await page.Locator("#inhalt .knapp .eintrag").First.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1.frage-titel")).ToContainTextAsync("Der Kanal ist gestört", Holds);
            // no points for who only reads
            await Assertions.Expect(page.Locator("#inhalt .noten")).ToHaveCountAsync(0);
            await StillAsync(page);
            await KeepAsync(page, "test-antwort");

            await page.Locator("#register .fragen button").First.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .angekreuzt li.an")).ToHaveCountAsync(1, Counted);
            await KeepAsync(page, "test-antwort-auswahl");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_corrected_test_shows_its_result()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests?tab=korrektur&stand=korrigiert");
            await OpenRowAsync(page, "Eule");
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("Bestanden mit", Holds);
            await StillAsync(page);
            await KeepAsync(page, "test-korrigiert");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/tests?tab=katalog", "Was prüfen wir?", "Funk im Einsatz", "tests-katalog")]
    [InlineData("/funk", "Auf welchem Kanal sind wir?", "411.7", "funk")]
    [InlineData("/wiedervorlagen", "Woran musst du denken?", "Pablo", "wiedervorlagen")]
    [InlineData("/watchlist", "Wem folgst du?", "Ricardo", "watchlist")]
    public async Task A_list_answers_its_question(string route, string question, string row, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, route);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(question, Said);
            await Assertions.Expect(Row(page, row)).ToHaveCountAsync(1, Counted);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), "Die Seite scrollt seitlich.");
            await UnfocusedAsync(page);
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_frequency_is_found_with_a_comma_and_the_dial_turns_to_it()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/funk");
            await Assertions.Expect(Row(page, "Ausweichkanal")).ToHaveCountAsync(1, Counted);
            await page.Locator("#q").FillAsync("446,5");
            await Assertions.Expect(page.Locator(Rows)).ToHaveCountAsync(1, Counted);
            await page.Locator(Rows).First.HoverAsync();
            await Assertions.Expect(page.Locator("#labels .lab").Filter(new LocatorFilterOptions { HasText = "446.5" })).ToHaveCountAsync(1, Counted);
            await KeepAsync(page, "funk-gefunden");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Changed_records_stand_before_the_others()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/watchlist");
            await Assertions.Expect(page.Locator("#inhalt .zeilen .trenner").First).ToContainTextAsync("Neu seit deinem letzten Blick", Holds);
            await Assertions.Expect(page.Locator(Rows).First).ToContainTextAsync("Ricardo", Holds);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // the demo account cannot take a test, so the script gets a questionnaire of its own
    [E2EFact]
    public async Task A_test_is_taken_with_the_keyboard()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests");
            await page.EvaluateAsync("""
                async () => {
                  const box = document.createElement('div');
                  box.id = 'probe';
                  box.innerHTML = `<input type="checkbox" data-wahl="1"><input type="checkbox" data-wahl="2"><textarea></textarea>
                    <button data-schritt="vor">Weiter</button><button data-schritt="zurueck">Zurück</button><button data-merken>Merken</button>`;
                  document.getElementById('inhalt').append(box);
                  window.gedrueckt = [];
                  box.addEventListener('click', e => { const b = e.target.closest('button'); if (b) window.gedrueckt.push(b.textContent); });
                  const script = await import('/js/pruefung.js');
                  script.tasten('probe');
                  window.loslassen = () => script.freigeben('probe');
                }
                """);
            var probe = page.Locator("#probe");

            await page.Keyboard.PressAsync("2");
            await Assertions.Expect(probe.Locator("[data-wahl='2']")).ToBeCheckedAsync();
            await Assertions.Expect(probe.Locator("[data-wahl='1']")).Not.ToBeCheckedAsync();
            foreach (var key in new[] { "ArrowRight", "ArrowLeft", "Enter", "m" })
            {
                await page.Keyboard.PressAsync(key);
            }
            Assert.Equal(["Weiter", "Zurück", "Weiter", "Merken"], await PressedAsync(page));

            // writing is not steering
            await probe.Locator("textarea").FocusAsync();
            await page.Keyboard.TypeAsync("1m");
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(probe.Locator("[data-wahl='1']")).Not.ToBeCheckedAsync();
            Assert.Equal(4, (await PressedAsync(page)).Length);

            await page.EvaluateAsync("() => { document.activeElement.blur(); window.loslassen(); }");
            await page.Keyboard.PressAsync("ArrowRight");
            Assert.Equal(4, (await PressedAsync(page)).Length);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/tests", "h1", "tests")]
    [InlineData("/tests?tab=korrektur", Rows, "tests-korrektur")]
    [InlineData("/tests?tab=katalog", Rows, "tests-katalog")]
    [InlineData("/funk", Rows, "funk")]
    [InlineData("/wiedervorlagen", Rows, "wiedervorlagen")]
    [InlineData("/watchlist", Rows, "watchlist")]
    public async Task On_a_phone_nothing_runs_off_the_side(string route, string there, string picture)
    {
        var page = await fixture.NewPhonePageAsync(390, 844);
        try
        {
            await RecordLinks.OpenAsync(page, route);
            await Assertions.Expect(page.Locator(there).First).ToBeVisibleAsync(Seen);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), "Die Seite scrollt seitlich.");
            await KeepAsync(page, $"handy-{picture}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task On_a_phone_an_answer_stands_above_its_solution()
    {
        var page = await fixture.NewPhonePageAsync(390, 844);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests?tab=korrektur");
            await OpenRowAsync(page, "Specht");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Specht", Said);
            await KeepAsync(page, "handy-test-abgabe");
            await page.Locator("#inhalt .knapp .eintrag").First.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .loesung")).ToBeVisibleAsync(Seen);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), "Die Seite scrollt seitlich.");
            await KeepAsync(page, "handy-test-antwort");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static ILocator Row(IPage page, string text) => page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = text });

    private static async Task OpenRowAsync(IPage page, string text)
    {
        var path = await Row(page, text).First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        await RecordLinks.OpenAsync(page, path!);
        await Assertions.Expect(page.Locator("#inhalt [data-geladen=true]").First).ToBeVisibleAsync(Seen);
    }

    private static Task<string[]> PressedAsync(IPage page) => page.EvaluateAsync<string[]>("() => window.gedrueckt");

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
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "dienst");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
