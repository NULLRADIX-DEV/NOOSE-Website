using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Approvals, accounts, tickets and trash on the demo data; the demo account reads everything and changes nothing.</summary>
[Collection(E2ECollection.Name)]
public sealed class LeadPagesTests(E2EFixture fixture)
{
    private const string Rows = "#inhalt .zeilen .zeile[data-id]";

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveAttributeOptions Marked = new() { Timeout = 15_000 };

    [E2ETheory]
    [InlineData("/admin/agenten", "Wer darf was?", "agenten")]
    [InlineData("/admin/agenten?tab=gesperrt", "Wer ist ausgesperrt?", "agenten-gesperrt")]
    [InlineData("/admin/agenten?tab=teamleitung", "Wer schaut nur zu?", "agenten-teamleitung")]
    [InlineData("/admin/agenten?tab=partner", "Wer liest von außen mit?", "agenten-partner")]
    [InlineData("/admin/agenten?tab=gekuendigt", "Wer ist gegangen?", "agenten-gekuendigt")]
    [InlineData("/tickets", "Wer braucht eine Antwort?", "tickets")]
    [InlineData("/tickets?tab=offen", "Was hat noch niemand angefasst?", "tickets-offen")]
    [InlineData("/tickets?tab=geschlossen", "Was ist erledigt?", "tickets-geschlossen")]
    [InlineData("/tickets?tab=beteiligt", "Woran bist du beteiligt?", "tickets-beteiligt")]
    [InlineData("/papierkorb", "Was kam weg?", "papierkorb")]
    [InlineData("/papierkorb?tab=aufgaben", "Was kam weg?", "papierkorb-aufgaben")]
    [InlineData("/papierkorb?arten=alle", "Was kam weg?", "papierkorb-alle-arten")]
    public async Task A_list_asks_its_question(string path, string question, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, path);
            await Assertions.Expect(page.Locator("#inhalt h1").First).ToHaveTextAsync(question, Said);
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#inhalt [role=alert]")).ToHaveCountAsync(0, Counted);
            // the demo account brings nothing back
            await Assertions.Expect(page.Locator("#inhalt .zurueck")).ToHaveCountAsync(0, Counted);
            await UnfocusedAsync(page);
            await page.Locator(Rows).First.HoverAsync();
            await Assertions.Expect(page.Locator("#vorschau p").First).ToBeVisibleAsync(Seen);
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task One_waits_large_and_the_arrow_keys_bring_the_next()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/admin/freigaben");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wer wartet auf dich?", Said);
            var name = page.Locator("#inhalt .gesuch");
            await Assertions.Expect(name).ToBeVisibleAsync(Seen);
            var others = page.Locator("#register .wartende button");
            await Assertions.Expect(others.First).ToBeVisibleAsync(Seen);
            Assert.True(await others.CountAsync() >= 6, "zu wenige Anträge in den Demo-Daten");
            // reading along decides nothing
            await Assertions.Expect(page.Locator("#inhalt .knopf")).ToHaveCountAsync(0, Counted);
            await StillAsync(page);
            await UnfocusedAsync(page);
            await KeepAsync(page, "freigaben");

            await Assertions.Expect(others.Nth(0)).ToHaveAttributeAsync("aria-pressed", "true", Marked);
            await page.Keyboard.PressAsync("ArrowDown");
            await Assertions.Expect(others.Nth(1)).ToHaveAttributeAsync("aria-pressed", "true", Marked);
            await RecordLinks.AddressAsync(page, u => u.Contains("eintrag=", StringComparison.Ordinal));
            await page.Keyboard.PressAsync("ArrowUp");
            await Assertions.Expect(others.Nth(0)).ToHaveAttributeAsync("aria-pressed", "true", Marked);

            // every kind fits on one screen
            var count = await others.CountAsync();
            for (var i = 0; i < count; i++)
            {
                await others.Nth(i).ClickAsync();
                await Assertions.Expect(others.Nth(i)).ToHaveAttributeAsync("aria-pressed", "true", Marked);
                await StillAsync(page);
                await KeepAsync(page, $"freigaben-{i:00}");
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("demo-agent-falke", "Falke", "konto-fuehrung")]
    [InlineData("demo-agent-eule", "Eule", "konto-agent")]
    [InlineData("demo-agent-uhu", "Uhu", "konto-teamleitung")]
    [InlineData("demo-agent-kraehe", "Krähe", "konto-gesperrt")]
    [InlineData("demo-partner-kiebitz", "Kiebitz", "konto-partner")]
    public async Task An_account_says_what_it_may_do(string id, string name, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, $"/admin/agenten?konto={id}");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(name, Said);
            await Assertions.Expect(page.Locator("#inhalt .rechte .eintrag").First).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#register a[aria-current='page']")).Not.ToHaveCountAsync(0, Counted);
            // nothing to change for who only reads
            await Assertions.Expect(page.Locator("#inhalt button")).ToHaveCountAsync(0, Counted);
            await StillAsync(page);
            await UnfocusedAsync(page);
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_ticket_is_a_quiet_talk_with_its_facts_beside_it()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tickets?art=extern");
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await page.Locator(Rows).First.ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath.Length > "/tickets/".Length);
            await Assertions.Expect(page.Locator("#inhalt .ticket-lage .kern")).ToBeVisibleAsync(Seen);

            var outside = page.GetByRole(AriaRole.Tab, new PageGetByRoleOptions { Name = "Mit dem Bürger" });
            var inside = page.GetByRole(AriaRole.Tab, new PageGetByRoleOptions { Name = "Nur im Haus" });
            await outside.ClickAsync();
            await Assertions.Expect(page.Locator("#gespraech-buerger .rede").Last).ToBeInViewportAsync(new LocatorAssertionsToBeInViewportOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#gespraech-intern")).ToBeHiddenAsync();
            // the demo account writes nowhere
            await Assertions.Expect(page.Locator("#inhalt .antwortfeld")).ToHaveCountAsync(0, Counted);
            await StillAsync(page);
            await KeepAsync(page, "ticket");

            await inside.ClickAsync();
            await Assertions.Expect(page.Locator("#gespraech-intern")).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#gespraech-buerger")).ToBeHiddenAsync();
            await StillAsync(page);
            await KeepAsync(page, "ticket-im-haus");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_ticket_of_the_house_has_one_thread_and_its_reminders_a_page()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/tickets?art=intern");
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await page.Locator(Rows).First.ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath.Length > "/tickets/".Length);
            await Assertions.Expect(page.Locator("#gespraech-intern")).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#inhalt [role=tab]")).ToHaveCountAsync(0, Counted);
            await StillAsync(page);
            await KeepAsync(page, "ticket-intern");

            await page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "Erinnerungen" }).ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.Contains("tab=wiedervorlagen", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt")).ToContainTextAsync("Woran willst du erinnert werden?", Holds);
            await KeepAsync(page, "ticket-erinnerungen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_trash_leads_from_all_kinds_to_one()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/papierkorb");
            await Assertions.Expect(page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = "Mara Lindholm" })).ToContainTextAsync("Falke", Holds);
            await page.Locator("#register a").Filter(new LocatorFilterOptions { HasText = "Fraktionen" }).Last.ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.Contains("tab=fraktionen", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = "Nordkai Logistik" })).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = "Mara Lindholm" })).ToHaveCountAsync(0, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/admin/agenten?tab=gibt-es-nicht", "Wer darf was?")]
    [InlineData("/tickets?tab=gibt-es-nicht", "Wer braucht eine Antwort?")]
    [InlineData("/papierkorb?tab=gibt-es-nicht", "Was kam weg?")]
    [InlineData("/admin/freigaben?eintrag=konto-gibt-es-nicht", "Wer wartet auf dich?")]
    public async Task An_unknown_address_leads_somewhere(string path, string question)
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

    [E2ETheory]
    [InlineData("/tickets/gibt-es-nicht", "Dieses Ticket gibt es nicht, oder es ist nicht für dich bestimmt.")]
    [InlineData("/admin/agenten?konto=gibt-es-nicht", "Dieses Konto gibt es nicht mehr.")]
    public async Task A_record_without_right_is_not_reachable_by_address(string path, string words)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, path);
            await Assertions.Expect(page.Locator("#inhalt")).ToContainTextAsync(words, Holds);
            await StillAsync(page);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/admin/freigaben", "freigaben")]
    [InlineData("/admin/agenten", "agenten")]
    [InlineData("/admin/agenten?tab=partner", "agenten-partner")]
    [InlineData("/admin/agenten?konto=demo-agent-falke", "konto")]
    [InlineData("/tickets", "tickets")]
    [InlineData("/tickets?tab=beteiligt", "tickets-beteiligt")]
    [InlineData("/papierkorb", "papierkorb")]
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
    public async Task A_ticket_fits_on_a_phone()
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, "/tickets");
            var ticket = await RecordLinks.FindDetailPathAsync(page, "/tickets/");
            Assert.True(ticket is not null, "kein Ticket in den Demo-Daten");
            await RecordLinks.OpenAsync(page, ticket!);
            await Assertions.Expect(page.Locator("#inhalt .ticket-lage")).ToBeVisibleAsync(Seen);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, new PageWaitForFunctionOptions { Timeout = 15_000 });
            await KeepAsync(page, "handy-ticket");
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
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "leitung");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
