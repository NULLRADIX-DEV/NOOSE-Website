using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Every sheet the demo account can open, on the desktop and on the phone, with its picture.</summary>
[Collection(E2ECollection.Name)]
public sealed class SheetTests(E2EFixture fixture)
{
    private const string Sheet = ".mud-dialog";
    private const string Heading = ".mud-dialog .nr h2";

    private static readonly LocatorAssertionsToBeVisibleOptions Shown = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };

    private Task<IPage> NewAsync(bool phone)
        => phone ? fixture.NewPhonePageAsync(390, 844) : fixture.NewPageAsync(1440, 900);

    private static LocatorGetByRoleOptions Named(string name) => new() { Name = name, Exact = true };

    // one picture per sheet, then: does it stand inside the window
    private static async Task KeepAsync(IPage page, string name, bool phone)
    {
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "blaetter");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(folder, $"{name}-{(phone ? "handy" : "breit")}.png"),
            Animations = ScreenshotAnimations.Disabled
        });
        var fits = await page.EvaluateAsync<bool>("""
            () => {
              const sheet = document.querySelector('.mud-dialog'), box = sheet.getBoundingClientRect(), words = sheet.querySelector('.nr');
              return box.left >= -1 && box.right <= innerWidth + 1 && words.scrollWidth <= words.clientWidth + 1;
            }
            """);
        Assert.True(fits, $"{name}: wider than the window");
    }

    private static async Task CloseAsync(IPage page, string button)
    {
        await page.Locator(Sheet).GetByRole(AriaRole.Button, Named(button)).ClickAsync();
        await Assertions.Expect(page.Locator(Sheet)).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_menu_settings_show_each_topic(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await page.Locator(".kopf-rechts summary[aria-label^='Profilmenü']").ClickAsync();
            await page.Locator("#ich").GetByRole(AriaRole.Button, Named("Navigation anpassen")).ClickAsync();

            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync("Wie soll dein Menü sein?", Said);
            var tabs = page.Locator($"{Sheet} [role='tab']");
            // the demo account keeps no views
            await Assertions.Expect(tabs).ToHaveTextAsync(new[] { "Menü", "Favoriten", "Startseite", "Lesen" });
            await Assertions.Expect(page.Locator($"{Sheet} .menuezeile").First).ToBeVisibleAsync(Shown);
            await KeepAsync(page, "menue", phone);

            foreach (var (topic, mark, name) in new[]
                     {
                         ("Favorites", "#menue-blatt :is(.lead, .menuezeile)", "menue-favoriten"),
                         ("Start", "#menue-start", "menue-start"),
                         ("Reading", "#menue-blatt > *", "menue-lesen"),
                     })
            {
                await page.Locator($"#menue-{topic}").ClickAsync();
                await Assertions.Expect(page.Locator($"#menue-{topic}")).ToHaveAttributeAsync("aria-selected", "true");
                await Assertions.Expect(page.Locator(mark).First).ToBeVisibleAsync(Shown);
                await KeepAsync(page, name, phone);
            }
            await CloseAsync(page, "Schließen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_shortcut_sheet_lists_the_keys(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            if (phone)
            {
                // no help menu down here
                await page.Keyboard.PressAsync("?");
            }
            else
            {
                await page.Locator(".leiste summary:has-text('Hilfe')").ClickAsync();
                await page.Locator("#hilfe [data-werk='kuerzel']").ClickAsync();
            }

            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync("Welche Taste macht was?", Said);
            await Assertions.Expect(page.Locator($"{Sheet} .kuerzel.zwei dt")).ToHaveCountAsync(12);
            await KeepAsync(page, "kuerzel", phone);
            await CloseAsync(page, "Schließen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_rights_of_the_accused_can_be_read_out(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            if (phone)
            {
                await page.Locator(".leiste [data-werk='menue']").ClickAsync();
                await page.Locator("#baum [data-werk='rechte']").ClickAsync();
            }
            else
            {
                await page.Locator(".leiste [data-werk='rechte']").ClickAsync();
            }

            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync("Rechte des Beschuldigten", Said);
            await Assertions.Expect(page.Locator($"{Sheet} .vorlesen p")).ToHaveCountAsync(9);
            await KeepAsync(page, "rechte", phone);
            await CloseAsync(page, "Schließen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deleting_a_record_asks_for_the_reason(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            var path = await RecordLinks.FindDetailPathAsync(page, "/personen/");
            Assert.True(path is not null, "/personen: no record in the demo data");
            await RecordLinks.OpenAsync(page, path!);
            await page.Locator("#inhalt .taten details.menu > summary").First.ClickAsync();
            await page.Locator("#inhalt .taten details.menu button:has-text('Löschen')").First.ClickAsync();

            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync("Akte löschen?", Said);
            await Assertions.Expect(page.Locator($"{Sheet} #begruendung")).ToBeVisibleAsync(Shown);
            await KeepAsync(page, "grund", phone);
            await CloseAsync(page, "Abbrechen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Leaving_an_unsaved_form_asks(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen/neu");
            await page.Locator("#p-name").FillAsync("Probe");
            await page.Locator("#p-name").PressAsync("Enter");
            await page.Locator("#inhalt .taten a").ClickAsync();

            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync("Ohne Speichern verlassen?", Said);
            await KeepAsync(page, "rueckfrage", phone);
            await CloseAsync(page, "Zurück");
            await Assertions.Expect(page.Locator("#p-name")).ToHaveValueAsync("Probe");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_paragraph_opens_what_belongs_to_it(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/gesetze/buch/StPO");
            var link = page.Locator(".verzeichnis a").Filter(new LocatorFilterOptions { HasText = "§ 136" }).First;
            var id = await link.GetAttributeAsync("data-ziel", new LocatorGetAttributeOptions { Timeout = 15_000 });
            await RecordLinks.OpenAsync(page, $"/gesetze/buch/StPO?p={id}");
            await page.Locator($"#inhalt .para[data-p='{id}'] header button").ClickAsync(new LocatorClickOptions { Timeout = 15_000 });

            await Assertions.Expect(page.Locator(Heading)).ToContainTextAsync("§ 136");
            await Assertions.Expect(page.Locator($"{Sheet} a[href$='/druck']")).ToBeVisibleAsync(Shown);
            await KeepAsync(page, "paragraf", phone);
            await CloseAsync(page, "Schließen");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
