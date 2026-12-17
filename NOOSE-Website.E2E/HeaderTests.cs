using System.Text.Json;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Phone header at 375 px: secondary actions sit in the drop from first paint.</summary>
[Collection(E2ECollection.Name)]
public sealed class HeaderTests(E2EFixture fixture)
{
    private const int Width = 375;
    private const int Height = 812;

    // every width
    private const string DropButton = ".mud-main-content .noose-tropfen-knopf >> visible=true";
    private const string MenuButton = ".mud-main-content .noose-kopfmenue-knopf button >> visible=true";
    private static readonly LocatorAssertionsToHaveAttributeOptions Landed = new() { Timeout = 10_000 };

    // The header row and its visible controls, measured against the screen.
    private const string HeaderScript = """
        () => {
          const row = document.querySelector('.mud-main-content .noose-kopf-umbruch');
          if (!row) return null;
          const vv = window.visualViewport;
          const shown = e => { for (let n = e; n; n = n.parentElement) { if (n.hasAttribute('inert') || getComputedStyle(n).opacity === '0') return false; } return true; };
          const visible = e => { const r = e.getBoundingClientRect(); return r.width > 0 && r.height > 0 && shown(e); };
          const controls = [...row.querySelectorAll('button, a, summary')].filter(visible);
          return {
            screenWidth: vv ? vv.width : window.innerWidth,
            rowRight: row.getBoundingClientRect().right,
            outside: controls
              .filter(e => e.getBoundingClientRect().right > (vv ? vv.width : window.innerWidth) + 0.5)
              .map(e => (e.getAttribute('aria-label') || e.textContent || e.tagName).trim()),
            labels: controls.map(e => (e.getAttribute('aria-label') || e.textContent || '').trim())
          };
        }
        """;

    /// <summary>
    /// The prerendered page, before any script runs, already has the narrow header: Blazor's script is blocked, so
    /// what the test sees is exactly the first paint, and nothing may wait for a width check on the circuit.
    /// </summary>
    [E2EFact]
    public async Task Header_is_narrow_on_first_paint()
    {
        var page = await fixture.NewPhonePageAsync(Width, Height);
        try
        {
            await page.RouteAsync("**/_framework/blazor.web.js*", route => route.AbortAsync());
            await page.GotoAsync("/personen", new PageGotoOptions { WaitUntil = WaitUntilState.Commit, Timeout = 60_000 });
            await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);

            var header = await page.EvaluateAsync<JsonElement>(HeaderScript);
            Assert.True(header.ValueKind == JsonValueKind.Object, "Seitenkopf (.noose-kopf-umbruch) fehlt in der ersten Auslieferung");

            var outside = header.GetProperty("outside").EnumerateArray().Select(e => e.GetString()).ToList();
            Assert.True(outside.Count == 0, $"Seitenkopf ragt über den Rand: {string.Join(", ", outside)}");

            var labels = header.GetProperty("labels").EnumerateArray().Select(e => e.GetString()).ToList();
            Assert.DoesNotContain(labels, l => l != null && l.Contains("CSV", StringComparison.Ordinal));
            // waits for layout: a busy runner checked before the stylesheet applied; Blazor stays blocked meanwhile
            await Assertions.Expect(page.Locator(DropButton))
                .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10_000 });
            await Assertions.Expect(page.Locator(".mud-main-content .noose-tropfen-liste").First).ToHaveAttributeAsync("inert", "");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Header_drop_holds_secondary_actions()
    {
        var page = await fixture.NewPhonePageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await FluidTests.ReadyDropAsync(page);

            var inlineCsv = page.Locator(".mud-main-content .noose-kopf-umbruch button:has-text('CSV')");
            Assert.False(await inlineCsv.IsVisibleAsync(), "CSV steht bei 375 px noch in der Kopfzeile");

            await page.Locator(DropButton).TapAsync();
            await Assertions.Expect(page.Locator(DropButton)).ToHaveAttributeAsync("aria-expanded", "true", Landed);
            await Assertions.Expect(Drop(page, "CSV herunterladen")).ToHaveAttributeAsync("data-tropfen-da", "", Landed);

            // same leadership check
            await Assertions.Expect(Drop(page, "Zusammenführen")).ToHaveAttributeAsync("data-tropfen-da", "", Landed);
            await Assertions.Expect(Drop(page, "Papierkorb")).ToHaveAttributeAsync("data-tropfen-da", "", Landed);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    /// <summary>From 960 px: side actions in the drop, no ⋮ menu.</summary>
    [E2EFact]
    public async Task Wide_header_puts_side_actions_in_the_drop()
    {
        var page = await fixture.NewPageAsync(1280, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await FluidTests.ReadyDropAsync(page);

            var row = page.Locator(".mud-main-content .noose-kopf-umbruch");
            // demo cannot write
            await Assertions.Expect(row.Locator("a:has-text('Neue Person')")).ToHaveCountAsync(0);
            await Assertions.Expect(row.Locator(".noose-tropfen-knopf >> visible=true")).ToBeVisibleAsync();
            await Assertions.Expect(Drop(page, "CSV herunterladen")).ToHaveCountAsync(1);
            await Assertions.Expect(Drop(page, "Zusammenführen")).ToHaveCountAsync(1);
            Assert.False(await row.Locator("button:has-text('CSV')").IsVisibleAsync(), "CSV steht noch als Knopf in der Kopfzeile");
            Assert.False(await page.Locator(MenuButton).IsVisibleAsync(), "⋮-Menü ist ab 960 px sichtbar");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static ILocator Drop(IPage page, string label)
        => page.Locator($".mud-main-content .noose-tropfen-eintrag:has([aria-label='{label}'])");
}
