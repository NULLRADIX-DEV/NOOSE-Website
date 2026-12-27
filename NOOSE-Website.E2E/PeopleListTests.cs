using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt people list on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class PeopleListTests(E2EFixture fixture)
{
    private const string Route = "/personen";
    private const string Rows = "#inhalt .zeilen a.zeile";
    private const string Status = "#inhalt p[role='status']";

    private static readonly LocatorAssertionsToBeVisibleOptions Shown = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    // every new non-empty text of the list's status line
    private const string Listen = """
        () => {
          window.__said = [];
          const line = document.querySelector("#inhalt p[role='status']");
          let before = line.textContent.trim();
          new MutationObserver(() => {
            const text = line.textContent.trim();
            if (text && text !== before) window.__said.push(text);
            before = text;
          }).observe(line, { childList: true, characterData: true, subtree: true });
        }
        """;

    private async Task<IPage> OpenAsync(string route = Route, bool phone = false)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, route);
        await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Shown);
        return page;
    }

    private static ILocator Choice(IPage page, string label)
        => page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = label });

    [E2EFact]
    public async Task Scrolling_to_the_end_loads_more_rows()
    {
        var page = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator(Rows)).ToHaveCountAsync(50);

            await page.EvaluateAsync("() => window.scrollTo(0, document.scrollingElement.scrollHeight)");

            await page.WaitForFunctionAsync("selector => document.querySelectorAll(selector).length > 50", Rows, Wait);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task One_search_is_announced_once()
    {
        var page = await OpenAsync();
        try
        {
            await page.EvaluateAsync(Listen);

            await page.Locator("#q").PressSequentiallyAsync("Rodriguez");
            await page.WaitForFunctionAsync("() => window.__said.length > 0", null, Wait);
            await page.WaitForTimeoutAsync(1500);

            var said = await page.EvaluateAsync<string[]>("() => window.__said");
            Assert.Matches(@"^\d+ Treffer$", Assert.Single(said));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // Enter is pressed while the rows still answer the empty search
    [E2EFact]
    public async Task Enter_right_after_typing_opens_the_searched_record()
    {
        var page = await OpenAsync();
        try
        {
            await page.Locator("#q").FillAsync("Vinnie Moretti");
            await page.Locator("#q").PressAsync("Enter");

            await page.WaitForURLAsync(u => RouteCatalog.IsDetailPath(new Uri(u).AbsolutePath, "/personen/"),
                new PageWaitForURLOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(".noose-aktenkopf").First).ToContainTextAsync("Vinnie Moretti",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Back_returns_to_the_place_and_the_chosen_row()
    {
        var page = await OpenAsync();
        try
        {
            var row = page.Locator(Rows).Nth(20);
            await row.EvaluateAsync("e => e.scrollIntoView({ block: 'center', behavior: 'instant' })");
            await row.HoverAsync();
            await Assertions.Expect(row).ToHaveClassAsync(new Regex("aktiv"));
            var id = await row.GetAttributeAsync("data-id");
            var before = await page.EvaluateAsync<double>("() => window.scrollY");

            await row.ClickAsync();
            await page.WaitForURLAsync(u => new Uri(u).AbsolutePath != Route, new PageWaitForURLOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(".noose-aktenkopf").First).ToBeVisibleAsync(Shown);
            await page.GoBackAsync();

            await Assertions.Expect(page.Locator($"{Rows}[data-id='{id}']")).ToHaveClassAsync(new Regex("aktiv"),
                new LocatorAssertionsToHaveClassOptions { Timeout = 15_000 });
            await page.WaitForFunctionAsync("y => Math.abs(window.scrollY - y) < 40", before, Wait);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_preset_in_the_side_list_filters_and_counts_like_the_list()
    {
        var page = await OpenAsync();
        try
        {
            var preset = Choice(page, "Alle Verdachtsfälle");
            await Assertions.Expect(preset.Locator("b")).ToHaveTextAsync(new Regex(@"^\d+$"),
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            var count = await preset.Locator("b").InnerTextAsync();

            await preset.ClickAsync();

            await Assertions.Expect(page.Locator(Status)).ToHaveTextAsync($"{count} Treffer");
            await Assertions.Expect(preset).ToHaveAttributeAsync("aria-pressed", "true");
            Assert.Contains("einstufung=SuspicionCase", page.Url);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_pages_stand_above_the_filters_with_room_between()
    {
        var page = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator("#register .seiten a[aria-current='page']")).ToContainTextAsync("Personen");
            var gap = await page.EvaluateAsync<double>("""
                () => document.querySelector('#register .wahl').getBoundingClientRect().top
                    - document.querySelector('#register .seiten').getBoundingClientRect().bottom
                """);
            Assert.InRange(gap, 50, 60);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_old_address_shows_its_preset_and_a_combination_is_ones_own()
    {
        var page = await OpenAsync(Route + "?einstufung=ReviewCase");
        try
        {
            await Assertions.Expect(Choice(page, "Alle Prüffälle")).ToHaveAttributeAsync("aria-pressed", "true");

            await Choice(page, "Genauer filtern").ClickAsync();
            var sheet = page.Locator(".mud-dialog");
            await Assertions.Expect(sheet).ToBeVisibleAsync(Shown);
            await sheet.Locator("label").Filter(new LocatorFilterOptions { HasTextRegex = new Regex(@"^\s*Aktuell\s*$") }).ClickAsync();
            await sheet.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Anzeigen" }).ClickAsync();

            await Assertions.Expect(Choice(page, "Eigene Auswahl")).ToHaveAttributeAsync("aria-pressed", "true");
            Assert.Contains("aktualitaet=Fresh", page.Url);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task On_the_phone_the_filters_open_under_Bereiche()
    {
        var page = await OpenAsync(phone: true);
        try
        {
            var preset = Choice(page, "Alle Prüffälle");
            await Assertions.Expect(preset).ToBeHiddenAsync();

            await page.Locator("#bereiche").ClickAsync();
            await preset.ClickAsync();

            await page.WaitForFunctionAsync("() => location.search.includes('einstufung=ReviewCase')", null, Wait);
            await Assertions.Expect(preset).ToBeHiddenAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_search_without_hits_reads_as_finished()
    {
        var page = await OpenAsync();
        try
        {
            await page.Locator("#q").FillAsync("zzzz nichts");

            await Assertions.Expect(page.Locator("#inhalt .leer h2")).ToHaveTextAsync("Dazu gibt es keine Akte",
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_list_fits_a_375px_phone()
    {
        var page = await OpenAsync(phone: true);
        try
        {
            var overflow = await OverflowProbe.MeasureAsync(page);

            Assert.True(overflow.Fits, string.Join("; ", overflow.Offenders));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
