using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt statistics, evidence log and leads on the demo data; the demo account reads only and is no admin.</summary>
[Collection(E2ECollection.Name)]
public sealed class AnalysisPagesTests(E2EFixture fixture)
{
    private const string Lines = "#inhalt .auswertung .eintrag";
    private const string Rows = "#inhalt .zeilen a.zeile";

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Soon = new() { Timeout = 15_000 };

    [E2ETheory]
    [InlineData("/statistik", "Wie steht es um die Akten?", "ueberblick")]
    [InlineData("/statistik?thema=akten", "Wie steht es um die Akten?", "ueberblick-akten")]
    [InlineData("/statistik?thema=zuwachs", "Wie steht es um die Akten?", "ueberblick-zuwachs")]
    [InlineData("/statistik?tab=bestand", "Woraus besteht der Bestand?", "bestand")]
    [InlineData("/statistik?tab=bestand&thema=aktualitaet", "Woraus besteht der Bestand?", "bestand-aktualitaet")]
    [InlineData("/statistik?tab=aktivitaet", "Wann wird gearbeitet?", "aktivitaet")]
    [InlineData("/statistik?tab=aktivitaet&thema=tage", "Wann wird gearbeitet?", "aktivitaet-tage")]
    [InlineData("/statistik?tab=bedrohung", "Wird es gefährlicher?", "bedrohung")]
    [InlineData("/statistik?tab=bedrohung&thema=bewegung", "Wird es gefährlicher?", "bedrohung-bewegung")]
    [InlineData("/statistik?tab=bedrohung&thema=datenlage", "Wird es gefährlicher?", "bedrohung-datenlage")]
    [InlineData("/statistik?tab=entfuehrungen", "Wie gehen Entführungen aus?", "entfuehrungen")]
    [InlineData("/statistik?tab=netzwerk", "Was hängt zusammen?", "netzwerk")]
    [InlineData("/statistik?tab=netzwerk&thema=wechsel", "Was hängt zusammen?", "netzwerk-wechsel")]
    [InlineData("/statistik?tab=routen", "Wo läuft die Ware?", "routen")]
    [InlineData("/statistik?tab=kasse", "Kommt mehr rein, als rausgeht?", "kasse")]
    [InlineData("/statistik?tab=finanzierung", "Wohin geht das Geld?", "finanzierung")]
    [InlineData("/statistik?tab=verpflegung", "Wer wird satt?", "verpflegung")]
    [InlineData("/statistik?tab=dienststelle", "Wer trägt die Dienststelle?", "dienststelle")]
    [InlineData("/statistik?tab=lageberichte", "Was stand in den Lageberichten?", "lageberichte")]
    [InlineData("/nachweis?tab=lagebild", "Benimmt sich jemand auffällig?", "lagebild")]
    [InlineData("/nachweis?tab=lagebild&thema=uhrzeiten", "Benimmt sich jemand auffällig?", "lagebild-uhrzeiten")]
    [InlineData("/nachweis?tab=regeln", "Wann schlägt es an?", "regeln")]
    [InlineData("/ermittlungshinweise", "Welcher Spur gehst du nach?", "hinweise")]
    public async Task A_page_answers_its_question_on_one_screen(string address, string question, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(question, Said);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToBeVisibleAsync(Seen);
            // the notice of the demo mode is no part of the page
            await page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
            await page.WaitForFunctionAsync("() => document.documentElement.scrollHeight <= window.innerHeight", null, Soon);
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/nachweis", "Was ist zuletzt passiert?", "chronik")]
    [InlineData("/nachweis?tab=aenderungen", "Wer hat was geändert?", "aenderungen")]
    [InlineData("/nachweis?tab=zugriffe", "Wer hat was gelesen?", "zugriffe")]
    [InlineData("/nachweis?tab=agenten-profil", "Welchen Agenten schaust du dir an?", "agenten")]
    [InlineData("/nachweis?tab=auffaelligkeiten", "Wer fällt auf?", "auffaelligkeiten")]
    public async Task A_log_is_a_list_with_rows(string address, string question, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(question, Said);
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/statistik?tab=bestand")]
    [InlineData("/statistik?tab=dienststelle")]
    [InlineData("/nachweis?tab=lagebild")]
    public async Task Pointing_at_a_line_changes_the_drawing(string address)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator(Lines).First).ToBeVisibleAsync(Seen);
            await page.WaitForFunctionAsync("() => document.querySelector('#labels')?.childElementCount > 0", null, Soon);
            var before = await page.EvaluateAsync<string>("() => document.querySelector('#labels').innerHTML + document.querySelector('#vorschau').innerHTML");

            await page.Locator(Lines).Nth(1).HoverAsync();

            await Assertions.Expect(page.Locator($"{Lines}.aktiv")).ToHaveCountAsync(1, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
            await page.WaitForFunctionAsync(
                "before => document.querySelector('#labels').innerHTML + document.querySelector('#vorschau').innerHTML !== before", before, Soon);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // bright grains outside the stage, for the stages of many windows and a few moments
    private const string Outside = """
        async () => {
          const { BILDER } = await import('/nr/analyse-bilder.js');
          const hours = Array.from({ length: 7 }, (_, d) => Array.from({ length: 24 }, (_, h) => (d * 7 + h * 3) % 19));
          const drawn = {
            finger: { arten: [['A', 120], ['B', 50], ['C', 20]], bruch: 0.2 }, ausbruch: { agenten: 31, weg: 9, nacht: 0.14 }, gegenstrom: { grad: 2, platz: 1 },
            draehte: { draehte: [[true, 5], [true, 0], [false, 0], [true, 12]] }, wende: { felder: 3 }, chronik: { at: -1 }, enden: { gemeinsam: 7 },
            gesichter: { naehe: 0.1 }, vergilbt: {}, stoss: {}, lichter: { spalten: ['Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa', 'So'], werte: hours },
          };
          const stock = { cube: JSON.stringify({ werte: Array.from({ length: 30 }, (_, i) => i % 9), namen: Array(30).fill('x'), neu: 0.9 }) };
          const stages = [[458, 564], [458, 360], [511, 612], [557, 744], [557, 540], [944, 924], [1584, 1284], [1584, 1080], [318, 582], [390, 287], [360, 218]];
          const bad = [];
          for (const [name, data] of Object.entries(drawn)) for (const [w, h] of stages) {
            const [shape] = BILDER[name]({ ...data, current: -1 }, stock);
            const out = [0, 1.3, 2.9].flatMap(t => shape.punkte(w, h, t)).filter(([x, y, light]) => light >= 0.2 && (x < 0 || y < 0 || x > w || y > h)).length;
            if (out) bad.push(`${name} ${w}x${h}: ${out}`);
          }
          return bad;
        }
        """;

    [E2EFact]
    public async Task No_drawing_of_the_evidence_pages_is_cut_at_any_window_size()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/nachweis?tab=agenten-profil");
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);

            Assert.Empty(await page.EvaluateAsync<string[]>(Outside));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(1280, 720)]
    [InlineData(2560, 1440)]
    public async Task The_print_of_an_agent_stands_whole_on_its_stage(int width, int height)
    {
        var page = await fixture.NewPageAsync(width, height);
        try
        {
            // someone who has read something
            await RecordLinks.OpenAsync(page, "/nachweis?tab=lagebild&thema=uhrzeiten");
            var reader = page.Locator($"{Lines}[href*='agent=']").First;
            await Assertions.Expect(reader).ToBeVisibleAsync(Seen);
            await RecordLinks.OpenAsync(page, (await reader.GetAttributeAsync("href"))!);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("außerhalb der Dienstzeit", new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await KeepAsync(page, $"agent-{width}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_period_stands_in_the_side_list_and_goes_along()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/statistik?tab=netzwerk");
            var month = page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "30 Tage" });
            await month.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });

            await Assertions.Expect(month).ToHaveAttributeAsync("aria-pressed", "true", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
            await page.WaitForFunctionAsync("() => location.search.includes('range=30d')", null, Soon);
            await Assertions.Expect(page.Locator("#register .seiten a").Filter(new LocatorFilterOptions { HasText = "Bestand" }))
                .ToHaveAttributeAsync("href", "/statistik?tab=bestand&range=30d");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_topic_changes_the_sentence_and_the_address()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/statistik");
            await Assertions.Expect(page.Locator("#thema-gefahr")).ToHaveAttributeAsync("aria-selected", "true", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });

            await page.Locator("#thema-akten").ClickAsync();

            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("stehen in den Akten", new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await page.WaitForFunctionAsync("() => location.search.includes('thema=akten')", null, Soon);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_change_opens_with_every_field()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/nachweis?tab=aenderungen&aktion=Modified");
            await page.Locator(Rows).First.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(".mud-dialog h2")).ToHaveTextAsync("Was wurde geändert?", Said);
            await KeepAsync(page, "aenderung");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_rule_is_built_in_three_steps()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/nachweis?tab=regeln");
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Neue Regel" }).ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(".mud-dialog h2")).ToHaveTextAsync("Neue Regel", Said);
            await Assertions.Expect(page.Locator(".mud-dialog [role=tab] span"))
                .ToHaveTextAsync(new[] { "Was wird beobachtet?", "Wann schlägt sie an?", "Wer erfährt es?" }, Said);
            await KeepAsync(page, "regel-schritt-1");

            await page.Locator("#r-schritt-1").ClickAsync();
            await Assertions.Expect(page.Locator("#r-schwelle")).ToBeVisibleAsync(Seen);
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Probelauf" }).ClickAsync();
            await Assertions.Expect(page.Locator(".mud-dialog [role=status]")).ToContainTextAsync("Heute", new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await KeepAsync(page, "regel-schritt-2");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/statistik", "ueberblick")]
    [InlineData("/statistik?tab=bestand", "bestand")]
    [InlineData("/statistik?tab=aktivitaet", "aktivitaet")]
    [InlineData("/statistik?tab=bedrohung", "bedrohung")]
    [InlineData("/statistik?tab=entfuehrungen", "entfuehrungen")]
    [InlineData("/statistik?tab=netzwerk", "netzwerk")]
    [InlineData("/statistik?tab=routen", "routen")]
    [InlineData("/statistik?tab=kasse", "kasse")]
    [InlineData("/statistik?tab=finanzierung", "finanzierung")]
    [InlineData("/statistik?tab=verpflegung", "verpflegung")]
    [InlineData("/statistik?tab=dienststelle", "dienststelle")]
    [InlineData("/statistik?tab=lageberichte", "lageberichte")]
    [InlineData("/nachweis", "chronik")]
    [InlineData("/nachweis?tab=aenderungen", "aenderungen")]
    [InlineData("/nachweis?tab=zugriffe", "zugriffe")]
    [InlineData("/nachweis?tab=lagebild", "lagebild")]
    [InlineData("/nachweis?tab=agenten-profil", "agenten")]
    [InlineData("/nachweis?tab=auffaelligkeiten", "auffaelligkeiten")]
    [InlineData("/nachweis?tab=regeln", "regeln")]
    [InlineData("/ermittlungshinweise", "hinweise")]
    public async Task A_phone_never_scrolls_sideways(string address, string picture)
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToBeVisibleAsync(Seen);
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Soon);
            await KeepAsync(page, $"handy-{picture}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "analyse");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
