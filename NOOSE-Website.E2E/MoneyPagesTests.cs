using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Cash, funding, food and absences on the demo data; the demo account reads everything and changes nothing.</summary>
[Collection(E2ECollection.Name)]
public sealed class MoneyPagesTests(E2EFixture fixture)
{
    private const string Rows = "#inhalt .zeilen a.zeile";

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };

    // what the address opens, its question and whether it stays on one screen
    [E2ETheory]
    [InlineData("/kasse", "Wie viel ist in der Kasse?", "kasse", false)]
    [InlineData("/kasse?tab=schwarzgeld", "Wie viel ist in der Kasse?", "kasse-schwarzgeld", false)]
    [InlineData("/kasse?tab=kopfgeld", "Reicht es für das Kopfgeld?", "kasse-kopfgeld", true)]
    [InlineData("/kasse?tab=vorlagen", "Was buchen wir immer wieder?", "kasse-vorlagen", true)]
    [InlineData("/finanzierungen", "Was kannst du dir noch holen?", "finanzierungen", true)]
    [InlineData("/finanzierungen?tab=alle", "Wer braucht Geld wofür?", "finanzierungen-alle", false)]
    [InlineData("/finanzierungen?tab=katalog", "Was zahlt das FIB?", "finanzierungen-katalog", true)]
    [InlineData("/finanzierungen?tab=budgets", "Wer hat noch wie viel übrig?", "finanzierungen-budgets", true)]
    [InlineData("/verpflegung", "Was steht dir noch zu?", "verpflegung", true)]
    [InlineData("/verpflegung?tab=alle", "Wer braucht etwas zu essen?", "verpflegung-alle", false)]
    [InlineData("/verpflegung?tab=katalog", "Was gibt es zu essen?", "verpflegung-katalog", true)]
    [InlineData("/verpflegung?tab=limits", "Wem steht diese Woche noch etwas zu?", "verpflegung-limits", true)]
    [InlineData("/abmeldungen", "Wer fehlt gerade?", "abmeldungen", true)]
    [InlineData("/abmeldungen?tab=meine", "Wann bist du weg?", "abmeldungen-meine", true)]
    [InlineData("/abmeldungen?tab=uebersicht", "Was hat noch niemand gesehen?", "abmeldungen-kenntnis", false)]
    [InlineData("/abmeldungen?tab=anwesenheit", "Wer fehlt unentschuldigt?", "abmeldungen-anwesenheit", true)]
    public async Task A_page_asks_its_question(string path, string question, string picture, bool still)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, path);
            await Assertions.Expect(page.Locator("#inhalt h1").First).ToHaveTextAsync(question, Said);
            await Assertions.Expect(page.Locator("#inhalt [aria-busy]")).ToHaveCountAsync(0, Counted);
            await Assertions.Expect(page.Locator("#register a[aria-current='page']")).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#inhalt [role=alert]")).ToHaveCountAsync(0, Counted);
            // the demo account gets no control that would fail
            await Assertions.Expect(page.Locator("#inhalt .knopf")).ToHaveCountAsync(0, Counted);
            if (still)
            {
                await StillAsync(page);
            }
            await UnfocusedAsync(page);
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_cash_tells_its_amount_and_every_booking_its_balance()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/kasse");
            await Assertions.Expect(page.Locator("#inhalt .tageswert b")).ToContainTextAsync("$", Holds);
            await Assertions.Expect(page.Locator("#inhalt h2.klein").First).ToBeVisibleAsync(Seen);
            var booking = page.Locator("#inhalt .eintrag").Filter(new LocatorFilterOptions { HasText = "Schießbahn für den Lehrgang" });
            await Assertions.Expect(booking.Locator(".betrag")).ToContainTextAsync("22.000", Holds);
            await booking.HoverAsync();
            await Assertions.Expect(page.Locator("#vorschau")).ToContainTextAsync("Danach in der Kasse", Holds);
            await KeepAsync(page, "kasse-buchung-gezeigt");

            await booking.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt [data-geladen='true']")).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToContainTextAsync("22.000", Holds);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("bezahlt aus dem Grüngeld", Holds);
            await StillAsync(page);
            await UnfocusedAsync(page);
            await KeepAsync(page, "buchung");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/finanzierungen?tab=alle", "Luchs", "Positionen,Begründung,Zuletzt passiert,Eckdaten", "auf eine Entscheidung", "antrag")]
    [InlineData("/verpflegung?tab=alle", "Wolf", "Positionen,Begründung,Zuletzt passiert,Eckdaten", "auf eine Entscheidung", "anforderung")]
    public async Task A_request_shows_one_topic_at_a_time(string list, string agent, string topics, string sentence, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, list);
            // what waits longest stands first
            await page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = agent }).First.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt [data-geladen='true']")).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync(sentence, Holds);
            var tabs = page.Locator("#inhalt .sichten button");
            await Assertions.Expect(tabs).ToHaveCountAsync(topics.Split(',').Length, Counted);
            await StillAsync(page);
            await UnfocusedAsync(page);
            await KeepAsync(page, picture);

            await tabs.Filter(new LocatorFilterOptions { HasText = "Begründung" }).ClickAsync();
            await Assertions.Expect(page.Locator("#sicht")).ToContainTextAsync("Wofür", Holds);
            await StillAsync(page);
            await KeepAsync(page, $"{picture}-begruendung");

            // reading along decides nothing
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Entscheiden" })).ToHaveCountAsync(0, Counted);
            await page.Locator("#register a").Filter(new LocatorFilterOptions { HasText = picture == "antrag" ? "Antrag" : "Anforderung" }).Last.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync("Was genau", Holds);
            await KeepAsync(page, $"{picture}-ganz");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_months_of_the_absences_can_be_turned()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/abmeldungen");
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("Luchs", Holds);
            var shown = await page.Locator("#inhalt .monatswahl .t").InnerTextAsync();

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Nächster Monat" }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .monatswahl .t")).Not.ToHaveTextAsync(shown, Said);
            await page.WaitForURLAsync(u => u.Contains("monat=", StringComparison.Ordinal), new PageWaitForURLOptions { Timeout = 15_000 });
            await StillAsync(page);
            await KeepAsync(page, "abmeldungen-naechster-monat");

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Heute", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .monatswahl .t")).ToHaveTextAsync(shown, Said);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/kasse/buchung/neu", "#b-betrag")]
    public async Task A_page_without_right_is_not_reachable_by_address(string path, string field)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, path);
            await Assertions.Expect(page.Locator(field)).ToHaveCountAsync(0, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/abmeldungen/uebersicht", "Was hat noch niemand gesehen?")]
    [InlineData("/kasse?tab=gibt-es-nicht", "Wie viel ist in der Kasse?")]
    public async Task An_old_or_unknown_address_leads_somewhere(string path, string question)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, path);
            await Assertions.Expect(page.Locator("#inhalt h1").First).ToHaveTextAsync(question, Said);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Statistics_and_trash_open_in_their_own_area()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/kasse?tab=statistik");
            await page.WaitForURLAsync(u => u.Contains("/statistik?tab=kasse", StringComparison.Ordinal), new PageWaitForURLOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, "/finanzierungen?tab=papierkorb");
            await page.WaitForURLAsync(u => u.Contains("/papierkorb?tab=finanzierungen", StringComparison.Ordinal), new PageWaitForURLOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/kasse", "kasse")]
    [InlineData("/kasse?tab=kopfgeld", "kasse-kopfgeld")]
    [InlineData("/kasse?tab=vorlagen", "kasse-vorlagen")]
    [InlineData("/finanzierungen", "finanzierungen")]
    [InlineData("/finanzierungen?tab=alle", "finanzierungen-alle")]
    [InlineData("/finanzierungen?tab=katalog", "finanzierungen-katalog")]
    [InlineData("/finanzierungen?tab=budgets", "finanzierungen-budgets")]
    [InlineData("/verpflegung", "verpflegung")]
    [InlineData("/verpflegung?tab=katalog", "verpflegung-katalog")]
    [InlineData("/verpflegung?tab=limits", "verpflegung-limits")]
    [InlineData("/abmeldungen", "abmeldungen")]
    [InlineData("/abmeldungen?tab=meine", "abmeldungen-meine")]
    [InlineData("/abmeldungen?tab=uebersicht", "abmeldungen-kenntnis")]
    [InlineData("/abmeldungen?tab=anwesenheit", "abmeldungen-anwesenheit")]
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

    // the router gives the heading to screen readers, controls stay alone
    private static async Task UnfocusedAsync(IPage page)
        => Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement?.closest('#inhalt :is(input, textarea, select, button, a, [contenteditable])')"), "Die Seite nimmt sich den Fokus.");

    // the page itself never scrolls
    private static Task StillAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollHeight <= window.innerHeight", null,
            new PageWaitForFunctionOptions { Timeout = 15_000 });

    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "geld");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
