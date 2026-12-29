using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The settings: every section in one group, found by name and content, offered by right.</summary>
public sealed class SettingsPagesTests
{
    private static readonly IAuthorizationService Authorization = new ServiceCollection()
        .AddLogging()
        .AddNooseAuthorization()
        .BuildServiceProvider()
        .GetRequiredService<IAuthorizationService>();

    private static readonly IReadOnlySet<string> Everything = SettingsPages.All.Select(e => e.Slug).ToHashSet();

    private static Task<IReadOnlySet<string>> OpenAsync(ClaimsPrincipal user)
        => SettingsPages.OpenAsync(async policy => (await Authorization.AuthorizeAsync(user, policy)).Succeeded);

    private static string Page([CallerFilePath] string here = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components", "Pages", "Admin", "Settings.razor"));

    [Fact]
    public void Every_section_stands_once_in_a_known_group_and_says_what_it_does()
    {
        Assert.Equal(SettingsPages.All.Count, Everything.Count);
        Assert.All(SettingsPages.All, e =>
        {
            Assert.Contains(SettingsPages.Groups, g => g.Key == e.Group);
            Assert.EndsWith(".", e.About);
            Assert.InRange(e.Label.Length, 2, 26);
        });
        Assert.All(SettingsPages.Groups, g => Assert.InRange(SettingsPages.In(g, Everything).Count, 1, 9));
        Assert.Equal(SettingsPages.All.Count, SettingsPages.All.Select(e => e.Label).Distinct().Count());
    }

    [Fact]
    public void The_page_draws_every_section_and_no_other()
        => Assert.Equal(Everything.Order(), Regex.Matches(Page(), @"case ""([a-z0-9-]+)"":").Select(m => m.Groups[1].Value).Order());

    [Fact]
    public async Task An_admin_gets_every_section()
        => Assert.Equal(Everything.Order(), (await OpenAsync(ClaimsPrincipalBuilder.Agent().WithRank(Rank.Director).AsAdmin().Build())).Order());

    [Fact]
    public async Task Leadership_and_supervision_get_what_their_policies_allow()
    {
        var leader = await OpenAsync(ClaimsPrincipalBuilder.Agent().WithRank(Rank.Director).Build());
        Assert.Contains("discord", leader);
        Assert.Contains("oeffentliche-fuehrung", leader);
        Assert.DoesNotContain("system", leader);
        Assert.DoesNotContain("oeffentliche-module", leader);

        var reader = await OpenAsync(ClaimsPrincipalBuilder.Agent().AsTeamLead().Build());
        Assert.Contains("system", reader);
        Assert.DoesNotContain("ki-anfragen", reader);
        Assert.DoesNotContain("oeffentliche-fuehrung", reader);

        Assert.Equal(leader.Order(), (await OpenAsync(ClaimsPrincipalBuilder.Agent().WithRank(Rank.Director).AsDemo().Build())).Order());
        var partner = ClaimsPrincipalBuilder.Agent().AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();
        Assert.False((await Authorization.AuthorizeAsync(partner, Policies.LeadershipPage)).Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("gibt-es-nicht")]
    [InlineData("ki-anfragen")]
    public void An_unknown_or_closed_section_leads_to_the_start(string? tab)
        => Assert.Null(SettingsPages.Known(tab, Everything.Where(s => s != "ki-anfragen").ToHashSet()));

    [Fact]
    public void An_open_section_names_its_group()
    {
        var section = SettingsPages.Known("tags", Everything);

        Assert.Equal("Tags", section?.Label);
        Assert.Equal("akten", SettingsPages.KnownGroup("fibi", section)?.Key);
        Assert.Equal("fibi", SettingsPages.KnownGroup("fibi", null)?.Key);
        Assert.Null(SettingsPages.KnownGroup("gibt-es-nicht", null));
    }

    [Theory]
    [InlineData("webhook", "discord")]
    [InlineData("logo", "system")]
    [InlineData("LOGO", "system")]
    [InlineData("tags", "tags")]
    [InlineData("not-aus", "oeffentliche-module")]
    [InlineData("defcon", "lage")]
    [InlineData("gutschein", "ki-anbieter")]
    [InlineData("öffentliche seiten", "oeffentliche-seiten")]
    public void The_search_finds_a_section_by_what_it_holds(string text, string first)
        => Assert.Equal(first, SettingsPages.Find(text, Everything).FirstOrDefault()?.Slug);

    [Fact]
    public void Tags_offer_no_colour_to_search_for()
        => Assert.DoesNotContain(SettingsPages.Find("farbe", Everything), e => e.Slug == "tags");

    [Fact]
    public void The_search_never_names_a_closed_section()
    {
        Assert.Empty(SettingsPages.Find("not-aus", Everything.Where(s => s != "oeffentliche-module").ToHashSet()));
        Assert.Empty(SettingsPages.Find("   ", Everything));
        Assert.Empty(SettingsPages.Find("quantenphysik", Everything));
    }

    [Fact]
    public void The_side_list_shows_the_open_group_and_every_group()
    {
        var section = SettingsPages.Entry("fehler")!;
        var blocks = SettingsPages.Blocks(section, SettingsPages.Group(section), Everything, new Dictionary<string, int?> { ["fehler"] = 3 });

        Assert.Equal(2, blocks.Count);
        Assert.Equal(SettingsPages.In(SettingsPages.Group(section), Everything).Select(e => e.Label), blocks[0].Links.Select(l => l.Label));
        var open = Assert.Single(blocks.SelectMany(b => b.Links), l => l.Current);
        Assert.Equal("/einstellungen?tab=fehler", open.Href);
        Assert.Equal(3, open.Count);
        Assert.Equal(SettingsPages.Groups.Count + 1, blocks[1].Links.Count);
    }

    [Fact]
    public void A_group_without_an_open_section_is_left_out()
    {
        var block = Assert.Single(SettingsPages.Blocks(null, null, new HashSet<string> { "tags" }, new Dictionary<string, int?>()));

        Assert.Equal(new[] { "Alle Einstellungen", "Akten" }, block.Links.Select(l => l.Label));
        Assert.True(block.Links[0].Current);
    }
}
