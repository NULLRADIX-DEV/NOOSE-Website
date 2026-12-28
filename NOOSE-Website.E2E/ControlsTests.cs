using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The shared controls: side list, menus, choices, numbers, sliders and the quick search. Pictures go to "bedienung".</summary>
[Collection(E2ECollection.Name)]
public sealed class ControlsTests(E2EFixture fixture)
{
    private static readonly LocatorAssertionsToBeVisibleOptions Shown = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    // a field as NumberInput draws it, put in by the test because the demo account writes nothing
    private const string Field = """
        () => {
          const box = document.createElement('div');
          box.innerHTML = `<label for="e2e-zahl">Menge</label><span class="zahl menge" style="width: 12rem"><input class="feld" id="e2e-zahl" type="text"
            role="spinbutton" aria-valuemin="1" aria-valuemax="20" data-schritt="1" data-stellen="2" value="3">
            <button type="button" tabindex="-1" data-um="-1" aria-label="Verringern"></button>
            <button type="button" tabindex="-1" data-um="1" aria-label="Erhöhen"></button></span><input id="e2e-danach">`;
          document.getElementById('inhalt').prepend(box);
          box.scrollIntoView({ block: 'center' });
          window.e2eChanges = 0;
          box.addEventListener('change', () => window.e2eChanges++);
        }
        """;

