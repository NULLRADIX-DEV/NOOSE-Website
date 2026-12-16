using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>Help and usage read the section from the current location.</summary>
public sealed class HelpAndUsageLocationTests : IDisposable
{
    private static readonly string[] Components =
    [
        "Components/Common/Shared/HandbookHelpButton.razor",
        "Components/Layout/UsageStamp.razor",
    ];

    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private sealed class FakeNav : Microsoft.AspNetCore.Components.NavigationManager
    {
        public FakeNav(string uri) => Initialize("https://noose.test/", "https://noose.test/" + uri);

        protected override void NavigateToCore(string uri, bool forceLoad) { }
    }

    private static string Source(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", relative)));

    [Theory]
    [InlineData("")]
    [InlineData("dashboard")]
    [InlineData("personen")]
    [InlineData("personen/abc")]
    [InlineData("personen/abc/bearbeiten")]
    [InlineData("personen/abc?tab=notizen")]
    [InlineData("fraktionen/xyz#oben")]
    [InlineData("ermittlungen/abc")]
    [InlineData("handbuch")]
    [InlineData("suche?q=ballas")]
    [InlineData("gibt/es/nicht")]
    public async Task Section_key_matches_the_route_lookup(string route)
    {
        using var location = new CurrentLocation(new FakeNav(route), new NavLabelService(_ctx.Factory));

        await location.InitializeAsync(new ViewerScope(false, false, "me", null));

        Assert.Equal(NavCatalog.ByRoute(route)?.Key, location.Current.SectionKey);
    }

    [Fact]
    public void Section_key_ignores_the_record()
    {
        var section = NavCatalog.ByRoute("personen");
        var plain = new NavLocation(section, null, null, null, string.Empty, "/personen/abc");
        var named = new NavLocation(section, "Person", "abc", "Max", "icon", "/personen/abc");

        Assert.Equal("personen", plain.SectionKey);
        Assert.Equal(plain.SectionKey, named.SectionKey);
        Assert.Null(default(NavLocation).SectionKey);
    }

    [Fact]
    public void Help_and_usage_read_the_current_location()
    {
        foreach (var file in Components)
        {
            var text = Source(file);
            Assert.DoesNotContain("NavCatalog.ByRoute", text, StringComparison.Ordinal);
            Assert.Contains("@inject ICurrentLocation", text, StringComparison.Ordinal);
            Assert.Contains(".Current.SectionKey", text, StringComparison.Ordinal);
            Assert.DoesNotContain("RecordName", text, StringComparison.Ordinal);
            Assert.DoesNotContain("EntityId", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Help_with_its_own_key_skips_the_location_lookup()
    {
        var text = Source(Components[0]);

        Assert.Single(Regex.Matches(text, @"Location\.InitializeAsync\("));
        Assert.Matches(new Regex(@"if \(NavKey is null\)\s*\{\s*await Location\.InitializeAsync\("), text);
    }
}
