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
    public async Task Who_takes_no_tests_lands_on_the_corrections()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests");
            // the demo account takes no tests
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was wartet auf Punkte?", Said);
            await Assertions.Expect(Row(page, "Specht")).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#register .seiten a")).ToHaveCountAsync(2, Counted);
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
    public async Task A_hand_in_lists_every_question_and_opens_each_in_place()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests?tab=korrektur");
            await OpenRowAsync(page, "Specht");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Specht", Said);
            // one line each, what still needs points first
            await Assertions.Expect(page.Locator("#inhalt .bogenzeilen .eintrag")).ToHaveCountAsync(4, Counted);
            Assert.Equal(["Offen", "Falsch", "Teilweise", "Richtig"],
                (await page.Locator("#inhalt .bogenzeilen .urteil").AllInnerTextsAsync()).Select(t => t.Trim()));
            await Assertions.Expect(page.Locator("#inhalt .summe b")).ToHaveTextAsync("2 von 9", Said);
            await FitsAsync(page, "#inhalt .summe");
            await StillAsync(page);
            await KeepAsync(page, "test-abgabe");

            foreach (var (state, picture) in new[] { ("Offen", "offen"), ("Falsch", "falsch"), ("Teilweise", "teilweise"), ("Richtig", "richtig") })
            {
                var line = Line(page, state);
                await line.ClickAsync();
                await Assertions.Expect(line).ToHaveAttributeAsync("aria-expanded", "true", new() { Timeout = 15_000 });
                await Assertions.Expect(page.Locator("#inhalt .loesung")).ToHaveCountAsync(1, Counted);
                await line.EvaluateAsync("e => e.scrollIntoView({ block: 'start', behavior: 'instant' })");
                await KeepAsync(page, $"test-antwort-{picture}");
            }
            // no points for who only reads
            await Assertions.Expect(page.Locator("#inhalt .noten")).ToHaveCountAsync(0);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // white and filled is right, a wrong tick is crossed out
    [E2EFact]
    public async Task The_right_answer_stands_out_from_the_wrong_tick()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests?tab=korrektur");
            await OpenRowAsync(page, "Specht");
            await Line(page, "Falsch").ClickAsync();

            var right = page.Locator("#inhalt .antwortbild .gilt");
            await Assertions.Expect(right).ToContainTextAsync("Deinen Codenamen", Holds);
            await Assertions.Expect(right).ToContainTextAsync("Richtig", Holds);
            Assert.Equal("rgb(250, 250, 251)", await right.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
            Assert.Equal("rgb(12, 12, 13)", await right.EvaluateAsync<string>("e => getComputedStyle(e).color"));
            var slip = page.Locator("#inhalt .antwortbild .daneben");
            await Assertions.Expect(slip).ToContainTextAsync("Angekreuzt", Holds);
            Assert.Contains("line-through", await slip.Locator(".a").EvaluateAsync<string>("e => getComputedStyle(e).textDecorationLine"), StringComparison.Ordinal);

            await page.Locator("#inhalt .taten button").Filter(new LocatorFilterOptions { HasText = "Alle aufklappen" }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .loesung")).ToHaveCountAsync(4, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_test_editor_marks_the_right_answers()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests?tab=katalog");
            await OpenRowAsync(page, "Funk im Einsatz");
            await Assertions.Expect(page.Locator("#inhalt .antwortbild")).ToHaveCountAsync(3, Counted);
            Assert.Equal("Deinen Codenamen", (await page.Locator("#inhalt .antwortbild .gilt .a").First.InnerTextAsync()).Trim());
            await KeepAsync(page, "test-vorlage");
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
    [InlineData("/wiedervorlagen/rueckstand", "Was bleibt liegen?", "Merryweather", "reminder-rueckstand")]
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
    public async Task A_reminder_shows_its_time_and_its_lead()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/wiedervorlagen");
            await Assertions.Expect(Row(page, "The Lost MC")).ToContainTextAsync("um 18:30 Uhr", Holds);
            await Row(page, "The Lost MC").HoverAsync();
            await Assertions.Expect(page.Locator("#vorschau")).ToContainTextAsync("10 Minuten vorher", Holds);
            Assert.DoesNotContain("wiedervorlage", await page.InnerTextAsync("body"), StringComparison.OrdinalIgnoreCase);
            await KeepAsync(page, "reminder-zeit");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_backlog_shows_every_open_one_and_lights_the_span_of_a_row()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/wiedervorlagen/rueckstand");
            await Assertions.Expect(page.Locator(Rows).First).ToContainTextAsync("Merryweather", Holds);
            await page.Locator(Rows).First.HoverAsync();
            await Assertions.Expect(page.Locator("#labels .lab").Filter(new LocatorFilterOptions { HasText = "Länger" })).ToHaveCountAsync(1, Counted);
            var late = await page.Locator(Rows).CountAsync();
            // demo only reads
            await Assertions.Expect(page.Locator("#inhalt .handgriffe")).ToHaveCountAsync(0, Counted);

            await page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "Alle offenen" }).ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.Contains("zeigen=alle", StringComparison.Ordinal));
            await Assertions.Expect(Row(page, "Kenji Tanaka")).ToHaveCountAsync(1, Counted);
            Assert.True(await page.Locator(Rows).CountAsync() > late);
            await KeepAsync(page, "reminder-rueckstand-alle");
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
    [InlineData("/tests", Rows, "tests")]
    [InlineData("/tests?tab=korrektur", Rows, "tests-korrektur")]
    [InlineData("/tests?tab=katalog", Rows, "tests-katalog")]
    [InlineData("/funk", Rows, "funk")]
    [InlineData("/wiedervorlagen", Rows, "wiedervorlagen")]
    [InlineData("/wiedervorlagen/rueckstand", Rows, "reminder-rueckstand")]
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
            var line = Line(page, "Falsch");
            await line.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .loesung")).ToBeVisibleAsync(Seen);
            await line.EvaluateAsync("e => e.scrollIntoView({ block: 'start', behavior: 'instant' })");
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), "Die Seite scrollt seitlich.");
            await KeepAsync(page, "handy-test-antwort");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // the line of the question in this state
    private static ILocator Line(IPage page, string state)
        => page.Locator("#inhalt .bogenzeilen .eintrag").Filter(new LocatorFilterOptions { Has = page.Locator(".urteil", new PageLocatorOptions { HasText = state }) });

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
