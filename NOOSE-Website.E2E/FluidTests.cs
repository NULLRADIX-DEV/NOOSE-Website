using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Dialog origin and the close clone from the fluidity layer.</summary>
[Collection(E2ECollection.Name)]
public sealed class FluidTests(E2EFixture fixture)
{
    private const string CustomizeLabel = "Navigation anpassen";
    private static readonly LocatorAssertionsToHaveCountOptions Settle = new() { Timeout = 15_000 };

    private static ILocator Opener(IPage page) =>
        page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = CustomizeLabel }).First;

    [E2EFact]
    public async Task Dialog_grows_from_its_button()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var button = Opener(page);
            var box = await button.BoundingBoxAsync();
            Assert.NotNull(box);

            await button.ClickAsync();
            var dialog = page.Locator(".mud-dialog");
            await dialog.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
            await page.WaitForFunctionAsync(
                "() => { const d = document.querySelector('.mud-dialog'); return !!d && d.style.getPropertyValue('--noose-ursprung-x') !== '' && d.getAnimations().every(a => a.playState === 'finished'); }",
                null, new PageWaitForFunctionOptions { Timeout = 15_000 });

            var origin = await page.EvaluateAsync<double[]>("""
                () => {
                  const d = document.querySelector('.mud-dialog');
                  const r = d.getBoundingClientRect();
                  const x = parseFloat(d.style.getPropertyValue('--noose-ursprung-x'));
                  const y = parseFloat(d.style.getPropertyValue('--noose-ursprung-y'));
                  return [r.left + x, r.top + y];
                }
                """);

            Assert.InRange(origin[0], box!.X - 2, box.X + box.Width + 2);
            Assert.InRange(origin[1], box.Y - 2, box.Y + box.Height + 2);
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [E2EFact]
    public async Task Closed_dialog_leaves_nothing_clickable()
    {
        var page = await fixture.NewPageAsync(1280, 800);
        try
        {
            await RecordLinks.OpenAsync(page, "/dashboard");
            var button = Opener(page);
            await button.ClickAsync();
            var dialog = page.Locator(".mud-dialog:not(.noose-nachbild)");
            await dialog.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });

            await dialog.Locator(".mud-button-close").ClickAsync();
            await Assertions.Expect(dialog).ToHaveCountAsync(0, Settle);

            await page.WaitForTimeoutAsync(300);
            await Assertions.Expect(page.Locator(".noose-nachbild")).ToHaveCountAsync(0, Settle);
            await button.ClickAsync(new LocatorClickOptions { Timeout = 5_000, Trial = true });
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
