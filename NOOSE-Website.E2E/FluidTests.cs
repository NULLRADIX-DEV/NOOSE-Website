using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Motion from the fluidity layer: overlays, badges and page changes.</summary>
[Collection(E2ECollection.Name)]
public sealed class FluidTests(E2EFixture fixture)
{
    private const string CustomizeLabel = "Navigation anpassen";
    private static readonly LocatorAssertionsToHaveCountOptions Settle = new() { Timeout = 15_000 };

    private const string Account = ".kopf-rechts summary[aria-label^='Profilmenü']";

    // the customizer button sits in the account menu
    private static async Task<ILocator> OpenerAsync(IPage page)
    {
        await page.Locator(Account).ClickAsync();
        return page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = CustomizeLabel }).First;
    }

    [E2EFact]
    public async Task Dialog_grows_from_its_button()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var button = await OpenerAsync(page);
            var box = await button.BoundingBoxAsync();
            Assert.NotNull(box);

            await button.ClickAsync();
            var dialog = page.Locator(".mud-dialog");
            await dialog.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
            await page.WaitForFunctionAsync(
                "() => { const d = document.querySelector('.mud-dialog'); return !!d && d.style.getPropertyValue('--noose-ursprung-x') !== '' && d.getAnimations().every(a => a.playState === 'finished'); }",
                null, new PageWaitForFunctionOptions { Timeout = 15_000 });

            var origin = await page.EvaluateAsync<double[]>("""
                () => {
                  const d = document.querySelector('.mud-dialog');
                  const r = d.getBoundingClientRect();
                  const x = parseFloat(d.style.getPropertyValue('--noose-ursprung-x'));
                  const y = parseFloat(d.style.getPropertyValue('--noose-ursprung-y'));
                  return [r.left + x, r.top + y, r.height];
                }
                """);

            Assert.False(double.IsNaN(origin[0]) || double.IsNaN(origin[1]), "Ursprung fehlt");
            Assert.InRange(origin[0], box!.X - 8, box.X + box.Width + 8);
            // later growth recentres
            var slack = origin[2] / 2 + 8;
            Assert.InRange(origin[1], box.Y - slack, box.Y + box.Height + slack);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Closed_dialog_leaves_nothing_clickable()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var button = await OpenerAsync(page);
            await button.ClickAsync();
            var dialog = page.Locator(".mud-dialog:not(.noose-nachbild)");
            await dialog.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });

            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Schließen", Exact = true }).ClickAsync();
            await Assertions.Expect(dialog).ToHaveCountAsync(0, Settle);

            await page.WaitForTimeoutAsync(300);
            await Assertions.Expect(page.Locator(".noose-nachbild")).ToHaveCountAsync(0, Settle);
            await page.Locator(Account).ClickAsync(new LocatorClickOptions { Timeout = 5_000, Trial = true });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Badge_bounces_when_count_changes()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.EvaluateAsync("""
                () => {
                  const b = document.createElement('span');
                  b.id = 'e2e-zahl';
                  b.setAttribute('data-fluid-zahl', 'true');
                  b.style.display = 'inline-block';
                  b.textContent = '3';
                  document.querySelector('#inhalt').appendChild(b);
                }
                """);
            await page.WaitForTimeoutAsync(100);
            await page.EvaluateAsync("() => { document.getElementById('e2e-zahl').firstChild.data = '4'; }");

            await page.WaitForFunctionAsync(
                "() => document.getElementById('e2e-zahl').getAnimations().some(a => a.playState === 'running')",
                null, new PageWaitForFunctionOptions { Timeout = 5_000 });
            Assert.Equal("4", await page.Locator("#e2e-zahl").InnerTextAsync());
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Snackbar_glides_out()
    {
        var page = await fixture.NewPageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.Locator("#mud-snackbar-container").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 });
            await page.EvaluateAsync("""
                () => {
                  const s = document.createElement('div');
                  s.id = 'e2e-meldung';
                  s.className = 'mud-snackbar mud-alert-filled-success';
                  s.textContent = 'Gespeichert';
                  document.getElementById('mud-snackbar-container').appendChild(s);
                }
                """);
            await page.WaitForTimeoutAsync(800);

            // one round trip
            var gliding = await page.EvaluateAsync<bool>("""
                async () => {
                  document.getElementById('e2e-meldung').remove();
                  await new Promise(r => setTimeout(r, 0));
                  return [...document.querySelectorAll('.mud-snackbar.noose-nachbild')].some(g => g.getAnimations().length > 0);
                }
                """);
            Assert.True(gliding);
            var width = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
            Assert.True(width <= 375, $"Seite scrollt seitlich ({width} px)");

            await page.WaitForTimeoutAsync(1_000);
            Assert.Equal(0, await page.Locator(".mud-snackbar.noose-nachbild").CountAsync());
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Row_click_opens_record_without_a_transition()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/personal");
            var link = page.Locator("#inhalt .brett a.t[href^='/personal/']").First;
            await link.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
            var href = await link.GetAttributeAsync("href");
            Assert.False(string.IsNullOrEmpty(href), "/personal: keine Karte in den Demo-Daten");
            await page.EvaluateAsync("""
                () => {
                  window.__vt = 0;
                  const end = performance.now() + 3000;
                  const tick = () => {
                    if (document.getAnimations().some(a => a.effect && (a.effect.pseudoElement || '').startsWith('::view-transition'))) window.__vt++;
                    if (performance.now() < end) setTimeout(tick, 5);
                  };
                  tick();
                }
                """);

            await link.ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == href);
            await Assertions.Expect(page.Locator("#inhalt h1.anker").First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });

            Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__vt"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
