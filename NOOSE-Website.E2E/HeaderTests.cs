using System.Text.Json;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Head of a page at 375 px: it fits from the first paint, secondary actions wait behind "Mehr".</summary>
[Collection(E2ECollection.Name)]
public sealed class HeaderTests(E2EFixture fixture)
{
    private const int Width = 375;
    private const int Height = 812;

    // every width
    private const string More = "#inhalt .taten details.menu > summary";
    private const string Panel = "#inhalt .taten details.menu[open] > div";

    // The question of the page and its visible controls, measured against the screen.
    private const string HeaderScript = """
        () => {
          const head = document.querySelector('#inhalt h1');
          if (!head) return null;
          const wide = window.visualViewport ? window.visualViewport.width : window.innerWidth;
          const shown = e => { const r = e.getBoundingClientRect(); return r.width > 0 && r.height > 0; };
          const parts = [head, ...document.querySelectorAll('#inhalt .taten :is(button, a, summary)')].filter(shown);
          return {
            outside: parts.filter(e => { const r = e.getBoundingClientRect(); return r.right > wide + 0.5 || r.left < -0.5; })
              .map(e => (e.getAttribute('aria-label') || e.textContent || e.tagName).trim())
          };
        }
        """;

    /// <summary>
    /// The prerendered page, before any script runs, already has the narrow head: Blazor's script is blocked, so
    /// what the test sees is exactly the first paint, and nothing may wait for a width check on the circuit.
    /// </summary>
    [E2EFact]
    public async Task Header_is_narrow_on_first_paint()
    {
        var page = await fixture.NewPhonePageAsync(Width, Height);
        try
        {
            await page.RouteAsync("**/_framework/blazor.web.js*", route => route.AbortAsync());
            await page.GotoAsync("/benachrichtigungen", new PageGotoOptions { WaitUntil = WaitUntilState.Commit, Timeout = 60_000 });
            await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
            // waits for layout: a busy runner checked before the stylesheet applied; Blazor stays blocked meanwhile
            await Assertions.Expect(page.Locator("#inhalt h1")).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10_000 });

            var header = await page.EvaluateAsync<JsonElement>(HeaderScript);
            Assert.True(header.ValueKind == JsonValueKind.Object, "Seitenkopf fehlt in der ersten Auslieferung");

            var outside = header.GetProperty("outside").EnumerateArray().Select(e => e.GetString()).ToList();
            Assert.True(outside.Count == 0, $"Seitenkopf ragt über den Rand: {string.Join(", ", outside)}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Secondary_actions_wait_behind_more(bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(Width, Height) : await fixture.NewPageAsync(1280, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            var record = await RecordLinks.FindDetailPathAsync(page, "/personen/");
            Assert.False(record is null, "/personen: keine Akte in den Demo-Daten");
            await RecordLinks.OpenAsync(page, record!);

            var more = page.Locator(More).First;
            await Assertions.Expect(more).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(Panel)).ToHaveCountAsync(0);
            await more.ClickAsync();
            await Assertions.Expect(page.Locator(Panel)).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10_000 });
            Assert.True(await page.Locator($"{Panel} :is(a, button) >> visible=true").CountAsync() > 1, "Menü ohne Einträge");

            var box = await page.Locator(Panel).BoundingBoxAsync();
            Assert.True(box!.X >= 0 && box.X + box.Width <= (phone ? Width : 1280), "Menü ragt über den Rand");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
