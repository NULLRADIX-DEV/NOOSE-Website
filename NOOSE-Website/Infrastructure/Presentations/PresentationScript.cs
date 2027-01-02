using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace NOOSE_Website.Infrastructure.Presentations;

/// <summary>The presentation module (js/praesentation.js), imported once per circuit and shared by every slide.</summary>
/// <remarks>A deck view holds up to 300 thumbnails; one import for all of them, not one per slide.</remarks>
public sealed class PresentationScript(IJSRuntime js) : IAsyncDisposable
{
    /// <summary>Every page imports the module under this one URL, so the browser keeps a single instance of it.</summary>
    public const string ModulePath = ModuleImports.Praesentation;

    private Task<IJSObjectReference>? _module;
    private Task<IJSObjectReference>? _dots;

    /// <summary>Draws a page of an imported deck into <paramref name="host"/>: once it is in view, or at once with
    /// <paramref name="eager"/> (print). False when the element was no longer on the page.</summary>
    public async Task<bool> ShowPageAsync(ElementReference host, string url, int page, bool eager)
    {
        var module = await ModuleAsync();
        return await module.InvokeAsync<bool>("seite", host, url, page, eager);
    }

    /// <summary>Waits until <paramref name="count"/> slides of the print view are drawn (or failed), at most
    /// <paramref name="timeout"/>; true when all are there.</summary>
    public async Task<bool> WhenDrawnAsync(int count, TimeSpan timeout)
    {
        var module = await ModuleAsync();
        return await module.InvokeAsync<bool>("fertig", timeout + TimeSpan.FromSeconds(5), count, (int)timeout.TotalMilliseconds);
    }

    /// <summary>Enters full screen with <paramref name="element"/>, or leaves it.</summary>
    public async Task ToggleFullscreenAsync(ElementReference element)
    {
        var module = await ModuleAsync();
        await module.InvokeVoidAsync("vollbild", element);
    }

    /// <summary>Lets the dots of the large slide in <paramref name="frame"/> fly to what it shows now.</summary>
    public Task DrawDotsAsync(ElementReference frame) => StageAsync("folie", frame);

    /// <summary>Lets in the points up to the one the slide in <paramref name="frame"/> names.</summary>
    public Task ShowStepAsync(ElementReference frame) => StageAsync("schritt", frame);

    /// <summary>Plays the way in of the slide in <paramref name="frame"/> once more.</summary>
    public Task ReplayAsync(ElementReference frame) => StageAsync("abspielen", frame);

    private async Task StageAsync(string action, ElementReference frame)
    {
        var task = _dots ??= js.InvokeAsync<IJSObjectReference>("import", ModuleImports.Folien).AsTask();
        try
        {
            await (await task).InvokeVoidAsync(action, frame);
        }
        catch when (!task.IsCompletedSuccessfully)
        {
            _dots = null;
            throw;
        }
    }

    private async Task<IJSObjectReference> ModuleAsync()
    {
        var task = _module ??= js.InvokeAsync<IJSObjectReference>("import", ModulePath).AsTask();
        try
        {
            return await task;
        }
        catch
        {
            // a failed import is tried again on the next call
            if (_module == task)
            {
                _module = null;
            }
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var module in new[] { _module, _dots })
        {
            if (module is not { IsCompletedSuccessfully: true })
            {
                continue;
            }
            try
            {
                await module.Result.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                /* the circuit is gone */
            }
        }
    }
}
