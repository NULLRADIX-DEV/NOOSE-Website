using System.Runtime.CompilerServices;
using System.Text.Json;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Tests.Services;

/// <summary>The installed app's start URL and the manifest that points at it.</summary>
public class AppEntryTests
{
    private static string WwwRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot"));

    private static JsonElement Manifest()
        => JsonDocument.Parse(File.ReadAllText(Path.Combine(WwwRoot(), "manifest.webmanifest"))).RootElement;

    [Theory]
    [InlineData(AgentStatus.Active, null, "/dashboard")]
    [InlineData(AgentStatus.Active, "/meine-schicht", "/meine-schicht")]
    [InlineData(AgentStatus.Applicant, "/meine-schicht", "/portal")]
    [InlineData(AgentStatus.Civilian, null, "/buerger")]
    [InlineData(AgentStatus.Pending, null, "/")]
    [InlineData(AgentStatus.Blocked, "/dashboard", "/")]
    [InlineData(AgentStatus.Terminated, "/dashboard", "/")]
    public void Each_status_opens_its_own_home(AgentStatus status, string? start, string expected)
        => Assert.Equal(expected, AppEntry.RouteFor(status, start));

    [Fact]
    public void Signed_out_opens_the_landing_page()
        => Assert.Equal("/", AppEntry.RouteFor(null, null));

    [Fact]
    public void Manifest_starts_at_the_entry_route()
    {
        var manifest = Manifest();
        Assert.Equal(AppEntry.Route, manifest.GetProperty("start_url").GetString());
        Assert.Equal("/", manifest.GetProperty("scope").GetString());
        Assert.Equal("standalone", manifest.GetProperty("display").GetString());
    }

    [Fact]
    public void Every_manifest_icon_exists_and_is_public()
    {
        // fetched without session
        var icons = Manifest().GetProperty("icons").EnumerateArray()
            .Select(i => i.GetProperty("src").GetString()!)
            .ToList();

        Assert.NotEmpty(icons);
        Assert.Contains(Manifest().GetProperty("icons").EnumerateArray(),
            i => i.GetProperty("purpose").GetString() == "maskable");
        foreach (var src in icons)
        {
            Assert.True(File.Exists(Path.Combine(WwwRoot(), src.TrimStart('/'))), src);
            Assert.True(PublicRoutes.IsPublic(src), src);
        }
        Assert.True(PublicRoutes.IsPublic("/manifest.webmanifest"));
    }
}
