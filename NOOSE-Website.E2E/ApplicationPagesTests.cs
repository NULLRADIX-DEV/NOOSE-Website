using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt application list and record on the demo data, seen by the demo reader.</summary>
[Collection(E2ECollection.Name)]
public sealed class ApplicationPagesTests(E2EFixture fixture)
{
    private const string Route = "/bewerbungen";
    private const string Everyone = Route + "?zeigen=alle";
    private const string Rows = "#inhalt .zeilen a.zeile";
    private const string Status = "#inhalt p[role='status']";
    private const string Loaded = "#inhalt [data-geladen='true']";
    private const string Applicant = "Emi Sato";

    private static readonly LocatorAssertionsToBeVisibleOptions Shown = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };

    /// <summary>The sections of a written application with their questions.</summary>
    private static readonly (string Slug, string Question)[] Sections =
    [
        ("anschreiben", "Was schreibt"), ("referenzen", "Wer kennt"), ("auskuenfte", "selbst an?"), ("angaben", "Wer ist"), ("pruefung", "Können wir"), ("test", "Was kam im Test heraus?"),
        ("bewertung", "Wie wirkt"), ("nachrichten", "Was wurde besprochen?"), ("entscheidung", ""), ("sperre", "wieder bewerben?"), ("quellen", "Worauf stützen wir uns?"),
        ("verknuepfungen", "Womit hängt das zusammen?"),
    ];

    /// <summary>What stands below the head of a written application.</summary>
    private static readonly string[] Parts = ["anschreiben", "referenzen", "auskuenfte", "test", "entscheidung", "sperre"];

    private async Task<IPage> OpenAsync(string route, bool phone = false)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, route);
        await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Shown);
        return page;
    }

    private static ILocator Choice(IPage page, string label)
        => page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = label });

    private static async Task<string> RecordOfAsync(IPage page, string applicant = Applicant)
    {
        var row = page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = applicant }).First;
        var path = await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        Assert.False(string.IsNullOrEmpty(path), $"{applicant}: keine Bewerbung in den Demo-Daten");
        return path!;
    }

    private static async Task OpenRecordAsync(IPage page, string path)
    {
        await RecordLinks.OpenAsync(page, path);
        await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        // particles gather first
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "bewerbung");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }

    [E2EFact]
    public async Task The_list_groups_by_who_is_waiting()
    {
        var page = await OpenAsync(Route);
        try
        {
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wer möchte zu uns?");
            await Assertions.Expect(page.Locator("#inhalt .trenner h2").Filter(new LocatorFilterOptions { HasText = "Noch niemand zuständig" }))
                .ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#inhalt .trenner h2").Filter(new LocatorFilterOptions { HasText = "Bei Kollegen" }))
                .ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator(Rows).First).ToHaveAttributeAsync("data-szene", new Regex("kind"));
            await KeepAsync(page, "bewerbungen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_preset_has_its_address_and_survives_going_back()
    {
        var page = await OpenAsync(Route);
        try
        {
            await Assertions.Expect(Choice(page, "Nur offene")).ToHaveAttributeAsync("aria-pressed", "true",
                new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
            var preset = Choice(page, "Alle Bewerbungen");
            await Assertions.Expect(preset.Locator("b")).ToHaveTextAsync(new Regex(@"^\d+$"),
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            var count = await preset.Locator("b").InnerTextAsync();

            await preset.ClickAsync();
            await Assertions.Expect(page.Locator(Status)).ToHaveTextAsync($"{count} Treffer");
            Assert.Contains("zeigen=alle", page.Url);

            await page.Locator(Rows).First.ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath != Route);
            await page.GoBackAsync();

            await Assertions.Expect(Choice(page, "Alle Bewerbungen")).ToHaveAttributeAsync("aria-pressed", "true",
                new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(Applicant, "bewerbung")]
    [InlineData("Desmond Grant", "bewertet")]
    [InlineData("Rosa Winter", "abgelehnt")]
    public async Task One_page_says_who_where_and_what_next(string applicant, string picture)
    {
        var page = await OpenAsync(Everyone);
        try
        {
            await OpenRecordAsync(page, await RecordOfAsync(page, applicant));

            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(applicant);
            await Assertions.Expect(page.Locator("#inhalt .werdegang li")).ToHaveCountAsync(5);
            await Assertions.Expect(page.Locator("#inhalt .werdegang [aria-current='step']")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator("#kapitel-ueberblick .kern")).ToHaveTextAsync(new Regex("\\w+"));
            await Assertions.Expect(page.Locator("#inhalt .kapitel .knopf")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#buehne")).ToBeHiddenAsync();
            Assert.Equal(Parts, await page.EvaluateAsync<string[]>(
                "() => [...document.querySelectorAll('#inhalt .teil .kapitel')].map(e => e.id.replace('kapitel-', ''))"));
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_chat_stands_beside_the_record_and_the_check_is_one_click_away()
    {
        var page = await OpenAsync(Everyone);
        try
        {
            await OpenRecordAsync(page, await RecordOfAsync(page));

            await Assertions.Expect(page.Locator("#kapitel-anschreiben")).ToContainTextAsync("schwere Kriminalität");
            var chat = page.Locator(".gegenueber .redewechsel");
            await Assertions.Expect(chat).ToBeVisibleAsync(Shown);
            var record = await page.Locator("#kapitel-ueberblick").BoundingBoxAsync();
            var talk = await chat.BoundingBoxAsync();
            Assert.True(talk!.X >= record!.X + record.Width, "chat is not beside the record");
            Assert.True(talk.Y + talk.Height <= 900, "chat leaves the window");

            await page.Locator("#kapitel-ueberblick a").Filter(new LocatorFilterOptions { HasText = "Zur Sicherheitsüberprüfung" }).ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.Contains("tab=pruefung", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#kapitel-pruefung .mittel")).ToContainTextAsync("Können wir",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Every_section_has_its_own_address(bool phone)
    {
        var page = await OpenAsync(Everyone, phone);
        try
        {
            var path = await RecordOfAsync(page, "Desmond Grant");
            foreach (var (slug, question) in Sections)
            {
                await RecordLinks.OpenAsync(page, $"{path}?tab={slug}");
                await Assertions.Expect(page.Locator($"#kapitel-{slug} .mittel")).ToContainTextAsync(question,
                    new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
                await Assertions.Expect(page.Locator($"#register a[href='{path}?tab={slug}']")).ToHaveAttributeAsync("aria-current", "page",
                    new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
                await Assertions.Expect(page.Locator("#inhalt .kapitel .knopf")).ToHaveCountAsync(0);
                if (phone)
                {
                    await AssertFitsAsync(page, $"handy-{slug}");
                }
                else
                {
                    await KeepAsync(page, slug);
                }
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task List_and_record_fit_a_375px_phone()
    {
        var page = await OpenAsync(Everyone, phone: true);
        try
        {
            await AssertFitsAsync(page, "handy-bewerbungen");

            await OpenRecordAsync(page, await RecordOfAsync(page));
            await AssertFitsAsync(page, "handy-bewerbung");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task AssertFitsAsync(IPage page, string name)
    {
        await KeepAsync(page, name);
        var overflow = await OverflowProbe.MeasureAsync(page);
        Assert.True(overflow.Fits, $"{name}: {string.Join("; ", overflow.Offenders)}");
    }
}
