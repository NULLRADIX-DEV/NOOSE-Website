using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Header rows, side list, tool bar and phone menu (as the demo Director sees them).</summary>
[Collection(E2ECollection.Name)]
public sealed class ShellTests(E2EFixture fixture)
{
    private const int Width = 1440;
    private const int Height = 900;
    private const int PhoneWidth = 375;
    private const int PhoneHeight = 812;

    private const string MenuButton = ".leiste [data-werk='menue']";
    private const string Account = ".kopf-rechts summary[aria-label^='Profilmenü']";
    private const string SideTabs = "#register a[href*='?tab=']";

    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Shown = new() { Timeout = 15_000 };

    private static ILocator Tab(IPage page, int row, string name) => page.Locator($"#zeile-{row} [data-name='{name}']");

    // left edge or top of every child
    private static Task<double[]> Edges(IPage page, string selector, string side) =>
        page.EvaluateAsync<double[]>(
            "([s, side]) => [...document.querySelectorAll(s)].map(e => e.getBoundingClientRect()[side])",
            new[] { selector, side });

    private static async Task<string> RecordAsync(IPage page)
    {
        await RecordLinks.OpenAsync(page, "/personen");
        var detail = await RecordLinks.FindDetailPathAsync(page, "/personen/");
        Assert.True(detail is not null, "/personen: kein Datensatz in den Demo-Daten");
        await RecordLinks.OpenAsync(page, detail!);
        await page.Locator(SideTabs).First.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 });
        return detail!;
    }

    // hrefs of the current second row
    private static Task<string[]> Hrefs(IPage page, string selector) =>
        page.EvaluateAsync<string[]>(
            "s => [...document.querySelectorAll(s)].map(a => a.getAttribute('href'))", selector);

    private static async Task<IReadOnlyList<string>> AreasAsync(IPage page) =>
        await page.EvaluateAsync<string[]>(
            "() => [...document.querySelectorAll('#zeile-1 button [data-name]')].map(e => e.dataset.name)");

    [E2EFact]
    public async Task Akten_Organisationen_Parteien_in_three_clicks()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await Tab(page, 1, "Akten").ClickAsync();
            await Tab(page, 2, "Organisationen").ClickAsync();
            await page.Locator("#register a[href='/parteien']").ClickAsync();

            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == "/parteien");
            await Assertions.Expect(page.Locator("#zeile-1 .an [data-name='Akten']")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator("#zeile-2 .an [data-name='Organisationen']")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator("#register a[href='/parteien']")).ToHaveAttributeAsync("aria-current", "page");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Opening_an_area_moves_nothing()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var before = await Edges(page, "#register, main", "top");
            await Tab(page, 1, "Akten").ClickAsync();
            await Tab(page, 2, "Personen-Akten").WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });

            Assert.Equal(before, await Edges(page, "#register, main", "top"));

            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator("#zeile-2 a")).ToHaveCountAsync(0);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Side_list_starts_at_the_same_height_everywhere()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            var wrong = new List<string>();
            var measured = 0;
            foreach (var route in RouteCatalog.StaticRoutes().Where(RouteCatalog.IsInternal))
            {
                await page.GotoAsync(route, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 60_000 });
                await page.WaitForTimeoutAsync(500);
                var top = await page.EvaluateAsync<double>("""
                    () => {
                      const side = document.querySelector('#register');
                      // a page without topics hides it
                      return side?.getClientRects().length ? side.getBoundingClientRect().top + parseFloat(getComputedStyle(side).paddingTop) : -1;
                    }
                    """);
                // redirects may leave the shell
                if (top < 0)
                    continue;
                measured++;
                if (Math.Abs(top - 124) > 1)
                    wrong.Add($"{route}: {top:0.#}");
            }
            Assert.True(measured > 50, $"nur {measured} Seiten mit Verzeichnis");
            Assert.True(wrong.Count == 0, string.Join('\n', wrong));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // plain request, no script; record pages load in the circuit only
    [E2ETheory]
    [InlineData("/einstellungen?tab=discord", "/einstellungen?tab=discord")]
    [InlineData("/administration", "/administration")]
    [InlineData("/administration/agents", "/administration/agents")]
    public async Task Side_list_is_there_before_any_script(string route, string current)
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            // signs the context in
            await RecordLinks.OpenAsync(page, "/dashboard");
            var response = await page.APIRequest.GetAsync(route);
            Assert.True(response.Ok, $"{route}: {response.Status}");

            var side = Regex.Match(await response.TextAsync(), "<aside id=\"register\".*?</aside>", RegexOptions.Singleline).Value;
            var links = Regex.Matches(side, "<a href=\"/(einstellungen\\?tab=|administration)").Count;
            Assert.True(links > 5, $"{route}: nur {links} Abschnitte in der ersten Auslieferung");
            Assert.Single(Regex.Matches(side, "aria-current=\"page\""));
            Assert.Contains($"<a href=\"{current}\" aria-current=\"page\"", side);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(1, "/dashboard", "/meine-schicht")]
    [InlineData(2, "/personen", "/drogenrouten")]
    public async Task Selecting_a_tab_does_not_shift_its_neighbours(int row, string first, string second)
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, first);
            var before = await Edges(page, $"#zeile-{row} > *", "left");
            Assert.True(before.Length > 1, $"Zeile {row} ist leer");
            await page.Locator($"#zeile-{row} a[href='{second}']").ClickAsync();
            await Assertions.Expect(page.Locator($"#zeile-{row} a[href='{second}']")).ToHaveAttributeAsync("aria-current", "page");
            await page.WaitForTimeoutAsync(1000);

            var after = await Edges(page, $"#zeile-{row} > *", "left");
            Assert.Equal(before.Length, after.Length);
            Assert.All(before.Zip(after), p => Assert.True(Math.Abs(p.First - p.Second) < 1, $"Reiter rückt von {p.First:0.#} auf {p.Second:0.#}"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Second_row_stays_on_one_line_at_1280()
    {
        var page = await fixture.NewPageAsync(1280, 720);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var areas = await AreasAsync(page);
            Assert.NotEmpty(areas);
            foreach (var area in areas)
            {
                await Tab(page, 1, area).ClickAsync();
                await Assertions.Expect(page.Locator($"#zeile-1 .an [data-name='{area}']")).ToHaveCountAsync(1);
                var tops = await Edges(page, "#zeile-2 > *", "top");
                Assert.NotEmpty(tops);
                Assert.True(tops.Distinct().Count() == 1, $"{area}: die zweite Zeile bricht um");
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Every_tool_opens_from_every_page_type()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            var record = await RecordAsync(page);
            foreach (var route in new[] { "/dashboard", "/personen", record, "/administration", "/einstellungen" })
            {
                await RecordLinks.OpenAsync(page, route);
                foreach (var (summary, panel) in new[]
                         {
                             (".leiste summary:has-text('Favoriten')", "#favoriten"),
                             (".leiste summary:has-text('Hilfe')", "#hilfe"),
                             (".kopf-rechts summary:has-text('Meldungen')", "#neues"),
                             (Account, "#ich"),
                         })
                {
                    await page.Locator(summary).ClickAsync();
                    await Assertions.Expect(page.Locator(panel)).ToBeVisibleAsync(Shown);
                    await page.Keyboard.PressAsync("Escape");
                    await Assertions.Expect(page.Locator(panel)).ToBeHiddenAsync();
                }

                await page.Keyboard.PressAsync("Control+k");
                await Assertions.Expect(page.Locator("#sprung")).ToBeVisibleAsync(Shown);
                await page.Keyboard.PressAsync("Escape");
                await Assertions.Expect(page.Locator("#sprung")).ToBeHiddenAsync();

                await Assertions.Expect(page.Locator(".leiste [data-werk='rechte']")).ToBeVisibleAsync();
                // read-only demo may lack the writing tools
                foreach (var tool in new[] { "erfassen", "schuss", "rechte" })
                {
                    var button = page.Locator($".leiste [data-werk='{tool}']");
                    if (await button.CountAsync() == 0)
                        continue;
                    await RecordLinks.OpenAsync(page, route);
                    await button.ClickAsync();
                    await Assertions.Expect(page.Locator(".mud-dialog")).ToBeVisibleAsync(Shown);
                }
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_search_at_the_top_opens_the_search_page()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.Locator("#suchen").ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == "/suche");

            await RecordLinks.OpenAsync(page, "/personen");
            await page.Keyboard.PressAsync("/");
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == "/suche");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_unknown_address_gets_a_page_of_the_design()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/das-gibt-es-nicht");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Seite nicht gefunden");
            await Assertions.Expect(page.Locator("#inhalt .knopf")).ToHaveAttributeAsync("href", "/dashboard");
            await Assertions.Expect(page.Locator("#inhalt .mud-paper")).ToHaveCountAsync(0);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Search_is_a_combobox_that_says_what_it_found()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.Keyboard.PressAsync("Control+k");
            var input = page.Locator("#sprung-q[role='combobox']");
            await input.FillAsync("a");
            await Assertions.Expect(page.Locator("#sprung [role='status']")).ToHaveTextAsync(
                new Regex("Treffer|Nichts gefunden"), new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            await Assertions.Expect(input).ToHaveAttributeAsync("aria-expanded", "true");

            await input.PressAsync("ArrowDown");
            var active = page.Locator("#sprung [role='option'][aria-selected='true']");
            await Assertions.Expect(active).ToHaveCountAsync(1);
            await Assertions.Expect(input).ToHaveAttributeAsync("aria-activedescendant", "sprung-o1");
            await Assertions.Expect(active).ToHaveAttributeAsync("id", "sprung-o1");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Focus_returns_to_the_menu_a_dialog_came_from()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordAsync(page);
            var summary = page.Locator("#inhalt .taten details.menu > summary").First;
            await summary.ClickAsync();
            await page.Locator("#inhalt .taten details.menu button:has-text('Löschen')").First.ClickAsync();
            var dialog = page.Locator(".mud-dialog");
            await Assertions.Expect(dialog).ToBeVisibleAsync(Shown);
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Abbrechen" }).ClickAsync();
            await Assertions.Expect(dialog).ToBeHiddenAsync();

            await Assertions.Expect(summary).ToBeFocusedAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Phone_menu_reaches_every_catalog_entry()
    {
        var desktop = await fixture.NewPageAsync(Width, Height);
        var wanted = new HashSet<string>(StringComparer.Ordinal) { "/fraktionen", "/personengruppen", "/parteien" };
        try
        {
            await RecordLinks.OpenAsync(desktop, "/dashboard");
            wanted.UnionWith(await Hrefs(desktop, "#zeile-1 a, #ich a[href^='/']:not([href='/']), #hilfe a[href^='/']"));
            foreach (var area in await AreasAsync(desktop))
            {
                await Tab(desktop, 1, area).ClickAsync();
                await Assertions.Expect(desktop.Locator($"#zeile-1 .an [data-name='{area}']")).ToHaveCountAsync(1);
                wanted.UnionWith(await Hrefs(desktop, "#zeile-2 a"));
            }
        }
        finally
        {
            await desktop.Context.CloseAsync();
        }

        var page = await fixture.NewPhonePageAsync(PhoneWidth, PhoneHeight);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.Locator(MenuButton).ClickAsync();
            await Assertions.Expect(page.Locator("#baum")).ToBeVisibleAsync(Shown);
            var reached = (await Hrefs(page, "#baum a, #ich a")).ToHashSet(StringComparer.Ordinal);

            Assert.True(wanted.Count > 20, $"nur {wanted.Count} Einträge gelesen");
            var missing = wanted.Where(h => !reached.Contains(h)).ToList();
            Assert.True(missing.Count == 0, $"auf dem Handy unerreichbar: {string.Join(", ", missing)}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // no grey block behind the content, no wider letters than the template
    [E2EFact]
    public async Task Header_page_and_footer_are_one_surface()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            var look = await page.EvaluateAsync<string[]>("""
                () => {
                  const body = getComputedStyle(document.body);
                  return [getComputedStyle(document.documentElement).backgroundColor, body.backgroundColor, body.letterSpacing];
                }
                """);
            Assert.Equal(["rgb(12, 12, 13)", "rgba(0, 0, 0, 0)", "normal"], look);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Header_and_tool_bar_fit_375px()
    {
        var page = await fixture.NewPhonePageAsync(PhoneWidth, PhoneHeight);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");

            var outside = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('.kopf :is(a, button, summary), .leiste :is(a, button, summary)')]
                  .filter(e => e.matches('summary') || !e.closest('details:not([open])'))
                  .filter(e => { const r = e.getBoundingClientRect(); return r.width > 0 && (r.left < -0.5 || r.right > window.visualViewport.width + 0.5); })
                  .map(e => e.textContent.trim())
                """);
            Assert.True(outside.Length == 0, $"ragt über den Rand: {string.Join(", ", outside)}");
            var home = await page.Locator(".kopf .marke").BoundingBoxAsync();
            Assert.True(home!.Height >= 43.5, $"Startlink nur {home.Height:0.#} px hoch");

            await page.Locator(Account).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Abmelden" })).ToBeVisibleAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/dashboard")]
    [InlineData("/personen")]
    public async Task Menu_stays_reachable_on_long_page(string route)
    {
        var page = await fixture.NewPhonePageAsync(PhoneWidth, PhoneHeight);
        try
        {
            await RecordLinks.OpenAsync(page, route);
            await page.EvaluateAsync("() => window.scrollTo(0, document.scrollingElement.scrollHeight)");
            await page.Locator(MenuButton).ClickAsync();
            await Assertions.Expect(page.Locator("#baum")).ToBeVisibleAsync(Shown);

            var box = await page.EvaluateAsync<JsonElement>("""
                () => {
                  const tree = document.querySelector('#baum').getBoundingClientRect();
                  return { top: tree.top, bottom: tree.bottom, screen: window.visualViewport.height };
                }
                """);
            Assert.True(box.GetProperty("top").GetDouble() >= 0, $"{route}: Menü beginnt über dem Bild");
            Assert.True(box.GetProperty("bottom").GetDouble() <= box.GetProperty("screen").GetDouble() + 1, $"{route}: Menü endet unter dem Bild");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Phone_menu_closes_after_tapping_an_entry()
    {
        var page = await fixture.NewPhonePageAsync(PhoneWidth, PhoneHeight);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.Locator(MenuButton).ClickAsync();
            await page.Locator("#baum a[href='/meine-schicht']").ClickAsync();

            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == "/meine-schicht");
            await Assertions.Expect(page.Locator("#baum")).ToBeHiddenAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Side_list_switches_the_section()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            Assert.True(await page.EvaluateAsync<bool>("() => matchMedia('(prefers-reduced-motion: reduce)').matches"),
                "der Test läuft nicht mit angeforderter reduzierter Bewegung");
            // a page with the section rail, which fades between its sections
            await RecordLinks.OpenAsync(page, "/einstellungen");
            await page.Locator(SideTabs).First.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 });
            await page.EvaluateAsync("""
                () => {
                  window.__fade = '';
                  document.addEventListener('animationstart', e => { if (e.animationName === 'noose-einblenden') window.__fade = e.animationName; }, true);
                }
                """);
            var target = page.Locator(SideTabs).Nth(1);
            var href = await target.GetAttributeAsync("href");
            await target.ClickAsync();

            await Assertions.Expect(page).ToHaveURLAsync(new Regex("[?&]tab="), new PageAssertionsToHaveURLOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator($"#register a[href='{href}']")).ToHaveAttributeAsync("aria-current", "page");
            // the page among its siblings above is marked as well
            await Assertions.Expect(page.Locator($"{SideTabs}[aria-current]")).ToHaveCountAsync(1);
            await page.WaitForFunctionAsync("() => window.__fade === 'noose-einblenden'", null, Wait);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/personen", "/personen/")]
    [InlineData("/fraktionen", "/fraktionen/")]
    public async Task Phone_side_list_switches_the_section(string listRoute, string prefix)
    {
        var page = await fixture.NewPageAsync(PhoneWidth, PhoneHeight);
        try
        {
            await RecordLinks.OpenAsync(page, listRoute);
            var detail = await RecordLinks.FindDetailPathAsync(page, prefix);
            Assert.True(detail is not null, $"{listRoute}: kein Datensatz in den Demo-Daten");
            await RecordLinks.OpenAsync(page, detail!);

            await page.Locator("#bereiche").ClickAsync();
            var target = page.Locator(SideTabs).Nth(1);
            var href = await target.GetAttributeAsync("href");
            await target.ClickAsync();

            await Assertions.Expect(page).ToHaveURLAsync(new Regex("[?&]tab="), new PageAssertionsToHaveURLOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator($"#register a[href='{href}']")).ToHaveAttributeAsync("aria-current", "page");
            // the list folds away again
            await Assertions.Expect(page.Locator("#register")).ToBeHiddenAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
