using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="ICurrentLocation" />
public sealed class CurrentLocation(NavigationManager nav, INavLabelService labels) : ICurrentLocation, IDisposable
{
    private ViewerScope _scope;
    private Func<ViewerScope>? _renew;
    private bool _hasScope;
    private bool _subscribed;
    private string? _resolvedPath;
    private Task _pending = Task.CompletedTask;
    private int _generation;
    private CancellationTokenSource? _cts;

    public NavLocation Current { get; private set; }

    public string? ResolvedPath { get; private set; }

    public string Path => Clean(nav.ToBaseRelativePath(nav.Uri));

    public event Action? Changed;

    public async Task InitializeAsync(ViewerScope scope, Func<ViewerScope>? renew = null)
    {
        _renew = renew ?? _renew;
        // older callers lag
        scope = _renew?.Invoke() ?? scope;
        if (!_hasScope || _scope != scope)
        {
            // drop other scope
            _scope = scope;
            _hasScope = true;
            _resolvedPath = null;
            Supersede();
            Current = default;
            ResolvedPath = null;
        }
        if (!_subscribed)
        {
            nav.LocationChanged += OnLocationChanged;
            _subscribed = true;
        }
        var task = ResolveCurrent();
        await task;
        // newer one pending
        while (!ReferenceEquals(task, _pending))
        {
            task = _pending;
            await task;
        }
    }

    public void Dispose()
    {
        nav.LocationChanged -= OnLocationChanged;
        _subscribed = false;
        Supersede();
        _cts?.Dispose();
        _cts = null;
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e) => _ = ResolveCurrent();

    // cancel older run
    private CancellationToken Supersede()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _generation++;
        _cts = new CancellationTokenSource();
        return _cts.Token;
    }

    private Task ResolveCurrent()
    {
        var path = Path;
        if (path == _resolvedPath)
        {
            return _pending;
        }
        _resolvedPath = path;
        var token = Supersede();
        // grants may expire
        _scope = _renew?.Invoke() ?? _scope;
        return _pending = ResolveAsync(path, _scope, _generation, token);
    }

    private async Task ResolveAsync(string path, ViewerScope scope, int generation, CancellationToken token)
    {
        NavLocation location;
        try
        {
            location = await labels.ResolveAsync(path, scope, token);
        }
        catch
        {
            /* best effort */
            if (generation == _generation)
            {
                _resolvedPath = null;
                Current = default;
                ResolvedPath = null;
                Changed?.Invoke();
            }
            return;
        }
        // stale result
        if (generation != _generation || token.IsCancellationRequested)
        {
            return;
        }
        Current = location;
        ResolvedPath = path;
        Changed?.Invoke();
    }

    private static string Clean(string relative) => relative.Split('?')[0].Split('#')[0].Trim().Trim('/');
}
