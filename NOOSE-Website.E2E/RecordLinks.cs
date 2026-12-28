using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Opening a route and finding the first record a list leads to, shared by the browser tests.</summary>
public static class RecordLinks
{
    /// <summary>The page of the shell the tests empty and fill with their own elements.</summary>
    public const string PlainPage = "/leitung";

    // the stage counts chapters and scenes, seen or not
    private const string EmptyScript = """
        () => {
          const main = document.getElementById('inhalt');
          for (const box of main.querySelectorAll('.kapitel')) box.classList.remove('kapitel');
          for (const drawn of main.querySelectorAll('[data-szene]')) drawn.removeAttribute('data-szene');
          for (const part of main.children) part.style.display = 'none';
        }
        """;

    /// <summary>Opens a route and waits until the page has settled (network idle plus 1.5 s for the circuit).</summary>
    public static async Task OpenAsync(IPage page, string route)
    {
        await page.GotoAsync(route, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 60_000 });
        await page.WaitForTimeoutAsync(1500);
    }

    /// <summary>Opens a live page of the shell and takes its own content away; every rebuilt page has scenes and lists of its own.</summary>
    public static async Task OpenEmptyAsync(IPage page)
    {
        await OpenAsync(page, PlainPage);
        await page.EvaluateAsync(EmptyScript);
    }

    /// <summary>Waits until the address is the wanted one.</summary>
    /// <remarks>
    /// Not <c>WaitForURLAsync</c>: it compares the address first and listens for changes afterwards, so a replaceState
    /// that lands in between is never seen and the wait runs into its timeout.
    /// </remarks>
    public static async Task AddressAsync(IPage page, Func<string, bool> wanted, int timeout = 15_000)
    {
        var until = Environment.TickCount64 + timeout;
        while (!wanted(page.Url))
        {
            if (Environment.TickCount64 > until)
            {
                throw new TimeoutException($"Die Adresse blieb nach {timeout} ms bei {page.Url}.");
            }
            await page.WaitForTimeoutAsync(50);
        }
    }

    // Clickable things in the page content that are no link or control: table rows and cards/list items with an
    // @onclick (cursor:pointer). Marked with data-e2e-candidate so the test can click them one by one.
    private const string MarkCandidatesScript = """
        () => {
          const root = document.querySelector('#inhalt, .mud-main-content') || document.body;
          const skip = 'a, button, input, select, textarea, label, [role=button], [role=tab], [role=menuitem], .mud-input-control, .mud-chip, nav, header, .mud-table-head, .mud-table-pagination';
          const found = [];
          for (const el of root.querySelectorAll('tbody tr.mud-table-row, [style*="cursor"], .cursor-pointer, .mud-list-item-clickable')) {
            if (el.closest(skip)) continue;
            if (getComputedStyle(el).cursor !== 'pointer' && !el.matches('tbody tr.mud-table-row')) continue;
            const r = el.getBoundingClientRect();
            if (r.width === 0 || r.height === 0) continue;
            if (found.some(f => f.contains(el) || el.contains(f))) continue;
            found.push(el);
            if (found.length >= 6) break;
          }
          found.forEach((el, i) => el.setAttribute('data-e2e-candidate', String(i)));
          return found.length;
        }
        """;

    /// <summary>
    /// First anchor to prefix + one segment; failing that, the first clickable row or card in the content that
    /// navigates there (many lists open a record with @onclick instead of a link).
    /// </summary>
    public static async Task<string?> FindDetailPathAsync(IPage page, string prefix)
    {
        var listUrl = page.Url;
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var hrefs = await page.EvaluateAsync<string[]>(
                // content only, the shell links records too
                "() => [...(document.querySelector('#inhalt') || document).querySelectorAll('a[href]')].map(a => a.pathname)");
            var hit = hrefs.FirstOrDefault(h => RouteCatalog.IsDetailPath(h, prefix));
            if (hit is not null)
                return hit;
            await page.WaitForTimeoutAsync(500);
        }

        var count = await page.EvaluateAsync<int>(MarkCandidatesScript);
        for (var i = 0; i < count; i++)
        {
            if (i > 0)
            {
                // back to a fresh list: the previous click may have opened a dialog or navigated elsewhere
                await OpenAsync(page, listUrl);
                if (await page.EvaluateAsync<int>(MarkCandidatesScript) <= i)
                    return null;
            }
            var before = new Uri(page.Url).AbsolutePath;
            try
            {
                await page.Locator($"[data-e2e-candidate='{i}']").ClickAsync(new LocatorClickOptions { Timeout = 5_000 });
                await AddressAsync(page, u => new Uri(u).AbsolutePath != before, 5_000);
            }
            catch (Exception e) when (e is TimeoutException or PlaywrightException)
            {
                continue;
            }
            var path = new Uri(page.Url).AbsolutePath;
            if (RouteCatalog.IsDetailPath(path, prefix))
                return path;
        }
        return null;
    }
}
