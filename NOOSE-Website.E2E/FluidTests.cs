using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Motion from the fluidity layer: overlays, rows, badges and page changes.</summary>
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
    public async Task New_rows_settle_within_300_ms()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenEmptyAsync(page);
            // the table comes by hand, the rebuilt pages have none
            await page.EvaluateAsync("""
                () => {
                  const box = document.createElement('div');
                  const row = name => `<tr class="mud-table-row"><td class="mud-table-cell">${name}</td><td class="mud-table-cell">Entwurf</td></tr>`;
                  box.innerHTML = `<table class="mud-table-root"><tbody class="mud-table-body">${row('Eins')}${row('Zwei')}${row('Drei')}</tbody></table>`;
                  document.getElementById('inhalt').prepend(box);
                }
                """);
            var rows = page.Locator(".mud-table-body tr");
            await page.WaitForTimeoutAsync(500);
            var first = await rows.First.InnerTextAsync();
            await page.EvaluateAsync("""
                () => {
                  const body = document.querySelector('.mud-table-body');
                  body.setAttribute('data-e2e-alt', '');
                  const fresh = [...body.querySelectorAll('tr')].map(r => r.cloneNode(true));
                  fresh[0].cells[0].textContent = 'neu';
                  body.replaceChildren(...fresh);
                }
                """);
            var change = await page.WaitForFunctionAsync("""
                first => {
                  const rows = [...document.querySelectorAll('.mud-table-body tr')];
                  if (!rows.length || rows[0].innerText === first) return null;
                  const fresh = rows.filter(r => !r.hasAttribute('data-e2e-alt') && r.parentElement.hasAttribute('data-e2e-alt'));
                  const ends = fresh.flatMap(r => r.getAnimations()).map(a => a.effect.getComputedTiming().endTime);
                  return { fresh: fresh.length, running: ends.length > 0, end: Math.max(0, ...ends) };
                }
                """, first, new PageWaitForFunctionOptions { Timeout = 15_000 });
            var seen = await change.JsonValueAsync<System.Text.Json.JsonElement>();
            if (seen.GetProperty("fresh").GetInt32() > 0)
                Assert.True(seen.GetProperty("running").GetBoolean(), "neue Zeilen kommen ohne Bewegung");
            Assert.InRange(seen.GetProperty("end").GetDouble(), 0, 300);
            // slow frames lag
            await page.EvaluateAsync("""
                () => Promise.allSettled([...document.querySelectorAll('.mud-table-body tr')]
                  .flatMap(r => r.getAnimations()).map(a => a.finished))
                """);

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

    private const string DropRoot = "#inhalt .noose-tropfen";
    private const string DropTrigger = "#inhalt .noose-tropfen-knopf";
    private const string DropList = "#inhalt .noose-tropfen-liste";
    private const string FocusInDrops = "() => !!(document.activeElement && document.activeElement.closest('.noose-tropfen-liste'))";

    // generous for CI
    private static readonly LocatorAssertionsToHaveAttributeOptions Soon = new() { Timeout = 5_000 };
    private static readonly LocatorAssertionsToHaveAttributeOptions Short = new() { Timeout = 2_000 };
    private static readonly PageWaitForFunctionOptions Settled = new() { Timeout = 10_000 };

    // markup of ActionDrops in a page head; no rebuilt page has one any more
    private const string HeaderMarkup = """
        <div style="position:absolute;top:140px;left:0;right:40px;z-index:5;display:flex;justify-content:flex-end">
          <div class="noose-tropfen no-print" id="noose-tropfen-kopf" data-tropfen-stufe="mittel">
            <div class="noose-tropfen-goo" aria-hidden="true"><span class="noose-tropfen-anker"></span></div>
            <span class="noose-tropfen-feld" aria-hidden="true"></span>
            <button type="button" class="mud-button-root mud-icon-button mud-inherit-text noose-tropfen-knopf" aria-label="Weitere Aktionen" aria-haspopup="true" aria-expanded="false" aria-controls="noose-tropfen-kopf-liste"><span class="mud-icon-button-label"><svg class="mud-icon-root mud-svg-icon mud-icon-size-medium" viewBox="0 0 24 24"><path d="M6 10a2 2 0 1 0 0 4 2 2 0 0 0 0-4zm6 0a2 2 0 1 0 0 4 2 2 0 0 0 0-4zm6 0a2 2 0 1 0 0 4 2 2 0 0 0 0-4z"/></svg></span></button>
            <div class="noose-tropfen-liste" id="noose-tropfen-kopf-liste" role="menu" aria-label="Weitere Aktionen" aria-hidden="true" inert>
              <div class="noose-tropfen-eintrag"><button type="button" class="mud-button-root mud-icon-button" aria-label="Alle als gelesen" role="menuitem">A</button><span class="noose-tropfen-text" aria-hidden="true">Alle als gelesen</span></div>
              <div class="noose-tropfen-eintrag"><a class="mud-button-root mud-icon-button" href="/profil" aria-label="Einstellen" role="menuitem">E</a><span class="noose-tropfen-text" aria-hidden="true">Einstellen</span></div>
            </div>
          </div>
        </div>
        """;

    /// <summary>A live page with a drop in its head, wired by fluid.js.</summary>
    private static async Task OpenWithDropAsync(IPage page)
    {
        await RecordLinks.OpenAsync(page, "/benachrichtigungen");
        await Assertions.Expect(page.Locator("#inhalt h1").First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
        await page.EvaluateAsync("html => document.querySelector('#inhalt').insertAdjacentHTML('beforeend', html)", HeaderMarkup);
        // the stage of the page would take the pointer
        await page.EvaluateAsync("() => document.querySelectorAll('#buehne, .vorn').forEach(e => e.style.setProperty('display', 'none', 'important'))");
        await page.EvaluateAsync("() => window.nooseFluid.attachDrops('noose-tropfen-kopf')");
        await ReadyDropAsync(page);
    }

    private const string SettledScript = "() => !document.querySelector('.noose-tropfen-fliesst')";

    /// <summary>Waits until fluid.js has wired the first drop of the page.</summary>
    private static async Task<ILocator> ReadyDropAsync(IPage page)
    {
        var root = page.Locator(DropRoot).First;
        await Assertions.Expect(root).ToHaveAttributeAsync("data-tropfen-bereit", "", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
        return root;
    }

    private static ILocator Drop(IPage page, string label) =>
        page.Locator($"#inhalt .noose-tropfen-eintrag:has([aria-label='{label}'])");

    [E2EFact]
    public async Task Drops_open_on_hover_and_keyboard()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await OpenWithDropAsync(page);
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
            await Assertions.Expect(Drop(page, "Einstellen")).ToHaveAttributeAsync("data-tropfen-da", "", Soon);
            await Assertions.Expect(page.Locator("#inhalt .noose-tropfen-liste a[aria-label='Einstellen']")).ToHaveCountAsync(1);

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
            await OpenWithDropAsync(page);
            var trigger = page.Locator(DropTrigger).First;
            var box = await trigger.BoundingBoxAsync();
            Assert.NotNull(box);
            await trigger.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true", Soon);

            // last slot early
            var count = await page.Locator("#inhalt .noose-tropfen-offen .noose-tropfen-eintrag").CountAsync();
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
            await OpenWithDropAsync(page);
            var trigger = page.Locator(DropTrigger).First;
            var list = page.Locator(DropList).First;
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(list).ToHaveAttributeAsync("inert", "");
            await Assertions.Expect(list).ToHaveAttributeAsync("aria-hidden", "true");
            var reachable = await page.EvaluateAsync<int>(
                "() => [...document.querySelectorAll('#inhalt .noose-tropfen-liste :is(button, a[href])')].filter(e => e.tabIndex !== -1).length");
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
            await OpenWithDropAsync(page);

            var trigger = page.Locator(DropTrigger).First;
            await trigger.TapAsync();
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true", Soon);
            var entries = page.Locator("#inhalt .noose-tropfen-offen .noose-tropfen-eintrag");
            Assert.True(await entries.CountAsync() > 1, "Seitenkopf ohne Tropfen");
            await page.WaitForFunctionAsync(SettledScript, null, Settled);

            var outside = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('#inhalt .noose-tropfen-offen .noose-tropfen-eintrag')]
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
            await RecordLinks.OpenAsync(page, "/benachrichtigungen");
            await Assertions.Expect(page.Locator("#inhalt h1").First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(".noose-schnell")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("[aria-label='Neu anlegen']")).ToHaveCountAsync(0);

            await RecordLinks.OpenAsync(page, "/personal");
            var record = await RecordLinks.FindDetailPathAsync(page, "/personal/");
            Assert.False(record is null, "/personal: keine Akte in den Demo-Daten");
            await RecordLinks.OpenAsync(page, record!);
            await Assertions.Expect(page.Locator("#inhalt h1.anker").First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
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
            await OpenWithDropAsync(page);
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
}
