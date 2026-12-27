using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The rebuilt editor and merge page on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class PersonEditorTests(E2EFixture fixture)
{
    private const string Heading = "#inhalt h1.anker.mittel";

    private static readonly LocatorAssertionsToHaveTextOptions Shown = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    private Task<IPage> NewAsync(bool phone)
        => phone ? fixture.NewPhonePageAsync(375, 812) : fixture.NewPageAsync(1440, 900);

    private static async Task<string> FindAsync(IPage page, string name)
    {
        await RecordLinks.OpenAsync(page, $"/personen?q={Uri.EscapeDataString(name)}");
        var row = page.Locator("#inhalt .zeilen a.zeile").Filter(new LocatorFilterOptions { HasText = name }).First;
        var path = await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 });
        Assert.False(string.IsNullOrEmpty(path), $"{name}: keine Akte in den Demo-Daten");
        return path!;
    }

    // pictures for the comparison with the mockup
    private static async Task KeepAsync(IPage page, string name)
    {
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "akte");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }

    private static Task FitsAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= 375", null, Wait);

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_new_person_opens_with_its_question(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen/neu");

            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync("Wie heißt die Person?", Shown);
            await Assertions.Expect(page.Locator("#inhalt h2.klein")).ToContainTextAsync(new[] { "Steckbrief", "Gefahr", "Umfeld" });
            await Assertions.Expect(page.Locator("#inhalt .taten a")).ToHaveAttributeAsync("href", "/personen");
            if (phone)
            {
                await FitsAsync(page);
            }
            await page.WaitForTimeoutAsync(1500);
            await KeepAsync(page, phone ? "handy-person-neu" : "person-neu");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_missing_name_is_said_at_its_field_and_leaving_asks()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen/neu");
            await Assertions.Expect(page.Locator(Heading)).ToHaveCountAsync(1, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });

            await page.Locator("#inhalt .taten .knopf").ClickAsync();

            await Assertions.Expect(page.Locator("#inhalt [role='alert']")).ToHaveTextAsync("Ohne Namen geht es nicht.", Shown);
            await Assertions.Expect(page.Locator("#p-name")).ToBeFocusedAsync();

            await page.Locator("#p-name").FillAsync("Probe");
            await page.Locator("#p-name").PressAsync("Enter");
            await Assertions.Expect(page.Locator("#p-name")).ToHaveValueAsync("Probe");

            await page.Locator("#inhalt .taten a").ClickAsync();
            await Assertions.Expect(page.Locator(".mud-dialog")).ToContainTextAsync("Ohne Speichern verlassen?");
            await page.Locator(".mud-dialog").GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Zurück" }).ClickAsync();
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
    public async Task An_existing_person_opens_with_its_question_and_no_save(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            var path = await FindAsync(page, "Vinnie Moretti");
            await RecordLinks.OpenAsync(page, $"{path}/bearbeiten");

            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync("Was stimmt bei Vinnie nicht mehr?", Shown);
            await Assertions.Expect(page.Locator("#p-name")).ToHaveValueAsync("Vinnie Moretti");
            await Assertions.Expect(page.Locator("#register a[aria-current='page']")).ToContainTextAsync("Bearbeiten");
            await Assertions.Expect(page.Locator("#inhalt .taten .knopf")).ToHaveCountAsync(0);
            if (phone)
            {
                await FitsAsync(page);
            }
            await page.WaitForTimeoutAsync(1500);
            await KeepAsync(page, phone ? "handy-person-bearbeiten" : "person-bearbeiten");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Merging_is_refused_and_not_linked_for_the_reader(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            await Assertions.Expect(page.Locator("#inhalt .zeilen a.zeile").First).ToBeAttachedAsync(
                new LocatorAssertionsToBeAttachedOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("a[href='/personen/zusammenfuehren']")).ToHaveCountAsync(0);

            await RecordLinks.OpenAsync(page, "/personen/zusammenfuehren");

            // opened by its address, a forbidden page answers like an unknown one
            await Assertions.Expect(page.Locator("#inhalt")).ToContainTextAsync("Seite nicht gefunden",
                new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#m-von")).ToHaveCountAsync(0);
            if (phone)
            {
                await FitsAsync(page);
            }
            await KeepAsync(page, phone ? "handy-zusammenfuehren" : "zusammenfuehren");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
