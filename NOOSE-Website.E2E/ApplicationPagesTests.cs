using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt application list and record on the demo data, seen by the demo reader.</summary>
[Collection(E2ECollection.Name)]
public sealed class ApplicationPagesTests(E2EFixture fixture)
{
    private const string Route = "/bewerbungen";
    private const string Rows = "#inhalt .zeilen a.zeile";
    private const string Status = "#inhalt p[role='status']";
    private const string Loaded = "#inhalt [data-geladen='true']";
    private const string Applicant = "Emi Sato";

    private static readonly LocatorAssertionsToBeVisibleOptions Shown = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };

    private static readonly string[] Chapters =
        ["ueberblick", "angaben", "pruefung", "test", "bewertung", "nachrichten", "entscheidung"];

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

    // pictures for the comparison with the mockup
    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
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
            var preset = Choice(page, "Nur offene");
            await Assertions.Expect(preset.Locator("b")).ToHaveTextAsync(new Regex(@"^\d+$"),
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            var count = await preset.Locator("b").InnerTextAsync();

            await preset.ClickAsync();
            await Assertions.Expect(page.Locator(Status)).ToHaveTextAsync($"{count} Treffer");
            Assert.Contains("zeigen=offen", page.Url);

            await page.Locator(Rows).First.ClickAsync();
            await page.WaitForURLAsync(u => new Uri(u).AbsolutePath != Route, new PageWaitForURLOptions { Timeout = 15_000 });
            await page.GoBackAsync();

            await Assertions.Expect(Choice(page, "Nur offene")).ToHaveAttributeAsync("aria-pressed", "true",
                new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_record_shows_every_chapter_without_a_write_action()
    {
        var page = await OpenAsync(Route);
        try
        {
            await OpenRecordAsync(page, await RecordOfAsync(page));

            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(Applicant);
            foreach (var chapter in Chapters)
            {
                await Assertions.Expect(page.Locator($"#kapitel-{chapter}")).ToHaveCountAsync(1);
            }
            await Assertions.Expect(page.Locator("#register a[data-k]")).ToHaveCountAsync(Chapters.Length);
            await Assertions.Expect(page.Locator("#inhalt .kapitel .knopf")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#kapitel-nachrichten")).ToContainTextAsync("Nur intern sichtbar",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await KeepAsync(page, "bewerbung");

            foreach (var chapter in Chapters.Skip(1))
            {
                await page.Locator($"#kapitel-{chapter}").ScrollIntoViewIfNeededAsync();
                await KeepAsync(page, chapter);
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("Desmond Grant", "bewertet", "Bestanden")]
    [InlineData("Rosa Winter", "abgelehnt", "Die Referenzen")]
    public async Task A_graded_and_a_rejected_application_fill_their_chapters(string applicant, string picture, string says)
    {
        var page = await OpenAsync(Route);
        try
        {
            await OpenRecordAsync(page, await RecordOfAsync(page, applicant));

            await Assertions.Expect(page.Locator("#inhalt")).ToContainTextAsync(says,
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000, IgnoreCase = true });
            await Assertions.Expect(page.Locator("#inhalt .kapitel .knopf")).ToHaveCountAsync(0);
            foreach (var chapter in Chapters)
            {
                await page.Locator($"#kapitel-{chapter}").ScrollIntoViewIfNeededAsync();
                await KeepAsync(page, $"{picture}-{chapter}");
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_sections_have_their_own_address()
    {
        var page = await OpenAsync(Route);
        try
        {
            var path = await RecordOfAsync(page);
            await OpenRecordAsync(page, path);

            await page.Locator("#register a").Filter(new LocatorFilterOptions { HasText = "Verknüpfungen" }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync("Womit hängt das zusammen?",
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            await KeepAsync(page, "verknuepfungen");

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task List_and_record_fit_a_375px_phone()
    {
        var page = await OpenAsync(Route, phone: true);
        try
        {
            await AssertFitsAsync(page, "handy-bewerbungen");

            await OpenRecordAsync(page, await RecordOfAsync(page));
            await AssertFitsAsync(page, "handy-bewerbung");
            foreach (var chapter in Chapters.Skip(1))
            {
                await page.Locator($"#kapitel-{chapter}").ScrollIntoViewIfNeededAsync();
                await AssertFitsAsync(page, $"handy-{chapter}");
            }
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
