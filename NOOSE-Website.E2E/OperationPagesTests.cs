using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt operation list, alarm list and alarm page on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class OperationPagesTests(E2EFixture fixture)
{
    private const string Route = "/operationen";
    private const string Alarms = "/einsatzalarme";
    private const string Rows = "#inhalt .zeilen a.zeile";
    private const string Status = "#inhalt p[role='status']";
    private const string Situation = "Geiselnahme in der Pacific Standard Bank";

    private static readonly LocatorAssertionsToBeVisibleOptions Shown = new() { Timeout = 15_000 };

    private async Task<IPage> OpenAsync(string route, bool phone = false)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, route);
        await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Shown);
        return page;
    }

    private static ILocator Choice(IPage page, string label)
        => page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = label });

    // pictures for the comparison with the mockup
    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "einsatz");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }

    [E2EFact]
    public async Task The_list_groups_what_is_ahead_before_what_is_over()
    {
        var page = await OpenAsync(Route);
        try
        {
            await Assertions.Expect(page.Locator("#inhalt .trenner h2")).ToHaveTextAsync(new[] { "Jetzt und als Nächstes", "Vorbei" });
            await page.Locator(Rows).Nth(1).HoverAsync();
            await Assertions.Expect(page.Locator(Rows).Nth(1)).ToHaveClassAsync(new Regex("aktiv"));
            await Assertions.Expect(page.Locator(Rows).Nth(1)).ToHaveAttributeAsync("data-szene", new Regex("kind"));
            // the second header row names both pages already
            await Assertions.Expect(page.Locator("#register .seiten")).ToHaveCountAsync(0);
            await KeepAsync(page, "operationen");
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
            var preset = Choice(page, "Alles Abgeschlossene");
            await Assertions.Expect(preset.Locator("b")).ToHaveTextAsync(new Regex(@"^\d+$"),
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            var count = await preset.Locator("b").InnerTextAsync();

            await preset.ClickAsync();
            await Assertions.Expect(page.Locator(Status)).ToHaveTextAsync($"{count} Treffer");
            Assert.Contains("lage=Closed", page.Url);

            await page.Locator(Rows).First.ClickAsync();
            await page.WaitForURLAsync(u => new Uri(u).AbsolutePath != Route, new PageWaitForURLOptions { Timeout = 15_000 });
            await page.GoBackAsync();

            await Assertions.Expect(Choice(page, "Alles Abgeschlossene")).ToHaveAttributeAsync("aria-pressed", "true",
                new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_old_status_address_still_filters()
    {
        var page = await OpenAsync(Route + "?status=Completed");
        try
        {
            await Assertions.Expect(Choice(page, "Eigene Auswahl")).ToHaveAttributeAsync("aria-pressed", "true");
            await Assertions.Expect(page.Locator("#inhalt .trenner h2")).ToHaveTextAsync(new[] { "Vorbei" });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_alarm_opens_with_its_place_answers_and_way_back()
    {
        var page = await OpenAsync(Alarms);
        try
        {
            await KeepAsync(page, "einsatzalarme");

            await page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = Situation }).ClickAsync();

            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync(Situation,
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#inhalt .fakten")).ToContainTextAsync("Vinewood");
            await Assertions.Expect(page.Locator("#inhalt .fakten")).ToContainTextAsync("Beendet");
            await Assertions.Expect(page.Locator("#inhalt .eintraege")).ToContainTextAsync("Noch keine Antwort");
            await Assertions.Expect(page.Locator("#register .seiten a")).ToHaveTextAsync("Alle Alarme");
            await KeepAsync(page, "einsatzalarm");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_three_pages_fit_a_375px_phone()
    {
        var page = await OpenAsync(Route, phone: true);
        try
        {
            await AssertFitsAsync(page, "handy-operationen");

            await RecordLinks.OpenAsync(page, Alarms);
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Shown);
            await AssertFitsAsync(page, "handy-einsatzalarme");

            await page.Locator(Rows).First.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToBeVisibleAsync(Shown);
            await AssertFitsAsync(page, "handy-einsatzalarm");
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
