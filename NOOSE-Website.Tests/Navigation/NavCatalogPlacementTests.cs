using NOOSE_Website.Authorization;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>Guards where catalog entries show up: drawer groups, app bar menus, or only search and their pages.</summary>
public class NavCatalogPlacementTests
{
    [Fact]
    public void Keys_are_unique()
    {
        var duplicates = NavCatalog.Internal.GroupBy(e => e.Key).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(duplicates);
    }

    [Fact]
    public void Internal_entries_sit_in_the_drawer_or_an_app_bar_menu()
    {
        var places = new HashSet<NavArea>([NavArea.Primary, .. NavAreaCatalog.Areas, .. NavAreaCatalog.MenuAreas]);
        var stray = NavCatalog.Internal.Where(e => !places.Contains(e.Area)).Select(e => e.Key).ToList();
        Assert.Empty(stray);
    }

    [Fact]
    public void Every_twin_names_an_existing_entry_of_another_route()
    {
        foreach (var entry in NavCatalog.Internal.Where(e => e.DrawerTwinOf is not null))
        {
            var twin = NavCatalog.ByKey(entry.DrawerTwinOf!);
            Assert.True(twin is not null, $"{entry.Key}: Zwilling {entry.DrawerTwinOf} fehlt im Katalog");
            Assert.NotEqual(entry.Key, twin!.Key);
        }
    }

    [Fact]
    public void Every_drawer_group_and_menu_lists_something()
    {
        foreach (var area in NavAreaCatalog.Areas.Concat(NavAreaCatalog.MenuAreas))
        {
            Assert.NotEmpty(NavAreaCatalog.ListedEntries(area));
        }
    }

    [Fact]
    public void A_plain_agent_sees_a_short_drawer()
    {
        // the policy every internal agent passes; leadership-only sections stay closed
        var listed = NavAreaCatalog.Areas
            .SelectMany(NavAreaCatalog.ListedEntries)
            .Where(e => NavSectionPolicy.For(e.Section) == Policies.InternalAgent)
            .ToList();
        Assert.InRange(listed.Count, 1, 36);
    }

    [Fact]
    public void Administration_lists_one_entry_and_keeps_every_section_in_the_catalog()
    {
        var sections = NavCatalog.Internal.Where(e => e.Section == NavSection.Administration).ToList();
        Assert.Equal(AdministrationSections.All.Count, sections.Count);
        var listed = Assert.Single(sections, e => e.InDrawer);
        Assert.Equal(AdministrationSections.Root, listed.Route);
        Assert.Equal("Administration", listed.Label);
    }

    [Theory]
    [InlineData("/bewerbungs-tests/abc", "bewerbungen")]
    [InlineData("/bewerbungs-vorlagen/neu", "bewerbungen")]
    [InlineData("/admin/vorlagen/personal-vorlage/neu", "einstellungen")]
    [InlineData("/lageberichte/archiv", "statistik")]
    public void Pages_with_an_address_of_their_own_belong_to_an_entry(string route, string key)
        => Assert.Equal(key, NavCatalog.ByRoute(route)!.Key);

    [Fact]
    public void Organisations_share_one_drawer_entry_and_the_trail_still_names_the_list()
    {
        var listed = NavAreaCatalog.ListedEntries(NavArea.Akten).Select(e => e.Key).ToList();
        Assert.Contains("organisationen", listed);
        Assert.DoesNotContain("fraktionen", listed);
        Assert.DoesNotContain("personengruppen", listed);
        Assert.DoesNotContain("parteien", listed);
        Assert.Equal("fraktionen", NavCatalog.ByRoute("/fraktionen")!.Key);
        Assert.Equal("fraktionen", NavCatalog.ByRoute("/fraktionen/abc")!.Key);
    }

    [Fact]
    public void Merged_personnel_sections_keep_their_keys_but_leave_the_drawer()
    {
        foreach (var key in new[] { "organigramm", "bestenliste" })
        {
            var entry = NavCatalog.ByKey(key)!;
            Assert.False(entry.InDrawer);
            Assert.StartsWith("/personal?tab=", entry.Route);
        }
    }

    [Fact]
    public void A_retired_page_keeps_its_address_and_is_offered_nowhere()
    {
        var entry = NavCatalog.ByKey("aktivitaeten")!;

        Assert.True(entry.Retired);
        Assert.Same(entry, NavCatalog.ByRoute("/aktivitaeten"));
        Assert.Same(entry, NavCatalog.ByRoute("/aktivitaeten/abc"));
        Assert.DoesNotContain(entry, NavAreaCatalog.ListedEntries(entry.Area));
        Assert.DoesNotContain(entry, NavCatalog.Section(entry.Section));
        Assert.DoesNotContain(entry, NavAreaCatalog.DrawerEntries(entry.Area, _ => true));
    }

