using System.Text.Json;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>
/// At 1280 px the branch must render like master: the same routes are screenshotted on both apps (both in demo mode)
/// and compared pixel by pixel. Nondeterministic regions (times, dates, "vor X Minuten", the build version) are
/// masked on both sides instead of raising the tolerance.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed class DesktopBaselineTests(E2EFixture fixture)
{
    private const int Width = 1280;
    private const int Height = 900;

    /// <summary>Share of differing pixels that still counts as equal (0.1 %).</summary>
    private const double Tolerance = 0.001;

    /// <summary>A pixel differs when one colour channel differs by more than this (rounding noise of the rasteriser).</summary>
    private const int ChannelThreshold = 2;

    /// <summary>
    /// Name of a case → how to reach it. A seed (list route, link prefix) is resolved on each app separately, the ids
    /// of the demo records differ between the two databases; <c>Suffix</c> is appended to the record path.
    /// <c>SortBy</c> clicks that grid column header first (on the seed list and on the shot route): the demo records
    /// are inserted in one batch with the same CreatedAt, so lists sorted by date or by a score with ties come back in
    /// database order, which differs between two databases. The case numbers are deterministic.
    /// <c>Masks</c> are extra CSS selectors masked on both sides (regions whose order depends on such ties).
    /// </summary>
    private sealed record Target(string? Route = null, string? SeedList = null, string? SeedPrefix = null, string Suffix = "",
        bool Print = false, string? SortBy = null, string[]? Masks = null);

    private static readonly Dictionary<string, Target> _targets = new(StringComparer.Ordinal)
    {
        // "Letzte Änderungen": entries seeded with the same timestamp come in database order
        ["/dashboard"] = new("/dashboard", Masks: [".mud-timeline"]),
        // the threat score comes from a background job, so whether it has run before the screenshot depends on timing;
        // the Gefährdung column (sixth) is masked. Aliases (third) come in key order, random per database, as on the record.
        ["/personen"] = new("/personen", SortBy: "Aktenzeichen", Masks: ["tbody td:nth-child(3)", "tbody td:nth-child(6)"]),
        // aliases, phones, vehicles, weapons and relations have no order of their own: they come in key order, and
        // the keys are random per database, so the chip rows (ProfileList) and those print cells are masked
        ["/personen/{id}"] = new(SeedList: "/personen", SeedPrefix: "/personen/", SortBy: "Aktenzeichen",
            Masks: [".d-flex.flex-wrap > .d-flex.flex-wrap:has(> .mud-chip-container)"]),
        // the threat score and its trend come from the same background job as on /personen: the sixth column is masked
        ["/fraktionen"] = new("/fraktionen", SortBy: "Aktenzeichen", Masks: ["tbody td:nth-child(6)"]),
        ["/einstellungen"] = new("/einstellungen"),
        ["/aufgaben"] = new("/aufgaben"),
        ["/kasse"] = new("/kasse"),
        ["/"] = new("/"),
        ["/gesucht"] = new("/gesucht"),
        ["/portal"] = new("/portal"),
        // print views with print media emulation (Review Focus 5)
        ["/personen/{id}/druck"] = new(SeedList: "/personen", SeedPrefix: "/personen/", Suffix: "/druck", Print: true,
            SortBy: "Aktenzeichen",
            Masks: ["section:has(> h2:has-text('Steckbrief')) td", "section:has(> h2:has-text('Beziehungen')) tbody td"]),
        // awards in rail
        ["/urkunden/ehrung/{id}"] = new(SeedList: "/profil?tab=leistung", SeedPrefix: "/urkunden/ehrung/", Print: true),
    };

    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>();
        foreach (var name in _targets.Keys)
            data.Add(name);
        return data;
    }

    [E2EBaselineTheory]
    [MemberData(nameof(Cases))]
    public async Task Desktop_matches_master(string name)
    {
        Skip.If(RedesignedSinceMaster.TryGetValue(name, out var redesign), $"{name}: {redesign}");
        var target = _targets[name];
        // one instant for both browsers, so client-side clocks render the same
        var now = DateTime.UtcNow;
        var master = await ShootAsync(E2EFixture.BaselineUrl!, target, now);
        var branch = await ShootAsync(E2EFixture.BaseUrl!, target, now);
        Skip.If(master.Path is null || branch.Path is null,
            $"{name}: no record found ({target.SeedList} → {target.SeedPrefix}…, master: {master.Path ?? "none"}, branch: {branch.Path ?? "none"})");

        var result = await CompareAsync(master.Png!, branch.Png!);
        var share = result.Total == 0 ? 0 : (double)result.Different / result.Total;
        var equal = result.SameSize && share <= Tolerance;
        if (!equal)
            await SaveAsync(name, master.Png!, branch.Png!, result.DiffPng);

        Assert.True(result.SameSize,
            $"{name}: size differs – master {result.MasterWidth}×{result.MasterHeight}, branch {result.BranchWidth}×{result.BranchHeight} ({branch.Path})");
        Assert.True(share <= Tolerance,
            $"{name}: {result.Different} of {result.Total} pixels differ ({share:P3}, allowed {Tolerance:P1}) ({branch.Path})");
    }

    private sealed record Shot(string? Path, byte[]? Png);

    /// <summary>
    /// Wanted changes that master cannot have yet, removed from the layout on both sides; a mask would paint a box master lacks.
    /// Empty this once master carries them.
    /// </summary>
    private const string HiddenSinceMaster = "";

    /// <summary>Redesigned pages, skipped until merged.</summary>
    private static readonly Dictionary<string, string> RedesignedSinceMaster = new(StringComparer.Ordinal)
    {
        ["/einstellungen"] = "section rail redesigned, the page scrolls as a whole",
        ["/kasse"] = "section rail redesigned, the page scrolls as a whole",
        ["/personen/{id}"] = "section rail and record card redesigned; secondary actions in a drop menu; quick create button for writers",
        ["/dashboard"] = "card grid and onboarding progress redesigned",
        ["/personen"] = "icon-only buttons with tooltips; secondary actions in a drop menu; quick create button for writers",
        ["/fraktionen"] = "icon-only buttons with tooltips; secondary actions in a drop menu; quick create button for writers",
        ["/aufgaben"] = "icon-only buttons with tooltips",
        ["/"] = "grouped public tab bar",
        ["/gesucht"] = "grouped public tab bar",
        ["/portal"] = "grouped public tab bar",
    };

    /// <summary>Regions still English on master, masked until merged.</summary>
    private static readonly string[] MaskedSinceMaster = [".mud-table-pagination"];

    private async Task<Shot> ShootAsync(string baseUrl, Target target, DateTime now)
    {
        var page = await fixture.NewPageAsync(Width, Height, baseUrl);
        try
        {
            await page.Clock.SetFixedTimeAsync(now);
            string path;
            if (target.Route is not null)
            {
                path = target.Route;
            }
            else
            {
                await RecordLinks.OpenAsync(page, target.SeedList!);
                await WaitForGridIdleAsync(page);
                if (target.SortBy is not null)
                    await SortByAsync(page, target.SortBy);
                var record = await RecordLinks.FindDetailPathAsync(page, target.SeedPrefix!);
                if (record is null)
                    return new Shot(null, null);
                path = record + target.Suffix;
            }

            if (target.Print)
                await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });
            await RecordLinks.OpenAsync(page, path);
            await WaitForGridIdleAsync(page);
            if (path == "/dashboard")
                await page.Locator(".dashboard-seite:not([data-geladen='false'])").WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
            // before any click: hiding chrome moves the content, and the mouse would rest on another column per side
            if (HiddenSinceMaster.Length > 0)
                await page.AddStyleTagAsync(new PageAddStyleTagOptions { Content = HiddenSinceMaster });
            if (target.SortBy is not null && target.Route is not null)
                await SortByAsync(page, target.SortBy);
            await page.EvaluateAsync(MarkMasksScript);
            await WaitForRestAsync(page);
            var mask = string.Join(", ", ["[data-e2e-mask]", .. MaskedSinceMaster, .. target.Masks ?? []]);
            var png = await page.ScreenshotAsync(new PageScreenshotOptions
            {
                FullPage = true,
                Animations = ScreenshotAnimations.Disabled,
                Caret = ScreenshotCaret.Hide,
                Mask = [page.Locator(mask)],
            });
            return new Shot(path, png);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    /// <summary>Sorts a data grid by one column (click on its sortable header) and waits for the re-render.</summary>
    private static async Task SortByAsync(IPage page, string column)
    {
        var header = page.Locator("th").Filter(new LocatorFilterOptions { HasText = column }).Locator(".sortable-column-header").First;
        await header.ClickAsync(new LocatorClickOptions { Timeout = 10_000 });
        await page.WaitForTimeoutAsync(500);
        await WaitForGridIdleAsync(page);
        await WaitForRestAsync(page);
    }

    /// <summary>Wait until only the shimmer runs, so the photo shows the rest state.</summary>
    private static Task<IJSHandle> WaitForRestAsync(IPage page) =>
        page.WaitForFunctionAsync("document.getAnimations().every(a => a.animationName === 'noose-schimmer')", null, new PageWaitForFunctionOptions { Timeout = 15_000 });

    /// <summary>Wait until grids show rows, nothing loads and no record placeholder remains.</summary>
    private static Task<IJSHandle> WaitForGridIdleAsync(IPage page) =>
        page.WaitForFunctionAsync("""
            () => {
              const loading = '.mud-table-loading, .mud-table-loading-progress, .mud-table-loading-row, .mud-main-content .mud-progress-linear';
              if (document.querySelector(loading)) return false;
              if (document.querySelector('.noose-aktenkopf[aria-busy="true"], .mud-main-content .mud-skeleton')) return false;
              return [...document.querySelectorAll('.mud-data-grid')].every(g => g.querySelector('tbody tr'));
            }
            """, null, new PageWaitForFunctionOptions { Timeout = 15_000 });

    // Marks the elements whose own text is a time, a date, a relative time or the build version: the two apps seeded
    // their demo data at different moments and are different builds. The mask covers the element box on both sides,
    // so the layout around it is still compared.
    private const string MarkMasksScript = """
        () => {
          const patterns = [
            /\b\d{1,2}:\d{2}\b/,                                   // 14:05
            /\b\d{1,2}\.\d{1,2}\.(\d{2,4})?/,                      // 06.11.2026, 06.11.
            /\b\d{4}-\d{2}-\d{2}\b/,                               // 2026-11-06
            /\bvor\s+(\d+|einer|einem|wenigen|kurzem)\b/i,         // vor 5 Minuten
            /\bin\s+\d+\s+(Sek|Min|Std|Stunde|Tag|Woche|Monat)/i,  // in 3 Tagen
            /\b(gerade eben|soeben|heute|gestern|morgen)\b/i,
            /\b\d+\s*(Sek|Min|Std|Stunden?|Tage?n?|Wochen?|Monate?n?)(?![a-zäöü])/i,  // 5 Min., 3 Tage
            /^\s*v?\d+\.\d+\.\d+(\.\d+)?([+-][0-9A-Za-z.]+)?\s*$/,  // 1.0.0+ed8e0984
          ];
          let count = 0;
          const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
          for (let node = walker.nextNode(); node; node = walker.nextNode()) {
            const text = node.textContent;
            if (!text || !text.trim()) continue;
            if (!patterns.some(p => p.test(text))) continue;
            const el = node.parentElement;
            if (!el || el.closest('script, style')) continue;
            el.setAttribute('data-e2e-mask', '');
            count++;
          }
          for (const el of document.querySelectorAll('time, [datetime]')) {
            el.setAttribute('data-e2e-mask', '');
            count++;
          }
          return count;
        }
        """;

    private sealed record Comparison(
        bool SameSize, int MasterWidth, int MasterHeight, int BranchWidth, int BranchHeight, long Total, long Different, byte[]? DiffPng);

    // Decodes both PNGs in a blank page, counts the differing pixels and draws a diff image (red = differs, the master
    // shot faded underneath). Done in the browser so the test needs no image library.
    private const string CompareScript = """
        async ([a, b, threshold, limit]) => {
          const decode = async (b64) => {
            const bytes = Uint8Array.from(atob(b64), c => c.charCodeAt(0));
            return await createImageBitmap(new Blob([bytes], { type: 'image/png' }));
          };
          const [ia, ib] = await Promise.all([decode(a), decode(b)]);
          const res = { sameSize: ia.width === ib.width && ia.height === ib.height,
                        mw: ia.width, mh: ia.height, bw: ib.width, bh: ib.height, total: 0, different: 0, diff: null };
          const w = Math.max(ia.width, ib.width), h = Math.max(ia.height, ib.height);
          const pixels = (img) => {
            const c = new OffscreenCanvas(w, h);
            const x = c.getContext('2d', { willReadFrequently: true });
            x.fillStyle = '#000'; x.fillRect(0, 0, w, h);
            x.drawImage(img, 0, 0);
            return x.getImageData(0, 0, w, h).data;
          };
          const pa = pixels(ia), pb = pixels(ib);
          const out = new ImageData(w, h);
          const od = out.data;
          let different = 0;
          for (let i = 0; i < pa.length; i += 4) {
            const d = Math.max(Math.abs(pa[i] - pb[i]), Math.abs(pa[i + 1] - pb[i + 1]), Math.abs(pa[i + 2] - pb[i + 2]));
            if (d > threshold) {
              different++;
              od[i] = 255; od[i + 1] = 0; od[i + 2] = 0;
            } else {
              const g = 255 - (255 - (pa[i] + pa[i + 1] + pa[i + 2]) / 3) * 0.25;
              od[i] = g; od[i + 1] = g; od[i + 2] = g;
            }
            od[i + 3] = 255;
          }
          res.total = w * h;
          res.different = different;
          if (!res.sameSize || different / res.total > limit) {
            const c = new OffscreenCanvas(w, h);
            c.getContext('2d').putImageData(out, 0, 0);
            const blob = await c.convertToBlob({ type: 'image/png' });
            const buf = new Uint8Array(await blob.arrayBuffer());
            let s = '';
            for (let i = 0; i < buf.length; i += 0x8000) s += String.fromCharCode.apply(null, buf.subarray(i, i + 0x8000));
            res.diff = btoa(s);
          }
          return res;
        }
        """;

    private async Task<Comparison> CompareAsync(byte[] master, byte[] branch)
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            var raw = await page.EvaluateAsync<JsonElement>(CompareScript,
                new object[] { Convert.ToBase64String(master), Convert.ToBase64String(branch), ChannelThreshold, Tolerance });
            var diff = raw.GetProperty("diff");
            return new Comparison(
                raw.GetProperty("sameSize").GetBoolean(),
                raw.GetProperty("mw").GetInt32(), raw.GetProperty("mh").GetInt32(),
                raw.GetProperty("bw").GetInt32(), raw.GetProperty("bh").GetInt32(),
                raw.GetProperty("total").GetInt64(), raw.GetProperty("different").GetInt64(),
                diff.ValueKind == JsonValueKind.String ? Convert.FromBase64String(diff.GetString()!) : null);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task SaveAsync(string name, byte[] master, byte[] branch, byte[]? diff)
    {
        Directory.CreateDirectory(E2EFixture.ArtifactsDirectory);
        var stem = name.Trim('/').Replace('/', '_').Replace("{", "").Replace("}", "");
        if (stem.Length == 0)
            stem = "root";
        var prefix = Path.Combine(E2EFixture.ArtifactsDirectory, $"desktop-{Width}-{stem}");
        await File.WriteAllBytesAsync($"{prefix}-master.png", master);
        await File.WriteAllBytesAsync($"{prefix}-branch.png", branch);
        if (diff is not null)
            await File.WriteAllBytesAsync($"{prefix}-diff.png", diff);
    }
}
