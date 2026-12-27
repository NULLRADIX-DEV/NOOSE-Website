using System.Text.Json;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The scripts and rules of the further blocks; the markup is put in by the test.</summary>
[Collection(E2ECollection.Name)]
public sealed class NrBlocksTests(E2EFixture fixture)
{
    // a page without blocks of its own
    private const string Route = "/einstellungen";

    private const string Net = """
        () => {
          const root = document.querySelector('.nr');
          root.removeAttribute('data-breit');
          root.setAttribute('data-gross', '');
          root.setAttribute('data-view', 'akte');
          const names = ['Eins', '<img src=x>', 'Drei'];
          const section = document.createElement('section');
          section.id = 'e2e-netz';
          section.className = 'kapitel seite';
          section.dataset.netz = JSON.stringify({ nodes: names.map(name => ({ name, full: false })), edges: [[0, 1], [0, 2]] });
          section.dataset.szene = JSON.stringify({ kind: 'statistik', data: { bild: 'netz', current: -1 } });
          const list = document.createElement('ul');
          list.className = 'eintraege';
          names.forEach((name, i) => {
            const row = document.createElement('a');
            row.className = 'eintrag';
            row.href = '/operationen';
            row.dataset.i = i;
            row.dataset.szene = JSON.stringify({ kind: 'statistik', data: { bild: 'netz', current: i } });
            row.textContent = name;
            const item = document.createElement('li');
            item.append(row);
            list.append(item);
          });
          section.append(list);
          document.getElementById('inhalt').prepend(section);
        }
        """;

    private async Task<IPage> OpenAsync(int width, int height)
    {
        var page = await fixture.NewPageAsync(width, height);
        await RecordLinks.OpenAsync(page, Route);
        return page;
    }

    private static Task<string> PlacesAsync(IPage page)
        => page.EvaluateAsync<string>("() => [...document.querySelectorAll('#labels .lab')].map(l => `${l.style.left} ${l.style.top}`).join('|')");

    private static Task ChangedAsync(IPage page, string before)
        => page.WaitForFunctionAsync(
            "before => [...document.querySelectorAll('#labels .lab')].map(l => `${l.style.left} ${l.style.top}`).join('|') !== before",
            before);

    [E2EFact]
    public async Task The_network_names_its_records_moves_and_opens_one()
    {
        var page = await OpenAsync(1440, 900);
        try
        {
            await page.EvaluateAsync(Net);
            var labels = page.Locator("#labels .lab");
            await Assertions.Expect(labels).ToHaveTextAsync(new[] { "Eins", "<img src=x>", "Drei" });
            await Assertions.Expect(page.Locator("#labels img")).ToHaveCountAsync(0);

            await page.Locator("#e2e-netz [data-i='1']").FocusAsync();
            await page.Keyboard.PressAsync("Shift+Tab");
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(page.Locator("#labels .lab.aktiv")).ToHaveTextAsync("<img src=x>");

            var before = await PlacesAsync(page);
            await page.Keyboard.PressAsync("-");
            await ChangedAsync(page, before);

            var stage = (await page.Locator("#buehne").BoundingBoxAsync())!;
            before = await PlacesAsync(page);
            await page.Mouse.MoveAsync(stage.X + 20, stage.Y + 20);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(stage.X + 80, stage.Y + 60, new MouseMoveOptions { Steps = 5 });
            await page.Mouse.UpAsync();
            await ChangedAsync(page, before);
            Assert.Equal(Route, new Uri(page.Url).AbsolutePath);

            // the busiest node sits just above its name
            var spot = await page.EvaluateAsync<JsonElement>(
                "() => { const l = document.querySelector('#labels .lab'); return [parseFloat(l.style.left), parseFloat(l.style.top) - 6]; }");
            await page.Mouse.ClickAsync(stage.X + (float)spot[0].GetDouble(), stage.Y + (float)spot[1].GetDouble());
            await page.WaitForURLAsync(u => new Uri(u).AbsolutePath == "/operationen", new PageWaitForURLOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_network_of_500_records_names_only_the_busiest()
    {
        var page = await OpenAsync(1440, 900);
        try
        {
            await page.EvaluateAsync(Net);
            await Assertions.Expect(page.Locator("#labels .lab")).ToHaveCountAsync(3);

            await page.EvaluateAsync("""
                () => {
                  document.getElementById('e2e-netz').dataset.netz = JSON.stringify({
                    nodes: Array.from({ length: 500 }, (_, i) => ({ name: `P${i}` })),
                    edges: Array.from({ length: 700 }, (_, i) => [i % 500, (i * 7 + 1) % 500]),
                  });
                }
                """);

            await Assertions.Expect(page.Locator("#labels .lab")).ToHaveCountAsync(30, new LocatorAssertionsToHaveCountOptions { Timeout = 10_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_table_names_every_cell_on_phones()
    {
        var page = await OpenAsync(375, 800);
        try
        {
            await page.EvaluateAsync("""
                () => {
                  const box = document.createElement('div');
                  box.innerHTML = `<table class="tafel" id="e2e-tafel"><thead><tr><th>Name</th><th>Dienstnummer</th></tr></thead>
                    <tbody><tr><td data-name="Name"><a href="/operationen">Ein sehr langer Name ohne Ende und noch ein Stück</a></td>
                    <td data-name="Dienstnummer">47114711471147114711471147114711471147114711</td></tr></tbody></table>`;
                  document.getElementById('inhalt').prepend(box);
                }
                """);

            var label = await page.EvaluateAsync<string>(
                "() => getComputedStyle(document.querySelectorAll('#e2e-tafel td')[1], '::before').content");
            var fits = await page.EvaluateAsync<bool>("() => document.getElementById('e2e-tafel').getBoundingClientRect().right <= 375");

            Assert.Equal("\"Dienstnummer\"", label);
            Assert.True(fits);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Older_lines_leave_the_reader_in_place()
    {
        var page = await OpenAsync(1440, 500);
        try
        {
            var moved = await page.EvaluateAsync<double>("""
                async () => {
                  const { attach } = await import('/nr/gespraech.js');
                  const list = document.createElement('div');
                  list.className = 'gespraech';
                  const line = i => {
                    const p = document.createElement('p');
                    p.dataset.zeile = i;
                    p.textContent = `Zeile ${i}`;
                    return p;
                  };
                  for (let i = 0; i < 60; i++) list.append(line(i));
                  document.getElementById('inhalt').prepend(list);
                  const frame = () => new Promise(done => requestAnimationFrame(() => setTimeout(done, 50)));
                  list.children[30].scrollIntoView({ block: 'center', behavior: 'instant' });
                  const handle = attach(list);
                  await frame();
                  const read = list.children[30];
                  const before = read.getBoundingClientRect().top;
                  for (let i = 1; i <= 10; i++) list.prepend(line(-i));
                  await frame();
                  const by = Math.abs(read.getBoundingClientRect().top - before);
                  handle.dispose();
                  return by;
                }
                """);

            Assert.True(moved < 2, $"moved by {moved}px");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_sheet_of_paper_is_drawn_with_its_paragraphs()
    {
        var page = await OpenAsync(1440, 900);
        try
        {
            var size = await page.EvaluateAsync<string>("""
                async () => {
                  const { picture } = await import('/nr/vorschau.js');
                  const text = `${'Wort '.repeat(200)}\nZweiter Absatz`;
                  const canvas = await picture({ papier: true, art: 'Dok', title: 'Verhör', meta: '15.12.', text });
                  return `${canvas.width}x${canvas.height}`;
                }
                """);

            Assert.Equal("780x1040", size);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
