using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Marks on a photo in the full view; the demo account may try the tools and stores nothing.</summary>
[Collection(E2ECollection.Name)]
public sealed class PersonPhotoMarkTests(E2EFixture fixture)
{
    private const string Marks = "#gross-bild .marken [data-marke]";

    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };

    private async Task<IPage> OpenAsync(bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, "/personen?q=Vinnie%20Moretti");
        var row = page.Locator("#inhalt .zeilen a.zeile").Filter(new LocatorFilterOptions { HasText = "Vinnie Moretti" }).First;
        await RecordLinks.OpenAsync(page, (await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 }))!);
        await Assertions.Expect(page.Locator("#inhalt [data-geladen='true']")).ToHaveCountAsync(1, Counted);
        await ShowAsync(page);
        return page;
    }

    // demo cannot upload
    private static async Task ShowAsync(IPage page)
    {
        await page.EvaluateAsync("""
            () => {
              const photo = document.createElement('button');
              photo.type = 'button';
              photo.id = 'probe';
              photo.textContent = 'Probe';
              photo.setAttribute('data-gross', 'true');
              photo.setAttribute('data-szene', JSON.stringify({ kind: 'vorschau', data: { url: '/FibIcon.png', title: 'Probe', foto: 'PersonPhoto/probe',
                marken: [{ id: 'a', art: 'rechteck', punkte: [0.25, 0.5, 0.75, 0.9], text: 'Unten' }] } }));
              document.querySelector('#kapitel-ueberblick').prepend(photo);
            }
            """);
        await page.Locator("#probe").ClickAsync();
        await Assertions.Expect(page.Locator("#gross")).ToHaveAttributeAsync("open", new Regex(".*"));
        await Assertions.Expect(page.Locator("#marken-an")).ToBeVisibleAsync();
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "akte");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }

    private static Task<double[]> SharesAsync(IPage page) => page.EvaluateAsync<double[]>("""
        () => {
          const photo = document.querySelector('#gross-bild img').getBoundingClientRect();
          const layer = document.querySelector('#gross-bild .marken');
          const [at, box] = [layer.getBoundingClientRect(), layer.querySelector('[data-marke] .fang').getBBox()];
          return [(at.left - photo.left + box.x) / photo.width, (at.top - photo.top + box.y) / photo.height,
            (at.left - photo.left + box.x + box.width) / photo.width, (at.top - photo.top + box.y + box.height) / photo.height];
        }
        """);

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Marks_lie_on_the_same_spot_at_every_size_and_can_be_hidden(bool phone)
    {
        var page = await OpenAsync(phone);
        try
        {
            await Assertions.Expect(page.Locator(Marks)).ToHaveCountAsync(1, Counted);
            var shares = await SharesAsync(page);
            foreach (var (expected, actual) in new[] { 0.25, 0.5, 0.75, 0.9 }.Zip(shares))
            {
                Assert.InRange(actual, expected - 0.02, expected + 0.02);
            }
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth"));
            // grain covers the photo
            var off = await page.EvaluateAsync<double[]>("""
                () => {
                  const [grain, photo] = ['.marken-korn', 'img'].map(name => document.querySelector(`#gross-bild ${name}`).getBoundingClientRect());
                  return [grain.left + grain.width / 2 - photo.left - photo.width / 2, grain.top + grain.height / 2 - photo.top - photo.height / 2, grain.width - photo.width - 28];
                }
                """);
            Assert.All(off, by => Assert.InRange(by, -1, 1));
            Assert.True(await page.EvaluateAsync<int>("async () => (await import('/nr/marken.js')).korn({ art: 'kreis', punkte: [0.1, 0.1, 0.9, 0.9] }, 600, 400, 6, 50).length / 4") > 3000);
            await KeepAsync(page, $"markierung-{(phone ? "handy" : "1440")}");

            await page.Locator("#marken-aus").ClickAsync();

            await Assertions.Expect(page.Locator("#gross-bild .marken")).ToBeHiddenAsync();
            await Assertions.Expect(page.Locator("#gross-bild .marken-korn")).ToBeHiddenAsync();
            await Assertions.Expect(page.Locator("#marken-aus")).ToHaveTextAsync("Markierungen zeigen");
            await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("data-ohne-marken", string.Empty);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_tools_draw_move_take_back_and_store_nothing_in_the_demo()
    {
        var page = await OpenAsync(phone: false);
        try
        {
            await page.Locator("#marken-an").ClickAsync();
            await Assertions.Expect(page.Locator("#marken-werkzeug")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("#marke-sichern")).ToBeHiddenAsync();
            await page.Locator("[data-form='kreis']").ClickAsync();

            var box = (await page.Locator("#gross-bild img").BoundingBoxAsync())!;
            await page.Mouse.MoveAsync(box.X + box.Width * 0.1f, box.Y + box.Height * 0.1f);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(box.X + box.Width * 0.4f, box.Y + box.Height * 0.4f, new MouseMoveOptions { Steps = 5 });
            await page.Mouse.UpAsync();

            await Assertions.Expect(page.Locator(Marks)).ToHaveCountAsync(2);
            await page.Locator("#marke-text").FillAsync("Oben links");
            await Assertions.Expect(page.Locator(Marks).Nth(1)).ToHaveAttributeAsync("aria-label", "Kreis, Oben links, 2 von 2");
            await KeepAsync(page, "markierung-werkzeug");

            var mark = page.Locator(Marks).First;
            await mark.FocusAsync();
            var before = await SharesAsync(page);
            await page.Keyboard.PressAsync("ArrowRight");
            await page.Keyboard.PressAsync("Shift+ArrowUp");
            var after = await SharesAsync(page);
            Assert.InRange(after[0] - before[0], 0.005, 0.015);
            Assert.InRange(after[3] - before[3], -0.015, -0.005);

            await page.Keyboard.PressAsync("Delete");
            await Assertions.Expect(page.Locator(Marks)).ToHaveCountAsync(1);
            await page.Keyboard.PressAsync("Control+z");
            await Assertions.Expect(page.Locator(Marks)).ToHaveCountAsync(2);

            await page.Locator("#marke-abbruch").ClickAsync();
            await Assertions.Expect(page.Locator(Marks)).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator("#marken-werkzeug")).ToBeHiddenAsync();
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_timeline_says_day_and_time()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen?q=Carlos%20Rodriguez");
            var row = page.Locator("#inhalt .zeilen a.zeile").Filter(new LocatorFilterOptions { HasText = "Carlos Rodriguez" }).First;
            await RecordLinks.OpenAsync(page, $"{await row.GetAttributeAsync("href", new LocatorGetAttributeOptions { Timeout = 15_000 })}?tab=historie");

            await Assertions.Expect(page.Locator("#inhalt .eintraege .eintrag .m").First)
                .ToHaveTextAsync(new Regex(@"\d{2}\.\d{2}\.(\d{4})? \d{2}:\d{2}$"), new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
            await KeepAsync(page, "historie-uhrzeit");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
