using System.Runtime.CompilerServices;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>Usage and the help link read the section from the current location.</summary>
public sealed class HelpAndUsageLocationTests : IDisposable
{
    private static readonly string[] Components =
    [
        "Components/Layout/UsageStamp.razor",
        "Components/Layout/PageHelpLink.razor",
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

    [Theory]
    [InlineData("personen/abc", "personen")]
    [InlineData("", "dashboard")]
    [InlineData("akten", "dashboard")]
    [InlineData("leitung", "dashboard")]
    [InlineData("administration", "administration")]
    [InlineData("administration/befoerderungen", "administration.beurteilungen")]
    [InlineData("administration/verfuegungen/abc", "administration.ermittlungsverfahren")]
    [InlineData("handbuch", null)]
    [InlineData("handbuch/anmelden", null)]
    [InlineData("gibt/es/nicht", null)]
    public void Every_page_finds_its_article_key(string path, string? expected)
        => Assert.Equal(expected, HelpPages.KeyFor(path, NavCatalog.ByRoute(path)?.Key));

    [Fact]
    public void The_help_link_is_for_internal_agents_only()
    {
        var text = Source("Components/Layout/PageHelpLink.razor");

        Assert.Contains("<AuthorizeView Policy=\"@Policies.InternalAgent\"", text, StringComparison.Ordinal);
        Assert.Contains("IsInternalAgent()", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Usage_and_help_read_the_current_location()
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
}
