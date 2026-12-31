using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt case list, record and editor on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class CasePagesTests(E2EFixture fixture)
{
    private const string Name = "Waffenschmuggel über den Containerhafen";

    private static readonly OrgPagesWalk Walk = new("/vorgaenge", Name, "Welcher Vorgang?", "Wie heißt der Vorgang?",
        "vorgang",
        [
            ("stammdaten", "Worum geht es?", "Ermittlungsverfahren"),
            ("einstufung", "eingestuft?", "Verdachtsfall"),
            ("anordnungen", "Was wurde angeordnet?", "Mendez"),
            ("zusatzfelder", "Was gibt es noch dazu?", "dazu"),
            ("inhalt", "Welche Akten gehören dazu?", "Ricardo Mendez"),
            ("agents", "Wer arbeitet daran?", "Habicht"),
            ("quellen", "Worauf stützt sich das?", "Frachtlisten Terminal Nord"),
            ("historie", "Was ist der Reihe nach passiert?", "Zeige"),
            ("kommentare", "Was sollten Kollegen wissen?", "Dienstag"),
            ("wiedervorlagen", "Was steht noch an?", "steht"),
            ("ki-kurzbrief", "Der Vorgang in einer Minute", "FIBI"),
        ])
    {
        Siblings = null,
        Topics = ["Zuletzt passiert", "Zu tun", "Inhalt", "Agenten", "Eckdaten"],
        FirstFact = "Status",
        Groups = ["Akte", "Struktur", "Anhänge", "Verlauf"],
        Folder = "vorgang",
        Urgent = "Aufgabe",
    };

    [E2EFact]
    public Task The_list_keeps_the_order() => Walk.ListAsync(fixture);

    [E2EFact]
    public Task The_record_leads_through_its_overview_and_sections() => Walk.RecordAsync(fixture);

    [E2EFact]
    public async Task Pointing_at_a_row_never_breaks_its_name_anew()
    {
        var page = await fixture.NewPageAsync(900, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/vorgaenge");
            await Assertions.Expect(page.Locator("#inhalt .zeilen a.zeile").First).ToBeVisibleAsync(new() { Timeout = 15_000 });
            await page.WaitForTimeoutAsync(800);

            var moved = await page.EvaluateAsync<string[]>("""
                async () => {
                    const breaks = name => {
                        const text = [...name.childNodes].find(n => n.nodeType === Node.TEXT_NODE && n.data.trim());
                        const range = document.createRange();
                        const tops = [...text.data].map((_, i) => {
                            range.setStart(text, i);
                            range.setEnd(text, i + 1);
                            return Math.round(range.getBoundingClientRect().top - name.getBoundingClientRect().top);
                        });
                        return tops.flatMap((top, i) => i && top - tops[i - 1] > 10 ? [i] : []).join();
                    };
                    const found = [];
                    for (const row of [...document.querySelectorAll('#inhalt .zeile')].slice(1, 8)) {
                        const name = row.querySelector('.name');
                        const before = breaks(name);
                        row.dispatchEvent(new PointerEvent('pointerover', { bubbles: true }));
                        await new Promise(done => setTimeout(done, 700));
                        if (breaks(name) !== before) found.push(name.textContent);
                    }
                    return found;
                }
                """);
            Assert.Empty(moved);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(1000)]
    [InlineData(1600)]
    public async Task Names_around_the_network_leave_the_text_and_each_other_free(int width)
    {
        var page = await fixture.NewPageAsync(width, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/vorgaenge");
            await page.Locator("#inhalt .zeilen a.zeile").Filter(new() { HasText = Name }).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt [data-geladen='true']")).ToHaveCountAsync(1, new() { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#labels .lab").First).ToBeAttachedAsync(new() { Timeout = 15_000 });

            var clashes = await page.EvaluateAsync<string[]>("""
                () => {
                    const text = document.querySelector('#inhalt').getBoundingClientRect().right;
                    const names = [...document.querySelectorAll('#labels .lab')].map(e => ({ name: e.textContent, box: e.getBoundingClientRect() })).filter(n => n.box.width);
                    const meet = (a, b) => a.left < b.right - 1 && b.left < a.right - 1 && a.top < b.bottom - 1 && b.top < a.bottom - 1;
                    const found = names.filter(n => n.box.left < text - 1 || n.box.right > innerWidth + 1).map(n => 'outside: ' + n.name);
                    names.forEach((a, i) => names.slice(i + 1).forEach(b => { if (meet(a.box, b.box)) found.push(a.name + ' / ' + b.name); }));
                    return names.length ? found : ['no name shown'];
                }
                """);
            Assert.Empty(clashes);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_editor_pages_ask_their_question(bool phone) => Walk.EditorAsync(fixture, phone);

    [E2EFact]
    public Task A_phone_never_scrolls_sideways() => Walk.PhoneAsync(fixture);
}
