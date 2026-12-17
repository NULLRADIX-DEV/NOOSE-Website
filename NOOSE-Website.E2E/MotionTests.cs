using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Markers, folds and fades in a browser that asks for reduced motion.</summary>
[Collection(E2ECollection.Name)]
public sealed class MotionTests(E2EFixture fixture)
{
    private const int Width = 1280;
    private const int Height = 800;
    private const int PhoneWidth = 375;
    private const int PhoneHeight = 812;

    private const string RailList = ".record-rail-liste";
    private const string RailActive = ".record-rail-aktiv";
    private const string RailEntry = ".record-rail-liste .mud-button-root:not(.record-rail-aktiv)";
    private const string NavList = "#noose-nav-liste";
    private const string NavActive = ".mud-nav-link.active";
    private const string Panel = ".noose-nav-panel";
    private const string ClassicRail = ".noose-nav-rail";
    private const string CustomizeLabel = "Navigation anpassen";
    private const string ClassicLabel = "Klassische Symbolleiste mit Panel";
    private const string ListLabel = "Liste mit aufklappbaren Bereichen";
    private const string IdentityMatrix = "matrix(1, 0, 0, 1, 0, 0)";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static readonly PageWaitForFunctionOptions Wait = new() { Timeout = 15_000 };

    private sealed record GlideSample(bool Gleitet, bool Shown, double Y, double? Ty, int Aktiv, int Pills);

    private sealed record SlideSample(double Tx, string Visibility, double Rail, double Drawer);

    // Per-frame sampler
    private const string StartProbeScript = """
        (o) => {
          const read = eval('(' + o.sample + ')');
          const probe = window.__probe = { samples: [], done: false };
          const t0 = performance.now();
          const tick = () => {
            probe.samples.push(read());
            if (performance.now() - t0 < o.ms) requestAnimationFrame(tick); else probe.done = true;
          };
          requestAnimationFrame(tick);
        }
        """;

    // Same as gleiter.js
    private const string OffsetScript = """
        (o) => {
          const c = document.querySelector(o.container);
          const r = c.querySelector(o.active).getBoundingClientRect();
          const b = c.getBoundingClientRect();
          return r.top - b.top - c.clientTop + c.scrollTop;
        }
        """;

    private static string GlideSampler(string container, string active, string scope) => $$"""
        () => {
          const c = document.querySelector({{Js(container)}});
          const s = document.querySelector({{Js(scope)}});
          const p = c ? c.querySelector(':scope > .noose-gleiter') : null;
          const style = p ? getComputedStyle(p) : null;
          const t = p ? /translate\(\s*[-\d.]+px,\s*([-\d.]+)px\)/.exec(p.style.transform) : null;
          return {
            gleitet: !!c && c.classList.contains('gleitet'),
            shown: !!style && style.display !== 'none',
            y: style ? new DOMMatrix(style.transform).m42 : 0,
            ty: t ? parseFloat(t[1]) : null,
            aktiv: s ? s.querySelectorAll({{Js(active)}}).length : 0,
            pills: s ? [...s.querySelectorAll('.noose-gleiter')].filter(x => getComputedStyle(x).display !== 'none').length : 0
          };
        }
        """;

    private static string Js(string value) => JsonSerializer.Serialize(value);

    private static Task StartProbeAsync(IPage page, string sample, int ms) =>
        page.EvaluateAsync(StartProbeScript, new { sample, ms });

    private static async Task<List<T>> ReadProbeAsync<T>(IPage page)
    {
        await page.WaitForFunctionAsync("() => window.__probe.done", null, Wait);
        var samples = await page.EvaluateAsync<JsonElement>("() => window.__probe.samples");
        return samples.Deserialize<List<T>>(Json)!;
    }

    private static Task WaitForGlideAsync(IPage page) =>
        page.WaitForFunctionAsync("() => window.__probe.samples.some(s => s.gleitet)", null, Wait);

