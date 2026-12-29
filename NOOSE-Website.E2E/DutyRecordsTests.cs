using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Calendar, meetings and presentations on the demo data, read only.</summary>
[Collection(E2ECollection.Name)]
public sealed class DutyRecordsTests(E2EFixture fixture)
{
    private const string Rows = "#inhalt .zeilen a.zeile";
    private const string DayKey = "#inhalt .tagtaste[tabindex='0']";

    // toolbar top edge
    private const int FirstScreen = 848;

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };

    [E2EFact]
    public async Task The_month_fits_the_window_and_tells_what_is_pointed_at()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/kalender");
            var today = page.Locator("#inhalt .tag.heute");
            await Assertions.Expect(today).ToHaveCountAsync(1, Counted);
            await Assertions.Expect(today.Locator("a").First).ToBeVisibleAsync(Seen);
            await StillAsync(page);
            await FitsAsync(page, "#inhalt .monat");
            await UnfocusedAsync(page);
            await KeepAsync(page, "kalender");

            var before = await today.BoundingBoxAsync();
            await today.Locator("a[href^='/kalender/'], a[href^='/besprechungen/']").First.HoverAsync();
            await Assertions.Expect(page.Locator("#inhalt .nur-hinweis")).ToContainTextAsync("FIB HQ", Holds);
            var after = await today.BoundingBoxAsync();
            Assert.Equal(before!.Height, after!.Height, 1);
            await StillAsync(page);
            await KeepAsync(page, "kalender-hinweis");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_month_is_usable_with_the_keyboard()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/kalender");
            await Assertions.Expect(page.Locator(DayKey)).ToHaveCountAsync(1, Counted);
            var start = await page.Locator(DayKey).GetAttributeAsync("aria-label");
            await page.Locator(DayKey).FocusAsync();

            await page.Keyboard.PressAsync("ArrowDown");
            await page.WaitForFunctionAsync(
                "start => document.activeElement?.matches('.tagtaste') && document.activeElement.getAttribute('aria-label') !== start", start,
                new PageWaitForFunctionOptions { Timeout = 15_000 });

            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#inhalt section.tagblatt")).ToBeVisibleAsync(Seen);
            await StillAsync(page);
            await KeepAsync(page, "kalender-tag");

            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator("#inhalt section.tagblatt")).ToHaveCountAsync(0, Counted);
            await page.WaitForFunctionAsync("() => document.activeElement?.matches('.tagtaste')", null,
                new PageWaitForFunctionOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("Woche", "ansicht=woche", "#inhalt .monat.woche", "kalender-woche")]
    [InlineData("Tag", "ansicht=tag", "#inhalt .tageliste", "kalender-tagesansicht")]
    [InlineData("Liste", "ansicht=liste", "#inhalt .tageliste h2", "kalender-liste")]
    [InlineData("Ganze Behörde", "wer=behoerde", "#inhalt .monat", "kalender-behoerde")]
    public async Task The_side_list_changes_the_calendar_and_the_address(string choice, string address, string shown, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/kalender");
            // wait for circuit
            await Assertions.Expect(page.Locator("#register .wahl b").First).ToBeVisibleAsync(Seen);
            var button = page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasTextRegex = new($"^{choice}$") });
            await button.ClickAsync();
            await RecordLinks.AddressAsync(page, u => u.Contains(address, StringComparison.Ordinal));
            await Assertions.Expect(page.Locator(shown).First).ToBeVisibleAsync(Seen);
            await StillAsync(page);
            await KeepAsync(page, picture);

            await RecordLinks.OpenAsync(page, $"/kalender?{address}");
            await Assertions.Expect(page.Locator(shown).First).ToBeVisibleAsync(Seen);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task An_appointment_says_when_and_where_and_leads_through_its_sections()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/kalender?ansicht=tag");
            var path = await page.Locator("#inhalt .tageliste a").Filter(new LocatorFilterOptions { HasText = "Schlüsselübergabe" }).First
                .GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, path!);
            await LoadedAsync(page);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Schlüsselübergabe Asservatenkammer", Said);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("in der Asservatenkammer", Holds);
            await FitsAsync(page, "#inhalt #kapitel-ueberblick > .taten");
            await StillAsync(page);
            await KeepAsync(page, "termin");

            await SectionsAsync(page, path!, "termin",
            [
                ("stammdaten", "Worum geht es genau?"), ("teilnehmer", "Wer kommt?"), ("verknuepfungen", "Worum dreht es sich?"),
                ("kommentare", "Was sollten Kollegen wissen?"), ("quellen", "Worauf stützt es sich?"), ("historie", "Was ist der Reihe nach passiert?"),
            ]);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_running_meeting_opens_on_its_agenda()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/besprechungen");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Wann treffen wir uns?", Said);
            await Assertions.Expect(page.Locator(Rows).First).ToContainTextAsync("Lagerunde vor der Nachtschicht", Holds);
            await UnfocusedAsync(page);
            await KeepAsync(page, "besprechungen");

            var path = await page.Locator(Rows).First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, path!);
            await Assertions.Expect(page.Locator("#inhalt .sitzung h1")).ToHaveTextAsync("Wer übernimmt das Terminal Nord?", Said);
            await Assertions.Expect(page.Locator("#inhalt .folge li")).ToHaveCountAsync(4, Counted);
            await Assertions.Expect(page.Locator("#inhalt .koepfe .da")).ToHaveCountAsync(5, Counted);
            await StillAsync(page);
            await UnfocusedAsync(page);
            await KeepAsync(page, "besprechung-laeuft");

            await page.Locator("#inhalt .folge li > button").Nth(2).ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .sitzung h1")).ToHaveTextAsync("Fahrzeuge und Ausrüstung", Said);

            var anchor = await page.Locator("#inhalt .folge li").First.GetAttributeAsync("id");
            await RecordLinks.OpenAsync(page, $"{path}?tab=agenda#{anchor}");
            await Assertions.Expect(page.Locator("#inhalt .sitzung h1")).ToHaveTextAsync("Übergabe der Tagschicht", Said);

            await RecordLinks.OpenAsync(page, $"{path}?tab=ueberblick");
            await LoadedAsync(page);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("fünf sind da", Holds);
            await StillAsync(page);
            await KeepAsync(page, "besprechung-laeuft-ueberblick");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_meeting_leads_from_its_overview_through_its_sections()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/besprechungen?zeit=vorbei");
            var path = await page.Locator(Rows).First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, path!);
            await LoadedAsync(page);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("im Lagezentrum", Holds);
            await FitsAsync(page, "#inhalt #kapitel-ueberblick > .taten");
            await StillAsync(page);
            await KeepAsync(page, "besprechung");

            await RecordLinks.OpenAsync(page, $"{path}?tab=agenda");
            await Assertions.Expect(page.Locator("#inhalt .sitzung h1")).ToBeVisibleAsync(Seen);
            await StillAsync(page);
            await KeepAsync(page, "besprechung-agenda");

            await SectionsAsync(page, path!, "besprechung",
            [
                ("anwesenheit", "Wer ist da?"), ("protokoll", "Was wurde beschlossen?"), ("verknuepfungen", "Worum dreht es sich?"),
                ("kommentare", "Was sollten Kollegen wissen?"), ("quellen", "Worauf stützt es sich?"), ("historie", "Was ist der Reihe nach passiert?"),
            ]);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_presentation_is_read_on_one_screen_and_turned_with_the_keys()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/praesentationen");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was führen wir vor?", Said);
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await UnfocusedAsync(page);
            await KeepAsync(page, "praesentationen");

            var path = await page.Locator(Rows).First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, path!);
            await Assertions.Expect(page.Locator("#inhalt .blaettern [role=status]")).ToContainTextAsync("Folie 1 von", Holds);
            await StillAsync(page);
            await FitsAsync(page, "#inhalt .folienband");
            await UnfocusedAsync(page);
            await KeepAsync(page, "praesentation");

            await page.Locator("#inhalt .vortrag").FocusAsync();
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(page.Locator("#inhalt .blaettern [role=status]")).ToContainTextAsync("Folie 2 von", Holds);
            await page.Locator("#inhalt .folienband li").First.ClickAsync();
            await Assertions.Expect(page.Locator("#inhalt .blaettern [role=status]")).ToContainTextAsync("Folie 1 von", Holds);

            await SectionsAsync(page, path!, "praesentation", [("verknuepfungen", "Worum dreht es sich?")]);

            // demo cannot start
            await RecordLinks.OpenAsync(page, $"{path}/live");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Gleich geht es los?", Said);
            await StillAsync(page);
            await KeepAsync(page, "praesentation-live");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Every_layout_of_a_slide_is_drawn_and_no_text_is_cut()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/praesentationen");
            Assert.DoesNotMatch(@"\b(ein|eine|zwei|drei|vier|fünf|sechs|sieben|acht|neun|zehn) (Folien?|Präsentation)", await page.Locator("#inhalt").InnerTextAsync());
            var path = await page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = "So sehen Folien aus" }).First
                .GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, path!);

            string[] layouts = ["titel", "kapitel", "text", "links", "rechts", "bild", "zahl", "zitat", "text", "schluss"];
            var large = page.Locator("#inhalt .praesentation-buehne .slide");
            for (var i = 0; i < layouts.Length; i++)
            {
                await Assertions.Expect(page.Locator("#inhalt .blaettern [role=status]")).ToContainTextAsync($"Folie {i + 1} von {layouts.Length}", Holds);
                await Assertions.Expect(large).ToHaveAttributeAsync("data-bild", layouts[i], new() { Timeout = 15_000 });
                await Assertions.Expect(page.Locator("#inhalt .praesentation-buehne .slide--an")).ToHaveCountAsync(1, new() { Timeout = 15_000 });
                Assert.True(await large.EvaluateAsync<bool>("e => [...e.querySelectorAll('.slide-body')].every(b => b.scrollHeight <= b.clientHeight + 3 && b.scrollWidth <= b.clientWidth + 3)"),
                    $"Auf Folie {i + 1} fehlt Text.");
                await KeepAsync(page, $"folie-{i + 1:00}-{layouts[i]}");
                if (i + 1 < layouts.Length)
                {
                    await page.Locator("#inhalt .blaettern button").Filter(new LocatorFilterOptions { HasText = "Weiter" }).ClickAsync();
                }
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task On_paper_the_slides_are_light()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/praesentationen");
            var path = await page.Locator(Rows).Filter(new LocatorFilterOptions { HasText = "So sehen Folien aus" }).First
                .GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            // print dialog blocks
            await page.AddInitScriptAsync("window.print = () => { }");
            await RecordLinks.OpenAsync(page, $"{path}/druck");
            var first = page.Locator(".praesentation-druck .slide--papier").First;
            await Assertions.Expect(first).ToBeVisibleAsync(Seen);
            Assert.Equal("rgb(255, 255, 255)", await first.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
            await Assertions.Expect(page.Locator(".praesentation-druck canvas.slide-punkte")).ToHaveCountAsync(0);
            await KeepAsync(page, "folien-druck");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_new_appointment_asks_a_question_and_takes_the_day_along()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/kalender/neu?tag=2027-03-05");
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync("Was steht an?", Said);
            await Assertions.Expect(page.Locator("#t-titel")).Not.ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#inhalt .paar input").First).ToHaveValueAsync("05.03.2027");
            await KeepAsync(page, "termin-neu");

            // day and time on one line
            var tops = await page.Locator("#inhalt .paar input").EvaluateAllAsync<double[]>("all => all.slice(0, 2).flatMap(e => { const r = e.getBoundingClientRect(); return [r.top, r.height]; })");
            Assert.InRange(tops[0] - tops[2], -1, 1);
            Assert.InRange(tops[1] - tops[3], -1, 1);

            var time = page.Locator("#inhalt .paar input[data-uhrzeit]").First;
            await time.ClickAsync();
            await KeepAsync(page, "uhrzeit-offen");
            await page.Locator(".uhrwahl button[data-teil='0'][data-wert='7']").ClickAsync();
            await page.Locator(".uhrwahl button[data-teil='1'][data-wert='45']").ClickAsync();
            await Assertions.Expect(time).ToHaveValueAsync("07:45");
            await Assertions.Expect(page.Locator(".uhrwahl")).ToHaveCountAsync(0);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/kalender", "#inhalt .tag a[href^='/kalender/']")]
    [InlineData("/kalender?ansicht=woche", null)]
    [InlineData("/kalender/neu", null)]
    [InlineData("/besprechungen", Rows)]
    [InlineData("/praesentationen", Rows)]
    public async Task A_phone_never_scrolls_sideways(string path, string? record)
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            var name = path.Trim('/').Replace('/', '-').Replace("?ansicht=", "-", StringComparison.Ordinal);
            await RecordLinks.OpenAsync(page, path);
            await NarrowAsync(page);
            await KeepAsync(page, $"handy-{name}");
            if (record is null)
            {
                return;
            }

            var href = await page.Locator(record).First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, href!);
            await NarrowAsync(page);
            await KeepAsync(page, $"handy-{name}-akte");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_phone_lists_the_days_from_today()
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, "/kalender");
            await Assertions.Expect(page.Locator("#inhalt .tag.heute")).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#inhalt .tag.leer-tag:not(.heute)").First).ToBeHiddenAsync();
            var shown = await page.Locator("#inhalt .tag.vorbei").EvaluateAllAsync<int>("all => all.filter(d => d.offsetHeight > 0).length");
            Assert.Equal(0, shown);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task SectionsAsync(IPage page, string path, string picture, (string Tab, string Question)[] sections)
    {
        foreach (var (tab, question) in sections)
        {
            await RecordLinks.OpenAsync(page, $"{path}?tab={tab}");
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync(question, Holds);
            await KeepAsync(page, $"{picture}-{tab}");
        }
    }

    private static Task LoadedAsync(IPage page)
        => Assertions.Expect(page.Locator("#inhalt [data-geladen='true']")).ToHaveCountAsync(1, Counted);

    // headings may focus
    private static async Task UnfocusedAsync(IPage page)
        => Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement?.closest('#inhalt :is(input, textarea, select, button, a, [contenteditable])')"), "Die Seite nimmt sich den Fokus.");

    private static Task StillAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollHeight <= window.innerHeight", null,
            new PageWaitForFunctionOptions { Timeout = 15_000 });

    private static Task NarrowAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null,
            new PageWaitForFunctionOptions { Timeout = 15_000 });

    private static Task FitsAsync(IPage page, string selector)
        => page.WaitForFunctionAsync(
            "([selector, limit]) => { const e = document.querySelector(selector); return !!e && e.getBoundingClientRect().bottom + window.scrollY <= limit; }",
            new object[] { selector, FirstScreen }, new PageWaitForFunctionOptions { Timeout = 15_000 });

    private static async Task KeepAsync(IPage page, string name)
    {
        // particles gather first
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "dienst");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
