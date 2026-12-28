using System.Text.Json;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Rebuilt pages must show the measured fonts, colours and positions; screenshots are saved for a look by eye.</summary>
[Collection(E2ECollection.Name)]
public sealed class MockupMatchTests(E2EFixture fixture)
{
    private const int Width = 1440;
    private const int Height = 900;
    private const string IdSuffix = "/{id}";

    private static readonly string[] _pages =
    [
        "/personen", "/personen/{id}", "/dashboard", "/operationen", "/operationen/{id}", "/einsatzalarme",
        "/bewerbungen", "/bewerbungen/{id}", "/fraktionen", "/fraktionen/{id}",
        "/personengruppen", "/personengruppen/{id}", "/parteien", "/parteien/{id}",
        "/drogenrouten", "/drogenrouten/{id}", "/vorgaenge", "/vorgaenge/{id}",
        "/ermittlungen", "/ermittlungen/{id}", "/taskforces", "/taskforces/{id}",
        "/asservatenkammer?ansicht=liste", "/anordnungen", "/anordnungen/{id}",
        "/fahndung", "/hinweise", "/informanten", "/informanten/{id}", "/entfuehrungen", "/entfuehrungen/{id}", "/schusswaffengebrauch",
        "/meine-schicht", "/aufgaben", "/aufgaben/{id}", "/brett", "/brett/{id}", "/aktivitaeten", "/aktivitaeten/{id}",
        "/statistik", "/nachweis", "/ermittlungshinweise", "/graph", "/suche", "/ki-assistent",
        "/kalender", "/kalender/{id}", "/besprechungen", "/besprechungen/{id}", "/praesentationen", "/praesentationen/{id}",
        "/personal", "/personal/{id}",
        "/kasse", "/kasse/buchung/{id}", "/finanzierungen", "/finanzierungen/{id}", "/verpflegung", "/verpflegung/{id}", "/abmeldungen",
        "/tests", "/funk", "/wiedervorlagen", "/watchlist",
        "/admin/freigaben", "/admin/agenten", "/tickets", "/tickets/{id}", "/papierkorb",
    ];

    private static readonly (int Width, int Height)[] _desks = [(Width, Height), (1280, 720)];

    /// <summary>Pages not rebuilt yet; remove a page once it is.</summary>
    private static readonly HashSet<string> Pending = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    // first rendered match per selector, null when there is none
    private const string ReadScript = """
        selectors => JSON.stringify(Object.fromEntries(selectors.map(selector => {
          const el = [...document.querySelectorAll(selector)].find(e => {
            const r = e.getBoundingClientRect();
            return r.width > 0 || r.height > 0;
          });
          if (!el) return [selector, null];
          const s = getComputedStyle(el);
          const r = el.getBoundingClientRect();
          return [selector, {
            font: s.fontFamily.split(',')[0].trim().replace(/^["']|["']$/g, ''),
            sizePx: parseFloat(s.fontSize),
            weight: s.fontWeight,
            color: s.color,
            left: r.left,
            top: r.top,
            height: r.height
          }];
        })))
        """;

    // endless animations never finish
    private const string SettledScript = """
        () => document.fonts.status === 'loaded'
          && !document.querySelector('.verschluesselt, .mud-table-loading, .mud-progress-linear, .mud-skeleton, [aria-busy="true"]')
          && document.getAnimations().every(a => a.playState !== 'running' || a.effect?.getComputedTiming().iterations === Infinity)
        """;

    public static TheoryData<string> Pages()
    {
        var data = new TheoryData<string>();
        foreach (var page in _pages)
            data.Add(page);
        return data;
    }

    public static TheoryData<string, int, int> Shots()
    {
        var data = new TheoryData<string, int, int>();
        foreach (var page in _pages)
            foreach (var (width, height) in _desks)
                data.Add(page, width, height);
        return data;
    }

    [E2ETheory]
    [MemberData(nameof(Pages))]
    public async Task Page_matches_the_mockup(string page)
    {
        Skip.If(Pending.Contains(page), $"{page}: not rebuilt yet");
        var browser = await fixture.NewPageAsync(Width, Height);
        try
        {
            var path = await OpenAsync(browser, page);
            Assert.True(path is not null, $"{page}: no record in the demo data");
            await SettleAsync(browser);

            var expected = MockupValues.For(page);
            // the notice of the demo mode moves everything below it
            await browser.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
            // the template has short names, long ones are set smaller on purpose
            await browser.EvaluateAsync("() => document.querySelector('main h1.lang')?.classList.remove('lang')");
            // as text, objects come with reference marks
            var raw = await browser.EvaluateAsync<string>(ReadScript, expected.Select(v => v.Selector).ToArray());
            var shown = JsonSerializer.Deserialize<Dictionary<string, ShownElement?>>(raw, _json)!;
            var differences = expected.SelectMany(v => v.Differences(shown[v.Selector])).ToList();
            // Assert.Empty would cut the list
            Assert.True(differences.Count == 0, $"{path}:\n{string.Join('\n', differences)}");
        }
        finally
        {
            await browser.Context.CloseAsync();
        }
    }

    // two theories, so that CI can run them side by side
    [E2ETheory]
    [MemberData(nameof(Shots))]
    public Task Desk_is_photographed(string page, int width, int height) => PhotographAsync(page, width, height);

    [E2ETheory]
    [MemberData(nameof(Pages))]
    public Task Phone_is_photographed(string page) => PhotographAsync(page, 375, 812);

    private async Task PhotographAsync(string page, int width, int height)
    {
        var browser = width < 600
            ? await fixture.NewPhonePageAsync(width, height)
            : await fixture.NewPageAsync(width, height);
        try
        {
            var path = await OpenAsync(browser, page);
            Skip.If(path is null, $"{page}: no record in the demo data");
            await SettleAsync(browser);

            var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "mockup");
            Directory.CreateDirectory(folder);
            var name = page.Trim('/').Replace('/', '_').Replace("{", "").Replace("}", "").Replace('?', '_').Replace('=', '_');
            await browser.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(folder, $"{name}-{width}x{height}.png"),
            });
        }
        finally
        {
            await browser.Context.CloseAsync();
        }
    }

    /// <summary>Opens the page, for a record page the first one of its list; null when the list has none.</summary>
    private static async Task<string?> OpenAsync(IPage browser, string page)
    {
        var path = page;
        if (page.EndsWith(IdSuffix, StringComparison.Ordinal))
        {
            var prefix = page[..^IdSuffix.Length] + "/";
            // some records are listed under another address
            var list = RouteCatalog.DetailSeeds.FirstOrDefault(s => s.LinkPrefix == prefix).ListRoute ?? prefix.TrimEnd('/');
            await RecordLinks.OpenAsync(browser, list);
            var record = await RecordLinks.FindDetailPathAsync(browser, prefix);
            if (record is null)
                return null;
            path = record;
        }
        await RecordLinks.OpenAsync(browser, path);
        return path;
    }

    private static async Task SettleAsync(IPage browser)
    {
        await browser.EvaluateAsync("() => document.fonts.ready.then(() => true)");
        try
        {
            await browser.WaitForFunctionAsync(SettledScript, null, new PageWaitForFunctionOptions { Timeout = 15_000 });
        }
        catch (TimeoutException)
        {
            /* best effort */
        }
        // canvas has no signal
        await browser.WaitForTimeoutAsync(3000);
    }
}
