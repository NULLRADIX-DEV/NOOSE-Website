using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Bookcase, book, handbook and legal texts on the demo data.</summary>
[Collection(E2ECollection.Name)]
public sealed class BookPagesTests(E2EFixture fixture)
{
    private const string Book = "StPO";
    private const string Long = "§ 136";
    private const string Shelf = "#inhalt ul.regal a[data-buch]";
    private const string Pages = "#inhalt [data-stand]";
    private const string Words = "#inhalt .buchleiste #q";

    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToContainTextOptions Told = new() { Timeout = 15_000 };
    private static readonly PageWaitForFunctionOptions Soon = new() { Timeout = 15_000 };

    private const string InWindow = """
        () => {
          const w = document.querySelector('.buch .fenster').getBoundingClientRect(), seen = [];
          const nodes = document.createTreeWalker(document.querySelector('.buch .fluss'), NodeFilter.SHOW_TEXT);
          let n = 0;
          for (let t = nodes.nextNode(); t; t = nodes.nextNode())
            for (const m of t.data.matchAll(/\S+/g)) {
              const r = document.createRange();
              r.setStart(t, m.index);
              r.setEnd(t, m.index + m[0].length);
              const b = r.getBoundingClientRect(), x = (b.left + b.right) / 2, y = (b.top + b.bottom) / 2;
              if (b.width <= 0) continue;
              if (x > w.left && x < w.right && y > w.top - 1 && y < w.bottom + 1) seen.push(n);
              n++;
            }
          return [n, ...seen];
        }
        """;

    private Task<IPage> NewAsync(bool phone) => phone ? fixture.NewPhonePageAsync(390, 844) : fixture.NewPageAsync(1440, 900);

    /// <summary>Opens a book and waits until the browser has cut it into pages.</summary>
    private static async Task OpenAsync(IPage page, string address)
    {
        await RecordLinks.OpenAsync(page, address);
        await Assertions.Expect(page.Locator(Pages)).ToContainTextAsync("Seite", Told);
        await page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
    }

    private static string Query(string url) => Uri.UnescapeDataString(new Uri(url).Query);

    private static string Path(string url) => Uri.UnescapeDataString(new Uri(url).AbsolutePath);

