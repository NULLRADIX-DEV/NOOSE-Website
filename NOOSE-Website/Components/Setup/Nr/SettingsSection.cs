using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;
using NOOSE_Website.Authorization;

namespace NOOSE_Website.Components.Setup.Nr;

/// <summary>What the sections of the settings share: the viewer, loading, writing with a message, unsaved input.</summary>
public abstract class SettingsSection : ComponentBase
{
    [CascadingParameter] protected Task<AuthenticationState> AuthStateTask { get; set; } = default!;

    [Inject] protected ISnackbar Snackbar { get; set; } = default!;

    [Inject] protected IDialogService DialogService { get; set; } = default!;

    private string _start = string.Empty;

    protected ClaimsPrincipal User { get; private set; } = new();

    /// <summary>False for who only reads along; the services refuse those anyway.</summary>
    public bool MayWrite => User.MayWrite();

    /// <summary>False until the first read is through.</summary>
    public bool Loaded { get; private set; }

    /// <summary>Set when the last read failed.</summary>
    public bool Failed { get; private set; }

    public bool Busy { get; private set; }

    /// <summary>True while input would be lost on leaving.</summary>
    public bool Dirty => Loaded && State != _start;

    /// <summary>Everything that waits for "Speichern", as one text.</summary>
    protected virtual string State => string.Empty;

    protected static string Shape(params object?[] values) => JsonSerializer.Serialize(values);

    /// <summary>Runs once before the first read, for the rights.</summary>
    protected virtual Task PrepareAsync() => Task.CompletedTask;

    protected abstract Task ReadAsync();

    protected override async Task OnInitializedAsync()
    {
        User = (await AuthStateTask).User;
        await PrepareAsync();
        await LoadAsync();
    }

    public async Task LoadAsync()
    {
        try
        {
            await ReadAsync();
            (Loaded, Failed) = (true, false);
            _start = State;
        }
        catch (Exception ex)
        {
            Failed = !Loaded;
            Snackbar.Add(ex.Message, Severity.Error);
        }
        StateHasChanged();
    }

    /// <summary>Writes, says so and reads again; false when it was refused.</summary>
    /// <param name="reload">False keeps what is typed elsewhere on the page.</param>
    protected async Task<bool> RunAsync(Func<Task> write, string? done = null, bool reload = true)
    {
        if (Busy)
        {
            return false;
        }
        Busy = true;
        try
        {
            await write();
            if (done is not null)
            {
                Snackbar.Add(done, Severity.Success);
            }
            if (reload)
            {
                await LoadAsync();
            }
            return true;
        }
        catch (Exception ex)
        {
            Snackbar.Add(ex.Message, Severity.Error);
            return false;
        }
        finally
        {
            Busy = false;
            StateHasChanged();
        }
    }
}
