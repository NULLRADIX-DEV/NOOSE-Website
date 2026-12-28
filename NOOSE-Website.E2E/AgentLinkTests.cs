using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>On the overview of every record of the demo data the name of an agent leads to the personnel file.</summary>
[Collection(E2ECollection.Name)]
public sealed class AgentLinkTests(E2EFixture fixture)
{
    // labels whose value is an agent
    private static readonly string[] Labels =
    [
        "Leitung", "Ermittlungsleitung", "Fallf\u00fchrer", "Aktenf\u00fchrung", "F\u00fchrung", "Bearbeiter", "Bearbeitung", "Beantragt von",
        "Angefordert von", "Gebucht von", "Agent", "Von",
    ];

    private static readonly string[] Nobody = ["niemand", "noch niemand", "unbekannt", "\u2014"];

    // label, value and address of every fact and every line of the open topic
    private const string Pairs = """
        () => [
          ...[...document.querySelectorAll('#inhalt .fakten > div')].map(d => [d.querySelector('dt'), d.querySelector('dd')]),
          ...[...document.querySelectorAll('#sicht .eintrag')].map(e => [e.querySelector('.d'), e.querySelector('.t')]),
        ].filter(([label, value]) => label && value).map(([label, value]) => [label.textContent.trim(), value.textContent.trim(),
          (value.querySelector('a') || value.closest('a'))?.getAttribute('href') ?? ''])
        """;

    [E2EFact]
    public async Task Every_fact_that_names_an_agent_leads_to_the_personnel_file()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        var seen = new List<string>();
        var bare = new List<string>();
        try
        {
            foreach (var (list, prefix) in RouteCatalog.DetailSeeds)
            {
                await RecordLinks.OpenAsync(page, list);
                if (await RecordLinks.FindDetailPathAsync(page, prefix) is not { } path)
                {
                    continue;
                }
                await RecordLinks.OpenAsync(page, path);
                var tabs = page.Locator("#inhalt .sichten [role='tab']");
                var topics = await tabs.CountAsync();
                for (var i = 0; i < Math.Max(1, topics); i++)
                {
                    if (i > 0)
                    {
                        await tabs.Nth(i).ClickAsync();
                        await Assertions.Expect(tabs.Nth(i)).ToHaveAttributeAsync("aria-selected", "true",
                            new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
                    }
                    foreach (var pair in await page.EvaluateAsync<string[][]>(Pairs))
                    {
                        if (!Labels.Contains(pair[0]) || Nobody.Contains(pair[1].ToLowerInvariant()))
                        {
                            continue;
                        }
                        seen.Add(pair[0]);
                        if (!pair[2].StartsWith("/personal/", StringComparison.Ordinal))
                        {
                            bare.Add($"{path}: {pair[0]} {pair[1]}");
                        }
                    }
                }
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
        Assert.Empty(bare);
        Assert.Contains("Leitung", seen);
        Assert.Contains("Beantragt von", seen);
    }

    [E2EFact]
    public async Task The_lead_of_an_operation_opens_the_personnel_file()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/operationen");
            var path = await RecordLinks.FindDetailPathAsync(page, "/operationen/");
            await RecordLinks.OpenAsync(page, path!);
            var lead = page.Locator("#inhalt .fakten > div").Filter(new LocatorFilterOptions { HasText = "Leitung" }).Locator("dd a").First;
            var name = await lead.InnerTextAsync();
            await lead.ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath.StartsWith("/personal/", StringComparison.Ordinal));
            await Assertions.Expect(page.Locator("#inhalt h1")).ToContainTextAsync(name, new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task The_preview_of_an_operation_names_its_lead_as_a_link()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        try
        {
            await RecordLinks.OpenAsync(page, "/operationen");
            var row = page.Locator("#inhalt .zeilen a.zeile[data-vorschau*='/personal/']").First;
            await row.HoverAsync();
            await Assertions.Expect(page.Locator("#vorschau dd a.agent").First).ToHaveAttributeAsync("href",
                new System.Text.RegularExpressions.Regex("^/personal/"), new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
            // the pointer reaches it
            await page.Locator("#vorschau dd a.agent").First.ClickAsync();
            await RecordLinks.AddressAsync(page, u => new Uri(u).AbsolutePath.StartsWith("/personal/", StringComparison.Ordinal));
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
