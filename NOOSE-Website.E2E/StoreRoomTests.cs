using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The evidence store as a room on the demo data; the demo account reads only.</summary>
[Collection(E2ECollection.Name)]
public sealed class StoreRoomTests(E2EFixture fixture)
{
    private const string Shelf = "Waffen";
    private const string Item = "Combat Pistol";
    private const string Heading = "#inhalt .kammerseite h1";
    private const string Shelves = "#inhalt [data-regal]";
    private const string Things = "#inhalt [data-ding]";

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Told = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorClickOptions Patient = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Soon = new() { Timeout = 15_000 };

    private async Task<IPage> RoomAsync(IPage page, string address = "/asservatenkammer")
    {
        await RecordLinks.OpenAsync(page, address);
        await Assertions.Expect(page.Locator(Heading)).ToBeVisibleAsync(Seen);
        await page.Locator("#kammer").WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
        // the notice of the demo mode is no part of the page
        await page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
        return page;
    }

    private static ILocator Named(IPage page, string rows, string name)
        => page.Locator(rows).Filter(new LocatorFilterOptions { HasText = name }).First;

    private static string Query(string url) => Uri.UnescapeDataString(new Uri(url).Query);

    [E2EFact]
    public async Task The_page_opens_in_the_room_and_one_walks_to_a_thing_and_back()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RoomAsync(page);
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync("Was liegt in der Kammer?", Said);
            await Assertions.Expect(Named(page, Shelves, Shelf)).ToBeVisibleAsync(Seen);
            await PictureAsync(page, "raum");

            await Named(page, Shelves, Shelf).HoverAsync();
            await PictureAsync(page, "raum-regal-gezeigt");

            await Named(page, Shelves, Shelf).ClickAsync(Patient);
            await RecordLinks.AddressAsync(page, u => Query(u).Contains($"regal={Shelf}", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Shelf, Said);
            await page.WaitForFunctionAsync("() => document.querySelectorAll('#labels .lab.fach').length > 0", null, Soon);
            await PictureAsync(page, "raum-regal");

            await Named(page, Things, Item).ClickAsync(Patient);
            await RecordLinks.AddressAsync(page, u => Query(u).Contains("gegenstand=", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Item, Said);
            await Assertions.Expect(page.Locator("#inhalt .fakten")).ToContainTextAsync("Zuletzt von", Told);
            await Assertions.Expect(page.Locator("#inhalt .ding .taten")).ToContainTextAsync("Akte öffnen", Told);
            await PictureAsync(page, "raum-gegenstand");

            // step by step back, by key and by the browser
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Shelf, Said);
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync("Was liegt in der Kammer?", Said);
            await page.GoBackAsync();
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Shelf, Said);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_shelves_show_the_things_in_the_shape_of_their_pictures()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        var asked = new List<string>();
        page.Request += (_, request) => { if (request.Url.Contains("/dateien/asservate/", StringComparison.Ordinal)) lock (asked) { asked.Add(new Uri(request.Url).AbsolutePath); } };
        try
        {
            await RoomAsync(page);
            await ShapedAsync(page);
            Assert.True(int.Parse((await page.Locator("#kammer").GetAttributeAsync("data-formen"))!) >= 4);
            await PictureAsync(page, "raum-formen");

            await Named(page, Shelves, Shelf).ClickAsync(Patient);
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Shelf, Said);
            await Named(page, Things, Item).HoverAsync();
            await PictureAsync(page, "raum-formen-regal");
            // one answer for all shelves, no picture of a single thing
            lock (asked) { Assert.Equal(["/dateien/asservate/formen"], asked.Distinct()); }

