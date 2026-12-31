using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Picks an answer, whether it stands side by side or in a list.</summary>
internal static class Choices
{
    public static async Task PickAsync(ILocator box, string label, string answer)
    {
        var list = box.Locator($".wahlfeld:has(> label:text-is('{label}')) select");
        if (await list.CountAsync() == 0)
        {
            await box.Locator($"fieldset.arten:has(legend:text-is('{label}')) label").Filter(new() { HasText = answer }).First.ClickAsync();
            return;
        }
        var value = await list.EvaluateAsync<string>("(e, answer) => [...e.options].find(o => o.text.trim().startsWith(answer)).value", answer);
        await list.SelectOptionAsync(value);
    }
}
