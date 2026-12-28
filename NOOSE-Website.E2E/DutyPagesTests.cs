using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The shift, the task board, the notice board and the activity archive on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class DutyPagesTests(E2EFixture fixture)
{
    private const string Rows = "#inhalt .zeilen a.zeile";

    // top edge of the tool bar at 900 px
    private const int FirstScreen = 848;

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };

    [E2EFact]
    public async Task The_shift_names_the_next_thing_and_fits_one_screen()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await ShiftAsync(page);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Demo", Said);
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("überfällig", Holds);
            await Assertions.Expect(page.Locator("#inhalt .naechstes .was")).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#inhalt .naechstes a.knopf")).ToHaveCountAsync(1, Counted);
            await FitsAsync(page, "#inhalt .schicht .kapitel > .taten");
            await StillAsync(page);
            await UnfocusedAsync(page);
            await KeepAsync(page, "schicht");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_topics_of_the_shift_switch_in_place()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await ShiftAsync(page);
            var tabs = page.Locator("#inhalt .sichten [role=tab]");
            await Assertions.Expect(tabs).ToHaveCountAsync(6, Counted);
            string[] keys = ["dran", "heute", "neu", "bestaetigen", "akten", "haus"];
            for (var i = 0; i < keys.Length; i++)
            {
                await tabs.Nth(i).ClickAsync();
                await Assertions.Expect(page.Locator("#inhalt [aria-selected=true]")).ToHaveIdAsync($"sicht-{keys[i]}");
                await Assertions.Expect(page.Locator("#sicht").Locator(".eintrag, .lead").First).ToBeVisibleAsync(Seen);
                await FitsAsync(page, "#inhalt .schicht .kapitel > .taten");
                await KeepAsync(page, $"schicht-{keys[i]}");
            }

            // the way back opens the same topic
            await RecordLinks.OpenAsync(page, "/meine-schicht?thema=bestaetigen");
            await Assertions.Expect(page.Locator("#inhalt [aria-selected=true]")).ToHaveIdAsync("sicht-bestaetigen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_column_heads_of_the_board_are_readable()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/aufgaben");
            var heads = page.Locator("#inhalt .brett h2");
            await Assertions.Expect(heads).ToHaveCountAsync(4, Counted);
            await Assertions.Expect(heads.First).ToContainTextAsync("Offen", Holds);
            var looks = await heads.EvaluateAllAsync<string[]>(
                "all => all.map(h => { const s = getComputedStyle(h); return `${s.color}|${s.fontSize}|${s.backgroundColor}`; })");
            // white on the ground
            Assert.All(looks, l => Assert.Equal("rgb(250, 250, 251)|18px|rgba(0, 0, 0, 0)", l));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_board_fits_the_window_and_filters_from_the_side()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/aufgaben");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was ist zu tun?", Said);
            await Assertions.Expect(page.Locator("#inhalt .brett li").First).ToBeVisibleAsync(Seen);
            await StillAsync(page);
            await UnfocusedAsync(page);
            await KeepAsync(page, "aufgaben");

            await page.Locator("#register .wahl button").Filter(new LocatorFilterOptions { HasText = "Nur meine" }).ClickAsync();
            await page.WaitForURLAsync(u => u.Contains("meine=1", StringComparison.Ordinal), new PageWaitForURLOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#register .wahl button[aria-pressed=true]").First).ToContainTextAsync("Nur meine", Holds);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_task_leads_from_its_overview_through_its_sections()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/aufgaben?meine=1");
            var path = await page.Locator("#inhalt .brett li a.t").First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, path!);
            await LoadedAsync(page);
            await Assertions.Expect(page.Locator("#inhalt .sichten [role=tab]")).ToHaveTextAsync(
                new System.Text.RegularExpressions.Regex[] { new("Zuletzt passiert"), new("Zu tun"), new("Agenten"), new("Inhalt"), new("Eckdaten") });
            await FitsAsync(page, "#inhalt #kapitel-ueberblick > .taten");
            await StillAsync(page);
            await KeepAsync(page, "aufgabe");

            (string Tab, string Question)[] sections =
            [
                ("stammdaten", "Was genau ist zu tun?"), ("beteiligte", "Wer kümmert sich?"), ("verknuepfungen", "Worum dreht es sich?"),
                ("kommentare", "Was sollten Kollegen wissen?"), ("quellen", "Worauf stützt es sich?"), ("historie", "Was ist der Reihe nach passiert?"),
            ];
            foreach (var (tab, question) in sections)
            {
                await RecordLinks.OpenAsync(page, $"{path}?tab={tab}");
                await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToContainTextAsync(question, Holds);
                await KeepAsync(page, $"aufgabe-{tab}");
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_notice_board_shows_what_waits_first()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/brett");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was gibt es Neues?", Said);
            await Assertions.Expect(page.Locator("#inhalt .zeilen .trenner h2").First).ToHaveTextAsync("Wartet auf deine Bestätigung", Said);
            await UnfocusedAsync(page);
            await KeepAsync(page, "brett");

            var path = await page.Locator(Rows).First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, path!);
            await Assertions.Expect(page.Locator("#inhalt .lesen h1")).ToHaveTextAsync("Neue Fassung der Dienstverordnung", Said);
            await StillAsync(page);
            await KeepAsync(page, "aushang");

            await RecordLinks.OpenAsync(page, $"{path}?tab=bestaetigungen");
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync("Wer hat es gelesen?", Said);
            await Assertions.Expect(page.Locator("#inhalt .eintrag").First).ToContainTextAsync("Offen", Holds);
            await KeepAsync(page, "aushang-bestaetigungen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_archive_lists_reports_and_one_fits_the_screen()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/aktivitaeten");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was war im Dienst los?", Said);
            await Assertions.Expect(page.Locator(Rows).First).ToBeVisibleAsync(Seen);
            await UnfocusedAsync(page);
            await KeepAsync(page, "aktivitaeten");

            var path = await page.Locator(Rows).First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, path!);
            await LoadedAsync(page);
            await Assertions.Expect(page.Locator("#inhalt .sichten [role=tab]")).ToHaveCountAsync(3, Counted);
            await FitsAsync(page, "#inhalt #kapitel-ueberblick > .taten");
            await StillAsync(page);
            await KeepAsync(page, "aktivitaet");

            await RecordLinks.OpenAsync(page, $"{path}?tab=bericht");
            await Assertions.Expect(page.Locator("#inhalt .lesen h1")).ToBeVisibleAsync(Seen);
            await KeepAsync(page, "aktivitaet-bericht");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/aufgaben/neu", "Was ist zu tun?", "#a-titel", "aufgabe-neu")]
    [InlineData("/brett/neu", "Was sollen alle wissen?", "#b-titel", "aushang-neu")]
    public async Task An_editor_asks_a_question_and_takes_no_focus(string path, string question, string first, string picture)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, path);
            await Assertions.Expect(page.Locator("#inhalt h1.mittel")).ToHaveTextAsync(question, Said);
            await Assertions.Expect(page.Locator(first)).Not.ToBeFocusedAsync();
            await KeepAsync(page, picture);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/meine-schicht", null)]
    [InlineData("/aufgaben", "#inhalt .brett li a.t")]
    [InlineData("/brett", Rows)]
    [InlineData("/aktivitaeten", Rows)]
    [InlineData("/aufgaben/neu", null)]
    [InlineData("/brett/neu", null)]
    public async Task A_phone_never_scrolls_sideways(string path, string? record)
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, path);
            await NarrowAsync(page);
            await KeepAsync(page, $"handy-{path.Trim('/').Replace('/', '-')}");
            if (record is null)
            {
                return;
            }

            var href = await page.Locator(record).First.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, href!);
            await NarrowAsync(page);
            await KeepAsync(page, $"handy-{path.Trim('/')}-akte");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_phone_shows_one_column_of_the_board()
    {
        var page = await fixture.NewPhonePageAsync(375, 812);
        try
        {
            await RecordLinks.OpenAsync(page, "/aufgaben");
            var columns = page.Locator("#inhalt .brett section");
            await Assertions.Expect(columns.Nth(0)).ToBeVisibleAsync(Seen);
            await Assertions.Expect(columns.Nth(1)).ToBeHiddenAsync();

            await page.Locator("#inhalt .sichten button").Nth(1).ClickAsync();
            await Assertions.Expect(columns.Nth(1)).ToBeVisibleAsync(Seen);
            await Assertions.Expect(columns.Nth(0)).ToBeHiddenAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task ShiftAsync(IPage page)
    {
        await RecordLinks.OpenAsync(page, "/meine-schicht");
        await LoadedAsync(page);
    }

    private static Task LoadedAsync(IPage page)
        => Assertions.Expect(page.Locator("#inhalt [data-geladen='true']")).ToHaveCountAsync(1, Counted);

    // the router gives the heading to screen readers, controls stay alone
    private static async Task UnfocusedAsync(IPage page)
        => Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement?.closest('#inhalt :is(input, textarea, select, button, a, [contenteditable])')"), "Die Seite nimmt sich den Fokus.");

    // the page itself never scrolls
    private static Task StillAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollHeight <= window.innerHeight", null,
            new PageWaitForFunctionOptions { Timeout = 15_000 });

    private static Task NarrowAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null,
            new PageWaitForFunctionOptions { Timeout = 15_000 });

    // nothing of it lies below the first screen
    private static Task FitsAsync(IPage page, string selector)
        => page.WaitForFunctionAsync(
            "([selector, limit]) => { const e = document.querySelector(selector); return !!e && e.getBoundingClientRect().bottom + window.scrollY <= limit; }",
            new object[] { selector, FirstScreen }, new PageWaitForFunctionOptions { Timeout = 15_000 });

    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "dienst");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