    private static async Task OpenRecordAsync(IPage page)
    {
        await RecordLinks.OpenAsync(page, "/personen");
        var detail = await RecordLinks.FindDetailPathAsync(page, "/personen/");
        Assert.True(detail is not null, "/personen: kein Datensatz in den Demo-Daten");
        await RecordLinks.OpenAsync(page, detail!);
        await page.Locator(RailEntry).First.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
    }

    // Marker start offset
    private static async Task<double> GlideAsync(
        IPage page, string container, string active, string scope, Func<Task> trigger)
    {
        var from = await page.EvaluateAsync<double>(OffsetScript, new { container, active });
        await StartProbeAsync(page, GlideSampler(container, active, scope), 1500);
        await trigger();
        await WaitForGlideAsync(page);
        return from;
    }

    private static void AssertGlides(double from, List<GlideSample> samples, bool? downward)
    {
        var glide = samples.Where(s => s.Gleitet).ToList();
        Assert.True(glide.Count > 0, "die Markierung gleitet nicht (nie gleitet gesetzt)");
        var to = glide.Last(s => s.Ty is not null).Ty!.Value;
        Assert.True(Math.Abs(to - from) > 1, $"Start {from:0.#} und Ziel {to:0.#} liegen gleich");
        if (downward is true)
            Assert.True(to > from, $"Ziel {to:0.#} liegt nicht unter dem Start {from:0.#}");
        var low = Math.Min(from, to) + 0.5;
        var high = Math.Max(from, to) - 0.5;
        Assert.True(glide.Any(s => s.Shown && s.Y > low && s.Y < high),
            $"kein Bild mit der Markierung zwischen {from:0.#} und {to:0.#}: {string.Join(", ", glide.Select(s => s.Y.ToString("0.#")))}");
    }

    private static Task WaitForGlideEndAsync(IPage page, string container) =>
        page.WaitForFunctionAsync("c => !document.querySelector(c).classList.contains('gleitet')", container,
            new PageWaitForFunctionOptions { Timeout = 1200 });

    private static async Task<bool> HasClassAsync(IPage page, string selector, string name) =>
        await page.EvaluateAsync<bool>("([s, n]) => document.querySelector(s).classList.contains(n)", new[] { selector, name });

    private static Task WaitForRestAsync(IPage page) =>
        page.WaitForFunctionAsync("document.getAnimations().every(a => a.playState === 'finished' || a.animationName === 'noose-schimmer')", null, Wait);

    [E2EFact]
    public async Task Motion_runs_with_reduced_motion_requested()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            Assert.True(await page.EvaluateAsync<bool>("() => matchMedia('(prefers-reduced-motion: reduce)').matches"),
                "der Test läuft nicht mit angeforderter reduzierter Bewegung");
            await OpenRecordAsync(page);

            var from = await GlideAsync(page, RailList, RailActive, ".record-rail",
                () => page.Locator(RailEntry).First.ClickAsync());
            await WaitForGlideEndAsync(page, RailList);

            Assert.False(await HasClassAsync(page, RailList, "gleitet"), "gleitet bleibt nach dem Gleiten stehen");
            Assert.True(await page.EvaluateAsync<bool>(
                "() => getComputedStyle(document.querySelector('.record-rail-liste > .noose-gleiter')).display === 'none'"),
                "die Überlagerung bleibt nach dem Gleiten sichtbar");

            var samples = await ReadProbeAsync<GlideSample>(page);
            AssertGlides(from, samples, null);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Rail_marker_rests_on_the_active_entry()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await OpenRecordAsync(page);
            var clicked = page.Locator(RailEntry).First;
            var label = (await clicked.Locator(".record-rail-label").InnerTextAsync()).Trim();
            await clicked.ClickAsync();
            var entry = page.Locator(".record-rail-liste .mud-button-root")
                .Filter(new LocatorFilterOptions { Has = page.GetByText(label, new PageGetByTextOptions { Exact = true }) });
            await Assertions.Expect(entry).ToHaveClassAsync(new Regex("record-rail-aktiv"), new LocatorAssertionsToHaveClassOptions { Timeout = 15_000 });
            await WaitForRestAsync(page);

            var rest = await page.EvaluateAsync<JsonElement>("""
                () => {
                  const aktiv = [...document.querySelectorAll('.record-rail-aktiv')];
                  const style = aktiv.length ? getComputedStyle(aktiv[0]) : null;
                  return {
                    aktiv: aktiv.length,
                    background: style ? style.backgroundColor : '',
                    shadow: style ? style.boxShadow : '',
                    animations: document.getAnimations().filter(a => a.playState !== 'finished' && a.animationName !== 'noose-schimmer').length,
                    pills: [...document.querySelectorAll('.record-rail .noose-gleiter')].filter(p => getComputedStyle(p).display !== 'none').length
                  };
                }
                """);
            Assert.Equal(1, rest.GetProperty("aktiv").GetInt32());
            Assert.Equal(0, rest.GetProperty("animations").GetInt32());
            Assert.Equal(0, rest.GetProperty("pills").GetInt32());
            Assert.NotEqual("rgba(0, 0, 0, 0)", rest.GetProperty("background").GetString());
            Assert.NotEqual("none", rest.GetProperty("shadow").GetString());
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Rail_switch_shows_one_marker_and_one_active_entry()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await OpenRecordAsync(page);
            await GlideAsync(page, RailList, RailActive, ".record-rail", () => page.Locator(RailEntry).First.ClickAsync());
            var samples = await ReadProbeAsync<GlideSample>(page);

            Assert.Contains(samples, s => s.Pills == 1);
            Assert.True(samples.All(s => s.Pills <= 1), "mehr als eine Überlagerung sichtbar in der Leiste");
            Assert.True(samples.All(s => s.Aktiv == 1), "nicht genau ein Eintrag trägt record-rail-aktiv");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Nav_marker_glides_downward_too()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var toggle = page.Locator($"{NavList} .noose-nav-group-toggle >> visible=true").First;
            if (await toggle.GetAttributeAsync("aria-expanded") != "true")
                await toggle.ClickAsync();
            var links = page.Locator($"{NavList} .noose-nav-unterpunkte a.mud-nav-link >> visible=true");
            await links.Nth(1).WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });

            await links.First.ClickAsync();
            await Assertions.Expect(links.First).ToHaveClassAsync(new Regex(@"\bactive\b"), new LocatorAssertionsToHaveClassOptions { Timeout = 15_000 });
            await WaitForRestAsync(page);

            var lower = links.Last;
            var from = await GlideAsync(page, NavList, NavActive, NavList, () => lower.ClickAsync());
            await WaitForGlideEndAsync(page, NavList);
            var samples = await ReadProbeAsync<GlideSample>(page);

            AssertGlides(from, samples, true);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Nav_group_fold_animates_and_ends_closed()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var toggle = page.Locator($"{NavList} .noose-nav-group-toggle >> visible=true").First;
            var id = await toggle.GetAttributeAsync("aria-controls");
            Assert.False(string.IsNullOrEmpty(id), "der Gruppenpfeil nennt seine Gruppe nicht");
            var fold = $"document.getElementById('{id}')?.closest('.noose-nav-faltung')";

            if (await toggle.GetAttributeAsync("aria-expanded") == "true")
            {
                await toggle.ClickAsync();
                await page.WaitForFunctionAsync($"() => !{fold}", null, Wait);
            }
            await toggle.ClickAsync();
            await page.WaitForFunctionAsync($"() => {{ const f = {fold}; return !!f && f.getAnimations().every(a => a.playState === 'finished'); }}", null, Wait);
            var full = await page.EvaluateAsync<double>($"() => {fold}.getBoundingClientRect().height");
            Assert.True(full > 10, $"die offene Gruppe ist nur {full:0.#} px hoch");

            await StartProbeAsync(page, $"() => {{ const f = document.getElementById('{id}')?.closest('.noose-nav-faltung'); return f ? f.getBoundingClientRect().height : -1; }}", 800);
            await toggle.ClickAsync();
            var heights = await ReadProbeAsync<double>(page);

            Assert.True(heights.Any(h => h > 0.5 && h < full - 0.5),
                $"keine Zwischenhöhe beim Zuklappen, Endhöhe {full:0.#}: {string.Join(", ", heights.Take(40).Select(h => h.ToString("0.#")))}");
            await Assertions.Expect(page.Locator($"#{id}")).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    // Kept per circuit
    private static async Task SetClassicAsync(IPage page, bool classic)
    {
        if (!classic)
            await page.Locator(ClassicRail).HoverAsync();
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = CustomizeLabel }).First.ClickAsync();
        var dialog = page.Locator(".mud-dialog");
        await dialog.GetByText(classic ? ClassicLabel : ListLabel).ClickAsync();
        await dialog.Locator(".mud-button-close").ClickAsync();
        await Assertions.Expect(dialog).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
        await page.Locator(classic ? ClassicRail : NavList).WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
        await page.Mouse.MoveAsync(900, 500);
    }

    private static async Task LeaveClassicAsync(IPage page)
    {
        try
        {
            if (await page.Locator(ClassicRail).CountAsync() > 0)
                await SetClassicAsync(page, false);
        }
        catch (Exception e) when (e is TimeoutException or PlaywrightException)
        {
            /* best effort */
        }
    }

    [E2EFact]
    public async Task Classic_drawer_panel_slides_on_hover()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await SetClassicAsync(page, true);
            await Assertions.Expect(page.Locator(Panel)).ToBeHiddenAsync(new LocatorAssertionsToBeHiddenOptions { Timeout = 15_000 });

            const string sampler = """
                () => {
                  const p = document.querySelector('.noose-nav-panel');
                  const s = getComputedStyle(p);
                  return {
                    tx: new DOMMatrix(s.transform).m41,
                    visibility: s.visibility,
                    rail: document.querySelector('.noose-nav-rail').getBoundingClientRect().width,
                    drawer: document.querySelector('.noose-drawer--klassisch').getBoundingClientRect().width
                  };
                }
                """;
            await StartProbeAsync(page, sampler, 1000);
            await page.Locator(ClassicRail).HoverAsync();
            await Assertions.Expect(page.Locator(Panel)).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
            var samples = await ReadProbeAsync<SlideSample>(page);

            Assert.Contains(samples, s => s.Tx < -1 && s.Tx > -235);
            Assert.True(samples.All(s => Math.Abs(s.Rail - 64) < 0.5), "die Leiste ist nicht durchgehend 64 px breit");
            Assert.True(samples.All(s => Math.Abs(s.Drawer - 64) < 0.5), "das Menü ist nicht durchgehend 64 px breit");
            var end = await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.noose-nav-panel')).transform");
            Assert.Contains(end, new[] { "none", IdentityMatrix });
        }
        finally
        {
            await LeaveClassicAsync(page);
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Classic_drawer_hands_the_marker_to_the_panel()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await SetClassicAsync(page, true);

            await page.Locator(ClassicRail).HoverAsync();
            await page.Locator($"{ClassicRail} button[aria-controls='noose-nav-panel']").First.ClickAsync();
            var link = page.Locator($"{Panel} a.mud-nav-link >> visible=true").First;
            await link.ClickAsync();
            await Assertions.Expect(page.Locator($"{Panel} {NavActive}")).ToHaveCountAsync(1, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
            await page.Mouse.MoveAsync(900, 500);
            await page.Locator(ClassicRail).HoverAsync();
            await Assertions.Expect(page.Locator(Panel)).ToBeVisibleAsync();
            await WaitForRestAsync(page);

            var state = await page.EvaluateAsync<JsonElement>("""
                () => {
                  const active = document.querySelector('.noose-nav-panel .mud-nav-link.active');
                  const box = active.getBoundingClientRect();
                  const panel = document.querySelector('.noose-nav-panel').getBoundingClientRect();
                  const shown = [...document.querySelectorAll('.noose-nav-rail .noose-gleiter, .noose-nav-panel .noose-gleiter')]
                    .filter(p => getComputedStyle(p).display !== 'none').length;
                  return {
                    href: new URL(active.href).pathname,
                    path: location.pathname,
                    inside: box.top >= panel.top - 0.5 && box.bottom <= panel.bottom + 0.5 && box.width > 0,
                    railActive: document.querySelectorAll('.noose-nav-rail-active').length,
                    shown: shown
                  };
                }
                """);
            Assert.Equal(state.GetProperty("path").GetString(), state.GetProperty("href").GetString());
            Assert.True(state.GetProperty("inside").GetBoolean(), "der aktive Eintrag liegt nicht im Panel");
            Assert.Equal(1, state.GetProperty("railActive").GetInt32());
            Assert.Equal(0, state.GetProperty("shown").GetInt32());
        }
        finally
        {
            await LeaveClassicAsync(page);
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Hidden_classic_panel_is_skipped_by_shift_tab()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await SetClassicAsync(page, true);
            await Assertions.Expect(page.Locator(Panel)).ToBeHiddenAsync(new LocatorAssertionsToBeHiddenOptions { Timeout = 15_000 });

            var focused = await page.EvaluateAsync<bool>("""
                () => {
                  const first = document.querySelector('.mud-main-content').querySelector('a[href], button:not([disabled]), input:not([disabled]), select, textarea, [tabindex]:not([tabindex="-1"])');
                  if (!first) return false;
                  first.focus();
                  return document.activeElement === first;
                }
                """);
            Assert.True(focused, "kein fokussierbares erstes Element im Inhalt");

            await page.Keyboard.PressAsync("Shift+Tab");
            var inPanel = await page.EvaluateAsync<bool>("() => !!document.activeElement.closest('.noose-nav-panel')");
            Assert.False(inPanel, "Shift+Tab landet im verborgenen Panel");
        }
        finally
        {
            await LeaveClassicAsync(page);
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Oberflaeche_reads_computed_style_once_per_batch()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await page.AddInitScriptAsync("""
                (() => {
                  const original = window.getComputedStyle;
                  window.__styleCalls = { all: 0, oberflaeche: 0 };
                  window.getComputedStyle = function () {
                    window.__styleCalls.all++;
                    if (new Error().stack.includes('oberflaeche')) window.__styleCalls.oberflaeche++;
                    return original.apply(this, arguments);
                  };
                })();
                """);
            await RecordLinks.OpenAsync(page, "/personen");
            await page.EvaluateAsync("() => { window.__styleCalls.all = 0; window.__styleCalls.oberflaeche = 0; }");

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = CustomizeLabel }).First.ClickAsync();
            var dialog = page.Locator(".mud-dialog");
            await dialog.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
            await dialog.Locator(".mud-button-close").ClickAsync();
            await Assertions.Expect(dialog).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 15_000 });
            await page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");

            var calls = await page.EvaluateAsync<JsonElement>("() => window.__styleCalls");
            var own = calls.GetProperty("oberflaeche").GetInt32();
            var probe = await page.EvaluateAsync<int>("() => { const before = window.__styleCalls.all; getComputedStyle(document.body); return window.__styleCalls.all - before; }");
            Assert.True(probe == 1, "Zähler-Hook ist nicht installiert");
            Assert.True(own <= 5, $"oberflaeche.js liest getComputedStyle {own}-mal (alle Aufrufer: {calls.GetProperty("all").GetInt32()})");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Count_text_still_shows_after_it_changes()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.EvaluateAsync("""
                () => {
                  const button = document.createElement('button');
                  button.id = 'e2e-zaehler';
                  button.type = 'button';
                  button.className = 'mud-button-root mud-button mud-button-text mud-button-text-default mud-button-text-size-medium';
                  button.innerHTML = '<span class="mud-button-label"><span class="mud-button-icon-start"><svg width="18" height="18" viewBox="0 0 24 24"><path d="M3 3h18v18H3z"/></svg></span>Notizen</span>';
                  document.querySelector('.mud-main-content').appendChild(button);
                }
                """);
            var label = page.Locator("#e2e-zaehler .mud-button-label");

            await Assertions.Expect(page.Locator("#e2e-zaehler")).ToHaveAttributeAsync("data-noose-tip", "Notizen", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
            Assert.Equal("0px", await label.EvaluateAsync<string>("e => getComputedStyle(e).fontSize"));

            await label.EvaluateAsync("e => { e.lastChild.data = 'Notizen (3)'; }");

            await Assertions.Expect(page.Locator("#e2e-zaehler")).ToHaveAttributeAsync("data-noose-text", "", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
            await Assertions.Expect(page.Locator("#e2e-zaehler")).Not.ToHaveAttributeAsync("data-noose-tip", "Notizen");
            Assert.NotEqual("0px", await label.EvaluateAsync<string>("e => getComputedStyle(e).fontSize"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Filled_obvious_button_keeps_its_label_as_tip_and_name()
    {
        var page = await fixture.NewPageAsync(Width, Height);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            await page.EvaluateAsync("""
                () => {
                  const button = document.createElement('button');
                  button.id = 'e2e-bearbeiten';
                  button.type = 'button';
                  button.className = 'mud-button-root mud-button mud-button-filled mud-button-filled-primary mud-button-filled-size-medium';
                  button.innerHTML = '<span class="mud-button-label"><span class="mud-button-icon-start"><svg width="18" height="18" viewBox="0 0 24 24"><path d="M3 3h18v18H3z"/></svg></span>Bearbeiten</span>';
                  document.querySelector('.mud-main-content').appendChild(button);
                }
                """);
            var edit = page.Locator("#e2e-bearbeiten");
            await Assertions.Expect(edit).ToHaveAttributeAsync("data-noose-icon", "", new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });

            await Assertions.Expect(edit).ToHaveAttributeAsync("data-noose-tip", "Bearbeiten");
            await Assertions.Expect(edit).ToHaveAttributeAsync("aria-label", "Bearbeiten");
            await Assertions.Expect(edit).ToContainTextAsync("Bearbeiten");
            await Assertions.Expect(edit.Locator(".mud-button-icon-start")).ToHaveCountAsync(1);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Handy_title_fades_on_section_switch()
    {
        var page = await fixture.NewPhonePageAsync(PhoneWidth, PhoneHeight);
        try
        {
            await RecordLinks.OpenAsync(page, "/personen");
            var detail = await RecordLinks.FindDetailPathAsync(page, "/personen/");
            Assert.True(detail is not null, "/personen: kein Datensatz in den Demo-Daten");
            await RecordLinks.OpenAsync(page, detail!);

            var before = (await page.Locator(".record-rail-leiste .record-rail-leiste-titel").InnerTextAsync()).Trim();
            await page.EvaluateAsync("""
                () => {
                  window.__fade = '';
                  document.addEventListener('animationstart', e => {
                    if (e.target.classList.contains('record-rail-leiste-titel')) window.__fade = e.animationName;
                  }, true);
                }
                """);
            await page.Locator(".record-rail-leiste .record-rail-leiste-knopf").ClickAsync();
            var items = page.Locator(".mud-popover-open .mud-menu-item");
            await items.First.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
            await items.Filter(new LocatorFilterOptions { HasNotText = before }).First.ClickAsync();

            await page.WaitForFunctionAsync("() => window.__fade === 'noose-einblenden'", null, Wait);
            await Assertions.Expect(page.Locator(".record-rail-leiste .record-rail-leiste-titel")).Not.ToHaveTextAsync(before);

            // no breakpoint replay
            await Assertions.Expect(page.Locator(".noose-einblenden")).ToHaveCountAsync(0);
            await page.EvaluateAsync("() => { window.__fade = ''; }");
            var size = page.ViewportSize!;
            await page.SetViewportSizeAsync(1280, size.Height);
            await page.SetViewportSizeAsync(size.Width, size.Height);
            var replays = await page.EvaluateAsync<int>("""
                () => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() =>
                  done(document.getAnimations().filter(a => a.animationName === 'noose-einblenden').length))))
                """);
            Assert.Equal(0, replays);
            Assert.Equal("", await page.EvaluateAsync<string>("() => window.__fade"));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
