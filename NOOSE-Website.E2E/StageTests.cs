using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Particle stage and clock, tested with elements put into an emptied page.</summary>
[Collection(E2ECollection.Name)]
public sealed class StageTests(E2EFixture fixture)
{
    private const string Route = RecordLinks.PlainPage;
    private const string Photo = "/e2e-foto.svg";

    private const string PhotoRow =
        """<li><a class="zeile" href="#e2e-foto" data-szene='{"kind":"vorschau","data":{"url":"/e2e-foto.svg"}}'><span class="name">Foto</span></a></li>""";

    private const string PhotoEntries = """
        <section class="kapitel" data-szene='{"kind":"vorschau","data":{"url":"/e2e-foto.svg?n=1","title":"Erstes"}}'>
          <ul class="eintraege">
            <li><button type="button" data-i="0" data-szene='{"kind":"vorschau","data":{"url":"/e2e-foto.svg?n=1","title":"Erstes"}}'>Erstes</button></li>
            <li><button type="button" data-i="1" data-szene='{"kind":"vorschau","data":{"url":"/e2e-foto.svg?n=2","title":"Zweites"}}'>Zweites</button></li>
          </ul>
        </section>
        """;

    private const string FigureRow =
        """<li><a class="zeile" href="#e2e-tuer" data-szene='{"kind":"tuer","data":{"current":-1}}'><span class="name">Tür</span></a></li>""";

    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    private const string CountFrames = """
        (() => {
          window.__frames = 0;
          const request = window.requestAnimationFrame.bind(window);
          window.requestAnimationFrame = step => {
            if (/\/nr\/(schwarm|uhr|buehne)/.test(new Error().stack)) window.__frames++;
            return request(step);
          };
        })();
        """;

    private const string Inject = """
        html => {
          document.querySelector('.nr').removeAttribute('data-breit');
          const box = document.createElement('div');
          box.id = 'e2e-buehne';
          box.innerHTML = html;
          document.getElementById('inhalt').prepend(box);
        }
        """;

    private const string LitPixels = """
        () => {
          const canvas = document.getElementById('schwarm');
          const data = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height).data;
          let lit = 0;
          for (let i = 3; i < data.length; i += 4) if (data[i] > 0) lit++;
          return lit;
        }
        """;

    private const string RedPixels = """
        () => {
          const canvas = document.getElementById('schwarm');
          const data = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height).data;
          let red = 0;
          for (let i = 0; i < data.length; i += 4) if (data[i] > 200 && data[i + 1] < 40 && data[i + 2] < 40 && data[i + 3] > 200) red++;
          return red;
        }
        """;

    private const string RedBox = """
        () => {
          const canvas = document.getElementById('schwarm');
          const data = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height).data;
          const box = [canvas.width, canvas.height, 0, 0];
          for (let y = 0; y < canvas.height; y++) for (let x = 0; x < canvas.width; x++) {
            const i = (y * canvas.width + x) * 4;
            if (!(data[i] > 200 && data[i + 1] < 40 && data[i + 2] < 40 && data[i + 3] > 200)) continue;
            box[0] = Math.min(box[0], x);
            box[1] = Math.min(box[1], y);
            box[2] = Math.max(box[2], x);
            box[3] = Math.max(box[3], y);
          }
          return box;
        }
        """;

    private const string RightmostRed = """
        y => {
          const canvas = document.getElementById('schwarm');
          const data = canvas.getContext('2d').getImageData(0, y, canvas.width, 1).data;
          for (let x = canvas.width - 1; x >= 0; x--)
            if (data[x * 4] > 200 && data[x * 4 + 1] < 40 && data[x * 4 + 2] < 40 && data[x * 4 + 3] > 200) return x;
          return -1;
        }
        """;

