using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Keys and preview of the shared list; the rows are put in by the test.</summary>
[Collection(E2ECollection.Name)]
public sealed class NrListTests(E2EFixture fixture)
{
    private const string Route = "/personen";

    private const string Rows = """
        <input id="q" type="search">
        <ul class="zeilen">
          <li><a class="zeile" href="/operationen" data-id="e2e-1" data-szene='{"kind":"knoten"}'
                 data-vorschau='{"summary":"Erste Zeile","facts":[]}'><span class="name">Eins</span></a></li>
          <li><a class="zeile" href="/fraktionen" data-id="e2e-2" data-szene='{"kind":"knoten"}'
                 data-vorschau='{"summary":"\"&lt;img src=x&gt;\" zwei","hint":"Hinweis","facts":[["Gruppe","Ballas"]]}'><span class="name">Zwei</span></a></li>
        </ul>
        """;

    private const string Inject = """
        html => {
          document.querySelector('.nr').removeAttribute('data-breit');
          const box = document.createElement('div');
          box.id = 'e2e-liste';
          box.innerHTML = html;
          document.getElementById('inhalt').prepend(box);
        }
        """;

    private async Task<IPage> OpenAsync()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, Route);
        await page.WaitForFunctionAsync("() => document.querySelector('#uhr')?.hasAttribute('data-partikel')", null,
            new PageWaitForFunctionOptions { Timeout = 15_000 });
        await page.EvaluateAsync(Inject, Rows);
        await Assertions.Expect(page.Locator("#e2e-liste [data-id='e2e-1']")).ToHaveClassAsync(new Regex("aktiv"));
        return page;
    }

    [E2EFact]
    public async Task Arrows_move_through_rows_and_show_their_preview_as_text()
    {
        var page = await OpenAsync();
        try
        {
            var second = page.Locator("#e2e-liste [data-id='e2e-2']");
            await page.Locator("#e2e-liste [data-id='e2e-1']").FocusAsync();
            await page.Keyboard.PressAsync("ArrowDown");

            await Assertions.Expect(second).ToBeFocusedAsync();
            await Assertions.Expect(second).ToHaveClassAsync(new Regex("aktiv"));
            await Assertions.Expect(page.Locator("#vorschau p").First).ToHaveTextAsync("\"<img src=x>\" zwei");
            await Assertions.Expect(page.Locator("#vorschau .hinweis")).ToHaveTextAsync("Hinweis");
            await Assertions.Expect(page.Locator("#vorschau dd")).ToHaveTextAsync("Ballas");
            await Assertions.Expect(page.Locator("#vorschau img")).ToHaveCountAsync(0);

            await page.Keyboard.PressAsync("Home");
            await Assertions.Expect(page.Locator("#vorschau p")).ToHaveTextAsync("Erste Zeile");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_search_field_walks_the_rows_and_Enter_opens_one()
    {
        var page = await OpenAsync();
        try
        {
            await page.Locator("#e2e-liste #q").FocusAsync();
            await page.Keyboard.PressAsync("ArrowDown");

            await Assertions.Expect(page.Locator("#e2e-liste #q")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#e2e-liste [data-id='e2e-2']")).ToHaveClassAsync(new Regex("aktiv"));

            await page.Keyboard.PressAsync("Enter");
            await page.WaitForURLAsync(u => new Uri(u).AbsolutePath == "/fraktionen", new PageWaitForURLOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
