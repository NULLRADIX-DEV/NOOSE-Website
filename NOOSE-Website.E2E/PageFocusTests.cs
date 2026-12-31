namespace NOOSE_Website.E2E;

[Collection(E2ECollection.Name)]
public sealed class PageFocusTests(E2EFixture fixture)
{
    [E2EFact]
    public async Task Following_a_link_puts_the_focus_on_the_heading_of_the_page()
    {
        var page = await fixture.NewPageAsync(1440, 900);
        await RecordLinks.OpenAsync(page, "/dashboard");

        await page.EvaluateAsync("""() => document.getElementById('inhalt').insertAdjacentHTML('afterbegin', '<a id="hin" href="/personen">Personen</a>')""");
        await page.Locator("#hin").DispatchEventAsync("click");
        await RecordLinks.AddressAsync(page, u => u.EndsWith("/personen", StringComparison.Ordinal));

        await page.WaitForFunctionAsync("() => !!document.activeElement?.matches('#inhalt :is(h1, h2, h3, h4)')", null, new() { Timeout = 15_000 });
    }
}