    private async Task<IPage> OpenAsync()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        await page.AddInitScriptAsync(CountFrames);
        await page.RouteAsync($"**{Photo}*", route => route.FulfillAsync(new RouteFulfillOptions
        {
            ContentType = "image/svg+xml",
            Body = """<svg xmlns="http://www.w3.org/2000/svg" width="400" height="300"><rect width="400" height="300" fill="#ff0000"/></svg>""",
        }));
        await RecordLinks.OpenEmptyAsync(page);
        await ReadyAsync(page);
        return page;
    }

    private static Task ReadyAsync(IPage page) =>
        page.WaitForFunctionAsync("() => document.querySelector('#uhr')?.hasAttribute('data-partikel')", null, Wait);

    [E2EFact]
    public async Task One_canvas_and_one_clock_survive_twenty_navigations()
    {
        var page = await OpenAsync();
        try
        {
            await page.EvaluateAsync("() => { document.getElementById('schwarm').__first = true; document.getElementById('uhr-feld').__first = true; }");
            string[] routes = ["/operationen", "/personen", "/dashboard", Route];
            for (var i = 0; i < 20; i++)
            {
                var route = routes[i % routes.Length];
                await page.EvaluateAsync("route => window.Blazor.navigateTo(route)", route);
                await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath == route);
                await page.WaitForTimeoutAsync(300);
            }

            var counts = await page.EvaluateAsync<int[]>(
                "() => ['#schwarm', '#uhr-feld', '#buehne', '#gross', '#uhr[data-partikel]'].map(s => document.querySelectorAll(s).length)");
            Assert.Equal(new[] { 1, 1, 1, 1, 1 }, counts);
            Assert.True(await page.EvaluateAsync<bool>(
                "() => document.getElementById('schwarm').__first === true && document.getElementById('uhr-feld').__first === true"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Loop_sleeps_when_nothing_moves()
    {
        var page = await OpenAsync();
        try
        {
            // avoid minute change
            await page.WaitForFunctionAsync("() => { const s = new Date().getSeconds(); return s >= 2 && s <= 45; }", null,
                new PageWaitForFunctionOptions { Timeout = 70_000 });
            await page.EvaluateAsync(Inject, $"<ul class=\"zeilen\">{FigureRow}</ul>");
            await page.WaitForTimeoutAsync(6500);
            var before = await page.EvaluateAsync<int>("() => window.__frames");
            await page.WaitForTimeoutAsync(1000);

            Assert.True(before > 0, "the stage never drew");
            Assert.Equal(before, await page.EvaluateAsync<int>("() => window.__frames"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Heading_decode_never_moves_the_text_below()
    {
        var page = await OpenAsync();
        try
        {
            var seen = await page.EvaluateAsync<JsonElement>("""
                async () => {
                  document.querySelector('.nr').removeAttribute('data-breit');
                  history.pushState(history.state, '', location.pathname + '?dok=e2e');
                  const box = document.createElement('div');
                  box.innerHTML = '<h1>Wer bist du wirklich</h1><p>Text darunter</p>';
                  document.getElementById('inhalt').prepend(box);
                  const below = box.querySelector('p');
                  const tops = [];
                  let decoded = false;
                  const start = performance.now();
                  while (performance.now() - start < 1200) {
                    await new Promise(requestAnimationFrame);
                    tops.push(below.getBoundingClientRect().top - box.getBoundingClientRect().top);
                    decoded ||= !!box.querySelector('.schleier');
                  }
                  return { decoded, moved: Math.max(...tops) - Math.min(...tops) };
                }
                """);

            Assert.True(seen.GetProperty("decoded").GetBoolean(), "the heading was not decoded");
            Assert.Equal(0, seen.GetProperty("moved").GetDouble());
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Clock_click_shows_seconds_and_is_remembered()
    {
        var page = await OpenAsync();
        try
        {
            var clock = page.Locator("#uhr");
            await clock.ClickAsync();
            await Assertions.Expect(clock).ToHaveAttributeAsync("aria-pressed", "true");
            await Assertions.Expect(clock).ToHaveAttributeAsync("aria-label", new Regex("Sekunden ausblenden$"));

            await RecordLinks.OpenAsync(page, Route);
            await ReadyAsync(page);

            await Assertions.Expect(clock).ToHaveAttributeAsync("aria-pressed", "true");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Clock_has_a_readable_name()
    {
        var page = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator("#uhr"))
                .ToHaveAttributeAsync("aria-label", new Regex(@"^\d{1,2}:\d{2} Uhr, Sekunden einblenden$"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Motion_off_shows_finished_pictures()
    {
        var page = await OpenAsync();
        try
        {
            await page.EvaluateAsync("() => document.querySelector('.nr').classList.add('calm')");
            await page.EvaluateAsync(Inject, $"<ul class=\"zeilen\">{FigureRow}</ul>");
            await page.WaitForTimeoutAsync(1500);

            var frames = await page.EvaluateAsync<int>("() => window.__frames");
            var lit = await page.EvaluateAsync<int>(LitPixels);
            await page.WaitForTimeoutAsync(1000);

            Assert.True(lit > 1000, $"only {lit} lit pixels");
            Assert.Equal(lit, await page.EvaluateAsync<int>(LitPixels));
            Assert.Equal(frames, await page.EvaluateAsync<int>("() => window.__frames"));
            await Assertions.Expect(page.Locator("#uhr:not([data-partikel])")).ToHaveTextAsync(new Regex(@"^\d{2}:\d{2}$"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Photo_fills_the_line_and_follows_it()
    {
        var page = await OpenAsync();
        try
        {
            await page.EvaluateAsync(Inject, $"<ul class=\"zeilen\">{PhotoRow}</ul>");
            await page.WaitForTimeoutAsync(6000);

            var box = await page.EvaluateAsync<int[]>(RedBox);
            var (left, top, right, bottom) = (box[0], box[1], box[2], box[3]);
            Assert.True(right - left > 200 && bottom - top > 100, $"no photo on the canvas: {string.Join(' ', box)}");
            var middle = (top + bottom) / 2;
            var resting = await page.EvaluateAsync<int>(RightmostRed, middle);

            await page.Mouse.MoveAsync(resting - 20, middle);
            await page.WaitForTimeoutAsync(2500);
            var bulged = await page.EvaluateAsync<int>(RightmostRed, middle);
            Assert.InRange(bulged, resting + 10, resting + 70);

            await page.Mouse.MoveAsync(resting + 20, middle);
            await page.WaitForTimeoutAsync(2500);
            var pressed = await page.EvaluateAsync<int>(RightmostRed, middle);
            Assert.InRange(pressed, resting - 70, resting - 10);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_chosen_photo_stays_on_the_way_to_the_stage()
    {
        var page = await OpenAsync();
        try
        {
            await page.EvaluateAsync(Inject, PhotoEntries);
            await page.WaitForFunctionAsync($"() => ({RedPixels})() > 10000", null, Wait);
            var second = page.Locator("#e2e-buehne [data-i='1']");
            await second.HoverAsync();
            await page.WaitForTimeoutAsync(3000);

            var box = await page.EvaluateAsync<int[]>(RedBox);
            var (x, y) = ((box[0] + box[2]) / 2, (box[1] + box[3]) / 2);
            await page.Mouse.MoveAsync(x, y, new MouseMoveOptions { Steps = 10 });
            await page.WaitForTimeoutAsync(500);

            await Assertions.Expect(second).ToHaveClassAsync(new Regex("aktiv"));
            await page.Mouse.ClickAsync(x, y);
            await Assertions.Expect(page.Locator("#gross-titel")).ToHaveTextAsync("Zweites");
            await Assertions.Expect(page.Locator("#gross-bild img")).ToHaveAttributeAsync("src", "/e2e-foto.svg?n=2");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("glaeser")]
    [InlineData("speise")]
    public async Task Every_glass_stands_whole_on_the_stage(string picture)
    {
        var page = await OpenAsync();
        try
        {
            var cut = await page.EvaluateAsync<string[]>("""
                async picture => {
                  const { BILDER } = await import('/nr/analyse-bilder.js');
                  const { GELD } = await import('/nr/geld-bilder.js');
                  const cut = [];
                  for (const n of [1, 2, 4, 7]) for (const left of [-3, 0, 6, 14]) for (const [w, h] of [[390, 215], [458, 640], [557, 744], [944, 924]]) {
                    const list = Array.from({ length: n }, (_, i) => ['Luchs', left, 10, i % 2]);
                    const [shape] = { ...BILDER, ...GELD }[picture]({ glaeser: list, speisen: list, current: -1 });
                    const dots = shape.punkte(w, h, 0.7);
                    if (dots.length > 7200 || dots.some(([x, y]) => !(x > 4 && x < w - 4 && y > 4 && y < h - 2))) cut.push(`${n} mit ${left} auf ${w}x${h}`);
                  }
                  return cut;
                }
                """, picture);
            Assert.Empty(cut);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task One_glass_alone_is_large()
    {
        var page = await OpenAsync();
        try
        {
            var wide = await page.EvaluateAsync<double>("""
                async () => {
                  const { BILDER } = await import('/nr/analyse-bilder.js');
                  const xs = BILDER.glaeser({ glaeser: [['Budget', 5, 10]] })[0].punkte(557, 744).map(dot => dot[0]);
                  return Math.max(...xs) - Math.min(...xs);
                }
                """);
            Assert.InRange(wide, 220, 400);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_row_stays_while_the_pointer_goes_to_a_picture_of_its_own()
    {
        var page = await OpenAsync();
        try
        {
            static string Coins(string name) => $$$"""{"kind":"statistik","data":{"bild":"stapel","stapel":[["{{{name}}}",9,9,"9"]],"current":-1}}""";
            await page.EvaluateAsync(Inject, $"""
                <section class="kapitel" data-szene='{Coins("Alles")}'>
                  <ul class="eintraege">
                    <li><button type="button" class="eintrag" data-i="0" data-szene='{Coins("Erstes")}'>Erstes</button></li>
                    <li><button type="button" class="eintrag" data-i="1" data-szene='{Coins("Zweites")}'>Zweites</button></li>
                  </ul>
                </section>
                """);
            var second = page.Locator("#e2e-buehne [data-i='1']");
            var label = page.Locator("#labels .lab").First;
            await second.HoverAsync();
            await Assertions.Expect(label).ToContainTextAsync("Zweites");

            var row = (await second.BoundingBoxAsync())!;
            var stage = (await page.Locator("#buehne").BoundingBoxAsync())!;
            var coins = (await label.BoundingBoxAsync())!;
            await page.Mouse.MoveAsync(stage.X + 10, row.Y + row.Height / 2, new MouseMoveOptions { Steps = 12 });
            await page.Mouse.MoveAsync(coins.X + coins.Width / 2, coins.Y + coins.Height + 40, new MouseMoveOptions { Steps = 12 });
            await page.WaitForTimeoutAsync(600);

            await Assertions.Expect(second).ToHaveClassAsync(new Regex("aktiv"));
            await Assertions.Expect(label).ToContainTextAsync("Zweites");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Things_stand_side_by_side_and_turn_with_the_pointer()
    {
        var page = await OpenAsync();
        try
        {
            static string Things(int current) => $$$"""{"kind":"statistik","data":{"bild":"dinge","dinge":[["Pistole","waffe","2"],["Messer","messer","1"],["Laptop","rechner","1"]],"current":{{{current}}}}}""";
            await page.EvaluateAsync(Inject, $"""
                <section class="kapitel" data-szene='{Things(-1)}'>
                  <ul class="eintraege">
                    <li><button type="button" class="eintrag" data-i="0" data-szene='{Things(0)}'>Pistole</button></li>
                    <li><button type="button" class="eintrag" data-i="1" data-szene='{Things(1)}'>Messer</button></li>
                    <li><button type="button" class="eintrag" data-i="2" data-szene='{Things(2)}'>Laptop</button></li>
                  </ul>
                </section>
                """);
            await Assertions.Expect(page.Locator("#vitrine")).ToHaveAttributeAsync("data-dinge", "3");
            var names = page.Locator("#labels .lab.ding");
            await Assertions.Expect(names).ToHaveCountAsync(3);

            await page.Locator("#e2e-buehne [data-i='1']").HoverAsync();
            await Assertions.Expect(names.Nth(1)).ToHaveClassAsync(new Regex("voran"));
            await Assertions.Expect(names).ToHaveCountAsync(3);

            var laptop = (await names.Nth(2).BoundingBoxAsync())!;
            var (x, y) = (laptop.X + laptop.Width / 2, laptop.Y - 50);
            await page.Mouse.MoveAsync(x, y, new MouseMoveOptions { Steps = 6 });
            await Assertions.Expect(names.Nth(2)).ToHaveClassAsync(new Regex("voran"));
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(x + 80, y, new MouseMoveOptions { Steps = 6 });
            await Assertions.Expect(page.Locator("#buehne")).ToHaveCSSAsync("cursor", "grabbing");
            await page.Mouse.UpAsync();
            await Assertions.Expect(names.Nth(2)).ToHaveClassAsync(new Regex("voran"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Leaving_a_photo_removes_it_from_the_canvas()
    {
        var page = await OpenAsync();
        try
        {
            await page.EvaluateAsync(Inject, $"<ul class=\"zeilen\">{PhotoRow}{FigureRow}</ul>");
            await page.WaitForFunctionAsync($"() => ({RedPixels})() > 10000", null, Wait);

            await page.Locator("#e2e-buehne .zeile").Nth(1).HoverAsync();
            await page.WaitForFunctionAsync($"() => ({RedPixels})() === 0", null, Wait);

            await page.EvaluateAsync("() => document.querySelector('.nr').setAttribute('data-breit', '')");
            await page.WaitForFunctionAsync($"() => ({LitPixels})() === 0", null, Wait);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