    private static async Task KeepAsync(IPage page, string name)
    {
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "bedienung");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }

    private async Task<(IPage Page, string Path)> RecordAsync(int width, int height)
    {
        var page = await fixture.NewPageAsync(width, height);
        await RecordLinks.OpenAsync(page, "/personen");
        var path = await RecordLinks.FindDetailPathAsync(page, "/personen/");
        Assert.True(path is not null, "/personen: kein Datensatz in den Demo-Daten");
        await RecordLinks.OpenAsync(page, path!);
        await Assertions.Expect(page.Locator("#inhalt .taten details.menu").First).ToBeAttachedAsync(new() { Timeout = 15_000 });
        return (page, path!);
    }

    // entries that wrap (titles of the handbook may) or, on a rebuilt page, are cut; counts are taken as three digits
    private const string Crowded = """
        () => {
          for (const b of document.querySelectorAll('#register li b')) if (/^\d+$/.test(b.textContent.trim())) b.textContent = '888';
          const old = !!document.querySelector('[data-breit]');
          const wrong = [];
          for (const entry of document.querySelectorAll('#register li :is(a, button)')) {
            if (!entry.getClientRects().length || entry.closest('.fragen, .handbuch-liste')) continue;
            const name = entry.querySelector('span');
            const text = entry.textContent.trim().replace(/\s+/g, ' ');
            const range = document.createRange();
            range.selectNodeContents(name ?? entry);
            const lines = new Set([...range.getClientRects()].filter(r => r.width > 1).map(r => Math.round(r.top / 4))).size;
            if (lines > 1) wrong.push(`bricht um: ${text}`);
            // names people gave are cut with dots
            const given = entry.closest('.unterhaltungen, .wartende') || entry.hasAttribute('data-h') || /^Chat: /.test(text);
            if (!old && !given && name && name.scrollWidth > name.clientWidth + 1) wrong.push(`passt nicht: ${text}`);
          }
          return wrong;
        }
        """;

    [E2EFact]
    public async Task Every_entry_of_the_side_list_is_one_line()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            var wrong = new List<string>();
            var measured = 0;
            var records = new List<string>();
            foreach (var route in RouteCatalog.StaticRoutes().Where(RouteCatalog.IsInternal))
            {
                await page.GotoAsync(route, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 60_000 });
                await page.WaitForTimeoutAsync(700);
                if (await page.Locator("#register").CountAsync() == 0)
                    continue;
                measured++;
                wrong.AddRange((await page.EvaluateAsync<string[]>(Crowded)).Select(w => $"{route}: {w}"));
                // the first record of each list as well
                foreach (var seed in RouteCatalog.DetailSeeds.Where(s => s.ListRoute == route))
                {
                    var hrefs = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('#inhalt a[href]')].map(a => a.pathname)");
                    if (hrefs.FirstOrDefault(h => RouteCatalog.IsDetailPath(h, seed.LinkPrefix)) is { } record)
                        records.Add(record);
                }
            }
            foreach (var record in records.Distinct())
            {
                await RecordLinks.OpenAsync(page, record);
                if (await page.Locator("#register").CountAsync() == 0)
                    continue;
                measured++;
                wrong.AddRange((await page.EvaluateAsync<string[]>(Crowded)).Select(w => $"{record}: {w}"));
            }

            Assert.True(measured > 60, $"nur {measured} Seiten mit Verzeichnis");
            Assert.True(wrong.Count == 0, string.Join('\n', wrong.Distinct()));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_closer_filter_stands_below_the_filters_and_counts()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/operationen");
            await Assertions.Expect(page.Locator("#register .wahl button").Filter(new() { HasText = "Geplant oder läuft" })).ToBeVisibleAsync(Shown);
            await KeepAsync(page, "liste-links");
            var gap = await page.EvaluateAsync<double>("""
                () => document.querySelector('#register .genauer button').getBoundingClientRect().top
                    - [...document.querySelectorAll('#register li')].at(-1).getBoundingClientRect().bottom
                """);
            Assert.True(gap >= 20, $"nur {gap:0.#} px Abstand");

            await RecordLinks.OpenAsync(page, "/personen?einstufung=ReviewCase&aktualitaet=Fresh");
            await Assertions.Expect(page.Locator("#register .genauer b")).ToContainTextAsync("2", new() { Timeout = 15_000 });
            await KeepAsync(page, "genauer-filtern");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // left, top, right and bottom room of the open panel, and the left edges of its words
    private const string Panel = """
        () => {
          const panel = document.querySelector('details.menu[open] > div');
          const box = panel.getBoundingClientRect();
          const entries = [...panel.querySelectorAll('a, button')].filter(e => e.getClientRects().length);
          const words = entries.map(e => {
            const range = document.createRange();
            range.selectNodeContents(e);
            return Math.round(range.getBoundingClientRect().left - e.getBoundingClientRect().left);
          });
          return [box.left, box.top, innerWidth - box.right, innerHeight - box.bottom, new Set(words).size, entries.length];
        }
        """;

    private static async Task FitsAsync(IPage page, string what)
    {
        await page.WaitForFunctionAsync("() => !!document.querySelector('details.menu[open] > div:popover-open')", null, Wait);
        var room = await page.EvaluateAsync<double[]>(Panel);
        Assert.True(room.Take(4).All(r => r >= 0), $"{what}: ragt hinaus ({string.Join(", ", room.Take(4).Select(r => $"{r:0.#}"))})");
        Assert.True(room[4] <= 1, $"{what}: Einträge beginnen verschieden");
        Assert.True(room[5] > 0, $"{what}: leer");
    }

    [E2ETheory]
    [InlineData(1440, 900)]
    [InlineData(1280, 720)]
    [InlineData(1024, 560)]
    public async Task Menus_stand_inside_the_window(int width, int height)
    {
        var (page, _) = await RecordAsync(width, height);
        try
        {
            foreach (var (summary, name) in new[]
                     {
                         (".leiste summary:has-text('Hilfe')", "hilfe"),
                         (".leiste summary:has-text('Favoriten')", "favoriten"),
                         ("#inhalt .taten details.menu > summary", "mehr"),
                     })
            {
                await page.Locator(summary).First.ClickAsync();
                await FitsAsync(page, name);
                await KeepAsync(page, $"menue-{name}-{width}");
                await page.Keyboard.PressAsync("Escape");
                await Assertions.Expect(page.Locator("details.menu[open]")).ToHaveCountAsync(0);
                await Assertions.Expect(page.Locator(summary).First).ToBeFocusedAsync();
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_menu_fits_the_phone()
    {
        var page = await fixture.NewPhonePageAsync(390, 844);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            var path = await RecordLinks.FindDetailPathAsync(page, "/personen/");
            await RecordLinks.OpenAsync(page, path!);
            var more = page.Locator("#inhalt .taten details.menu > summary").First;
            await more.ScrollIntoViewIfNeededAsync();
            await more.TapAsync();
            await FitsAsync(page, "mehr");
            await KeepAsync(page, "menue-mehr-handy");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Arrow_keys_walk_through_a_menu()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.Locator(".leiste summary:has-text('Hilfe')").FocusAsync();
            await page.Keyboard.PressAsync("ArrowDown");
            var entries = page.Locator("#hilfe :is(a, button)");
            await Assertions.Expect(entries.First).ToBeFocusedAsync(new() { Timeout = 15_000 });
            await page.Keyboard.PressAsync("ArrowUp");
            await Assertions.Expect(entries.Last).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Home");
            await page.Keyboard.PressAsync("ArrowDown");
            await Assertions.Expect(entries.Nth(1)).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#hilfe h3")).ToHaveTextAsync(new[] { "Nachschlagen", "Zur App", "Rechtliches" });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_single_action_stands_in_the_line()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/einstellungen");
            var seen = await page.EvaluateAsync<bool[]>("""
                () => {
                  const menu = entries => `<details class="menu runter" data-mehr><summary>Mehr</summary><div popover="manual">${entries}</div></details>`;
                  const list = document.createElement('ul');
                  list.innerHTML = `<li class="mit-mehr"><span>Eins</span>${menu('<button type="button">Entfernen</button>')}</li>
                    <li class="mit-mehr"><span>Zwei</span>${menu('<button type="button">Bearbeiten</button><hr><button type="button">Löschen</button>')}</li>
                    <li class="mit-mehr"><span>Keins</span>${menu('')}</li>`;
                  document.getElementById('inhalt').prepend(list);
                  const visible = e => !!e && e.checkVisibility({ contentVisibilityAuto: true, visibilityProperty: true }) && e.getClientRects().length > 0;
                  return [...list.children].flatMap(li => [visible(li.querySelector('summary')), visible(li.querySelector('button'))]);
                }
                """);
            Assert.Equal(new[] { false, true, true, false, false, false }, seen);
            await page.EvaluateAsync("() => window.scrollTo(0, 0)");
            await KeepAsync(page, "einzelne-handlung");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_choice_opens_in_the_design_and_follows_the_keys()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/aktivitaeten");
            await page.Locator("#register .genauer button").ClickAsync(new() { Timeout = 15_000 });
            var kind = page.Locator("#f-art");
            await Assertions.Expect(kind).ToBeVisibleAsync(Shown);
            await page.WaitForFunctionAsync("() => document.querySelectorAll('#f-art option').length > 1", null, Wait);
            await kind.ClickAsync();
            await page.WaitForFunctionAsync("() => document.querySelector('#f-art').matches(':open')", null, Wait);
            await page.WaitForTimeoutAsync(400);
            await KeepAsync(page, "auswahl-offen");

            await page.Keyboard.PressAsync("ArrowDown");
            await page.Keyboard.PressAsync("Enter");
            var chosen = await page.EvaluateAsync<string>("() => document.querySelectorAll('#f-art option')[1].value");
            await Assertions.Expect(kind).ToHaveValueAsync(chosen);
            await Assertions.Expect(page.Locator(".mud-dialog")).ToBeVisibleAsync();

            var look = await kind.EvaluateAsync<string>("e => getComputedStyle(e).appearance");
            Assert.Equal("base-select", look);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_number_steps_keeps_its_limits_and_the_page_stands_still()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await page.EvaluateAsync(Field);
            var field = page.Locator("#e2e-zahl");
            var box = page.Locator(".zahl:has(#e2e-zahl)");
            await KeepAsync(page, "zahlenfeld");

            // without the focus the wheel belongs to the page
            await field.HoverAsync();
            await page.Mouse.WheelAsync(0, 120);
            await page.WaitForTimeoutAsync(400);
            await Assertions.Expect(field).ToHaveValueAsync("3");
            await field.ScrollIntoViewIfNeededAsync();

            await box.GetByRole(AriaRole.Button, new() { Name = "Erhöhen" }).ClickAsync();
            await Assertions.Expect(field).ToHaveValueAsync("4");
            await Assertions.Expect(field).ToBeFocusedAsync();

            var before = await page.EvaluateAsync<double>("() => scrollY");
            await field.HoverAsync();
            await page.Mouse.WheelAsync(0, -100);
            await Assertions.Expect(field).ToHaveValueAsync("5");
            await page.Mouse.WheelAsync(0, 100);
            await Assertions.Expect(field).ToHaveValueAsync("4");
            Assert.Equal(before, await page.EvaluateAsync<double>("() => scrollY"));

            await field.PressAsync("ArrowUp");
            await field.PressAsync("PageUp");
            await Assertions.Expect(field).ToHaveValueAsync("15");

            await field.FillAsync("99");
            await page.Locator("#e2e-danach").FocusAsync();
            await Assertions.Expect(field).ToHaveValueAsync("20");
            await field.FillAsync("7,255");
            await page.Locator("#e2e-danach").FocusAsync();
            await Assertions.Expect(field).ToHaveValueAsync(new Regex("^7,2[56]$"));
            await field.FillAsync("viele");
            await page.Locator("#e2e-danach").FocusAsync();
            await Assertions.Expect(field).ToHaveValueAsync(new Regex("^7,2[56]$"));

            // holding repeats and counts as one change
            await field.FillAsync("1");
            await page.Locator("#e2e-danach").FocusAsync();
            await page.WaitForTimeoutAsync(400);
            await page.EvaluateAsync("() => { window.e2eChanges = 0; }");
            var plus = (await box.GetByRole(AriaRole.Button, new() { Name = "Erhöhen" }).BoundingBoxAsync())!;
            await page.Mouse.MoveAsync(plus.X + plus.Width / 2, plus.Y + plus.Height / 2);
            await page.Mouse.DownAsync();
            await page.WaitForFunctionAsync("() => Number(document.querySelector('#e2e-zahl').value) > 4", null, Wait);
            await page.Mouse.UpAsync();
            Assert.Equal(1, await page.EvaluateAsync<int>("() => window.e2eChanges"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_slider_follows_the_hand_and_rests_on_a_day()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var slider = page.Locator("#kapitel-puls .regler");
            await slider.WaitForAsync(new() { State = WaitForSelectorState.Attached, Timeout = 30_000 });
            await page.Locator("#kapitel-puls").EvaluateAsync("e => e.scrollIntoView({ behavior: 'instant' })");
            await Assertions.Expect(slider).ToHaveAttributeAsync("data-fein", "", new() { Timeout = 15_000 });
            var line = page.Locator("#kapitel-puls .tageswert span");
            var today = await line.InnerTextAsync();
            var box = (await slider.BoundingBoxAsync())!;
            var place = "e => [Number(e.style.getPropertyValue('--ort')), Number(e.value) / Number(e.max)]";

            await page.Mouse.MoveAsync(box.X + box.Width - 14, box.Y + box.Height / 2);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(box.X + box.Width * 0.515f, box.Y + box.Height / 2 + 30);
            // while the hand still holds it
            await Assertions.Expect(line).Not.ToHaveTextAsync(today);
            var held = await slider.EvaluateAsync<double[]>(place);
            Assert.InRange(held[0], 0.5, 0.53);
            await KeepAsync(page, "regler-gezogen");
            await page.Mouse.UpAsync();

            await page.WaitForTimeoutAsync(500);
            var rested = await slider.EvaluateAsync<double[]>(place);
            Assert.Equal(rested[1], rested[0], 3);
            await KeepAsync(page, "regler");

            await slider.PressAsync("ArrowRight");
            var stepped = await slider.EvaluateAsync<double[]>(place);
            Assert.True(stepped[0] > rested[0]);
            Assert.Equal(stepped[1], stepped[0], 3);
            // a finger moves it, not the page
            Assert.Equal("none", await slider.EvaluateAsync<string>("e => getComputedStyle(e).touchAction"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Names_on_the_stage_have_no_box()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.Locator("#kapitel-bestand").EvaluateAsync("e => e.scrollIntoView({ behavior: 'instant' })");
            await page.WaitForFunctionAsync("() => document.querySelectorAll('#labels .lab').length > 3", null, Wait);
            await page.WaitForTimeoutAsync(800);
            await KeepAsync(page, "buehne-namen");

            var grounds = await page.EvaluateAsync<string[]>(
                "() => [...new Set([...document.querySelectorAll('#labels .lab')].map(e => getComputedStyle(e).backgroundColor))]");
            Assert.Equal("rgba(0, 0, 0, 0)", Assert.Single(grounds));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // dots on the globe, and a sum that changes when it turns
    private const string Globe = """
        () => {
          const canvas = document.querySelector('#sprung canvas');
          const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
          let [lit, sum] = [0, 0];
          for (let i = 3; i < data.length; i += 4) if (data[i] > 60) { lit++; sum = (sum + i * data[i]) % 1000003; }
          return [lit, sum];
        }
        """;

    [E2EFact]
    public async Task The_quick_search_stands_in_the_middle_under_a_globe()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.Keyboard.PressAsync("Control+k");
            await Assertions.Expect(page.Locator("#sprung")).ToBeVisibleAsync(Shown);
            await Assertions.Expect(page.Locator("#sprung-q")).ToBeFocusedAsync();
            await page.WaitForFunctionAsync("() => { const c = document.querySelector('#sprung canvas'); return c.width > 300 && c.getContext('2d').getImageData(0, 0, c.width, c.height).data.some(v => v > 0); }", null, Wait);
            await page.WaitForTimeoutAsync(600);
            await KeepAsync(page, "schnellsuche");

            var room = await page.EvaluateAsync<double[]>("""
                () => {
                  const box = document.querySelector('#sprung').getBoundingClientRect();
                  const wide = document.documentElement.clientWidth;
                  return [Math.abs(box.left - (wide - box.right)), Math.abs(box.top - (innerHeight - box.bottom)), box.left];
                }
                """);
            Assert.True(room[0] <= 16 && room[1] <= 2 && room[2] > 100, $"steht nicht in der Mitte: {string.Join(", ", room)}");

            // reduced motion: it stands still
            var still = await page.EvaluateAsync<long[]>(Globe);
            Assert.True(still[0] > 500, $"nur {still[0]} helle Punkte");
            await page.WaitForTimeoutAsync(500);
            Assert.Equal(still[1], (await page.EvaluateAsync<long[]>(Globe))[1]);

            // typing never moves the window
            var top = await page.Locator("#sprung-q").EvaluateAsync<double>("e => e.getBoundingClientRect().top");
            await page.Locator("#sprung-q").FillAsync("zzzz");
            await page.WaitForTimeoutAsync(800);
            Assert.Equal(top, await page.Locator("#sprung-q").EvaluateAsync<double>("e => e.getBoundingClientRect().top"));

            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator("#sprung")).ToBeHiddenAsync();
            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.NoPreference });
            await page.Keyboard.PressAsync("Control+k");
            await Assertions.Expect(page.Locator("#sprung")).ToBeVisibleAsync(Shown);
            await page.WaitForTimeoutAsync(400);
            var turning = await page.EvaluateAsync<long[]>(Globe);
            await page.WaitForTimeoutAsync(700);
            Assert.NotEqual(turning[1], (await page.EvaluateAsync<long[]>(Globe))[1]);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_quick_search_fits_the_phone()
    {
        var page = await fixture.NewPhonePageAsync(390, 844);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.Locator(".leiste [data-werk='suche']").ClickAsync();
            await Assertions.Expect(page.Locator("#sprung")).ToBeVisibleAsync(Shown);
            await page.WaitForTimeoutAsync(600);
            await KeepAsync(page, "schnellsuche-handy");
            Assert.True(await page.EvaluateAsync<bool>("() => { const b = document.querySelector('#sprung').getBoundingClientRect(); return b.left >= 0 && b.right <= innerWidth && b.bottom <= innerHeight; }"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_archived_activities_are_offered_nowhere_and_still_open()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/dienststelle");
            await Assertions.Expect(page.Locator("#zeile-2 a[href='/abmeldungen']")).ToBeVisibleAsync(Shown);
            await Assertions.Expect(page.Locator("a[href='/aktivitaeten']")).ToHaveCountAsync(0);

            await page.Keyboard.PressAsync("Control+k");
            await page.Locator("#sprung-q").FillAsync("Aktivitäten");
            await Assertions.Expect(page.Locator("#sprung [role='status']")).ToHaveTextAsync(new Regex("Treffer|Nichts gefunden"), new() { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#sprung a[href='/aktivitaeten']")).ToHaveCountAsync(0);

            await RecordLinks.OpenAsync(page, "/aktivitaeten");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was war im Dienst los?", new() { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