    [Theory]
    [InlineData("/aktivitaeten", true)]
    [InlineData("/aktivitaeten?art=Streife", true)]
    [InlineData("/aktivitaeten/abc", false)]
    [InlineData("/tests", false)]
    [InlineData(null, false)]
    public void Only_the_list_itself_leaves_the_quick_search(string? route, bool retired)
        => Assert.Equal(retired, NavCatalog.IsRetired(route));

    [Fact]
    public void Every_page_of_the_help_menu_stands_under_a_heading()
        => Assert.All(NavAreaCatalog.ListedEntries(NavArea.Hilfe),
            e => Assert.Contains(e.Group, new[] { NavAreaCatalog.LookUp, NavAreaCatalog.AboutTheApp }));

    [Fact]
    public void Every_drawer_group_has_an_overview_that_its_route_resolves_to()
    {
        foreach (var area in NavAreaCatalog.Areas)
        {
            var hub = NavCatalog.ByKey(NavAreaCatalog.HubKey(area));
            Assert.True(hub is not null, $"{area}: keine Übersicht im Katalog");
            Assert.Equal(area, hub!.Area);
            Assert.False(hub.InDrawer);
            Assert.Equal(NavAreaCatalog.HubRoute(area), hub.Route);
            Assert.Equal(hub.Key, NavCatalog.ByRoute(hub.Route)!.Key);
        }
    }

    [Fact]
    public void Overview_routes_do_not_swallow_their_longer_neighbours()
    {
        // "/ermittlung" must not claim "/ermittlungen", nor "/akten" anything else
        Assert.Equal("ermittlungen", NavCatalog.ByRoute("/ermittlungen")!.Key);
        Assert.Equal("ermittlungen", NavCatalog.ByRoute("/ermittlungen/abc")!.Key);
        Assert.Equal("hub.ermittlung", NavCatalog.ByRoute("/ermittlung")!.Key);
    }

    [Fact]
    public void Twins_drop_out_only_when_the_viewer_may_open_the_other_entry()
    {
        var firearm = NavCatalog.ByKey("schusswaffengebrauch")!;

        var both = NavAreaCatalog.WithoutTwins([firearm], _ => true);
        Assert.Empty(both);

        var leadershipOnly = NavAreaCatalog.WithoutTwins([firearm], e => e.Section != NavSection.Administration);
        Assert.Single(leadershipOnly);
    }

    private static Func<NavEntry, bool> With(params string[] policies)
        => e => policies.Contains(NavSectionPolicy.For(e.Section), StringComparer.Ordinal);

    private static List<string> Drawer(NavArea area, Func<NavEntry, bool> allowed)
        => NavAreaCatalog.DrawerEntries(area, allowed).Select(e => e.Key).ToList();

    [Fact]
    public void Every_bundle_names_hidden_pages_and_opens_its_first()
    {
        foreach (var bundle in NavCatalog.Internal.Where(e => e.Bundle is not null))
        {
            var members = NavAreaCatalog.Members(bundle, _ => true);
            Assert.Equal(bundle.Bundle!.Count, members.Count);
            Assert.All(members, m => Assert.False(m.InDrawer));
            Assert.All(members, m => Assert.Equal(bundle.Area, m.Area));
            Assert.All(members, m => Assert.Same(bundle, NavAreaCatalog.BundleOf(m.Key)));
            Assert.Equal(members[0].Route, bundle.Route);
        }
    }

    [Fact]
    public void Leadership_gets_one_inbox()
    {
        var drawer = Drawer(NavArea.Leitung, With(Policies.HighestClassificationPage, Policies.Staffing, Policies.LeadershipPage));

        Assert.Contains("eingang", drawer);
        Assert.DoesNotContain("admin.freigaben", drawer);
        Assert.DoesNotContain("bewerbungen", drawer);
        Assert.DoesNotContain("tickets", drawer);
    }

    [Theory]
    [InlineData(Policies.HighestClassificationPage, "admin.freigaben")]
    [InlineData(Policies.Staffing, "bewerbungen")]
    public void A_single_right_leads_straight_to_its_page(string policy, string expected)
    {
        var drawer = Drawer(NavArea.Leitung, With(policy));

        Assert.Contains(expected, drawer);
        Assert.DoesNotContain("eingang", drawer);
    }

    [Fact]
    public void A_plain_agent_sees_no_inbox_but_the_appointments()
    {
        Assert.Empty(Drawer(NavArea.Leitung, With(Policies.InternalAgent)));
        var station = Drawer(NavArea.Dienststelle, With(Policies.InternalAgent));
        Assert.Contains("termine", station);
        Assert.DoesNotContain("brett", station);
        Assert.Equal("kalender", NavCatalog.ByRoute("/kalender/neu")!.Key);
        Assert.Equal("brett", NavCatalog.ByRoute("/brett")!.Key);
    }
}
