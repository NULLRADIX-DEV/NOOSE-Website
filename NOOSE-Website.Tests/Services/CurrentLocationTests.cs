using NOOSE_Website.Navigation;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>The current location is resolved once per path and shared by breadcrumbs, recents and the layout.</summary>
public class CurrentLocationTests
{
    private sealed class FakeNav : Microsoft.AspNetCore.Components.NavigationManager
    {
        public FakeNav(string uri) => Initialize("https://noose.test/", "https://noose.test/" + uri);

        public void Go(string relative)
        {
            Uri = "https://noose.test/" + relative;
            NotifyLocationChanged(false);
        }

        protected override void NavigateToCore(string uri, bool forceLoad) { }
    }

    private static readonly ViewerScope Scope = new(false, false, "me", null);

    private static NavLocation Record(string name, string id = "abc")
        => new(NavCatalog.ByRoute("personen"), "Person", id, name, "icon", "/personen/" + id);

    private static INavLabelService Labels(Func<string?, NavLocation> resolve)
    {
        var labels = Substitute.For<INavLabelService>();
        labels.ResolveAsync(Arg.Any<string?>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(resolve(call.ArgAt<string?>(0))));
        return labels;
    }

    [Fact]
    public async Task Resolves_a_record_route_once_for_breadcrumbs_and_recents()
    {
        var labels = Labels(_ => Record("Max"));
        using var location = new CurrentLocation(new FakeNav("personen/abc"), labels);

        await location.InitializeAsync(Scope);
        var breadcrumbs = location.Current;
        await location.InitializeAsync(Scope);
        var recents = location.Current;

        Assert.Equal("Max", breadcrumbs.RecordName);
        Assert.Equal(breadcrumbs, recents);
        await labels.Received(1).ResolveAsync("personen/abc", Scope, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_later_path_is_resolved_with_what_the_viewer_may_see_then()
    {
        var nav = new FakeNav("personen/abc");
        var labels = Labels(_ => Record("Max"));
        using var location = new CurrentLocation(nav, labels);
        var later = Scope with { MayClassifiedRead = !Scope.MayClassifiedRead };
        var now = Scope;
        await location.InitializeAsync(Scope, () => now);

        now = later;
        nav.Go("personen/def");
        // old scope
        await location.InitializeAsync(Scope);

        await labels.Received(1).ResolveAsync("personen/abc", Scope, Arg.Any<CancellationToken>());
        await labels.Received(1).ResolveAsync("personen/def", later, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Path_drops_query_and_fragment()
    {
        using var location = new CurrentLocation(new FakeNav("/personen/abc/?tab=x#a"), Labels(_ => Record("Max")));

        Assert.Equal("personen/abc", location.Path);
        await location.InitializeAsync(Scope);
    }

    [Fact]
    public async Task Query_only_change_does_not_resolve_again()
    {
        var nav = new FakeNav("personen/abc");
        var labels = Labels(_ => Record("Max"));
        using var location = new CurrentLocation(nav, labels);
        await location.InitializeAsync(Scope);

        nav.Go("personen/abc?tab=notizen");
        await location.InitializeAsync(Scope);

        await labels.Received(1).ResolveAsync(Arg.Any<string?>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Path_change_resolves_again()
    {
        var nav = new FakeNav("personen/abc");
        var labels = Labels(p => Record(p == "personen/abc" ? "Max" : "Moritz", p!.Split('/')[1]));
        using var location = new CurrentLocation(nav, labels);
        await location.InitializeAsync(Scope);

        nav.Go("personen/def");
        await location.InitializeAsync(Scope);

        await labels.Received(2).ResolveAsync(Arg.Any<string?>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>());
        Assert.Equal("Moritz", location.Current.RecordName);
        Assert.Equal("def", location.Current.EntityId);
    }

    [Fact]
    public async Task Stale_result_is_dropped_when_a_newer_path_won()
    {
        var nav = new FakeNav("personen/abc");
        var first = new TaskCompletionSource<NavLocation>();
        var labels = Substitute.For<INavLabelService>();
        labels.ResolveAsync("personen/abc", Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(first.Task);
        labels.ResolveAsync("personen/def", Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Record("Moritz", "def")));
        using var location = new CurrentLocation(nav, labels);
        var changes = 0;
        location.Changed += () => changes++;

        var initial = location.InitializeAsync(Scope);
        nav.Go("personen/def");
        await location.InitializeAsync(Scope);
        first.SetResult(Record("Max"));
        await initial;

        Assert.Equal("Moritz", location.Current.RecordName);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Invisible_record_yields_section_only()
    {
        var section = NavCatalog.ByRoute("personen");
        var labels = Labels(_ => new NavLocation(section, null, null, null, section!.Icon, "/personen/abc"));
        using var location = new CurrentLocation(new FakeNav("personen/abc"), labels);

        await location.InitializeAsync(Scope);

        Assert.False(location.Current.IsRecord);
        Assert.Null(location.Current.RecordName);
        Assert.Equal(section, location.Current.Section);
    }

    [Fact]
    public async Task Changed_fires_after_resolution()
    {
        var nav = new FakeNav("personen/abc");
        using var location = new CurrentLocation(nav, Labels(p => Record(p == "personen/abc" ? "Max" : "Moritz", p!.Split('/')[1])));
        await location.InitializeAsync(Scope);
        string? seen = null;
        location.Changed += () => seen = location.Current.RecordName;

        nav.Go("personen/def");
        await location.InitializeAsync(Scope);

        Assert.Equal("Moritz", seen);
    }

    [Fact]
    public async Task A_result_is_never_served_to_another_scope()
    {
        var other = Scope with { MayClassifiedRead = true };
        var labels = Substitute.For<INavLabelService>();
        labels.ResolveAsync(Arg.Any<string?>(), Scope, Arg.Any<CancellationToken>()).Returns(Task.FromResult(Record("Max")));
        labels.ResolveAsync(Arg.Any<string?>(), other, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new NavLocation(NavCatalog.ByRoute("personen"), null, null, null, string.Empty, "/personen/abc")));
        using var location = new CurrentLocation(new FakeNav("personen/abc"), labels);

        await location.InitializeAsync(Scope);
        Assert.Equal("Max", location.Current.RecordName);
        await location.InitializeAsync(other);

        Assert.Null(location.Current.RecordName);
        await labels.Received(1).ResolveAsync("personen/abc", other, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Dispose_unsubscribes_from_navigation()
    {
        var nav = new FakeNav("personen/abc");
        var labels = Labels(_ => Record("Max"));
        var location = new CurrentLocation(nav, labels);
        await location.InitializeAsync(Scope);

        location.Dispose();
        nav.Go("personen/def");

        await labels.Received(1).ResolveAsync(Arg.Any<string?>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resolved_path_keeps_the_full_path_of_the_result()
    {
        using var location = new CurrentLocation(new FakeNav("personen/abc/bearbeiten"), Labels(_ => Record("Max")));

        await location.InitializeAsync(Scope);

        Assert.Equal("personen/abc/bearbeiten", location.ResolvedPath);
        Assert.Equal("/personen/abc", location.Current.Route);
    }

    [Fact]
    public async Task A_superseded_resolution_is_cancelled_and_silent()
    {
        var nav = new FakeNav("personen/abc");
        var first = new TaskCompletionSource<NavLocation>();
        CancellationToken seen = default;
        var labels = Substitute.For<INavLabelService>();
        labels.ResolveAsync("personen/abc", Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Returns(call => { seen = call.ArgAt<CancellationToken>(2); return first.Task; });
        labels.ResolveAsync("personen/def", Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Record("Moritz", "def")));
        using var location = new CurrentLocation(nav, labels);
        var initial = location.InitializeAsync(Scope);

        nav.Go("personen/def");
        Assert.True(seen.IsCancellationRequested);
        first.SetCanceled();
        await initial;

        Assert.Equal("Moritz", location.Current.RecordName);
        Assert.Equal("personen/def", location.ResolvedPath);
    }

    [Fact]
    public async Task A_failed_resolution_clears_the_location_and_raises_changed()
    {
        var nav = new FakeNav("personen/abc");
        var labels = Substitute.For<INavLabelService>();
        labels.ResolveAsync("personen/abc", Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(Record("Max")));
        labels.ResolveAsync("personen/def", Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<NavLocation>(new InvalidOperationException()));
        using var location = new CurrentLocation(nav, labels);
        await location.InitializeAsync(Scope);
        var changes = 0;
        location.Changed += () => changes++;

        nav.Go("personen/def");

        Assert.Null(location.Current.RecordName);
        Assert.Null(location.ResolvedPath);
        Assert.Equal(1, changes);
    }
}
