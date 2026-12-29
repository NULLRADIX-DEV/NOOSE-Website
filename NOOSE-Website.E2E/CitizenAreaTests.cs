using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Own area, application, sign in and legal texts on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class CitizenAreaTests(E2EFixture fixture)
{
    private const string MineArea = "#zeile-1 a[data-bereich='Mein Bereich'][role='button']";
    private const string Still = ".nr[data-amt].calm";

    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Told = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };

    // swallowed text
    private const string SwallowedScript = """
        () => [...document.querySelectorAll('#inhalt *')].filter(el => {
          if (el.matches('input, textarea, select, option') || el.closest('.visually-hidden') || el.clientWidth <= 1) return false;
          const s = getComputedStyle(el), cut = v => v === 'hidden' || v === 'clip';
          return (cut(s.overflowX) && el.scrollWidth > el.clientWidth + 1 || cut(s.overflowY) && el.scrollHeight > el.clientHeight + 1)
            && el.innerText.trim() !== '';
        }).map(el => el.tagName.toLowerCase() + '.' + el.className + ' ' + el.innerText.trim().slice(0, 40))
        """;

    private Task<IPage> NewAsync(bool phone) => phone ? fixture.NewPhonePageAsync(390, 844) : fixture.NewPageAsync(1440, 900);

    private static string Path(IPage page) => new Uri(page.Url).AbsolutePath;

    private static async Task PictureAsync(IPage page, string name, bool phone)
    {
        await page.WaitForTimeoutAsync(1200);
        var folder = System.IO.Path.Combine(E2EFixture.ArtifactsDirectory, "buerger");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = System.IO.Path.Combine(folder, $"{name}{(phone ? "-handy" : string.Empty)}.png") });
    }

    private static async Task SoundAsync(IPage page)
    {
        await Assertions.Expect(page.Locator("h1")).ToHaveCountAsync(1, Counted);
        await Assertions.Expect(page.Locator("#inhalt :is(.mud-table, .mud-paper, .mud-chip, .mud-alert)")).ToHaveCountAsync(0, Counted);
        var measured = await OverflowProbe.MeasureAsync(page);
        Assert.True(measured.Fits, $"{page.Url}: {measured.ScrollWidth}px: {string.Join("; ", measured.Offenders)}");
        Assert.Empty(await page.EvaluateAsync<string[]>(SwallowedScript));
    }

    // lost before circuit
    private static async Task UntilAsync(IPage page, Func<Task> act, Func<Task<bool>> done)
    {
        var until = Environment.TickCount64 + 15_000;
        do
        {
            await act();
            await page.WaitForTimeoutAsync(500);
            if (await done())
            {
                return;
            }
        }
        while (Environment.TickCount64 < until);
        Assert.Fail($"{page.Url} did not answer");
    }

    public static TheoryData<string, string, string, string?, bool> Pages()
    {
        // legal: no amt.js
        (string Address, string Name, string Heading, string? Drawn)[] pages =
        [
            ("/buerger", "bereich", "Willkommen", MineArea),
            ("/buerger/hinweise", "hinweise", "Was wurde aus Ihren Hinweisen?", MineArea),
            ("/buerger/tickets", "tickets", "Was hat die Führung geantwortet?", MineArea),
            ("/buerger/einspruch", "einspruch", "Suchen wir Sie zu Unrecht?", MineArea),
            ("/buerger/profil", "konto", "Wie heißen Sie?", MineArea),
            ("/Account/Login", "anmelden", "Anmelden", Still),
            ("/Account/Ausstehend", "ausstehend", "Konto wartet auf Freigabe", Still),
            ("/Account/Gesperrt", "gesperrt", "Konto gesperrt", Still),
            ("/Account/Gesperrt?grund=gekuendigt", "gekuendigt", "Konto gekündigt", Still),
            ("/datenschutz", "datenschutz", "Datenschutzerklärung", null),
            ("/nutzungsbedingungen", "nutzung", "Nutzungsbedingungen", null),
        ];
        var data = new TheoryData<string, string, string, string?, bool>();
        foreach (var (address, name, heading, drawn) in pages)
        {
            data.Add(address, name, heading, drawn, false);
            data.Add(address, name, heading, drawn, true);
        }
        return data;
    }

    [E2ETheory]
    [MemberData(nameof(Pages))]
    public async Task Every_page_answers_its_question(string address, string name, string heading, string? drawn, bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(heading, Said);
            if (drawn is not null)
            {
                await Assertions.Expect(page.Locator(drawn)).ToHaveCountAsync(1, Counted);
            }
            await SoundAsync(page);
            await PictureAsync(page, name, phone);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    public static TheoryData<string, string, string, string, bool> Turned()
    {
        (string Address, string Landing, string Name, string Heading)[] pages =
        [
            ("/buerger/hinweise/FIB-H-1999-9999", "/buerger/hinweise", "hinweis-fremd", "Was wurde aus Ihren Hinweisen?"),
            ("/buerger/tickets/FIB-T-1999-9999", "/buerger/tickets", "ticket-fremd", "Was hat die Führung geantwortet?"),
            ("/portal", "/karriere", "portal", "Wollen Sie zu uns?"),
            ("/portal/status", "/karriere", "portal-status", "Wollen Sie zu uns?"),
            ("/portal/test", "/karriere", "portal-test", "Wollen Sie zu uns?"),
            ("/portal/test/unbekannt", "/karriere", "portal-test-eins", "Wollen Sie zu uns?"),
        ];
        var data = new TheoryData<string, string, string, string, bool>();
        foreach (var (address, landing, name, heading) in pages)
        {
            data.Add(address, landing, name, heading, false);
            data.Add(address, landing, name, heading, true);
        }
        return data;
    }

    [E2ETheory]
    [MemberData(nameof(Turned))]
    public async Task A_page_without_anything_to_show_leads_on(string address, string landing, string name, string heading, bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == landing);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(heading, Said);
            await SoundAsync(page);
            await PictureAsync(page, name, phone);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_overview_shows_the_rows_of_an_agent_without_a_name(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/buerger");
            var rows = page.Locator("#inhalt ul.eintraege a.eintrag");
            await Assertions.Expect(rows).ToHaveCountAsync(4, Counted);
            Assert.Equal(["/buerger/hinweise", "/buerger/tickets", "/buerger/einspruch", "/buerger/profil"],
                await rows.EvaluateAllAsync<string[]>("all => all.map(a => a.getAttribute('href'))"));
            await Assertions.Expect(rows.Nth(0)).ToContainTextAsync("Sie haben noch keinen gegeben.", Told);
            await Assertions.Expect(rows.Nth(3)).ToContainTextAsync("Name fehlt", Told);

            // back inside
            if (phone)
            {
                await page.Locator("details[data-werk='menue'] > summary").ClickAsync();
                await Assertions.Expect(page.Locator("#baum a[href='/dashboard']")).ToBeVisibleAsync(Seen);
                await PictureAsync(page, "menue", phone);
            }
            else
            {
                await Assertions.Expect(page.Locator("#kopf a[href='/dashboard']")).ToBeVisibleAsync(Seen);
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tips_and_tickets_are_empty_and_a_ticket_can_be_begun(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/buerger/hinweise");
            await Assertions.Expect(page.Locator("#inhalt")).ToContainTextAsync("Sie haben noch keinen Hinweis gegeben.", Told);
            await Assertions.Expect(page.Locator("#inhalt a.knopf[href='/hinweis']")).ToHaveTextAsync("Neuen Hinweis geben", Said);

            await RecordLinks.OpenAsync(page, "/buerger/tickets");
            await Assertions.Expect(page.Locator("#inhalt")).ToContainTextAsync("Sie haben noch kein Ticket eröffnet.", Told);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Internes Ticket" })).ToBeVisibleAsync(Seen);

            // never sent
            var sheet = page.Locator(".mud-dialog");
            var begin = page.GetByRole(AriaRole.Button, new() { Name = "Neues Ticket" });
            await UntilAsync(page, async () =>
            {
                if (await sheet.CountAsync() == 0)
                {
                    await begin.ClickAsync();
                }
            }, async () => await sheet.CountAsync() > 0);
            await Assertions.Expect(sheet).ToContainTextAsync("Worum geht es?", Told);
            await Assertions.Expect(sheet.Locator("#ticket-betreff")).ToBeVisibleAsync(Seen);
            await PictureAsync(page, "ticket-neu", phone);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_objection_form_answers_a_case_number(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/buerger/einspruch");
            var number = page.Locator("#akz");
            var answer = page.Locator("#akz ~ p[role='status']");
            await Assertions.Expect(answer).ToHaveTextAsync("Es steht auf dem Steckbrief.", Said);
            await UntilAsync(page, async () =>
            {
                await number.FillAsync(string.Empty);
                await number.FillAsync("FIB-FA-1999-9999");
                await number.PressAsync("Tab");
            }, async () => (await answer.TextContentAsync())!.Contains("keine laufende Ausschreibung", StringComparison.Ordinal));
            await PictureAsync(page, "einspruch-unbekannt", phone);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_demo_only_reads_its_account()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await RecordLinks.OpenAsync(page, "/buerger/profil");
            await Assertions.Expect(page.Locator("#inhalt")).ToContainTextAsync("In dieser Rolle können Sie die Seite nur ansehen.", Told);
            await Assertions.Expect(page.Locator("#vorname")).ToBeDisabledAsync();
            await Assertions.Expect(page.Locator("#nachname")).ToBeDisabledAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Namen festlegen" })).ToBeDisabledAsync();
            await Assertions.Expect(page.Locator("#inhalt input[type='checkbox']")).ToHaveCountAsync(0);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_sign_in_page_posts_to_discord_and_says_why_it_failed()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await RecordLinks.OpenAsync(page, "/Account/Login?fehler=Probe");
            var form = page.Locator("#inhalt form[action='/Account/PerformExternalLogin']");
            await Assertions.Expect(form.GetByRole(AriaRole.Button, new() { Name = "Mit Discord anmelden" })).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#inhalt [role='alert']")).ToContainTextAsync("Probe", Told);
            Assert.Equal("/Account/Login", Path(page));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
