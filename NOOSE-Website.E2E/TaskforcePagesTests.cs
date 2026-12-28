using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt taskforce list, record, chat and editor on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class TaskforcePagesTests(E2EFixture fixture)
{
    private const string Name = "Taskforce Hafen";

    private static readonly OrgPagesWalk Walk = new("/taskforces", Name, "Welche Taskforce?", "Wie heißt die Taskforce?",
        "taskforce",
        [
            ("stammdaten", "Wozu gibt es sie?", "Waffenschmuggel"),
            ("zusatzfelder", "Was gibt es noch dazu?", "dazu"),
            ("agents", "Wer gehört dazu?", "Habicht"),
            ("ermittlungen", "Woran wird ermittelt?", "Überfall auf das Zolllager"),
            ("beziehungen", "Um wen geht es?", "Ricardo Mendez"),
            ("chat", "Was wird besprochen?", "Lagebesprechung"),
            ("quellen", "Worauf stützt sich das?", "Schichtplan Terminal Nord"),
            ("historie", "Was ist der Reihe nach passiert?", "Zeige"),
            ("kommentare", "Was sollten Kollegen wissen?", "Schichten"),
            ("wiedervorlagen", "Was steht noch an?", "Zwischenstand"),
            ("ki-kurzbrief", "Die Taskforce in einer Minute", "FIBI"),
        ])
    {
        Siblings = null,
        Topics = ["Zuletzt passiert", "Zu tun", "Ermittlungen", "Beziehungen", "Agenten", "Eckdaten"],
        FirstFact = "Status",
        Groups = ["Akte", "Struktur", "Kommunikation", "Anhänge", "Verlauf"],
        Folder = "vorgang",
        Urgent = "Zwischenstand",
    };

    [E2EFact]
    public Task The_list_keeps_the_order() => Walk.ListAsync(fixture);

    [E2EFact]
    public Task The_record_leads_through_its_overview_and_sections() => Walk.RecordAsync(fixture);

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_editor_pages_ask_their_question(bool phone) => Walk.EditorAsync(fixture, phone);

    [E2EFact]
    public Task A_phone_never_scrolls_sideways() => Walk.PhoneAsync(fixture);

    [E2ETheory]
    [InlineData(1440, 500)]
    [InlineData(375, 560)]
    public async Task The_chat_opens_at_its_newest_message(int width, int height)
    {
        var page = width < 600 ? await fixture.NewPhonePageAsync(width, height) : await fixture.NewPageAsync(width, height);
        try
        {
            await RecordLinks.OpenAsync(page, $"/taskforces?q={Uri.EscapeDataString(Name)}");
            var path = await page.Locator("#inhalt .zeilen a.zeile").First
                .GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            Assert.False(string.IsNullOrEmpty(path), $"{Name}: nicht in den Demo-Daten");

            await RecordLinks.OpenAsync(page, $"{path}?tab=chat");
            var newest = page.Locator("#inhalt .rede").Last;
            await Assertions.Expect(newest).ToContainTextAsync("Observation um drei Tage",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await Assertions.Expect(newest).ToBeInViewportAsync(new LocatorAssertionsToBeInViewportOptions { Timeout = 15_000 });
            await KeepAsync(page, width < 600 ? "taskforce-chat-handy" : "taskforce-chat-niedrig");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_chat_divides_days_and_sides_and_shows_what_a_message_said_before(bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(390, 844) : await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, $"/taskforces?q={Uri.EscapeDataString(Name)}");
            var path = await page.Locator("#inhalt .zeilen a.zeile").First
                .GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, $"{path}?tab=chat");

            await Assertions.Expect(page.Locator("#inhalt .rede.eigen").First).ToContainTextAsync("Der Beschluss liegt", Holds);
            await Assertions.Expect(page.Locator("#inhalt .teiler").Nth(1)).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
            var (own, other) = (await page.Locator("#inhalt .eigen .gesagt").First.BoundingBoxAsync(), await page.Locator("#inhalt .fremd .gesagt").First.BoundingBoxAsync());
            Assert.True(own!.X + own.Width > other!.X + other.Width - 1 && other.X < own.X, "Eigene Nachrichten stehen nicht rechts.");

            // the demo account leads, so it may look at the wording before
            var edited = page.Locator("#inhalt .rede").Filter(new LocatorFilterOptions { HasText = "bearbeitet" });
            await Assertions.Expect(edited).ToHaveCountAsync(1, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
            await edited.ScrollIntoViewIfNeededAsync();
            await KeepAsync(page, phone ? "taskforce-chat-bearbeitet-handy" : "taskforce-chat-bearbeitet");
            var before = page.Locator("#inhalt .rede .menu > div button").Filter(new LocatorFilterOptions { HasText = "Frühere Fassungen" });
            await edited.Locator("summary").ClickAsync();
            await before.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(".mud-dialog .fassungen li")).ToHaveCountAsync(2, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator(".mud-dialog .fassungen li").Last).ToContainTextAsync("HRT steht für den Zugriff bereit.", Holds);
            await KeepAsync(page, phone ? "taskforce-chat-fassungen-handy" : "taskforce-chat-fassungen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static readonly LocatorAssertionsToContainTextOptions Holds = new() { Timeout = 15_000 };

    private static async Task KeepAsync(IPage page, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "vorgang");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
