using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The walk through the pages of a rebuilt record area; the demo account reads only.</summary>
public sealed record OrgPagesWalk(string Route, string Record, string ListQuestion, string NewQuestion, string Pictures,
    (string Slug, string Question, string Content)[] Sections)
{
    private const string Rows = "#inhalt .zeilen a.zeile";
    private const string Loaded = "#inhalt [data-geladen='true']";
    private const string Question = "#inhalt h1.mittel";

    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    /// <summary>Sibling pages above the filters; null where the area is not checked for them.</summary>
    public string[]? Siblings { get; init; } = ["Fraktionen", "Personengruppen", "Parteien"];

    /// <summary>Chapters below the actions, in order.</summary>
    public string[] Chapters { get; init; } = ["mitglieder", "beziehungen", "unterlagen", "verlauf", "profil"];

    public string FirstFact { get; init; } = "Einstufung";

    public string[] Groups { get; init; } = ["Akte", "Struktur", "Ermittlung", "Anhänge", "Verlauf"];

    /// <summary>A second row to hover over; 0 where the demo data has one record.</summary>
    public int HoverRow { get; init; } = 1;

    /// <summary>Folder of the pictures.</summary>
    public string Folder { get; init; } = "organisation";

    /// <summary>Sentence expected under "Jetzt wichtig".</summary>
    public string? Urgent { get; init; }

    public async Task ListAsync(E2EFixture fixture)
    {
        var page = await OpenListAsync(fixture, Route, false);
        try
        {
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(ListQuestion, Said);
            if (Siblings is not null)
            {
                await Assertions.Expect(page.Locator("#register .seiten a span")).ToHaveTextAsync(Siblings);
            }
            await Assertions.Expect(page.Locator("#register .wahl h2")).ToHaveTextAsync(new[] { "Zeigen", "Ordnen" });
            await Assertions.Expect(page.Locator("#inhalt .knopf")).ToHaveCountAsync(0);
            await page.Locator(Rows).Nth(HoverRow).HoverAsync();
            await Assertions.Expect(page.Locator(Rows).Nth(HoverRow)).ToHaveClassAsync(new Regex("aktiv"));
            await KeepAsync(page, "liste");

            var order = page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "Von A bis Z" });
            await order.ClickAsync();
            await page.WaitForURLAsync(u => u.Contains("ordnung=name"), new PageWaitForURLOptions { Timeout = 15_000 });
            await page.Locator(Rows).First.ClickAsync();
            await page.WaitForURLAsync(u => new Uri(u).AbsolutePath != Route, new PageWaitForURLOptions { Timeout = 15_000 });
            await page.GoBackAsync();
            await Assertions.Expect(order).ToHaveAttributeAsync("aria-pressed", "true",
                new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    public async Task RecordAsync(E2EFixture fixture)
    {
        var (page, path) = await OpenRecordAsync(fixture, false);
        try
        {
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(Record);
            var order = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('#inhalt h1, #inhalt .alias, #inhalt .kern, #inhalt .fakten, #inhalt .taten, #inhalt .kapitel[id]')]
                  .map(e => e.id || e.className || e.tagName.toLowerCase())
                """);
            Assert.Equal(
                ["kapitel-ueberblick", "anker", "alias", "kern", "fakten", "taten", .. Chapters.Select(c => $"kapitel-{c}")],
                order);
            await Assertions.Expect(page.Locator("#inhalt .fakten dt").First).ToHaveTextAsync(FirstFact);
            if (Urgent is not null)
            {
                await Assertions.Expect(page.Locator("#inhalt #kapitel-ueberblick")).ToContainTextAsync(Urgent, Holds);
            }
            await Assertions.Expect(page.Locator("#inhalt .kapitel .knopf")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#register h2")).ToHaveTextAsync(Groups);
            await KeepAsync(page, "ueberblick");

            foreach (var (slug, question, content) in Sections)
            {
                await GoToAsync(page, $"{path}?tab={slug}");
                await Assertions.Expect(page.Locator(Question)).ToContainTextAsync(question, Holds);
                await Assertions.Expect(page.Locator("#inhalt .kapitel")).ToContainTextAsync(content, Holds);
                await KeepAsync(page, slug);
                await Assertions.Expect(page.Locator("#inhalt .kapitel .knopf")).ToHaveCountAsync(0);
            }

            await GoToAsync(page, path);
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    public async Task EditorAsync(E2EFixture fixture, bool phone)
    {
        var (page, path) = await OpenRecordAsync(fixture, phone);
        try
        {
            foreach (var (address, question, name) in new[]
            {
                ($"{path}/bearbeiten", "Was hat sich geändert?", "bearbeiten"),
                ($"{Route}/neu", NewQuestion, "neu"),
            })
            {
                await RecordLinks.OpenAsync(page, address);
                await Assertions.Expect(page.Locator(Question)).ToHaveTextAsync(question, Said);
                await Assertions.Expect(page.Locator("#f-name")).ToHaveCountAsync(1);
                if (phone)
                {
                    await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
                }
                await KeepAsync(page, phone ? $"handy-{name}" : name);
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    public async Task PhoneAsync(E2EFixture fixture)
    {
        var (page, path) = await OpenRecordAsync(fixture, true);
        try
        {
            await KeepAsync(page, "handy-ueberblick");
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
            foreach (var (slug, _, _) in Sections)
            {
                await GoToAsync(page, $"{path}?tab={slug}");
                await Assertions.Expect(page.Locator($"#register a[href='{path}?tab={slug}']"))
                    .ToHaveAttributeAsync("aria-current", "page", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
                await Assertions.Expect(page.Locator(Question)).ToHaveCountAsync(1, Counted);
                await KeepAsync(page, $"handy-{slug}");
                await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
            }
            await RecordLinks.OpenAsync(page, Route);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
            await KeepAsync(page, "handy-liste");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task<IPage> OpenListAsync(E2EFixture fixture, string route, bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, route);
        await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
        return page;
    }

    private async Task<(IPage Page, string Path)> OpenRecordAsync(E2EFixture fixture, bool phone)
    {
        var page = await OpenListAsync(fixture, $"{Route}?q={Uri.EscapeDataString(Record)}", phone);
        var row = page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = Record }).First;
        var path = await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        Assert.False(string.IsNullOrEmpty(path), $"{Record}: nicht in den Demo-Daten");
        await RecordLinks.OpenAsync(page, path!);
        await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
        return (page, path!);
    }

    private static Task GoToAsync(IPage page, string address)
        => page.EvaluateAsync("address => window.Blazor.navigateTo(address)", address);

    // pictures for the comparison with the mockup
    private async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, Folder);
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{Pictures}-{name}.png") });
    }
}
