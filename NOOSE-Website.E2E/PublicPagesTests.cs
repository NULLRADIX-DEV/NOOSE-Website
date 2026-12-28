using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The public site on the demo data, as an anonymous visitor sees it, with and without a script.</summary>
[Collection(E2ECollection.Name)]
public sealed class PublicPagesTests(E2EFixture fixture)
{
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };

    private Task<IPage> NewAsync(bool phone) => phone ? fixture.NewPhonePageAsync(390, 844) : fixture.NewPageAsync(1440, 900);

    /// <summary>A page of a browser that runs no script.</summary>
    private async Task<IPage> WithoutScriptAsync(bool phone)
    {
        var probe = await fixture.NewPageAsync(320, 320);
        var browser = probe.Context.Browser!;
        await probe.Context.CloseAsync();
        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = E2EFixture.BaseUrl,
            JavaScriptEnabled = false,
            ViewportSize = phone ? new ViewportSize { Width = 390, Height = 844 } : new ViewportSize { Width = 1440, Height = 900 },
            Locale = "de-DE",
        });
        return await context.NewPageAsync();
    }

    private static async Task PictureAsync(IPage page, string name, bool phone)
    {
        await page.WaitForTimeoutAsync(1200);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "oeffentlich");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}{(phone ? "-handy" : string.Empty)}.png") });
    }

    private static async Task FitsAsync(IPage page)
        => Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), $"{page.Url} is wider than the screen");

    /// <summary>The first notice of the board.</summary>
    private static async Task<(string Name, string Address)> NoticeAsync(IPage page)
    {
        await page.GotoAsync("/gesucht");
        var row = page.Locator("#inhalt a.eintrag").First;
        await Assertions.Expect(row).ToBeVisibleAsync(Seen);
        return ((await row.Locator(".t").TextContentAsync())!.Trim(), (await row.GetAttributeAsync("href"))!);
    }

    public static TheoryData<string, string, string, bool> Pages()
    {
        (string Address, string Name, string Heading)[] pages =
        [
            ("/", "start", "Defending Our Nation. Securing the Future."),
            ("/gesucht", "gesucht", "Wer wird gesucht?"),
            ("/gefasst", "gefasst", "Wer ist schon gefasst?"),
            ("/hinweis", "hinweis", "Was haben Sie gesehen?"),
            ("/lage", "lage", "Wie gefährlich ist es gerade?"),
            ("/warnungen", "warnungen", "Wovor warnen wir gerade?"),
            ("/gefahr/personen", "gefahr-personen", "Wer ist besonders gefährlich?"),
            ("/gefahr/fraktionen", "gefahr-organisationen", "Welche Gruppen sind besonders gefährlich?"),
            ("/organisationen", "organisationen", "Wen beobachten wir?"),
            ("/presse", "presse", "Was gibt es Neues?"),
            ("/berichte", "berichte", "Wie war der Monat?"),
            ("/recht", "recht", "Worauf stützen wir uns?"),
            ("/fuehrung", "fuehrung", "Wer führt das FIB?"),
            ("/karriere", "karriere", "Wollen Sie zu uns?"),
            ("/info", "info", "Was macht das FIB?"),
            ("/faq", "faq", "Häufige Fragen"),
            ("/suche-oeffentlich?q=Zugriff", "suche", "Wonach suchen Sie?"),
            ("/gibt-es-nicht", "fehlt", "Seite nicht gefunden"),
        ];
        var data = new TheoryData<string, string, string, bool>();
        foreach (var (address, name, heading) in pages)
        {
            data.Add(address, name, heading, false);
            data.Add(address, name, heading, true);
        }
        return data;
    }

    [E2ETheory]
    [MemberData(nameof(Pages))]
    public async Task Every_page_answers_its_question(string address, string name, string heading, bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(heading, Said);
            // the drawing runs once the script names its stage calm
            await Assertions.Expect(page.Locator(".nr[data-amt].calm")).ToHaveCountAsync(1, new() { Timeout = 15_000 });
            await FitsAsync(page);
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
    public async Task A_notice_opens_and_leads_to_the_form(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            var (name, address) = await NoticeAsync(page);
            await page.Locator("#inhalt a.eintrag").First.ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == address);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(name, Said);
            await FitsAsync(page);
            await PictureAsync(page, "steckbrief", phone);

            await page.Locator("#inhalt a.knopf").First.ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == "/hinweis");
            await Assertions.Expect(page.Locator("#inhalt form button[type=submit]")).ToBeVisibleAsync(Seen);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_area_opens_its_row_in_place()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await RecordLinks.OpenAsync(page, "/");
            var law = page.Locator("#zeile-2 a[href='/recht']");
            await Assertions.Expect(law).ToBeHiddenAsync();
            var agency = page.Locator("#zeile-1 a[data-bereich='Behörde']");
            await Assertions.Expect(agency).ToHaveAttributeAsync("aria-expanded", "false");
            await agency.ClickAsync();
            await Assertions.Expect(law).ToBeVisibleAsync(Seen);
            Assert.Equal("/", new Uri(page.Url).AbsolutePath);
            await PictureAsync(page, "navigation", phone: false);
            await law.ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == "/recht");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_phone_menu_lists_the_areas()
    {
        var page = await NewAsync(phone: true);
        try
        {
            await RecordLinks.OpenAsync(page, "/presse");
            await page.Locator("details[data-werk='menue'] > summary").ClickAsync();
            await Assertions.Expect(page.Locator("#baum a[href='/presse'][aria-current='page']")).ToBeVisibleAsync(Seen);
            await PictureAsync(page, "menue", phone: true);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_visitor_receives_nothing_of_the_inside()
    {
        var page = await NewAsync(phone: false);
        try
        {
            var loaded = new List<string>();
            page.Request += (_, request) => loaded.Add(new Uri(request.Url).AbsolutePath);
            foreach (var address in new[] { "/", "/gesucht", "/recht" })
            {
                await RecordLinks.OpenAsync(page, address);
                var html = await page.ContentAsync();
                Assert.DoesNotContain("kammer", html);
                Assert.DoesNotContain("marken.js", html);
                Assert.DoesNotContain("/dashboard", html);
            }

            Assert.Contains(loaded, l => l.Contains("/nr/amt", StringComparison.Ordinal));
            Assert.DoesNotContain(loaded, l => l.Contains("nullradix", StringComparison.Ordinal) || l.Contains("app.", StringComparison.Ordinal)
                || l.Contains("buehne", StringComparison.Ordinal) || l.Contains("blazor.web", StringComparison.Ordinal));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Start_notice_and_form_read_without_a_script(bool phone)
    {
        var page = await WithoutScriptAsync(phone);
        try
        {
            await page.GotoAsync("/");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Defending Our Nation. Securing the Future.", Said);
            await Assertions.Expect(page.Locator("#inhalt a[href='/gesucht']").First).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#konto form button[type=submit]")).ToBeVisibleAsync(Seen);
            await PictureAsync(page, "ohne-skript-start", phone);

            var (name, address) = await NoticeAsync(page);
            await page.GotoAsync(address);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(name, Said);
            await Assertions.Expect(page.Locator("#inhalt .fakten")).ToContainTextAsync(address[(address.LastIndexOf('/') + 1)..]);
            await Assertions.Expect(page.Locator("#inhalt .dokument-html")).ToBeVisibleAsync(Seen);
            await PictureAsync(page, "ohne-skript-steckbrief", phone);

            await page.Locator("#inhalt a.knopf").First.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was haben Sie gesehen?", Said);
            // the way in is a plain post with its token
            var form = page.Locator("#inhalt form[action='/Account/PerformExternalLogin']");
            await Assertions.Expect(form.Locator("button[type=submit]")).ToBeVisibleAsync(Seen);
            await Assertions.Expect(form.Locator("input[name='__RequestVerificationToken']")).ToHaveCountAsync(1);
            await Assertions.Expect(form.Locator("input[name='source']")).ToHaveValueAsync("buerger");
            await PictureAsync(page, "ohne-skript-hinweis", phone);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
