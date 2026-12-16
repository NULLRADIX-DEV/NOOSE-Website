using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="ICurrentLocation" />
public sealed class CurrentLocation(NavigationManager nav, INavLabelService labels) : ICurrentLocation, IDisposable
{
    private ViewerScope _scope;
    private bool _hasScope;
    private bool _subscribed;
    private string? _resolvedPath;
    private Task _pending = Task.CompletedTask;
    private int _generation;

    public NavLocation Current { get; private set; }

    public string Path => Clean(nav.ToBaseRelativePath(nav.Uri));

    public event Action? Changed;

    public Task InitializeAsync(ViewerScope scope)
    {
        if (!_hasScope || _scope != scope)
        {
            // drop other scope
            _scope = scope;
            _hasScope = true;
            _resolvedPath = null;
            _generation++;
            Current = default;
        }
        if (!_subscribed)
        {
            nav.LocationChanged += OnLocationChanged;
            _subscribed = true;
        }
        return ResolveCurrent();
    }

    public void Dispose()
    {
        nav.LocationChanged -= OnLocationChanged;
        _subscribed = false;
        _generation++;
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e) => _ = ResolveCurrent();

    private Task ResolveCurrent()
    {
        var path = Path;
        if (path == _resolvedPath)
        {
            return _pending;
        }
        _resolvedPath = path;
        return _pending = ResolveAsync(path, _scope, ++_generation);
    }

    private async Task ResolveAsync(string path, ViewerScope scope, int generation)
    {
        NavLocation location;
        try
        {
            location = await labels.ResolveAsync(path, scope);
        }
        catch
        {
            /* best effort */
            if (generation == _generation)
            {
                _resolvedPath = null;
                Current = default;
            }
            return;
        }
        // stale result
        if (generation != _generation)
        {
            return;
        }
        Current = location;
        Changed?.Invoke();
    }

    private static string Clean(string relative) => relative.Split('?')[0].Split('#')[0].Trim().Trim('/');
}
