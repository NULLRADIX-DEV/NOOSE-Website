using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>The settings and the template editors on the demo data; the demo account reads along.</summary>
[Collection(E2ECollection.Name)]
public sealed class SettingsPagesTests(E2EFixture fixture)
{
    private const string Start = "Was willst du einstellen?";
    private const string Hits = "#inhalt [data-einstellungen='treffer'] a.eintrag";
    private const string Loaded = "#inhalt .einstellung[data-geladen='true'], #inhalt .eintraege .eintrag";
    private const string Sections = "#register a[href*='/einstellungen?tab=']";

    private static readonly LocatorAssertionsToHaveTextOptions Said = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeVisibleOptions Seen = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveCountOptions Counted = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToHaveAttributeOptions Marked = new() { Timeout = 15_000 };

    [E2ETheory]
    [InlineData("website", false)]
    [InlineData("meldungen", false)]
    [InlineData("akten", false)]
    [InlineData("vorlagen", false)]
    [InlineData("dienststelle", false)]
    [InlineData("fibi", false)]
    [InlineData("oeffentlich", false)]
    [InlineData("bekanntmachungen", false)]
    [InlineData("website", true)]
    [InlineData("meldungen", true)]
    [InlineData("akten", true)]
    [InlineData("vorlagen", true)]
    [InlineData("dienststelle", true)]
    [InlineData("fibi", true)]
    [InlineData("oeffentlich", true)]
    [InlineData("bekanntmachungen", true)]
    public async Task Every_section_of_a_group_opens_and_fits(string group, bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, $"/einstellungen?bereich={group}");
            await Assertions.Expect(page.Locator($"#inhalt [data-einstellungen='{group}'] a.eintrag").First).ToBeVisibleAsync(Seen);
            await KeepAsync(page, phone, $"{group}");
            // the group lists the same sections as the side list
            var links = await page.Locator($"#inhalt [data-einstellungen='{group}'] a.eintrag").EvaluateAllAsync<string[]>("all => all.map(a => a.getAttribute('href'))");
            Assert.NotEmpty(links);

            var wrong = new List<string>();
            foreach (var link in links)
            {
                await RecordLinks.OpenAsync(page, link);
                await Assertions.Expect(page.Locator(Loaded).First).ToBeVisibleAsync(Seen);
                var seen = await page.EvaluateAsync<string[]>("""
                    () => {
                      const box = document.getElementById('inhalt');
                      const wide = document.documentElement.scrollWidth - document.documentElement.clientWidth;
                      return [
                        box.querySelector('h1')?.textContent.trim() ?? '',
                        box.querySelector('[role=alert]')?.textContent.trim() ?? '',
                        document.activeElement?.closest('#inhalt :is(input, textarea, select, button, a, [contenteditable])') ? 'fokus' : '',
                        wide > 0 ? `${wide} px zu breit` : '',
                      ];
                    }
                    """);
                if (seen[0].Length == 0 || seen[0] == Start)
                    wrong.Add($"{link}: öffnet nicht");
                wrong.AddRange(seen.Skip(1).Where(s => s.Length > 0).Select(s => $"{link}: {s}"));
                if (!phone)
                    await Assertions.Expect(page.Locator($"#register a[href='{link}']")).ToHaveAttributeAsync("aria-current", "page", Marked);
                await KeepAsync(page, phone, Regex.Match(link, "tab=([a-z0-9-]+)").Groups[1].Value);
            }

            Assert.True(wrong.Count == 0, string.Join('\n', wrong));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_search_finds_a_section_by_what_it_holds_and_the_address_keeps_it(bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/einstellungen");
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(Start, Said);
            await Assertions.Expect(page.Locator("#inhalt [data-einstellungen='bereiche'] a.eintrag")).ToHaveCountAsync(8, Counted);
            await KeepAsync(page, phone, "start");

            await page.Locator("#inhalt #q").FillAsync("Webhook");
            await Assertions.Expect(page.Locator($"{Hits} .t").First).ToHaveTextAsync("Discord-Kanäle", Said);
            await KeepAsync(page, phone, "suche");
            await page.Locator("#inhalt #q").PressAsync("Enter");
            await RecordLinks.AddressAsync(page, u => u.Contains("tab=discord", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was geht nach Discord?", Said);

            await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync("Was geht nach Discord?", Said);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task A_topic_stands_in_the_address()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/einstellungen?tab=bedrohungs-score");
            await page.Locator("#thema-person").ClickAsync(new() { Timeout = 15_000 });
            await RecordLinks.AddressAsync(page, u => u.Contains("thema=person", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#bs-teil option").Nth(1)).ToHaveTextAsync("Bewaffnung im Einzelnen", Said);
            // reading along saves nothing
            await Assertions.Expect(page.Locator("#inhalt .knopf")).ToHaveCountAsync(0, Counted);

            await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await Assertions.Expect(page.Locator("#thema-person")).ToHaveAttributeAsync("aria-selected", "true", Marked);
            await Assertions.Expect(page.Locator("#bs-teil option").Nth(1)).ToHaveTextAsync("Bewaffnung im Einzelnen", Said);
            await KeepAsync(page, false, "thema");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/einstellungen?tab=gibt-es-nicht")]
    [InlineData("/einstellungen?tab=system")]
    public async Task An_unknown_or_closed_section_leads_to_the_start(string address)
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator("#inhalt h1")).ToHaveTextAsync(Start, Said);
            await Assertions.Expect(page.Locator(Sections)).ToHaveCountAsync(0, Counted);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2ETheory]
    [InlineData("/admin/vorlagen/aktivitaet-vorlage/neu", "vorlage-aktivitaet", false)]
    [InlineData("/admin/vorlagen/dokument-vorlage/neu", "vorlage-dokument", false)]
    [InlineData("/admin/vorlagen/personal-vorlage/neu", "vorlage-personal", false)]
    [InlineData("/admin/vorlagen/personal-vorlage/neu", "vorlage-personal", true)]
    public async Task A_template_starts_with_its_name_and_its_text(string address, string picture, bool phone)
    {
        var page = phone ? await fixture.NewPhonePageAsync(375, 812) : await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, address);
            await Assertions.Expect(page.Locator("#v-name")).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#inhalt .ql-editor")).ToBeVisibleAsync(Seen);
            await Assertions.Expect(page.Locator("#v-kurz")).ToBeHiddenAsync();
            await page.WaitForFunctionAsync("() => document.documentElement.scrollWidth <= innerWidth", null, new PageWaitForFunctionOptions { Timeout = 15_000 });
            await KeepAsync(page, phone, picture);

            // what is typed survives a look at the details
            await page.Locator("#v-name").FillAsync("Probe");
            await page.Locator("#thema-angaben").ClickAsync();
            await Assertions.Expect(page.Locator("#v-kurz")).ToBeVisibleAsync(Seen);
            await page.Locator("#thema-text").ClickAsync();
            await Assertions.Expect(page.Locator("#v-name")).ToHaveValueAsync("Probe");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    private static async Task KeepAsync(IPage page, bool phone, string name)
    {
        // the figure needs a moment to gather
        await page.WaitForTimeoutAsync(1500);
        var folder = Path.Combine(E2EFixture.ArtifactsDirectory, "einstellungen");
        Directory.CreateDirectory(folder);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, $"{(phone ? "handy-" : string.Empty)}{name}.png") });
    }
}
