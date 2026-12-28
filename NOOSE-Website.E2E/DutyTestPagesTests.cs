using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Internal tests, the radio plan, the own follow-ups and the followed records on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class DutyTestPagesTests(E2EFixture fixture)
{
    private const string Rows = "#inhalt .zeilen .zeile[data-id]";
    private const string Table = "#inhalt .testtafel tbody tr:not([aria-hidden])";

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
            await Assertions.Expect(TableRow(page, "Specht")).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#register .seiten a[href^='/tests']")).ToHaveCountAsync(2, Counted);
            await UnfocusedAsync(page);
            await KeepAsync(page, "tests");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_assignments_are_one_table_with_its_filters_above()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests?tab=korrektur");
            await Assertions.Expect(TableRow(page, "Specht")).ToHaveCountAsync(1, Counted);
            Assert.Equal(["Agent", "Test", "Fällig", "Stand", "Ergebnis", "Aktion"],
                await page.Locator("#inhalt .testtafel thead th").EvaluateAllAsync<string[]>("all => all.map(e => e.textContent.trim())"));
            // the demo account reads only
            await Assertions.Expect(page.Locator("#inhalt .testtafel tbody button")).ToHaveCountAsync(0);
            await UnfocusedAsync(page);
            await KeepAsync(page, "tests-korrektur");

            await page.Locator("#inhalt .testwahl label").Filter(new LocatorFilterOptions { HasText = "Offen" }).ClickAsync();
            await Assertions.Expect(TableRow(page, "Reiher")).ToHaveCountAsync(1, Counted);
            await KeepAsync(page, "tests-offen");
            await page.Locator("#inhalt .testwahl label").Filter(new LocatorFilterOptions { HasText = "Alle" }).ClickAsync();
            await Assertions.Expect(TableRow(page, "Eule")).Not.ToHaveCountAsync(0, Counted);
            await KeepAsync(page, "tests-alle");

            await page.Locator("#q").FillAsync("reiher");
            await Assertions.Expect(TableRow(page, "Eule")).ToHaveCountAsync(0, Counted);
            await Assertions.Expect(TableRow(page, "Reiher")).Not.ToHaveCountAsync(0, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_hand_in_shows_every_question_open_below_the_other()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await OpenCorrectionAsync(page, "/tests?tab=korrektur", "Specht");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Funk im Einsatz", Said);
            await Assertions.Expect(page.Locator("#inhalt .fragenliste .frage")).ToHaveCountAsync(4, Counted);
            Assert.Equal(["Falsch", "Offen", "Richtig", "Teilweise"],
                (await page.Locator("#inhalt .frage .bogenkopf .standwort").AllInnerTextsAsync()).Select(t => t.Trim()).Order(StringComparer.Ordinal));
            Assert.Equal(["1", "2", "3", "4"], await page.Locator("#inhalt .fragennr").EvaluateAllAsync<string[]>("all => all.map(e => e.lastChild.textContent.trim())"));
            // the head says points, percent and where it is passed
            await Assertions.Expect(page.Locator("#inhalt .erreicht")).ToContainTextAsync("2 von 9 Punkten", Holds);
            await Assertions.Expect(page.Locator("#inhalt .testfeld > .punktbalken i")).ToHaveCountAsync(1, Counted);
            // no points for who only reads
            await Assertions.Expect(page.Locator("#inhalt .noten")).ToHaveCountAsync(0);
            await KeepAsync(page, "test-abgabe");
            await KeepAsync(page, "test-abgabe-ganz", true);

            await page.Locator("#inhalt .testfilter label").Filter(new LocatorFilterOptions { HasText = "Falsch" }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .fragenliste .frage")).ToHaveCountAsync(1, Counted);
            await KeepAsync(page, "test-abgabe-falsch");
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
            await OpenCorrectionAsync(page, "/tests?tab=korrektur", "Specht");
            var wrong = page.Locator("#inhalt .frage").Filter(new LocatorFilterOptions { Has = page.Locator(".bogenkopf .standwort", new PageLocatorOptions { HasText = "Falsch" }) });

            var right = wrong.Locator(".antwortbild .gilt");
            await Assertions.Expect(right).ToContainTextAsync("Deinen Codenamen", Holds);
            await Assertions.Expect(right).ToContainTextAsync("Richtig", Holds);
            Assert.Equal("rgb(250, 250, 251)", await right.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
            Assert.Equal("rgb(12, 12, 13)", await right.EvaluateAsync<string>("e => getComputedStyle(e).color"));
            var slip = wrong.Locator(".antwortbild .daneben");
            await Assertions.Expect(slip).ToContainTextAsync("Angekreuzt", Holds);
            Assert.Contains("line-through", await slip.Locator(".a").EvaluateAsync<string>("e => getComputedStyle(e).textDecorationLine"), StringComparison.Ordinal);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_test_editor_marks_the_right_answers_and_holds_the_settings_beside_them()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await OpenCorrectionAsync(page, "/tests?tab=katalog", "Funk im Einsatz");
            await Assertions.Expect(page.Locator("#inhalt .antwortbild")).ToHaveCountAsync(3, Counted);
            Assert.Equal("Deinen Codenamen", (await page.Locator("#inhalt .antwortbild .gilt .a").First.InnerTextAsync()).Trim());
            Assert.Equal(["Einstellungen", "Fragen je Versuch"], (await page.Locator("#inhalt .seitlich h2").AllInnerTextsAsync()).Select(t => t.Trim()));
            Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('.fragenliste').getBoundingClientRect().right < document.querySelector('.seitlich').getBoundingClientRect().left"), "Die Einstellungen stehen nicht neben den Fragen.");
            await KeepAsync(page, "test-vorlage");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_corrected_test_shows_its_result_and_its_answers_on_demand()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await OpenCorrectionAsync(page, "/tests?tab=korrektur&stand=korrigiert", "Eule");
            await Assertions.Expect(page.Locator("#inhalt .erreicht .standwort").First).ToContainTextAsync("Bestanden", Holds);
            await Assertions.Expect(page.Locator("#inhalt .frage")).ToHaveCountAsync(0, Counted);
            await KeepAsync(page, "test-korrigiert");
            await page.Locator("#inhalt button").Filter(new LocatorFilterOptions { HasText = "Antworten ansehen" }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .frage").First).ToBeVisibleAsync(Seen);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_catalogue_is_a_table()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests?tab=katalog");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was prüfen wir?", Said);
            await Assertions.Expect(TableRow(page, "Funk im Einsatz")).ToHaveCountAsync(1, Counted);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), "Die Seite scrollt seitlich.");
            await UnfocusedAsync(page);
            await KeepAsync(page, "tests-katalog");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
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

    // the demo account cannot take a test, so sheet and script get a questionnaire of their own
    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task While_a_test_is_taken_the_bar_stays_and_a_number_leads_to_its_question(bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(390, 844) : await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tests");
            await Assertions.Expect(TableRow(page, "Specht")).ToHaveCountAsync(1, Counted);
            await page.EvaluateAsync("""
                async () => {
                  const fields = Array.from({ length: 12 }, (_, i) => `<section class="testfeld" id="probe-${i + 1}"><header class="fragekopf"><span class="fragennr">${i + 1}</span>
                    <h2>Was sagst du zuerst, wenn du den Kanal betrittst?</h2><span class="rechts">Pflicht</span></header><fieldset class="antworten">
                    ${['Deinen Codenamen', 'Deinen Standort'].map(t => `<label class="gruppe"><input type="radio" name="p${i}"><span class="t">${t}</span></label>`).join('')}</fieldset></section>`);
                  const box = document.querySelector('#inhalt .testseite');
                  box.id = 'probe';
                  box.innerHTML = `<h1 class="mittel">Funk im Einsatz</h1><div class="pruefleiste"><span class="zahl">2 von 12 beantwortet</span><span class="uhr">Noch 24 Minuten</span>
                    <span class="gesichert">Zwischenstand gespeichert, 16:20 Uhr</span><span class="punktbalken" style="--voll:16%"></span></div>
                    <div class="pruefung"><div class="wasser"><div>${'<span>Specht 28.12.2026</span>'.repeat(40)}</div></div>
                    <nav class="fragennavi">${fields.map((_, i) => `<button type="button" data-zu="probe-${i + 1}">${i + 1}</button>`).join('')}</nav><div class="fragenliste">${fields.join('')}</div></div>
                    <div class="testschluss"><span class="standwort">Zehn Pflichtfragen sind noch offen.</span><span class="fort"></span><button type="button" class="knopf">Test abgeben</button></div>`;
                  const script = await import('/js/pruefung.js');
                  script.wege('probe');
                }
                """);
            await KeepAsync(page, phone ? "handy-test-ablegen" : "test-ablegen");

            await page.Locator("#inhalt .fragennavi button").Nth(8).ClickAsync();
            // below the bar and above the closing line, all three in view
            await page.WaitForFunctionAsync("""
                () => {
                  const box = s => document.querySelector(s).getBoundingClientRect();
                  const [bar, question, end] = [box('.pruefleiste'), box('#probe-9'), box('.testschluss')];
                  return bar.top >= 0 && question.top >= bar.bottom - 1 && question.top < end.top && end.bottom <= innerHeight;
                }
                """, null, new PageWaitForFunctionOptions { Timeout = 15_000 });
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), "Die Seite scrollt seitlich.");
            // the name still lies over what is seen
            Assert.True(await page.EvaluateAsync<bool>("() => { const r = document.querySelector('.wasser').getBoundingClientRect(); return r.top <= 1 && r.bottom >= innerHeight - 1; }"), "Das Wasserzeichen bleibt zurück.");
            await KeepAsync(page, phone ? "handy-test-ablegen-mitte" : "test-ablegen-mitte");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/tests", Table, "tests")]
    [InlineData("/tests?tab=korrektur", Table, "tests-korrektur")]
    [InlineData("/tests?tab=katalog", Table, "tests-katalog")]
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
    public async Task On_a_phone_a_hand_in_keeps_its_order_in_one_column()
    {
        var page = await fixture.NewPhonePageAsync(390, 844);
        try
        {
            await OpenCorrectionAsync(page, "/tests?tab=korrektur", "Specht");
            await Assertions.Expect(page.Locator("#inhalt .fragenliste .frage")).ToHaveCountAsync(4, Counted);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), "Die Seite scrollt seitlich.");
            await KeepAsync(page, "handy-test-abgabe");
            await page.Locator("#inhalt .frage").Nth(1).EvaluateAsync("e => e.scrollIntoView({ block: 'start', behavior: 'instant' })");
            await KeepAsync(page, "handy-test-antwort");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static ILocator TableRow(IPage page, string text) => page.Locator(Table).Filter(new LocatorFilterOptions { HasText = text });

    private static ILocator Row(IPage page, string text) => page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = text });

    // the last cell leads to the correction, the first of the catalogue to its test
    private static async Task OpenCorrectionAsync(IPage page, string list, string text)
    {
        await RecordLinks.OpenAsync(page, list);
        var path = await TableRow(page, text).First.Locator("a[href^='/tests/korrektur/'], a[href^='/bewerbungs-tests/']").First
            .GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        await RecordLinks.OpenAsync(page, path!);
        await Assertions.Expect(page.Locator("#inhalt [data-geladen=true]").First).ToBeVisibleAsync(Seen);
    }

    // the router gives the heading to screen readers, controls stay alone
    private static async Task UnfocusedAsync(IPage page)
        => Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement?.closest('#inhalt :is(input, textarea, select, button, a, [contenteditable])')"), "Die Seite nimmt sich den Fokus.");

    private static async Task KeepAsync(IPage page, string name, bool whole = false)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "dienst");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png"), FullPage = whole });
    }
}