    private static async Task FitsAsync(IPage page)
        => Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), $"{page.Url} is wider than the screen");

    private static async Task PictureAsync(IPage page, string name)
    {
        await page.WaitForTimeoutAsync(600);
        var folder = System.IO.Path.Combine(E2EFixture.ArtifactsDirectory, "buch");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = System.IO.Path.Combine(folder, $"{name}.png") });
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_shelf_names_every_book_and_a_click_opens_it(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/gesetze");
            var book = page.Locator($"{Shelf}[data-buch='{Book}']");
            await Assertions.Expect(book).ToBeVisibleAsync(Seen);
            await FitsAsync(page);
            await PictureAsync(page, phone ? "regal-handy" : "regal");

            await book.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await RecordLinks.AddressAsync(page, u => Path(u) == $"/gesetze/buch/{Book}");
            await Assertions.Expect(page.Locator(Pages)).ToContainTextAsync("Seite", Told);
            await FitsAsync(page);
            await PictureAsync(page, phone ? "buch-handy" : "buch");

            await page.Keyboard.PressAsync("Escape");
            await RecordLinks.AddressAsync(page, u => Path(u) == "/gesetze");
            await Assertions.Expect(book).ToBeVisibleAsync(Seen);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Every_book_can_be_clicked_everywhere_and_the_case_stands_still()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await RecordLinks.OpenAsync(page, "/gesetze");
            await Assertions.Expect(page.Locator($"#inhalt ul.regal[data-da] a[data-buch='{Book}']")).ToBeVisibleAsync(Seen);
            await page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
            Assert.Empty(await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('.regal a')].filter(a => {
                  const r = a.getBoundingClientRect();
                  return [0.1, 0.5, 0.9].some(x => [0.1, 0.5, 0.9].some(y => document.elementFromPoint(r.left + r.width * x, r.top + r.height * y) !== a));
                }).map(a => a.dataset.buch)
                """));

            await page.EvaluateAsync("""
                () => {
                  const [regal, satz] = [document.querySelector('.regal'), document.querySelector('.regalfuss > p')];
                  window.spur = [];
                  const look = () => {
                    const r = regal.getBoundingClientRect(), now = [r.top, r.height, getComputedStyle(satz).display].join(' ');
                    if (window.spur.at(-1) !== now) window.spur.push(now);
                    requestAnimationFrame(look);
                  };
                  look();
                }
                """);
            var links = await page.Locator(Shelf).AllAsync();
            foreach (var link in links.Take(6))
            {
                var at = (await link.BoundingBoxAsync())!;
                await page.Mouse.MoveAsync(at.X + at.Width / 2, at.Y + at.Height / 2, new MouseMoveOptions { Steps = 6 });
                await page.WaitForTimeoutAsync(80);
            }

            var seen = await page.EvaluateAsync<string[]>("() => window.spur");
            Assert.Equal(2, seen.Length);
            Assert.EndsWith("block", seen[0], StringComparison.Ordinal);
            Assert.Equal(seen[0].Replace("block", "none", StringComparison.Ordinal), seen[1]);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_contents_come_when_the_book_lies_open()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.NoPreference });
            await RecordLinks.OpenAsync(page, "/gesetze");
            var book = page.Locator($"#inhalt ul.regal[data-da] a[data-buch='{Book}']");
            await Assertions.Expect(book).ToBeVisibleAsync(Seen);
            await page.EvaluateAsync("""
                () => {
                  document.querySelector('.hinweise')?.style.setProperty('display', 'none');
                  window.early = 0;
                  const look = () => {
                    const side = document.querySelector('#register');
                    if (document.querySelector('.buch[data-flug]') && side.checkVisibility({ visibilityProperty: true })) window.early++;
                    requestAnimationFrame(look);
                  };
                  look();
                }
                """);
            await book.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });

            await Assertions.Expect(page.Locator("#register a[data-abschnitt='']")).ToBeVisibleAsync(Seen);
            Assert.Equal(0, await page.EvaluateAsync<int>("() => window.early"));

            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("#register a[data-abschnitt='']")).ToBeVisibleAsync(Seen);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Spines_grow_a_little_with_their_paragraphs()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await RecordLinks.OpenAsync(page, "/gesetze");
            var shares = await page.EvaluateAsync<double[]>("""
                async () => {
                  const { thickness } = await import('/nr/regal-form.js');
                  return [...thickness([1, 30, 400]), ...thickness([20, 20]), ...thickness([20, 24])];
                }
                """);
            Assert.True(shares[0] < shares[1] && shares[1] < shares[2], string.Join(' ', shares));
            Assert.All(shares, share => Assert.InRange(share, 0.17, 0.41));
            Assert.Equal(shares[3], shares[4]);
            Assert.InRange(shares[6] - shares[5], 0.001, 0.05);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_missing_book_does_not_keep_the_way_back_waiting()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.NoPreference });
            await RecordLinks.OpenAsync(page, "/gesetze");
            var book = page.Locator($"#inhalt ul.regal[data-da] a[data-buch='{Book}']");
            await Assertions.Expect(book).ToBeVisibleAsync(Seen);
            await page.EvaluateAsync("() => document.querySelector('.hinweise')?.style.setProperty('display', 'none')");
            await book.EvaluateAsync("a => a.setAttribute('href', '/gesetze/buch/Keins')");

            await book.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            var back = page.Locator("#inhalt .kapitel a.knopf");
            await Assertions.Expect(back).ToHaveTextAsync("Zum Regal", Said);
            await back.ClickAsync(new LocatorClickOptions { Timeout = 2_000 });

            await RecordLinks.AddressAsync(page, u => Path(u) == "/gesetze", 2_000);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task No_line_moves_up_or_down_while_a_page_turns()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.NoPreference });
            await OpenAsync(page, $"/gesetze/buch/{Book}");
            await page.WaitForFunctionAsync("() => document.querySelector('.buch').matches('[data-da]:not([data-flug])')", null, Soon);
            await page.Keyboard.PressAsync("ArrowRight");
            await page.WaitForFunctionAsync("() => document.querySelector('.zahl-l').textContent === '3' && !document.querySelector('.umblatt')", null, Soon);
            var moved = await page.EvaluateAsync<string[]>("""
                () => {
                  const tops = root => {
                    const own = root.getBoundingClientRect(), nodes = document.createTreeWalker(root, NodeFilter.SHOW_TEXT), list = [];
                    for (let t = nodes.nextNode(); t; t = nodes.nextNode()) {
                      const r = document.createRange();
                      r.selectNodeContents(t);
                      for (const b of r.getClientRects()) if (b.width > 2 && b.left > own.left - 2 && b.left < own.left + own.width - 2) list.push([t.data.trim(), Math.round(b.top)].join('@'));
                    }
                    return list;
                  };
                  const lies = new Set(tops(document.querySelector('.buch .fenster')));
                  document.querySelector('[data-blatt="vor"]').click();
                  const copy = tops(document.querySelector('.umblatt .bleibt .fenster'));
                  return copy.length ? copy.filter(line => !lies.has(line)) : ['no copy'];
                }
                """);
            Assert.Empty(moved);
            await PictureAsync(page, "buch-pfeile");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_leap_turns_several_leaves_and_a_click_beside_the_book_puts_it_back()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.NoPreference });
            await OpenAsync(page, $"/gesetze/buch/{Book}");
            await page.WaitForFunctionAsync("() => document.querySelector('.buch').matches('[data-da]:not([data-flug])')", null, Soon);
            var leaves = await page.EvaluateAsync<int>("""
                () => {
                  document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'End', bubbles: true, cancelable: true }));
                  return document.querySelectorAll('.umblatt .blatt').length;
                }
                """);
            Assert.True(leaves > 1, $"{leaves} leaves for a leap to the end");
            await page.WaitForFunctionAsync("() => !document.querySelector('.umblatt')", null, Soon);

            var book = (await page.Locator("#inhalt .buch").BoundingBoxAsync())!;
            await page.Mouse.ClickAsync(book.X + book.Width / 4, book.Y + book.Height / 2);
            await page.WaitForTimeoutAsync(300);
            Assert.StartsWith("/gesetze/buch/", Path(page.Url), StringComparison.Ordinal);

            await page.Mouse.ClickAsync(120, book.Y + book.Height - 40);
            await RecordLinks.AddressAsync(page, u => Path(u) == "/gesetze");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(1440, 900)]
    [InlineData(1024, 768)]
    [InlineData(390, 844)]
    public async Task Leafing_shows_every_word_once_and_in_order(int width, int height)
    {
        var page = await fixture.NewPageAsync(width, height);
        try
        {
            await OpenAsync(page, $"/gesetze/buch/{Book}");
            var read = new List<int>();
            var all = 0;
            var last = string.Empty;
            for (var i = 0; i < 100; i++)
            {
                var stand = await page.Locator(Pages).TextContentAsync() ?? string.Empty;
                if (stand == last)
                {
                    break;
                }
                last = stand;
                var words = await page.EvaluateAsync<int[]>(InWindow);
                all = words[0];
                read.AddRange(words[1..]);
                await page.Keyboard.PressAsync("ArrowRight");
                await page.WaitForTimeoutAsync(150);
            }

            Assert.True(all > 200, $"only {all} words in the book");
            Assert.Equal(Enumerable.Range(0, all), read);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_address_follows_the_page_and_opens_it_again()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await OpenAsync(page, $"/gesetze/buch/{Book}");
            var link = page.Locator(".verzeichnis a").Filter(new LocatorFilterOptions { HasText = Long });
            var id = await link.GetAttributeAsync("data-ziel");
            await link.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await RecordLinks.AddressAsync(page, u => Query(u).Contains($"p={id}", StringComparison.Ordinal));
            await PictureAsync(page, "buch-paragraf");
            var shared = page.Url;
            var stand = await page.Locator(Pages).TextContentAsync();

            await page.GoBackAsync();
            await RecordLinks.AddressAsync(page, u => !Query(u).Contains("p=", StringComparison.Ordinal));
            await OpenAsync(page, shared);
            await Assertions.Expect(page.Locator(Pages)).ToHaveTextAsync(stand!, Said);
            await OpenAsync(page, $"/gesetze/{id}");
            await Assertions.Expect(page.Locator(Pages)).ToHaveTextAsync(stand!, Said);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_search_leads_from_the_shelf_to_the_marked_words(bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await RecordLinks.OpenAsync(page, "/gesetze");
            await page.Locator("#inhalt .regalkopf #q").FillAsync("Dolmetscher");
            var hit = page.Locator(".regalfunde a").First;
            await Assertions.Expect(hit).ToContainTextAsync(Long, Told);
            await hit.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });

            await RecordLinks.AddressAsync(page, u => Query(u).Contains("q=Dolmetscher", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator(Words)).ToHaveValueAsync("Dolmetscher", new LocatorAssertionsToHaveValueOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("[data-funde]")).ToContainTextAsync("1", Told);
            await page.WaitForFunctionAsync("() => [...CSS.highlights.values()].some(h => h.size > 0)", null, Soon);
            await FitsAsync(page);
            await PictureAsync(page, phone ? "buch-suche-handy" : "buch-suche");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task With_motion_a_leaf_turns_and_the_picture_comes_to_rest()
    {
        var page = await NewAsync(phone: false);
        try
        {
            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.NoPreference });
            await OpenAsync(page, $"/gesetze/buch/{Book}");
            var before = await page.Locator(Pages).TextContentAsync();
            await page.Keyboard.PressAsync("ArrowRight");
            await page.WaitForFunctionAsync("t => document.querySelector('[data-stand]').textContent !== t", before, Soon);
            await page.WaitForFunctionAsync("() => document.querySelector('.buch .blaetter').childElementCount === 0", null, Soon);
            await PictureAsync(page, "buch-geblaettert");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(1440, 900)]
    [InlineData(1024, 768)]
    public async Task The_handbook_keeps_its_list_beside_every_page(int width, int height)
    {
        var page = await fixture.NewPageAsync(width, height);
        try
        {
            await RecordLinks.OpenAsync(page, "/handbuch");
            var list = page.Locator("#register .handbuch-liste");
            await Assertions.Expect(list).ToBeVisibleAsync(Seen);
            await PictureAsync(page, $"handbuch-{width}");

            await list.Locator("summary").First.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            var article = list.Locator("details[open] a").First;
            var title = (await article.TextContentAsync())!.Trim();
            await article.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await RecordLinks.AddressAsync(page, u => Path(u).StartsWith("/handbuch/", StringComparison.Ordinal));

            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(title, Said);
            await Assertions.Expect(list.Locator("[aria-current='page']")).ToHaveTextAsync(title, Said);
            await Assertions.Expect(list).ToBeVisibleAsync(Seen);
            await FitsAsync(page);
            await PictureAsync(page, $"handbuch-artikel-{width}");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/datenschutz", false)]
    [InlineData("/datenschutz", true)]
    [InlineData("/nutzungsbedingungen", false)]
    public async Task The_legal_texts_open_without_the_app_and_lead_to_their_sections(string address, bool phone)
    {
        var page = await NewAsync(phone);
        try
        {
            await page.GotoAsync(address, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 60_000 });
            await Assertions.Expect(page.Locator(".rechtstext h1")).ToBeVisibleAsync(Seen);
            Assert.Equal(0, await page.Locator("#nav, #register").CountAsync());
            await FitsAsync(page);
            await PictureAsync(page, $"recht-{address.Trim('/')}{(phone ? "-handy" : string.Empty)}");

            if (phone)
            {
                await page.Locator(".rechtstext summary").ClickAsync();
            }
            var section = page.Locator(".rechtstext aside a").Nth(8);
            var target = new Uri(new Uri(page.Url), await section.GetAttributeAsync("href")).Fragment;
            await section.ClickAsync(new LocatorClickOptions { Timeout = 15_000 });
            await RecordLinks.AddressAsync(page, u => Path(u) == address && new Uri(u).Fragment == target);
            await Assertions.Expect(page.Locator(target)).ToBeInViewportAsync(new LocatorAssertionsToBeInViewportOptions { Timeout = 15_000 });

            await page.Locator("#kopf .marke").ClickAsync();
            await RecordLinks.AddressAsync(page, u => Path(u) != address);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
