using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The net of relations and the situation reports on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class AnalysisGraphTests(E2EFixture fixture)
{
    private const string Names = "#inhalt [data-knoten]";
    private const string Sentence = "#inhalt .kern";
    private const string Preview = ".netz-tafel";

    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Told = new() { Timeout = 15_000 };
    private static readonly LocatorClickOptions Patient = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Soon = new() { Timeout = 15_000 };

    private const string FindNode = """
        () => {
          const stage = document.querySelector('#buehne');
          const box = stage.getBoundingClientRect();
          for (let y = 20; y < box.height - 140; y += 8) for (let x = 20; x < box.width - 20; x += 8) {
            stage.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, clientX: box.left + x, clientY: box.top + y, pointerId: 77, pointerType: 'mouse' }));
            if (stage.style.cursor === 'pointer' && document.querySelector('[data-knoten].aktiv')) return [box.left + x, box.top + y];
          }
          return [];
        }
        """;

    private async Task<IPage> OpenAsync(string address)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, address);
        await Assertions.Expect(page.Locator(Names).First).ToBeVisibleAsync(Seen);
        await page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
        await page.WaitForFunctionAsync("() => document.querySelectorAll('#labels .lab.knoten').length > 0", null, Soon);
        return page;
    }

    /// <summary>Address of the surroundings of the busiest record.</summary>
    private static async Task<string> AroundAsync(IPage page)
    {
        var id = (await page.Locator(Names).First.GetAttributeAsync("data-knoten"))!.Split(':', 2);
        return $"/graph?typ={id[0]}&id={id[1]}";
    }

    private static Task ChooseAsync(IPage page, string side)
        => page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = side }).First.ClickAsync(Patient);

    private static async Task MoreAsync(IPage page, string name)
    {
        await page.Locator(".netz-griffe summary").ClickAsync(Patient);
        await page.Locator(".netz-griffe .menu div").GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = name, Exact = true }).ClickAsync(Patient);
    }

    [E2EFact]
    public async Task The_whole_net_fits_the_window()
    {
        var page = await OpenAsync("/graph");
        try
        {
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wer kennt wen?", Said);
            await Assertions.Expect(page.Locator(Sentence)).ToContainTextAsync("Akten hängen zusammen", Told);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollHeight <= window.innerHeight", null, Soon);
            await KeepAsync(page, "graph-ganz");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Names_are_text_and_a_large_net_names_only_the_busiest()
    {
        var page = await OpenAsync("/graph");
        try
        {
            // node field order
            await page.EvaluateAsync("""
                () => document.querySelector('#inhalt [data-netz]').setAttribute('data-netz', JSON.stringify({
                  k: [['a', 'Eins', 'Person', 'kreis', 2, 0, 0, 0, 0, 0], ['b', '<img src=x>', 'Person', 'kreis', 1, 0, 0, 220, 0, 0],
                    ['c', 'Drei', 'Person', 'kreis', 1, 0, 0, -220, 0, 0]],
                  f: [[0, 1, 0, 0, ''], [0, 2, 0, 0, '']],
                }))
                """);
            await Assertions.Expect(page.Locator("#labels .lab.knoten").Filter(new LocatorFilterOptions { HasText = "<img src=x>" })).ToHaveCountAsync(1, new() { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#labels img")).ToHaveCountAsync(0);

            await page.EvaluateAsync("""
                () => document.querySelector('#inhalt [data-netz]').setAttribute('data-netz', JSON.stringify({
                  k: Array.from({ length: 500 }, (_, i) => [`p${i}`, `P${i}`, 'Person', 'kreis', 3, 0, 0, i % 25 * 60, Math.floor(i / 25) * 60, 0]),
                  f: Array.from({ length: 700 }, (_, i) => [i % 500, (i * 7 + 1) % 500, 0, 0, '']),
                }))
                """);
            await page.WaitForFunctionAsync(
                "() => { const all = [...document.querySelectorAll('#labels .lab.knoten')]; return all.length > 0 && all.length <= 70 && all.every(l => /^P/.test(l.textContent)); }",
                null, Soon);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private const string ThreeIslands = """
        () => {
          const k = [], f = [], centres = [[-420, 0], [420, 0], [0, 640]];
          centres.forEach(([x, y], isle) => k.push([`f${isle}`, `Insel ${isle + 1}`, 'Fraktion', 'eck', 20, 0, 0, x, y, 0, isle]));
          centres.forEach(([x, y], isle) => { for (let i = 0; i < 20; i++) {
            f.push([k.length, isle, 0, 1, '']);
            k.push([`p${isle}-${i}`, `Mitglied ${isle}-${i}`, 'Person', 'kreis', 1, 0, 0, x + Math.cos(i * Math.PI / 10) * 130, y + Math.sin(i * Math.PI / 10) * 130, 0, isle]);
          } });
          f.push([k.length, 0, 0, 1, ''], [k.length, 1, 0, 1, '']);
          k.push(['z', 'Zwischen Zweien', 'Person', 'kreis', 2, 0, 0, 0, 0, 0, -1]);
          document.querySelector('#inhalt [data-netz]').setAttribute('data-netz', JSON.stringify({ k, f, inseln: [0, 1, 2] }));
        }
        """;

    private const string FindMiddle = """
        async () => {
          const stage = document.querySelector('#buehne');
          const box = stage.getBoundingClientRect();
          for (let y = 20; y < box.height - 60; y += 6) for (let x = 20; x < box.width - 20; x += 6) {
            stage.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, clientX: box.left + x, clientY: box.top + y, pointerId: 77, pointerType: 'mouse' }));
            if (stage.style.cursor !== 'pointer') continue;
            await new Promise(next => setTimeout(next, 60));
            if (document.querySelector('#labels .lab.aktiv')?.dataset.t === 'Insel 1') return [box.left + x + 3, box.top + y + 3];
          }
          return [];
        }
        """;

    [E2EFact]
    public async Task Every_faction_is_an_island_whose_name_stands_clear_of_the_others()
    {
        var page = await OpenAsync("/graph");
        try
        {
            await page.EvaluateAsync(ThreeIslands);

            await Assertions.Expect(page.Locator("#labels .lab.insel")).ToHaveCountAsync(3, new() { Timeout = 15_000 });
            await page.WaitForFunctionAsync("""
                () => {
                  const all = [...document.querySelectorAll('#labels .lab.insel')].map(l => l.getBoundingClientRect());
                  return all.every((a, i) => all.every((b, j) => i === j || a.right <= b.left || b.right <= a.left || a.bottom <= b.top || b.bottom <= a.top));
                }
                """, null, Soon);
            await KeepAsync(page, "graph-inseln");

            await MoreAsync(page, "Frei anordnen");
            await page.WaitForFunctionAsync("() => JSON.parse(document.querySelector('[data-stand]').dataset.stand).frei === true", null, Soon);
            var middle = await page.EvaluateAsync<float[]>(FindMiddle);
            Assert.Equal(2, middle.Length);
            await page.Mouse.MoveAsync(middle[0], middle[1]);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(middle[0] + 40, middle[1] + 60, new MouseMoveOptions { Steps = 8 });
            await page.Mouse.UpAsync();
            // itself plus members
            await page.WaitForFunctionAsync(
                "() => { const said = document.querySelector('[data-netz-ruf]').value; return said.startsWith('platz ') && JSON.parse(said.slice(6)).length === 21; }", null, Soon);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_deep_link_opens_the_surroundings_of_its_record()
    {
        var page = await OpenAsync("/graph");
        try
        {
            var name = await page.Locator($"{Names} .t").First.TextContentAsync();
            await RecordLinks.OpenAsync(page, await AroundAsync(page));

            await Assertions.Expect(page.Locator(Sentence)).ToContainTextAsync($"im Umfeld von {name}", Told);
            await Assertions.Expect(page.Locator("#register .wahl button[aria-pressed='true']").First).ToHaveTextAsync("Umfeld einer Akte", Said);
            await page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
            await page.WaitForFunctionAsync("() => document.documentElement.scrollHeight <= window.innerHeight", null, Soon);
            await KeepAsync(page, "graph-umfeld");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Pointing_at_a_name_lights_its_record_and_pointing_at_a_record_marks_its_name()
    {
        var page = await OpenAsync("/graph");
        try
        {
            var name = await page.Locator($"{Names} .t").Nth(1).TextContentAsync();
            await page.Locator(Names).Nth(1).HoverAsync();
            await Assertions.Expect(page.Locator("#labels .lab.knoten.aktiv")).ToContainTextAsync(name!, Told);
            await KeepAsync(page, "graph-zeigen");

            var spot = await page.EvaluateAsync<float[]>(FindNode);
            Assert.Equal(2, spot.Length);
            await page.Mouse.MoveAsync(spot[0], spot[1]);
            await Assertions.Expect(page.Locator($"{Names}.aktiv")).ToHaveCountAsync(1, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_name_opens_and_closes_its_preview_by_keyboard()
    {
        var page = await OpenAsync("/graph");
        try
        {
            var name = await page.Locator($"{Names} .t").First.TextContentAsync();
            Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.body || document.activeElement?.id === 'inhalt' || document.activeElement?.matches('h1')"));

            await page.Locator(Names).First.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator($"{Preview} h2")).ToHaveTextAsync(name!, Said);
            await Assertions.Expect(page.Locator($"{Preview} h2")).ToBeFocusedAsync(new LocatorAssertionsToBeFocusedOptions { Timeout = 15_000 });
            Assert.InRange(await page.Locator($"{Preview} .fakten > div").CountAsync(), 1, 3);
            await KeepAsync(page, "graph-gewaehlt");

            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator(Preview)).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(Names).First).ToBeFocusedAsync(new LocatorAssertionsToBeFocusedOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_record_becomes_the_middle_and_the_address_follows()
    {
        var page = await OpenAsync("/graph");
        try
        {
            var name = await page.Locator($"{Names} .t").Nth(2).TextContentAsync();
            await page.Locator(Names).Nth(2).ClickAsync(Patient);
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Als Mittelpunkt" }).ClickAsync(Patient);

            await Assertions.Expect(page.Locator(Sentence)).ToContainTextAsync($"im Umfeld von {name}", Told);
            await page.WaitForFunctionAsync("() => new URLSearchParams(location.search).has('typ') && new URLSearchParams(location.search).has('id')", null, Soon);

            await ChooseAsync(page, "Ganzes Netz");
            await page.WaitForFunctionAsync("() => !new URLSearchParams(location.search).has('id')", null, Soon);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_way_between_two_records_is_drawn_with_its_steps()
    {
        var page = await OpenAsync("/graph");
        try
        {
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Weg finden" }).ClickAsync(Patient);
            await Assertions.Expect(page.Locator(".mud-dialog h2")).ToHaveTextAsync("Wie hängen zwei Akten zusammen?", Said);
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Weg zeigen" }).ClickAsync(Patient);
            await Assertions.Expect(page.Locator(".mud-dialog [role=alert]")).ToHaveTextAsync("Wähl beide Akten aus.", Said);

            foreach (var (at, name) in new[] { (0, "Lamar Davis"), (1, "Michael De Santa") })
            {
                await page.Locator(".mud-dialog .netz-paar input").Nth(at).FillAsync(name);
                await page.Locator(".mud-popover-open .mud-list-item").Filter(new LocatorFilterOptions { HasText = name }).First.ClickAsync(Patient);
            }
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Weg zeigen" }).ClickAsync(Patient);

            await Assertions.Expect(page.Locator(Sentence)).ToContainTextAsync("Michael De Santa", Told);
            await Assertions.Expect(page.Locator($"{Names} .t").First).ToHaveTextAsync("Lamar Davis", Said);
            await KeepAsync(page, "graph-weg");

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Zurück zum Netz" }).ClickAsync(Patient);
            await Assertions.Expect(page.Locator(Sentence)).ToContainTextAsync("Akten hängen zusammen", Told);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Free_arranging_keeps_a_dragged_record_where_it_was_put()
    {
        var page = await OpenAsync("/graph");
        try
        {
            await MoreAsync(page, "Frei anordnen");
            await page.WaitForFunctionAsync("() => JSON.parse(document.querySelector('[data-stand]').dataset.stand).frei === true", null, Soon);
            var spot = await page.EvaluateAsync<float[]>(FindNode);
            Assert.Equal(2, spot.Length);

            await page.Mouse.MoveAsync(spot[0], spot[1]);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(spot[0] + 90, spot[1] + 60, new MouseMoveOptions { Steps = 8 });
            await page.Mouse.UpAsync();

            await page.WaitForFunctionAsync("() => document.querySelector('[data-netz-ruf]').value.startsWith('platz [[')", null, Soon);
            await KeepAsync(page, "graph-frei");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_second_finger_drops_the_dragged_record()
    {
        var page = await OpenAsync("/graph");
        try
        {
            var spot = await page.EvaluateAsync<float[]>(FindNode);
            Assert.Equal(2, spot.Length);
            // the page needs doubles
            var point = new double[] { spot[0], spot[1] };

            await page.Mouse.MoveAsync(spot[0], spot[1]);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(spot[0] + 90, spot[1] + 60, new MouseMoveOptions { Steps = 8 });
            await page.EvaluateAsync("([x, y]) => document.querySelector('#buehne').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, clientX: x, clientY: y, pointerId: 78, pointerType: 'touch', button: 0 }))", point);
            await page.Mouse.UpAsync();
            await page.EvaluateAsync("() => document.querySelector('#buehne').dispatchEvent(new PointerEvent('pointerup', { bubbles: true, pointerId: 78, pointerType: 'touch' }))");

            await page.WaitForFunctionAsync("""
                ([x, y]) => {
                  const stage = document.querySelector('#buehne');
                  stage.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, clientX: 0, clientY: 0, pointerId: 77, pointerType: 'mouse' }));
                  stage.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, clientX: x, clientY: y, pointerId: 77, pointerType: 'mouse' }));
                  return stage.style.cursor === 'pointer';
                }
                """, point, Soon);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Opening_a_record_leaves_full_screen()
    {
        var page = await OpenAsync("/graph");
        try
        {
            await page.Locator("[data-netz-tu=voll]").ClickAsync(Patient);
            await page.WaitForFunctionAsync("() => !!document.fullscreenElement", null, Soon);
            await page.WaitForTimeoutAsync(1500);
            var spot = await page.EvaluateAsync<float[]>(FindNode);
            Assert.Equal(2, spot.Length);

            await page.Mouse.DblClickAsync(spot[0], spot[1]);

            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath != "/graph");
            await page.WaitForFunctionAsync("() => !document.fullscreenElement", null, Soon);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_kept_view_opens_and_a_reader_is_offered_no_changes()
    {
        var page = await OpenAsync("/graph");
        try
        {
            await page.Locator(".netz-griffe summary").ClickAsync(Patient);
            var menu = page.Locator(".netz-griffe .menu div button");
            await Assertions.Expect(menu.Filter(new LocatorFilterOptions { HasText = "Zeichen erklären" })).ToBeVisibleAsync(Seen);
            Assert.DoesNotContain(await menu.AllInnerTextsAsync(), t => t.Trim() is "Verknüpfen" or "Ansicht speichern");
            await KeepAsync(page, "graph-mehr");
            await menu.Filter(new LocatorFilterOptions { HasText = "Rund um die Grove Street" }).ClickAsync(Patient);

            await Assertions.Expect(page.Locator(Sentence)).ToContainTextAsync("im Umfeld von Grove Street Families", Told);
            await MoreAsync(page, "Zeichen erklären");
            await Assertions.Expect(page.Locator(".mud-dialog .zeichen dt").First).ToBeVisibleAsync(Seen);
            await KeepAsync(page, "graph-zeichen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task On_a_phone_the_net_stands_on_top_and_the_names_below()
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, "/graph");
            var first = page.Locator(Names).First;
            await Assertions.Expect(first).ToBeVisibleAsync(Seen);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Soon);
            await KeepAsync(page, "handy-graph");

            var net = await page.Locator("#buehne").BoundingBoxAsync();
            var names = await first.BoundingBoxAsync();
            Assert.True(names!.Y >= net!.Y + net.Height - 1, "names overlap the net");

            await first.ClickAsync(Patient);
            await Assertions.Expect(page.Locator($"{Preview} h2")).ToBeVisibleAsync(Seen);
            await KeepAsync(page, "handy-graph-gewaehlt");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_archive_leads_to_the_statistics_and_a_report_reads_on_one_screen()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/lageberichte/archiv");
            await RecordLinks.AddressAsync(page, u => u.Contains("/statistik?tab=lageberichte"));
            var path = await RecordLinks.FindDetailPathAsync(page, "/lageberichte/");
            Assert.True(path is not null, "no report in the demo data");

            foreach (var part in new[] { "", "personen", "fraktionen", "arbeit", "geld" })
            {
                await RecordLinks.OpenAsync(page, part.Length == 0 ? path! : $"{path}?teil={part}");
                await Assertions.Expect(page.Locator(Sentence)).ToBeVisibleAsync(Seen);
                await Assertions.Expect(page.Locator("#inhalt .auswertung .eintrag").First).ToBeVisibleAsync(Seen);
                await page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
                await page.WaitForFunctionAsync("() => document.documentElement.scrollHeight <= window.innerHeight", null, Soon);
                await KeepAsync(page, $"lagebericht{(part.Length == 0 ? "" : $"-{part}")}");
            }
            await Assertions.Expect(page.Locator("#inhalt a.knopf")).ToHaveAttributeAsync("href", $"{path}/druck");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_report_on_a_phone_never_scrolls_sideways()
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, "/statistik?tab=lageberichte");
            var path = await RecordLinks.FindDetailPathAsync(page, "/lageberichte/");
            Assert.True(path is not null, "no report in the demo data");
            await RecordLinks.OpenAsync(page, path!);
            await Assertions.Expect(page.Locator(Sentence)).ToBeVisibleAsync(Seen);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Soon);
            await KeepAsync(page, "handy-lagebericht");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        // particles gather first
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "analyse");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
