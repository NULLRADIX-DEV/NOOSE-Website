using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Library, documents, their editor and the service regulation on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class ReadingPagesTests(E2EFixture fixture)
{
    // a demo document with headings
    private const string Guide = "Leitfaden Vernehmung";
    // the demo agent still owes this paragraph
    private const string Radio = "Funkdisziplin";

    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Told = new() { Timeout = 15_000 };

    private Task<IPage> NewAsync(bool phone) => phone ? fixture.NewPhonePageAsync(390, 844) : fixture.NewPageAsync(1440, 900);

    private static string Path(string url) => Uri.UnescapeDataString(new Uri(url).AbsolutePath);

    private static string Query(string url) => Uri.UnescapeDataString(new Uri(url).Query);

    private static async Task OpenAsync(IPage page, string address)
    {
        await RecordLinks.OpenAsync(page, address);
        // the notice of the demo mode is no part of the page
        await page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
    }

    private static async Task FitsAsync(IPage page)
        => Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), $"{page.Url} is wider than the screen");

    private static async Task PictureAsync(IPage page, string name, bool phone)
    {
        await page.WaitForTimeoutAsync(1200);
        var folder = System.IO.Path.Combine(E2EFixture.ArtifactsDirectory, "dokumente");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = System.IO.Path.Combine(folder, $"{name}{(phone ? "-handy" : string.Empty)}.png") });
    }

    private static ILocator Row(IPage page, string name) => page.Locator("#inhalt .zeilen a.zeile").Filter(new() { HasText = name });

    private static async Task<string> GuideAsync(IPage page)
    {
        await OpenAsync(page, "/dokumente");
        await Assertions.Expect(Row(page, Guide)).ToBeVisibleAsync(Seen);
        return (await Row(page, Guide).GetAttributeAsync("href"))!;
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_library_finds_a_document_and_opens_it(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await OpenAsync(page, "/dokumente");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was willst du nachlesen?", Said);
            await Assertions.Expect(Row(page, Guide)).ToBeVisibleAsync(Seen);
            await FitsAsync(page);
            await PictureAsync(page, "bibliothek", phone);

            await page.Locator("#q").FillAsync("vernehmung");
            await RecordLinks.AddressAsync(page, u => Query(u).Contains("q=vernehmung", StringComparison.Ordinal));
            await Row(page, Guide).ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await RecordLinks.AddressAsync(page, u => Path(u).StartsWith("/dokumente/", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(Guide, Said);
            await FitsAsync(page);
            await PictureAsync(page, "dokument", phone);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_heading_in_the_side_list_leads_to_its_place()
    {
        // low enough that every text scrolls
        var page = await fixture.NewPageAsync(1440, 500);
        try
        {
            await OpenAsync(page, await GuideAsync(page));
            var heads = page.Locator("#register a[data-h]");
            await Assertions.Expect(heads.First).ToBeVisibleAsync(Seen);
            var last = await heads.CountAsync() - 1;
            Assert.True(last > 0, "the demo document has no headings");

            // a jump scrolls and stays on the page
            var before = page.Url;
            await heads.Nth(last).ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await Assertions.Expect(heads.Nth(last)).ToHaveAttributeAsync("aria-current", "location", new() { Timeout = 15_000 });
            Assert.Equal(before, page.Url);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("angaben", "Was gehört dazu?")]
    [InlineData("akten", "Wo hängt es an?")]
    [InlineData("einsicht", null)]
    public async Task Every_page_of_a_document_opens(string tab, string? heading)
    {
        var page = await NewAsync(phone: false);
        try
        {
            await OpenAsync(page, $"{await GuideAsync(page)}?tab={tab}");
            // without the right the text stands there
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(
                heading ?? await page.Locator("#inhalt h1").InnerTextAsync(), Said);
            await FitsAsync(page);
            await PictureAsync(page, $"dokument-{tab}", phone: false);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_files_are_a_page_beside_the_documents(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await OpenAsync(page, "/dokumente?tab=dateien");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Welche Datei brauchst du?", Said);
            await FitsAsync(page);
            await PictureAsync(page, "dateien", phone);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_editor_opens_without_taking_the_focus(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await OpenAsync(page, "/dokumente/neu");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was willst du festhalten?", Said);
            await Assertions.Expect(page.Locator("#inhalt .ql-editor")).ToBeVisibleAsync(Seen);
            Assert.Equal("BODY", await page.EvaluateAsync<string>("() => document.activeElement.tagName"));
            await FitsAsync(page);
            await PictureAsync(page, "schreiben", phone);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_regulation_leads_from_the_overview_to_a_paragraph_in_its_section(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await OpenAsync(page, "/dienstverordnung");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wie arbeiten wir?", Said);
            await Assertions.Expect(page.Locator("#sicht a.eintrag").First).ToBeVisibleAsync(Seen);
            await FitsAsync(page);
            await PictureAsync(page, "verordnung", phone);

            await page.Locator("#q").FillAsync(Radio);
            var hit = page.Locator("#inhalt a.eintrag").Filter(new() { HasText = Radio }).First;
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wo steht das?", Said);
            await PictureAsync(page, "verordnung-suche", phone);
            await hit.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await RecordLinks.AddressAsync(page, u => Query(u).Contains("absatz=", StringComparison.Ordinal));
            var paragraph = page.Locator(".vorschrift").Filter(new() { HasText = Radio }).First;
            await Assertions.Expect(paragraph).ToBeInViewportAsync(new() { Timeout = 15_000 });
            await FitsAsync(page);
            await PictureAsync(page, "verordnung-abschnitt", phone);

            await paragraph.Locator("a.weiterlesen").ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await RecordLinks.AddressAsync(page, u => Path(u).StartsWith("/dienstverordnung/absatz/", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt h1")).ToContainTextAsync(Radio, Told);
            await FitsAsync(page);
            await PictureAsync(page, "absatz", phone);

            await OpenAsync(page, $"{Path(page.Url)}?tab=fassungen");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was hat sich geändert?", Said);
            await Assertions.Expect(page.Locator("#inhalt .eintraege a.eintrag").First).ToBeVisibleAsync(Seen);
            await FitsAsync(page);
            await PictureAsync(page, "fassungen", phone);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
