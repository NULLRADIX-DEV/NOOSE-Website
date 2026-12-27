using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The dashboard as a record page of statistics, on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class DashboardTests(E2EFixture fixture)
{
    private const string Route = "/dashboard";
    private const string Loaded = "#inhalt [data-geladen='true']";
    private const string Side = "#register a[data-k]";

    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    private static readonly Regex Current = new("page");

    // top of a circle
    private const string LabelPoint = """
        index => {
          const stage = document.getElementById('buehne').getBoundingClientRect();
          const label = document.querySelectorAll('#labels .lab')[index];
          return [stage.left + parseFloat(label.style.left), stage.top + parseFloat(label.style.top) + 5];
        }
        """;

    private async Task<IPage> OpenAsync(bool phone = false)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, Route);
        await page.Locator(Loaded).WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 });
        return page;
    }

    private static Task ScrollToAsync(IPage page, string chapter)
        => page.Locator($"#kapitel-{chapter}").EvaluateAsync("e => e.scrollIntoView({ behavior: 'instant' })");

    private static int Number(string text) => int.Parse(Regex.Replace(text, @"\D", ""), System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<int> SumAsync(IPage page)
        => (await page.Locator("#kapitel-bestand .eintrag .m").AllInnerTextsAsync()).Sum(Number);

    [E2EFact]
    public async Task The_side_list_follows_the_chapters_and_leads_to_them()
    {
        var page = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator("h1")).ToHaveCountAsync(1);
            var links = page.Locator(Side);
            await Assertions.Expect(links).ToHaveCountAsync(8);
            await Assertions.Expect(links.Nth(0)).ToHaveAttributeAsync("aria-current", Current);

            await links.Nth(1).ClickAsync();
            await page.WaitForFunctionAsync(
                "() => Math.abs(document.getElementById('kapitel-bestand').getBoundingClientRect().top) < innerHeight * 0.45", null, Wait);
            await Assertions.Expect(links.Nth(1)).ToHaveAttributeAsync("aria-current", Current);
            Assert.Equal(Route, new Uri(page.Url).AbsolutePath);

            await page.EvaluateAsync("() => window.scrollTo(0, document.scrollingElement.scrollHeight)");
            await Assertions.Expect(links.Nth(7)).ToHaveAttributeAsync("aria-current", Current);
            await Assertions.Expect(page.Locator($"{Side}[aria-current]")).ToHaveCountAsync(1);

            // scrolls, no navigation
            await page.EvaluateAsync("() => window.scrollTo(0, 0)");
            await page.Locator("#kapitel-heute .werte a", new PageLocatorOptions { HasText = "Veraltete Akten" }).ClickAsync();
            await Assertions.Expect(links.Nth(6)).ToHaveAttributeAsync("aria-current", Current);
            Assert.Equal(Route, new Uri(page.Url).AbsolutePath);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Every_figure_is_readable_text()
    {
        var page = await OpenAsync();
        try
        {
            var figures = await page.Locator("#kapitel-heute .werte a").AllInnerTextsAsync();
            Assert.InRange(figures.Count, 5, 6);
            Assert.All(figures, f => Assert.Matches(@"^[\d.]+\s+\S", f.Trim()));

            // same figure twice
            var people = Number(await page.Locator("#kapitel-heute .werte a[data-i='0'] b").InnerTextAsync());
            var row = page.Locator("#kapitel-bestand .eintrag[data-i='0'] .m");
            Assert.Equal(people, Number(await row.InnerTextAsync()));

            foreach (var chapter in new[] { "bestand", "gefahr", "puls", "antraege", "massnahmen", "pflege" })
            {
                await Assertions.Expect(page.Locator($"#kapitel-{chapter} :is(.eintraege li, .lead)").First).Not.ToBeEmptyAsync();
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Regrouping_keeps_the_total()
    {
        var page = await OpenAsync();
        try
        {
            var total = Number(await page.Locator("#kapitel-bestand h2").InnerTextAsync());
            Assert.True(total > 0);
            Assert.Equal(total, await SumAsync(page));

            await ScrollToAsync(page, "bestand");
            var age = page.Locator("#kapitel-bestand .ordnungen button", new PageLocatorOptions { HasText = "Aktualität" });
            await age.ClickAsync();

            await Assertions.Expect(age).ToHaveAttributeAsync("aria-pressed", "true");
            await Assertions.Expect(page.Locator("#kapitel-bestand .eintrag")).ToHaveCountAsync(3);
            Assert.Equal(total, await SumAsync(page));
            await Assertions.Expect(page.Locator("#labels .lab.wert")).ToHaveCountAsync(3, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_hazard_chapter_leads_to_the_whole_list()
    {
        var page = await OpenAsync();
        try
        {
            await ScrollToAsync(page, "gefahr");
            await page.Locator("#kapitel-gefahr .weiter a", new PageLocatorOptions { HasText = "Alle Personen nach Gefährdung" }).ClickAsync();

            await page.WaitForURLAsync(u => new Uri(u).PathAndQuery == "/personen?ordnung=gefahr",
                new PageWaitForURLOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Hovering_a_picture_highlights_its_row_and_back()
    {
        var page = await OpenAsync();
        try
        {
            await ScrollToAsync(page, "bestand");
            // heute looks alike
            await Assertions.Expect(page.Locator(Side).Nth(1)).ToHaveAttributeAsync("aria-current", Current);
            var labels = page.Locator("#labels .lab");
            await Assertions.Expect(labels).ToHaveCountAsync(6, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });

            var point = await page.EvaluateAsync<double[]>(LabelPoint, 0);
            await page.Mouse.MoveAsync((float)point[0], (float)point[1]);

            var first = page.Locator("#kapitel-bestand .eintrag[data-i='0']");
            await Assertions.Expect(first).ToHaveClassAsync(new Regex("aktiv"));
            await Assertions.Expect(labels.Nth(0)).ToHaveClassAsync(new Regex("aktiv"));

            await page.Locator("#kapitel-bestand .eintrag[data-i='1']").HoverAsync();
            await Assertions.Expect(labels.Nth(1)).ToHaveClassAsync(new Regex("aktiv"));
            await Assertions.Expect(first).Not.ToHaveClassAsync(new Regex("aktiv"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_slider_names_the_chosen_day()
    {
        var page = await OpenAsync();
        try
        {
            await ScrollToAsync(page, "puls");
            var line = page.Locator("#kapitel-puls .tageswert span");
            var today = await line.InnerTextAsync();
            Assert.EndsWith("bis jetzt", today);

            var slider = page.Locator("#kapitel-puls .regler");
            await slider.FocusAsync();
            await slider.PressAsync("ArrowLeft");

            await Assertions.Expect(line).Not.ToHaveTextAsync(today);
            await Assertions.Expect(line).Not.ToContainTextAsync("bis jetzt");
            await Assertions.Expect(slider).ToHaveAttributeAsync("aria-valuetext", new Regex(@"\d+\."));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_whole_page_fits_375px()
    {
        var page = await OpenAsync(phone: true);
        try
        {
            await Assertions.Expect(page.Locator("h1")).ToHaveCountAsync(1);
            foreach (var chapter in new[] { "heute", "bestand", "gefahr", "puls", "antraege", "massnahmen", "pflege", "ehrungen" })
            {
                await ScrollToAsync(page, chapter);
                await page.WaitForTimeoutAsync(200);
                var width = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
                Assert.True(width <= 375, $"{chapter}: {width} px breit");
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
