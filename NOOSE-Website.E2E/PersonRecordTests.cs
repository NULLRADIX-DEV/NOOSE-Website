using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt person record on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class PersonRecordTests(E2EFixture fixture)
{
    private const string Loaded = "#inhalt [data-geladen='true']";
    private const string Name = "#inhalt h1";
    private const string Current = "#register a[aria-current]";

    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    private static readonly string[] OldSlugs =
    [
        "steckbrief", "doks", "ueberwachung", "entfuehrungen", "asservate", "oeffentlich", "sachfahndung", "hinweisgeber",
        "anordnungen", "ermittlungen", "einstufung", "gefaehrdung", "fotos", "quellen", "wiedervorlagen",
        "verknuepfungen", "zugehoerigkeit", "kommentare", "zusatzfelder", "historie", "ki-kurzbrief",
    ];

    private static async Task<string> FindAsync(IPage page, string name)
    {
        await RecordLinks.OpenAsync(page, $"/personen?q={Uri.EscapeDataString(name)}");
        var row = page.Locator("#inhalt .zeilen a.zeile").Filter(new LocatorFilterOptions { HasText = name }).First;
        var path = await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        Assert.False(string.IsNullOrEmpty(path), $"{name}: keine Akte in den Demo-Daten");
        return path!;
    }

    private async Task<(IPage Page, string Path)> OpenAsync(bool phone = false, string name = "Vinnie Moretti")
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        var path = await FindAsync(page, name);
        await RecordLinks.OpenAsync(page, path);
        await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
        return (page, path);
    }

    private static Task GoToAsync(IPage page, string address)
        => page.EvaluateAsync("address => window.Blazor.navigateTo(address)", address);

    [E2EFact]
    public async Task The_overview_stands_in_the_template_order()
    {
        var (page, _) = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator(Name)).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator(Name)).ToContainTextAsync("Vinnie Moretti");

            await OverviewWalk.CheckAsync(page, ["Zuletzt passiert", "Zu tun", "Umfeld", "Unterlagen", "Steckbrief"],
                name => KeepAsync(page, name));
            await OverviewWalk.TopicsAsync(page);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_side_list_leads_to_the_sections_and_back_returns()
    {
        var (page, path) = await OpenAsync();
        try
        {
            await Assertions.Expect(page.Locator("#register h2")).ToHaveTextAsync(
                new[] { "Person", "Akte" });
            await Assertions.Expect(page.Locator(Current)).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator(Current)).ToContainTextAsync("Überblick");

            await page.Locator($"#register a[href='{path}?tab=steckbrief']").ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.Contains("tab=steckbrief", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync("Was wissen wir über Vinnie?");
            await Assertions.Expect(page.Locator("#inhalt h2.mittel").First).ToContainTextAsync("Wie sieht Vinnie aus?");
            await Assertions.Expect(page.Locator(Current)).ToContainTextAsync("Steckbrief");

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator(Current)).ToContainTextAsync("Überblick");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_section_opens_at_its_beginning()
    {
        var (page, path) = await OpenAsync();
        try
        {
            await page.SetViewportSizeAsync(1440, 480);
            await page.EvaluateAsync("() => window.scrollTo({ top: 1500, behavior: 'instant' })");
            await page.WaitForFunctionAsync("() => window.scrollY > 100", null, Wait);

            await page.Locator($"#register a[href='{path}?tab=historie']").ClickAsync();

            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveCountAsync(1, Counted);
            await page.WaitForFunctionAsync(
                "() => window.scrollY < 5 && document.querySelector('#inhalt h1').getBoundingClientRect().top >= 0", null, Wait);

            await page.GoBackAsync();
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            await page.WaitForFunctionAsync("() => window.scrollY < 5", null, Wait);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_address_inside_a_shared_page_opens_at_its_section()
    {
        var (page, path) = await OpenAsync();
        try
        {
            await page.SetViewportSizeAsync(1440, 480);
            await GoToAsync(page, $"{path}?tab=fotos");

            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync("Welche Bilder gibt es von Vinnie?",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await page.WaitForFunctionAsync("""
                () => {
                  const top = document.querySelector('#inhalt h1.mittel').getBoundingClientRect().top;
                  return scrollY > 0 && top >= 0 && top < innerHeight;
                }
                """, null, Wait);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Record_to_record_navigation_shows_the_new_person_and_picture()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            var first = await FindAsync(page, "Carlos Rodriguez");
            var second = await FindAsync(page, "Vinnie Moretti");
            await RecordLinks.OpenAsync(page, first);
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            var picture = await page.Locator("#kapitel-ueberblick").GetAttributeAsync("data-szene");

            await GoToAsync(page, second);

            await Assertions.Expect(page.Locator(Name)).ToContainTextAsync("Vinnie Moretti",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            Assert.NotEqual(picture, await page.Locator("#kapitel-ueberblick").GetAttributeAsync("data-szene"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // demo cannot upload
    [E2EFact]
    public async Task A_photo_opens_full_screen()
    {
        var (page, _) = await OpenAsync();
        try
        {
            await page.EvaluateAsync("""
                () => {
                  const photo = document.createElement('button');
                  photo.type = 'button';
                  photo.id = 'probe';
                  photo.textContent = 'Probe';
                  photo.setAttribute('data-gross', 'true');
                  photo.setAttribute('data-szene', JSON.stringify({ kind: 'vorschau', data: { url: '/favicon.png', title: 'Probe' } }));
                  document.querySelector('#kapitel-ueberblick').prepend(photo);
                }
                """);

            await page.Locator("#probe").ClickAsync();

            await Assertions.Expect(page.Locator("#gross")).ToHaveAttributeAsync("open", new Regex(".*"));
            await Assertions.Expect(page.Locator("#gross-titel")).ToHaveTextAsync("Probe");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Every_old_address_opens_its_section()
    {
        var (page, path) = await OpenAsync();
        try
        {
            foreach (var slug in OldSlugs)
            {
                await GoToAsync(page, $"{path}?tab={slug}");
                await Assertions.Expect(page.Locator($"#register a[href='{path}?tab={slug}']"))
                    .ToHaveAttributeAsync("aria-current", "page", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
                await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveCountAsync(1, Counted);
            }

            await GoToAsync(page, $"{path}?tab=gibt-es-nicht");
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_phone_never_scrolls_sideways()
    {
        var (page, path) = await OpenAsync(phone: true);
        try
        {
            foreach (var slug in new[]
            {
                "", "steckbrief", "aussehen", "fotos", "zusatzfelder", "gefaehrdung", "einstufung", "oeffentlich",
                "sachfahndung", "doks", "historie", "verknuepfungen", "zugehoerigkeit", "entfuehrungen", "hinweisgeber",
                "orte", "ueberwachung", "ermittlungen", "kommentare", "wiedervorlagen", "asservate", "quellen",
                "anordnungen", "ki-kurzbrief",
            })
            {
                if (slug.Length > 0)
                {
                    await GoToAsync(page, $"{path}?tab={slug}");
                    await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveCountAsync(1, Counted);
                }
                await page.WaitForTimeoutAsync(1500);
                await KeepAsync(page, $"handy-{(slug.Length == 0 ? "ueberblick" : slug)}");

                await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("steckbrief", "Was wissen wir über Carlos?", "Declasse Tornado")]
    [InlineData("aussehen", "Wie sieht Carlos aus?", "Gespeichert wird nichts")]
    [InlineData("fotos", "Welche Bilder gibt es von Carlos?", "Noch keine Fotos.")]
    [InlineData("zusatzfelder", "Was gibt es noch zu Carlos?", "Noch kein Zusatzfeld ausgefüllt.")]
    [InlineData("gefaehrdung", "Wie gefährlich ist Carlos?", "Wie sicher ist der Wert?")]
    [InlineData("einstufung", "Wie ist Carlos eingestuft?", "Gesichert staatsgefährdend")]
    [InlineData("oeffentlich", "Carlos", "Öffentliche Ausschreibung")]
    [InlineData("sachfahndung", "Welche Dinge suchen wir?", "kein Fahrzeug und keine Waffe")]
    [InlineData("doks", "Was hat Carlos ausgesagt?", "Verhör nach Razzia")]
    [InlineData("verknuepfungen", "Womit ist Carlos verbunden?", "Maria Rodriguez")]
    [InlineData("zugehoerigkeit", "Zu wem gehört Carlos?", "Los Santos Vagos")]
    [InlineData("entfuehrungen", "Wen hat Carlos entführt?", "Wen hat Carlos entführt?")]
    [InlineData("hinweisgeber", "Was melden Bürger?", "Anonymität")]
    [InlineData("orte", "Wo trifft man Carlos an?", "Vespucci Canals")]
    [InlineData("ueberwachung", "Was haben wir beobachtet?", "beobachtet")]
    [InlineData("historie", "Was ist der Reihe nach passiert?", "Zeige")]
    [InlineData("ermittlungen", "Worin wird gegen Carlos ermittelt?", "beteiligt")]
    [InlineData("kommentare", "Was sollten Kollegen wissen?", "Kollegen")]
    [InlineData("wiedervorlagen", "Was steht noch an?", "steht")]
    [InlineData("asservate", "Was liegt in der Kammer?", "Kammer")]
    [InlineData("quellen", "Worauf stützt sich das?", "stützt")]
    [InlineData("anordnungen", "Was ist genehmigt?", "Keine Anordnungen")]
    [InlineData("ki-kurzbrief", "Die Akte in einer Minute", "FIBI")]
    public async Task A_rebuilt_section_asks_its_question_and_offers_no_writing(string slug, string question, string content)
    {
        var (page, path) = await OpenAsync(name: "Carlos Rodriguez");
        try
        {
            await GoToAsync(page, $"{path}?tab={slug}");

            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync(question,
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#inhalt .kapitel:has(h1.mittel)")).ToContainTextAsync(content,
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            // particles gather first
            await page.WaitForTimeoutAsync(1500);
            await KeepAsync(page, slug);
            await Assertions.Expect(page.Locator("#inhalt .kapitel .knopf")).ToHaveCountAsync(0);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "akte");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }

    [E2EFact]
    public async Task A_dok_has_its_own_page_and_address()
    {
        var (page, path) = await OpenAsync(name: "Carlos Rodriguez");
        try
        {
            await GoToAsync(page, $"{path}?tab=doks");
            var entry = page.Locator("#inhalt .eintraege a.eintrag").First;
            await Assertions.Expect(entry).ToHaveAttributeAsync("data-szene", new Regex("papier"),
                new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
            var address = await entry.GetAttributeAsync("href");
            Assert.Matches("\\?tab=doks&dok=", address);

            await entry.ClickAsync();

            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync("Verhör nach Razzia",
                new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#inhalt .fakten")).ToContainTextAsync("Carlos Rodriguez");
            await Assertions.Expect(page.Locator("#inhalt .taten")).ToContainTextAsync("Alle Doks");
            await page.WaitForTimeoutAsync(1500);
            await KeepAsync(page, "dok");
            await Assertions.Expect(page.Locator("#inhalt .taten .knopf")).ToHaveCountAsync(0);

            var other = await FindAsync(page, "Vinnie Moretti");
            var id = address![(address.IndexOf("dok=", StringComparison.Ordinal) + 4)..];
            foreach (var refused in new[] { $"{path}?tab=doks&dok=gibt-es-nicht", $"{other}?tab=doks&dok={id}" })
            {
                await RecordLinks.OpenAsync(page, refused);
                await Assertions.Expect(page.Locator("#inhalt [role='alert']")).ToHaveTextAsync("Dieses Dok gibt es nicht mehr.",
                    new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
                if (refused.StartsWith(other, StringComparison.Ordinal))
                {
                    await Assertions.Expect(page.Locator("#inhalt .kapitel")).Not.ToContainTextAsync("Waffenlieferungen");
                }
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_web_lights_the_contact_pointed_at_and_opens_it()
    {
        var (page, path) = await OpenAsync(name: "Carlos Rodriguez");
        try
        {
            await GoToAsync(page, $"{path}?tab=verknuepfungen");
            var entry = page.Locator("#inhalt .eintraege .eintrag").Filter(new LocatorFilterOptions { HasText = "Maria Rodriguez" }).First;
            await Assertions.Expect(entry).ToHaveCountAsync(1, Counted);

            await entry.HoverAsync();

            var lit = page.Locator("#labels .lab.aktiv");
            await Assertions.Expect(lit).ToHaveTextAsync("Maria Rodriguez", new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            var address = await lit.GetAttributeAsync("href");
            await lit.ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.EndsWith(address!, StringComparison.Ordinal));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_map_lights_the_place_pointed_at()
    {
        var (page, path) = await OpenAsync(name: "Carlos Rodriguez");
        try
        {
            await GoToAsync(page, $"{path}?tab=orte");
            var entry = page.Locator("#inhalt .eintraege .eintrag").Filter(new LocatorFilterOptions { HasText = "Vespucci Canals" }).First;
            await Assertions.Expect(entry).ToHaveCountAsync(1, Counted);

            await entry.HoverAsync();

            await Assertions.Expect(page.Locator("#labels .lab.aktiv")).ToContainTextAsync("Vespucci",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_timeline_walks_a_path_and_stays_small()
    {
        var (page, path) = await OpenAsync(name: "Carlos Rodriguez");
        try
        {
            await GoToAsync(page, $"{path}?tab=historie");
            var entry = page.Locator("#inhalt .eintraege .eintrag").Nth(1);
            await Assertions.Expect(entry).ToHaveCountAsync(1, Counted);

            await entry.HoverAsync();

            await Assertions.Expect(page.Locator("#labels .lab.aktiv")).ToHaveCountAsync(1, Counted);
            Assert.InRange(await page.Locator("#labels .lab").CountAsync(), 1, 8);
            var size = await page.EvaluateAsync<int>("""
                () => [...document.querySelectorAll('#inhalt [data-szene], #inhalt [data-pfad]')]
                  .reduce((sum, e) => sum + (e.getAttribute('data-szene') ?? '').length + (e.getAttribute('data-pfad') ?? '').length, 0)
                """);
            Assert.InRange(size, 1, 60_000);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // demo stores nothing
    [E2EFact]
    public async Task The_portrait_follows_a_choice_and_the_page_stays()
    {
        var (page, path) = await OpenAsync(name: "Carlos Rodriguez");
        try
        {
            await GoToAsync(page, $"{path}?tab=aussehen");
            var chapter = page.Locator("#kapitel-aussehen");
            var sentence = page.Locator("#kapitel-aussehen form p.lead[role='status']");
            await Assertions.Expect(sentence).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(page.Locator("#kapitel-aussehen form")).Not.ToContainTextAsync("Haarfarbe");
            var stored = await sentence.InnerTextAsync();
            var picture = await chapter.GetAttributeAsync("data-szene");

            var choice = page.Locator("#kapitel-aussehen form select").First;
            await choice.ScrollIntoViewIfNeededAsync();
            var before = await page.EvaluateAsync<double>("() => window.scrollY");
            var other = await choice.EvaluateAsync<int>("e => e.selectedIndex === 2 ? 3 : 2");
            await choice.SelectOptionAsync(new SelectOptionValue { Index = other });

            await Assertions.Expect(chapter).Not.ToHaveAttributeAsync("data-szene", picture!);
            Assert.Equal(before, await page.EvaluateAsync<double>("() => window.scrollY"));

            await page.Locator("#inhalt .taten a.leise").ClickAsync();
            await Assertions.Expect(page.Locator(Loaded)).ToHaveCountAsync(1, Counted);
            await RecordLinks.OpenAsync(page, $"{path}?tab=aussehen");
            await Assertions.Expect(sentence).ToHaveTextAsync(stored, new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
