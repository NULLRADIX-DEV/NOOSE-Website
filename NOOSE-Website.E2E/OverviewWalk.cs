using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>What every record's overview has to be: one screen, three facts, one topic at a time.</summary>
public static class OverviewWalk
{
    private const string Tabs = "#inhalt .sichten [role='tab']";

    /// <summary>Opens each topic, keeps its picture and measures the page.</summary>
    /// <param name="keep">Stores a picture under the given name.</param>
    /// <param name="urgent">Words expected under "Zu tun".</param>
    public static async Task CheckAsync(IPage page, string[] topics, Func<string, Task> keep, string? urgent = null)
    {
        var order = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('#inhalt .start > *')].map(e => e.classList[0] || e.getAttribute('role'))
              .filter(c => ['anker', 'kern', 'fakten', 'sichten', 'tabpanel', 'taten'].includes(c))
            """);
        Assert.Equal(["anker", "kern", "fakten", "sichten", "tabpanel", "taten"], order);
        Assert.Equal(1, await page.Locator("#inhalt .kapitel").CountAsync());
        Assert.InRange(await page.Locator("#inhalt .fakten > div").CountAsync(), 1, 3);
        await Assertions.Expect(page.Locator($"{Tabs} [data-name]")).ToHaveTextAsync(topics,
            new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });

        for (var i = 0; i < topics.Length; i++)
        {
            var tab = page.Locator(Tabs).Nth(i);
            if (i > 0)
            {
                await tab.ClickAsync();
            }
            await Assertions.Expect(tab).ToHaveAttributeAsync("aria-selected", "true",
                new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
            // rows or the sentence of an empty topic
            await Assertions.Expect(page.Locator("#sicht :is(.eintrag, .lead)").First).ToBeVisibleAsync(
                new LocatorAssertionsToBeVisibleOptions { Timeout = 15_000 });
            if (topics[i] == "Zu tun" && urgent is not null)
            {
                await Assertions.Expect(page.Locator("#sicht")).ToContainTextAsync(urgent,
                    new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
            }
            await keep(i == 0 ? "ueberblick" : $"ueberblick-{i + 1}");
            var over = await OverflowAsync(page);
            Assert.True(over <= 0, $"{topics[i]}: {over} px unter dem ersten Bildschirm");
        }
    }

    /// <summary>The address keeps the topic, arrow keys walk on, a row tells more on the stage.</summary>
    public static async Task TopicsAsync(IPage page)
    {
        var tabs = page.Locator(Tabs);
        await tabs.Nth(1).ClickAsync();
        await page.WaitForURLAsync(u => u.Contains("thema=", StringComparison.Ordinal), new PageWaitForURLOptions { Timeout = 15_000 });
        await tabs.Nth(1).PressAsync("ArrowLeft");
        await Assertions.Expect(tabs.First).ToHaveAttributeAsync("aria-selected", "true",
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 15_000 });
        await Assertions.Expect(tabs.First).ToBeFocusedAsync();
        await page.WaitForURLAsync(u => !u.Contains("thema=", StringComparison.Ordinal), new PageWaitForURLOptions { Timeout = 15_000 });

        var row = page.Locator("#sicht .eintrag").Last;
        await row.HoverAsync();
        await Assertions.Expect(page.Locator("#vorschau p").First).ToHaveTextAsync(await row.Locator(".t").InnerTextAsync(),
            new LocatorAssertionsToHaveTextOptions { Timeout = 15_000 });
    }

    // the notice of the demo is no part of the page
    private static Task<int> OverflowAsync(IPage page)
        => page.EvaluateAsync<int>("""
            () => {
                const notice = document.querySelector('.hinweise');
                const room = notice ? notice.offsetHeight + parseFloat(getComputedStyle(notice).marginBottom || 0) : 0;
                return Math.ceil(document.documentElement.scrollHeight - room - innerHeight);
            }
            """);
}