            await Named(page, Things, Item).ClickAsync(Patient);
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Item, Said);
            await page.WaitForFunctionAsync("() => document.querySelector('img[data-ding-bild]')?.naturalWidth > 0", null, Soon);
            await page.WaitForTimeoutAsync(2500);
            await KeepAsync(page, "raum-formen-hand");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Without_the_shapes_the_room_stands_with_its_symbols()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await page.RouteAsync("**/dateien/asservate/formen", route => route.AbortAsync());
            await RoomAsync(page);
            await Named(page, Shelves, Shelf).ClickAsync(Patient);
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Shelf, Said);
            await PictureAsync(page, "raum-symbole");
            Assert.Null(await page.Locator("#kammer").GetAttributeAsync("data-formen"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_click_beside_the_thing_in_the_hand_goes_back_to_its_shelf()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RoomAsync(page);
            await Named(page, Shelves, Shelf).ClickAsync(Patient);
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Shelf, Said);
            await Named(page, Things, Item).ClickAsync(Patient);
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Item, Said);
            await PictureAsync(page, "raum-gegenstand-daneben");

            var stage = await page.Locator("#buehne").BoundingBoxAsync() ?? throw new InvalidOperationException("keine Bühne");
            // on the thing nothing happens
            await page.Mouse.ClickAsync(stage.X + stage.Width / 2, stage.Y + stage.Height / 2);
            await page.WaitForTimeoutAsync(500);
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Item, Said);

            await page.Mouse.ClickAsync(stage.X + stage.Width * 0.06f, stage.Y + stage.Height * 0.1f);
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Shelf, Said);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_click_in_the_picture_opens_the_shelf_under_the_pointer()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RoomAsync(page);
            await RestAsync(page);

            var name = await FindShelfAsync(page);

            Assert.False(string.IsNullOrEmpty(name), "Im Bild ließ sich kein Regal zeigen.");
            await page.Mouse.DownAsync();
            await page.Mouse.UpAsync();
            await RecordLinks.AddressAsync(page, u => Query(u).Contains($"regal={name}", StringComparison.Ordinal));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_keys_walk_through_shelves_and_things()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RoomAsync(page);
            await Assertions.Expect(page.Locator(Shelves).First).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator(Shelves).First).Not.ToBeFocusedAsync();

            await page.Locator(Shelves).First.FocusAsync();
            await page.Keyboard.PressAsync("ArrowDown");
            var second = page.Locator(Shelves).Nth(1);
            await Assertions.Expect(second).ToBeFocusedAsync();
            var name = await second.Locator(".t").TextContentAsync();
            await page.Keyboard.PressAsync("Enter");

            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(name!, Said);
            await Assertions.Expect(page.Locator(Things).First).ToBeFocusedAsync(new LocatorAssertionsToBeFocusedOptions { Timeout = 15_000 });
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#inhalt .fakten")).ToContainTextAsync("Bestand", Told);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_search_lights_its_hits_and_the_list_keeps_it()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RoomAsync(page);
            await page.Locator("#q").FillAsync("Funk");
            await Assertions.Expect(page.Locator("#inhalt .kern")).ToContainTextAsync("passt dazu", Told);
            await RecordLinks.AddressAsync(page, u => Query(u).Contains("q=Funk", StringComparison.Ordinal));
            await PictureAsync(page, "raum-suche");

            await page.Locator(".netz-griffe button").Filter(new LocatorFilterOptions { HasText = "Als Liste" }).ClickAsync(Patient);
            await RecordLinks.AddressAsync(page, u => Query(u).Contains("ansicht=liste", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt .zeilen a.zeile").First).ToContainTextAsync("Funk", Told);
            await Assertions.Expect(page.Locator("#kammer")).ToHaveCountAsync(0);
            await KeepAsync(page, "raum-als-liste");

            await page.Locator("#inhalt .stand button").Filter(new LocatorFilterOptions { HasText = "Als Raum" }).ClickAsync(Patient);
            await Assertions.Expect(page.Locator(Shelves).First).ToBeVisibleAsync(Seen);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_phone_starts_with_the_list_and_the_room_is_one_tap_away()
    {
        var page = await fixture.NewPhonePageAsync(390, 844);
        try
        {
            await RecordLinks.OpenAsync(page, "/asservatenkammer");
            await Assertions.Expect(page.Locator("#inhalt .zeilen a.zeile").First).ToBeVisibleAsync(Seen);
            await KeepAsync(page, "handy-raum-liste");

            await page.Locator("#inhalt .stand button").Filter(new LocatorFilterOptions { HasText = "Als Raum" }).TapAsync();
            await Assertions.Expect(page.Locator(Shelves).First).ToBeVisibleAsync(Seen);
            await ShapedAsync(page);
            await PictureAsync(page, "handy-raum");
            await NarrowAsync(page);

            await Named(page, Shelves, Shelf).TapAsync();
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Shelf, Said);
            await PictureAsync(page, "handy-raum-regal");

            await Named(page, Things, Item).TapAsync();
            await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Item, Said);
            await PictureAsync(page, "handy-raum-gegenstand");
            await NarrowAsync(page);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Without_a_picture_the_list_takes_over()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await page.AddInitScriptAsync("""
                const real = HTMLCanvasElement.prototype.getContext;
                HTMLCanvasElement.prototype.getContext = function (kind, ...rest) { return kind === 'webgl' ? null : real.call(this, kind, ...rest); };
                """);
            await RecordLinks.OpenAsync(page, "/asservatenkammer");

            await RecordLinks.AddressAsync(page, u => Query(u).Contains("ansicht=liste", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt .zeilen a.zeile").First).ToBeVisibleAsync(Seen);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // walks the pointer over the stage until the picture answers
    private static async Task<string?> FindShelfAsync(IPage page)
    {
        var stage = (await page.Locator("#buehne").BoundingBoxAsync())!;
        for (var y = 0.75f; y > 0.2f; y -= 0.1f)
        {
            for (var x = 0.15f; x < 0.9f; x += 0.08f)
            {
                await page.Mouse.MoveAsync(stage.X + stage.Width * x, stage.Y + stage.Height * y);
                var name = await page.EvaluateAsync<string?>("""
                    () => document.querySelector('#buehne').style.cursor === 'pointer'
                      ? document.querySelector('#inhalt [data-regal].aktiv')?.dataset.regal ?? null : null
                    """);
                if (name is not null)
                {
                    return name;
                }
            }
        }
        return null;
    }

    private static Task NarrowAsync(IPage page)
        => page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= innerWidth", null, Soon);

    private static Task RestAsync(IPage page)
        => page.Locator("#kammer[data-ruht]").WaitForAsync(new LocatorWaitForOptions { Timeout = 20_000 });

    // every shape has its dots
    private static Task ShapedAsync(IPage page)
        => page.Locator("#kammer[data-formen]").WaitForAsync(new LocatorWaitForOptions { Timeout = 20_000 });

    private static async Task PictureAsync(IPage page, string name)
    {
        await page.WaitForTimeoutAsync(600);
        await RestAsync(page);
        await KeepAsync(page, name);
        // a plain ground packs into almost nothing, a room full of dots does not
        var canvas = await page.Locator("#kammer").ScreenshotAsync();
        Assert.True(canvas.Length > 40_000, $"{name}: das Bild blieb leer ({canvas.Length} Bytes)");
    }

    private static async Task KeepAsync(IPage page, string name)
    {
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "feld");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{name}.png") });
    }
}
