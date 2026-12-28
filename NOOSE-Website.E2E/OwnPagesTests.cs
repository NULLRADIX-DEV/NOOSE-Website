using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The Administration and the personal pages on the demo data; the demo account reads everything and changes nothing.</summary>
[Collection(E2ECollection.Name)]
public sealed class OwnPagesTests(E2EFixture fixture)
{
    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveAttributeOptions Marked = new() { Timeout = 15_000 };

    public static readonly TheoryData<string, string, string> Pages = new()
    {
        { "/administration", "Was ist gerade offen?", "verwaltung" },
        { "/administration/informationen", "Wie arbeitet die Administration?", "verwaltung-informationen" },
        { "/administration/chat", "Was gibt es zu besprechen?", "verwaltung-chat" },
        { "/administration/agents", "Wer gehört dazu?", "verwaltung-agenten" },
        { "/administration/beziehungen", "Wer steht sich nahe?", "verwaltung-beziehungen" },
        { "/administration/beurteilungen", "Wer braucht eine Beurteilung?", "verwaltung-beurteilungen" },
        { "/administration/versetzungen", "Wer soll wechseln?", "verwaltung-versetzungen" },
        { "/administration/auszeichnungen", "Wer verdient eine Ehrung?", "verwaltung-ehrungen" },
        { "/administration/dienstzeugnisse", "Wer hat ein Zeugnis?", "verwaltung-zeugnisse" },
        { "/administration/ermittlungsverfahren", "Gegen wen läuft etwas?", "verwaltung-verfahren" },
        { "/administration/verfuegungen", "Wie ging es aus?", "verwaltung-verfuegungen" },
        { "/administration/parlament", "Was fragt das Parlament?", "verwaltung-parlament" },
        { "/benachrichtigungen", "Was ist neu?", "meldungen" },
        { "/profil?tab=leistung", "Was hast du geschafft?", "profil-leistung" },
        { "/profil?tab=benachrichtigungen", "Was soll dich erreichen?", "profil-benachrichtigungen" },
        { "/profil?tab=textbausteine", "Was schreibst du immer wieder?", "profil-textbausteine" },
        { "/profil?tab=handy-app", "Das FIB in der Hosentasche?", "profil-handy" },
        { "/neuerungen", "Was hat sich geändert?", "neuerungen" },
        { "/feedback", "Was fällt dir auf?", "feedback" },
        { "/feedback?tab=eingang", "Was fällt den anderen auf?", "feedback-alle" },
        { "/akten", "Wen oder was suchst du?", "bereich-akten" },
        { "/leitung", "Was musst du regeln?", "bereich-leitung" },
    };

    [E2ETheory]
    [MemberData(nameof(Pages))]
    public async Task A_page_asks_its_question(string path, string question, string picture)
    {
        foreach (var phone in new[] { false, true })
        {
            var page = phone ? await fixture.NewPhonePageAsync(390, 844) : await fixture.NewPageAsync(1440, 900);
            try
            {
                await RecordLinks.OpenAsync(page, path);
                await Assertions.Expect(page.Locator("#inhalt h1").First).ToHaveTextAsync(question, Said);
                await Assertions.Expect(page.Locator("#inhalt [role=alert]")).ToHaveCountAsync(0, Counted);
                Assert.Equal(0, await page.Locator("#inhalt :is(.mud-table, .mud-paper, .mud-chip, .mud-alert):not(.hinweise *)").CountAsync());
                await UnfocusedAsync(page);
                if (!phone)
                {
                    // exactly one place in the side list
                    Assert.True(await page.Locator("#register .seiten [aria-current=page]").CountAsync() <= 1, "Seitenliste markiert mehrere");
                }
                await KeepAsync(page, phone ? $"{picture}-handy" : picture);
            }
            finally
            {
                await page.Context.CloseAsync();
            }
        }
    }

    [E2EFact]
    public async Task What_waits_leads_to_its_section()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/administration");
            var row = page.Locator("#inhalt .stand-liste a").First;
            await Assertions.Expect(row).ToBeVisibleAsync(Seen);
            var target = await row.GetAttributeAsync("href");
            await row.ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.EndsWith(target!, StringComparison.Ordinal));
            await Assertions.Expect(page.Locator($"#register a[href='{target}']")).ToHaveAttributeAsync("aria-current", "page", Marked);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/administration/ermittlungsverfahren", "verfahren-offen")]
    [InlineData("/administration/parlament", "anfrage")]
    public async Task A_row_opens_the_matter_in_full(string list, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, list);
            var row = page.Locator("#inhalt .zeile[data-id]").First;
            await Assertions.Expect(row).ToBeVisibleAsync(Seen);
            var address = await row.GetAttributeAsync("href");
            await RecordLinks.OpenAsync(page, address!);
            await Assertions.Expect(page.Locator("#inhalt .werdegang li")).ToHaveCountAsync(3, Counted);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToBeVisibleAsync(Seen);
            // reading along changes nothing
            await Assertions.Expect(page.Locator("#inhalt button.knopf")).ToHaveCountAsync(0, Counted);
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_inbox_puts_unread_first_and_filters_from_the_side()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/benachrichtigungen");
            await Assertions.Expect(page.Locator("#inhalt .meldungen h2").First).ToBeVisibleAsync(Seen);
            // the demo account has some, or it has read them all
            if (await page.Locator("#inhalt .meldungen .neu").CountAsync() > 0)
            {
                await Assertions.Expect(page.Locator("#inhalt .meldungen h2").First).ToHaveTextAsync("Neu", Said);
            }

            await page.Locator("#register button:has-text('Ungelesen')").ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.Contains("ungelesen=1", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt .meldungen li:not(.neu)")).ToHaveCountAsync(0, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_old_anchor_of_the_profile_still_opens_the_notifications()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/profil#benachrichtigungen");
            await Assertions.Expect(page.Locator("#inhalt h1").First).ToHaveTextAsync("Was soll dich erreichen?", Said);

            await page.Locator("#inhalt .sichten button:has-text('Arbeit')").ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .meldewahl li").First).ToBeVisibleAsync(Seen);
            // everyone shares the demo account
            Assert.Equal(0, await page.Locator("#inhalt .meldewahl :is(input, select):not([disabled])").CountAsync());
            await KeepAsync(page, "profil-meldewahl");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // the router gives the heading to screen readers, controls stay alone
    private static async Task UnfocusedAsync(IPage page)
        => Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement?.closest('#inhalt :is(input, textarea, select, button, a, [contenteditable])')"), "Die Seite nimmt sich den Fokus.");

    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "eigenes");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
