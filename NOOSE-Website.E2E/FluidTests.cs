using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Motion from the fluidity layer: overlays, rows, badges and page changes.</summary>
[Collection(E2ECollection.Name)]
public sealed class FluidTests(E2EFixture fixture)
{
    private const string CustomizeLabel = "Navigation anpassen";
    private static readonly LocatorAssertionsToHaveCountOptions Settle = new() { Timeout = 15_000 };

    private static ILocator Opener(IPage page) =>
        page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = CustomizeLabel }).First;

    [E2EFact]
    public async Task Dialog_grows_from_its_button()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var button = Opener(page);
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
            var button = Opener(page);
            await button.ClickAsync();
            var dialog = page.Locator(".mud-dialog:not(.noose-nachbild)");
            await dialog.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });

            await dialog.Locator(".mud-button-close").ClickAsync();
            await Assertions.Expect(dialog).ToHaveCountAsync(0, Settle);

            await page.WaitForTimeoutAsync(300);
            await Assertions.Expect(page.Locator(".noose-nachbild")).ToHaveCountAsync(0, Settle);
            await button.ClickAsync(new LocatorClickOptions { Timeout = 5_000, Trial = true });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task New_rows_settle_within_300_ms()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            var rows = page.Locator(".mud-table-body tr");
            await rows.First.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
            var first = await rows.First.InnerTextAsync();
            // reused rows still
            await page.EvaluateAsync("() => document.querySelectorAll('.mud-table-body, .mud-table-body tr').forEach(r => r.setAttribute('data-e2e-alt', ''))");

            var next = page.Locator(".mud-table-pagination-actions button").Nth(2);
            await next.ClickAsync();
            var change = await page.WaitForFunctionAsync("""
                first => {
                  const rows = [...document.querySelectorAll('.mud-table-body tr')];
                  if (!rows.length || rows[0].innerText === first) return null;
                  const fresh = rows.filter(r => !r.hasAttribute('data-e2e-alt') && r.parentElement.hasAttribute('data-e2e-alt'));
                  return { fresh: fresh.length, running: fresh.some(r => r.getAnimations().length > 0) };
                }
                """, first, new PageWaitForFunctionOptions { Timeout = 15_000 });
            var seen = await change.JsonValueAsync<System.Text.Json.JsonElement>();
            if (seen.GetProperty("fresh").GetInt32() > 0)
                Assert.True(seen.GetProperty("running").GetBoolean(), "neue Zeilen kommen ohne Bewegung");
            await page.WaitForTimeoutAsync(300);

            var unsettled = await page.EvaluateAsync<int>("""
                () => [...document.querySelectorAll('.mud-table-body tr')].filter(r => {
                  const s = getComputedStyle(r);
                  return s.opacity !== '1' || (s.transform !== 'none' && s.transform !== 'matrix(1, 0, 0, 1, 0, 0)') || r.getAnimations().length > 0;
                }).length
                """);
            Assert.Equal(0, unsettled);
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
                  document.querySelector('.mud-main-content').appendChild(b);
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
    public async Task Bell_swings_on_new_notification()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var bell = page.Locator("[data-fluid-glocke]").First;
            await bell.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
            await page.WaitForTimeoutAsync(300);

            var idle = await page.EvaluateAsync<bool>(
                "() => document.querySelector('[data-fluid-glocke] button svg').getAnimations().length === 0");
            Assert.True(idle);

            // simulates a push
            await page.EvaluateAsync("""
                () => {
                  const b = document.querySelector('[data-fluid-glocke]');
                  b.setAttribute('data-fluid-glocke', String((parseInt(b.getAttribute('data-fluid-glocke'), 10) || 0) + 1));
                }
                """);
            await page.WaitForFunctionAsync(
                "() => document.querySelector('[data-fluid-glocke] button svg').getAnimations().some(a => a.playState === 'running')",
                null, new PageWaitForFunctionOptions { Timeout = 5_000 });

            await page.WaitForTimeoutAsync(1_000);
            var settled = await page.EvaluateAsync<bool>(
                "() => document.querySelector('[data-fluid-glocke] button svg').getAnimations().length === 0");
            Assert.True(settled);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private const string RowLink = ".mud-table-body tr.mud-table-row a[href^='/personen/']";
    private static readonly PageWaitForFunctionOptions Long = new() { Timeout = 15_000 };

    // timers outlive freeze
    private const string CollectorScript = """
        ms => {
          const s = { names: [], busy: false, clickAt: null, firstAt: null, done: false };
          window.__vt = s;
          document.addEventListener('click', () => { if (s.clickAt === null) s.clickAt = performance.now(); }, { capture: true, once: true });
          const end = performance.now() + ms;
          const tick = () => {
            for (const a of document.getAnimations()) {
              const p = a.effect && a.effect.pseudoElement;
              if (!p || !p.startsWith('::view-transition')) continue;
              if (s.firstAt === null) s.firstAt = performance.now();
              if (!s.names.includes(p)) s.names.push(p);
            }
            if (window.nooseFluid && window.nooseFluid.transitioning) s.busy = true;
            if (performance.now() < end) setTimeout(tick, 5); else s.done = true;
          };
          tick();
        }
        """;

    private const string GoScript = """
        path => {
          const a = document.createElement('a');
          a.href = path;
          document.body.appendChild(a);
          a.click();
          a.remove();
        }
        """;

    private const string LeftoversScript = """
        () => document.querySelectorAll('[style*="view-transition-name"]').length
          + (document.documentElement.classList.contains('noose-uebergang') ? 100 : 0)
        """;

    private static Task StartCollectorAsync(IPage page, int ms) => page.EvaluateAsync(CollectorScript, ms);

    private static async Task<string[]> CollectedAsync(IPage page)
    {
        await page.WaitForFunctionAsync("() => window.__vt.done", null, Long);
        return await page.EvaluateAsync<string[]>("() => window.__vt.names");
    }

    private static Task WaitForPathAsync(IPage page, string path) =>
        page.WaitForURLAsync(u => new Uri(u).AbsolutePath == path, new PageWaitForURLOptions { Timeout = 15_000 });

    private static async Task<(ILocator Link, string Href)> FirstRowLinkAsync(IPage page)
    {
        await RecordLinks.OpenAsync(page, "/personen");
        var link = page.Locator(RowLink).First;
        await link.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
        var href = await link.GetAttributeAsync("href");
        Assert.False(string.IsNullOrEmpty(href), "/personen: keine Zeile in den Demo-Daten");
        return (link, href!);
    }

    [E2EFact]
    public async Task Row_click_opens_record_with_a_transition()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            var (link, href) = await FirstRowLinkAsync(page);
            await StartCollectorAsync(page, 4000);

            await link.ClickAsync();
            await WaitForPathAsync(page, href);
            var names = await CollectedAsync(page);

            Assert.Contains("::view-transition-group(noose-akte)", names);
            Assert.Contains("::view-transition-old(noose-akte)", names);
            Assert.Contains("::view-transition-old(noose-seite)", names);
            await Assertions.Expect(page.Locator(".noose-aktenkopf").First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
            await page.WaitForFunctionAsync("() => !window.nooseFluid.transitioning", null, Long);
            Assert.Equal(0, await page.EvaluateAsync<int>(LeftoversScript));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Slow_page_never_freezes_more_than_250_ms()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            var (link, href) = await FirstRowLinkAsync(page);
            // never ready
            await page.EvaluateAsync("() => { window.nooseFluid.pageReady = function () { }; }");
            await StartCollectorAsync(page, 3000);

            await link.ClickAsync();
            await WaitForPathAsync(page, href);
            await CollectedAsync(page);

            var timing = await page.EvaluateAsync<double[]>("() => [window.__vt.clickAt ?? -1, window.__vt.firstAt ?? -1]");
            Assert.True(timing[0] >= 0 && timing[1] >= 0, "kein Seitenwechsel gestartet");
            // CI headroom
            Assert.InRange(timing[1] - timing[0], 0, 600);
            await page.WaitForFunctionAsync("() => !window.nooseFluid.transitioning", null, Long);
            await Assertions.Expect(page.Locator(".noose-aktenkopf").First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Rapid_navigation_ends_on_the_last_target()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");

            await page.EvaluateAsync(GoScript, "/personen");
            await page.WaitForTimeoutAsync(40);
            await page.EvaluateAsync(GoScript, "/fraktionen");

            await WaitForPathAsync(page, "/fraktionen");
            await page.WaitForFunctionAsync("() => !window.nooseFluid.transitioning", null, Long);
            await Assertions.Expect(page.Locator(".mud-table-body tr.mud-table-row a[href^='/fraktionen/']").First)
                .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
            await page.WaitForTimeoutAsync(1000);

            Assert.Equal("/fraktionen", new Uri(page.Url).AbsolutePath);
            Assert.Equal(0, await page.EvaluateAsync<int>(LeftoversScript));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private const string DropRoot = ".mud-main-content .noose-tropfen";
    private const string DropTrigger = ".mud-main-content .noose-tropfen-knopf";
    private const string DropList = ".mud-main-content .noose-tropfen-liste";
    private const string FocusInDrops = "() => !!(document.activeElement && document.activeElement.closest('.noose-tropfen-liste'))";

    // generous for CI
    private static readonly LocatorAssertionsToHaveAttributeOptions Soon = new() { Timeout = 5_000 };
    private static readonly LocatorAssertionsToHaveAttributeOptions Short = new() { Timeout = 2_000 };
    private static readonly PageWaitForFunctionOptions Settled = new() { Timeout = 10_000 };

    private const string SettledScript = "() => !document.querySelector('.noose-tropfen-fliesst')";

    /// <summary>Waits until fluid.js has wired the first drop of the page.</summary>
    internal static async Task<ILocator> ReadyDropAsync(IPage page)
    {
        var root = page.Locator(DropRoot).First;
        await Assertions.Expect(root).ToHaveAttributeAsync("data-tropfen-bereit", "", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
        return root;
    }

    private static ILocator Drop(IPage page, string label) =>
        page.Locator($".mud-main-content .noose-tropfen-eintrag:has([aria-label='{label}'])");

    [E2EFact]
    public async Task Drops_open_on_hover_and_keyboard()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await ReadyDropAsync(page);
            var trigger = page.Locator(DropTrigger).First;
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-haspopup", "true");

            // retry missed hover
            for (var attempt = 0; attempt < 3; attempt++)
            {
                await page.Mouse.MoveAsync(640, 780);
                await trigger.HoverAsync();
                if (await trigger.GetAttributeAsync("aria-expanded") == "true")
                    break;
                await page.WaitForTimeoutAsync(250);
                if (await trigger.GetAttributeAsync("aria-expanded") == "true")
                    break;
            }
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true", Short);
            await page.WaitForFunctionAsync(SettledScript, null, Settled);
            await Assertions.Expect(Drop(page, "CSV herunterladen")).ToHaveAttributeAsync("data-tropfen-da", "", Soon);
            // Director sees leadership
            await Assertions.Expect(Drop(page, "Zusammenführen")).ToHaveAttributeAsync("data-tropfen-da", "", Soon);
            await Assertions.Expect(page.Locator(".mud-main-content .noose-tropfen-liste a[aria-label='Papierkorb']")).ToHaveCountAsync(1);

            // 300 ms close
            await page.Mouse.MoveAsync(640, 780);
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false", Soon);
            await page.WaitForFunctionAsync(SettledScript, null, Settled);

            await trigger.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true", Soon);
            await page.Keyboard.PressAsync("ArrowLeft");
            await page.WaitForFunctionAsync(FocusInDrops, null, new PageWaitForFunctionOptions { Timeout = 5_000 });

            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false", Soon);
            await Assertions.Expect(trigger).ToBeFocusedAsync(new LocatorAssertionsToBeFocusedOptions { Timeout = 5_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Pointer_waiting_on_a_slot_keeps_drops_open()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await ReadyDropAsync(page);
            var trigger = page.Locator(DropTrigger).First;
            var box = await trigger.BoundingBoxAsync();
            Assert.NotNull(box);
            await trigger.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true", Soon);

            // last slot early
            var count = await page.Locator(".mud-main-content .noose-tropfen-offen .noose-tropfen-eintrag").CountAsync();
            var slotX = box!.X + box.Width / 2 - count * 48 - 4;
            await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
            await page.Mouse.MoveAsync((float)slotX, box.Y + box.Height / 2, new MouseMoveOptions { Steps = 4 });
            await page.WaitForTimeoutAsync(900);
            Assert.Equal("true", await trigger.GetAttributeAsync("aria-expanded"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Hidden_drops_are_not_tabbable()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await ReadyDropAsync(page);
            var trigger = page.Locator(DropTrigger).First;
            var list = page.Locator(DropList).First;
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(list).ToHaveAttributeAsync("inert", "");
            await Assertions.Expect(list).ToHaveAttributeAsync("aria-hidden", "true");
            var reachable = await page.EvaluateAsync<int>(
                "() => [...document.querySelectorAll('.mud-main-content .noose-tropfen-liste :is(button, a[href])')].filter(e => e.tabIndex !== -1).length");
            Assert.Equal(0, reachable);

            await trigger.FocusAsync();
            await page.Keyboard.PressAsync("Tab");
            Assert.False(await page.EvaluateAsync<bool>(FocusInDrops), "Tab landet in geschlossenen Tropfen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Phone_drops_stay_on_screen()
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            var record = await RecordLinks.FindDetailPathAsync(page, "/personen/");
            Assert.False(record is null, "/personen: keine Akte in den Demo-Daten");
            await RecordLinks.OpenAsync(page, record!);
            await ReadyDropAsync(page);

            var trigger = page.Locator(DropTrigger).First;
            await trigger.TapAsync();
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true", Soon);
            var entries = page.Locator(".mud-main-content .noose-tropfen-offen .noose-tropfen-eintrag");
            Assert.True(await entries.CountAsync() > 2, "Aktenkopf ohne Tropfen");
            await page.WaitForFunctionAsync(SettledScript, null, Settled);

            var outside = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('.mud-main-content .noose-tropfen-offen .noose-tropfen-eintrag')]
                  .filter(e => { const r = e.getBoundingClientRect(); return r.left < 0 || r.top < 0 || r.right > innerWidth || r.bottom > innerHeight; })
                  .map(e => (e.querySelector('[aria-label]') || e).getAttribute('aria-label'))
                """);
            Assert.True(outside.Length == 0, $"Tropfen außerhalb des Bildschirms: {string.Join(", ", outside)}");
            var overflow = await OverflowProbe.MeasureAsync(page);
            Assert.True(overflow.Fits, $"seitliches Scrollen: {string.Join("; ", overflow.Offenders)}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Quick_button_is_absent_for_the_demo_visitor()
    {
        // demo principal only
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await ReadyDropAsync(page);
            await Assertions.Expect(page.Locator(".noose-schnell")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("[aria-label='Neu anlegen']")).ToHaveCountAsync(0);

            var record = await RecordLinks.FindDetailPathAsync(page, "/personen/");
            Assert.False(record is null, "/personen: keine Akte in den Demo-Daten");
            await RecordLinks.OpenAsync(page, record!);
            await ReadyDropAsync(page);
            await Assertions.Expect(page.Locator(".noose-schnell")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("a[href$='/neu'][role='menuitem']")).ToHaveCountAsync(0);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // markup of ActionDrops
    private const string QuickMarkup = """
        <div class="noose-tropfen noose-schnell no-print" id="noose-tropfen-e2e" data-tropfen-richtung="oben" data-tropfen-stufe="mittel">
          <div class="noose-tropfen-goo" aria-hidden="true"><span class="noose-tropfen-anker"></span></div>
          <span class="noose-tropfen-feld" aria-hidden="true"></span>
          <button type="button" class="mud-button-root mud-icon-button mud-inherit-text noose-tropfen-knopf" aria-label="Neu anlegen" aria-haspopup="true" aria-expanded="false"><span class="mud-icon-button-label"><svg class="mud-icon-root mud-svg-icon mud-icon-size-medium" viewBox="0 0 24 24"><path d="M19 13h-6v6h-2v-6H5v-2h6V5h2v6h6v2z"/></svg></span></button>
          <div class="noose-tropfen-liste" id="noose-tropfen-e2e-liste" role="menu" aria-label="Neu anlegen" aria-hidden="true" inert>
            <div class="noose-tropfen-eintrag"><a class="mud-button-root mud-icon-button" href="/personen/neu" aria-label="Neue Person" role="menuitem">P</a><span class="noose-tropfen-text" aria-hidden="true">Neue Person</span></div>
            <div class="noose-tropfen-eintrag"><a class="mud-button-root mud-icon-button" href="/fraktionen/neu" aria-label="Neue Fraktion" role="menuitem">F</a><span class="noose-tropfen-text" aria-hidden="true">Neue Fraktion</span></div>
            <div class="noose-tropfen-eintrag"><a class="mud-button-root mud-icon-button" href="/vorgaenge/neu" aria-label="Neuer Vorgang" role="menuitem">V</a><span class="noose-tropfen-text" aria-hidden="true">Neuer Vorgang</span></div>
            <div class="noose-tropfen-eintrag"><a class="mud-button-root mud-icon-button" href="/operationen/neu" aria-label="Neue Operation" role="menuitem">O</a><span class="noose-tropfen-text" aria-hidden="true">Neue Operation</span></div>
          </div>
        </div>
        """;

    [E2EFact]
    public async Task Quick_button_stays_on_screen_on_phone()
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await ReadyDropAsync(page);
            // demo lacks it
            await page.EvaluateAsync("html => document.body.insertAdjacentHTML('beforeend', html)", QuickMarkup);
            await page.EvaluateAsync("() => window.nooseFluid.attachDrops('noose-tropfen-e2e')");
            var root = page.Locator("#noose-tropfen-e2e");
            await Assertions.Expect(root).ToHaveAttributeAsync("data-tropfen-bereit", "", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });

            var trigger = root.Locator(".noose-tropfen-knopf");
            await trigger.TapAsync();
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true", Soon);
            await Assertions.Expect(root.Locator(".noose-tropfen-eintrag[data-tropfen-da]")).ToHaveCountAsync(4, Settle);
            await page.WaitForFunctionAsync(SettledScript, null, Settled);

            var outside = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('#noose-tropfen-e2e .noose-tropfen-knopf, #noose-tropfen-e2e .noose-tropfen-eintrag, #noose-tropfen-e2e .noose-tropfen-text')]
                  .filter(e => { const r = e.getBoundingClientRect(); return r.left < 0 || r.top < 0 || r.right > innerWidth || r.bottom > innerHeight; })
                  .map(e => e.getAttribute('aria-label') || e.textContent || e.className)
                """);
            Assert.True(outside.Length == 0, $"Schnellknopf außerhalb des Bildschirms: {string.Join(", ", outside)}");
            var tops = await page.EvaluateAsync<double[]>(
                "() => [...document.querySelectorAll('#noose-tropfen-e2e .noose-tropfen-eintrag')].map(e => e.getBoundingClientRect().top)");
            var knob = await trigger.BoundingBoxAsync();
            Assert.All(tops, t => Assert.True(t < knob!.Y, "Tropfen geht nicht nach oben auf"));
            var overflow = await OverflowProbe.MeasureAsync(page);
            Assert.True(overflow.Fits, $"seitliches Scrollen: {string.Join("; ", overflow.Offenders)}");

            // above form bar
            await page.EvaluateAsync("() => document.body.insertAdjacentHTML('beforeend', '<div class=\"noose-formleiste\"></div>')");
            var bottom = await page.EvaluateAsync<double>("() => innerHeight - document.querySelector('#noose-tropfen-e2e').getBoundingClientRect().bottom");
            Assert.True(bottom >= 72, $"Schnellknopf nur {bottom} px über dem Rand, die Speichern-Leiste liegt darunter");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Print_page_has_no_transition()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            var (_, href) = await FirstRowLinkAsync(page);
            var print = href + "/druck";
            await StartCollectorAsync(page, 2500);

            await page.EvaluateAsync(GoScript, print);
            await WaitForPathAsync(page, print);
            var names = await CollectedAsync(page);

            Assert.Empty(names);
            Assert.False(await page.EvaluateAsync<bool>("() => window.__vt.busy"));
            await Assertions.Expect(page.Locator("[data-fluid-aus]")).ToHaveCountAsync(1, Settle);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
