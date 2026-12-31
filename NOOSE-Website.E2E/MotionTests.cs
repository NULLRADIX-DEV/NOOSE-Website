using System.Text.Json;
using Microsoft.Playwright;

namespace NOOSE_Website.E2E;

/// <summary>Button labels and tips in the page content, in a browser that asks for reduced motion.</summary>
[Collection(E2ECollection.Name)]
public sealed class MotionTests(E2EFixture fixture)
{
    private const int Width = 1280;
    private const int Height = 800;

    private const string CustomizeLabel = "Navigation anpassen";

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

            await page.Locator(".kopf-rechts summary[aria-label^='Profilmenü']").ClickAsync();
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = CustomizeLabel }).First.ClickAsync();
            var dialog = page.Locator(".mud-dialog");
            await dialog.WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 });
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Schließen", Exact = true }).ClickAsync();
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
                  document.querySelector('#inhalt').appendChild(button);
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
                  document.querySelector('#inhalt').appendChild(button);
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
}
