using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The scripts and rules of the further blocks; the markup is put in by the test.</summary>
[Collection(E2ECollection.Name)]
public sealed class NrBlocksTests(E2EFixture fixture)
{
    [E2EFact]
    public async Task No_step_of_the_way_lies_on_the_crossing_of_its_line()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/karriere");
            var close = await page.EvaluateAsync<string[]>("""
                async () => {
                  const { sceneFor, spots } = await import('/nr/faden.js');
                  const found = [];
                  for (const [w, h] of [[640, 660], [900, 560], [345, 300]]) for (const steps of [2, 3, 4, 5, 6]) {
                    const shape = { kind: 'weg', steps, current: 0, forward: true };
                    const { line, nodes } = sceneFor(shape, w, h);
                    let best = [Infinity, 0];
                    for (let i = 0; i < line.length; i++) for (let k = i + 60; k < line.length; k++) {
                      const gap = Math.hypot(line[k][0] - line[i][0], line[k][1] - line[i][1]);
                      if (gap < best[0]) best = [gap, i];
                    }
                    const [x, y] = line[best[1]];
                    spots(shape, w, h).forEach((spot, i) => {
                      if (Math.hypot(spot[0] - x, spot[1] - y) < Math.min(w, h) * 0.08) found.push(`${w}x${h}, ${steps} Schritte: Schritt ${i + 1}`);
                      if (i > 0 && nodes[i] <= nodes[i - 1]) found.push(`${w}x${h}, ${steps} Schritte: Reihenfolge`);
                    });
                  }
                  return found;
                }
                """);
            Assert.True(close.Length == 0, string.Join("; ", close));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private async Task<IPage> OpenAsync(int width, int height)
    {
        var page = await fixture.NewPageAsync(width, height);
        await RecordLinks.OpenEmptyAsync(page);
        return page;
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
