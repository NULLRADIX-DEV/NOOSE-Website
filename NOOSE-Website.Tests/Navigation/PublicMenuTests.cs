using NOOSE_Website.Models.Public;
using NOOSE_Website.Navigation.Shell;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The public header shows what the switches allow and nothing about the rest.</summary>
public sealed class PublicMenuTests
{
    private static PublicModuleState State(PublicModuleDefinition module, bool on, string? label = null)
        => new(module.Key, label ?? module.Label, module.Description, module.Icon, module.NavRoute, module.Group, module.SortOrder, on,
            module.DefaultOfflineText, module.Available, label);

    private static PublicModuleSnapshot On(params string[] keys)
        => new(false, PublicModules.All.Select(m => State(m, keys.Contains(m.Key))).ToList());

    private static PublicModuleSnapshot Everything(bool killSwitch = false)
        => new(killSwitch, PublicModules.All.Select(m => State(m, true)).ToList());

    private static IReadOnlyList<PublicArea> Menu(PublicModuleSnapshot snapshot, string path = "/")
        => PublicMenu.Build(snapshot, path, []);

    private static IEnumerable<string> Hrefs(IEnumerable<PublicArea> areas) => areas.SelectMany(a => a.Links).Select(l => l.Href);

    [Fact]
    public void Every_module_with_a_page_is_reached_once()
    {
        var snapshot = Everything();
        var hrefs = Hrefs(Menu(snapshot)).ToList();

        Assert.Equal(hrefs.Count, hrefs.Distinct().Count());
        foreach (var module in snapshot.NavEntries())
        {
            // the search stands on the right
            Assert.True(module.Key == PublicModules.PublicSearch ? PublicMenu.Search(snapshot)?.Href == module.NavRoute : hrefs.Contains(module.NavRoute!), module.Key);
        }
    }

    [Fact]
    public void Nothing_is_listed_that_is_off()
    {
        Assert.Equal(["/"], Hrefs(Menu(On())));
        Assert.Null(PublicMenu.Search(On()));
        Assert.Equal(["/", "/presse"], Hrefs(Menu(On(PublicModules.Press))));
    }

    [Fact]
    public void The_kill_switch_leaves_the_start_page()
    {
        Assert.Equal(["/"], Hrefs(Menu(Everything(killSwitch: true))));
        Assert.Null(PublicMenu.Search(Everything(killSwitch: true)));
    }

    [Fact]
    public void A_hazard_list_needs_the_module_its_rows_come_from()
    {
        Assert.DoesNotContain(Hrefs(Menu(On(PublicModules.HazardLists))), h => h.StartsWith("/gefahr", StringComparison.Ordinal));
        Assert.Contains(PublicMenu.PeopleHazards, Hrefs(Menu(On(PublicModules.HazardLists, PublicModules.Wanted))));
        Assert.DoesNotContain(PublicMenu.OrganisationHazards, Hrefs(Menu(On(PublicModules.HazardLists, PublicModules.Wanted))));
    }

    [Fact]
    public void An_area_with_one_page_is_that_page()
    {
        var area = Menu(On(PublicModules.Press)).Last();

        Assert.Equal("Presse", area.Label);
        Assert.Equal("/presse", area.Href);
        Assert.Equal(["Start", "Fahndung", "Lage", "Behörde", "Karriere"], Menu(Everything()).Select(a => a.Label));
    }

    [Theory]
    [InlineData("/gesucht/FIB-F-0001", "/gesucht")]
    [InlineData("/Gesucht", "/gesucht")]
    [InlineData("/gefahr/personen", "/gefahr/personen")]
    [InlineData("/hinweis/gestellt", "/hinweis")]
    [InlineData("/", "/")]
    public void The_open_page_is_marked(string path, string marked)
        => Assert.Equal([marked], Menu(Everything(), path).SelectMany(a => a.Links).Where(l => l.Current).Select(l => l.Href));

    [Fact]
    public void An_own_name_of_a_module_is_kept()
    {
        var law = PublicModules.Find(PublicModules.Law)!;
        var level = PublicModules.Find(PublicModules.HazardLevel)!;
        var snapshot = new PublicModuleSnapshot(false, [State(law, true, "Gesetze"), State(level, true)]);

        Assert.Equal(["Start", "Gefahrenlage", "Gesetze"], Menu(snapshot).Select(a => a.Label));
    }

    [Fact]
    public void An_own_name_of_the_search_stands_on_its_button()
    {
        var search = PublicModules.Find(PublicModules.PublicSearch)!;

        Assert.Equal("Suchen", PublicMenu.Search(new(false, [State(search, true)]))?.Label);
        Assert.Equal("Finden", PublicMenu.Search(new(false, [State(search, true, "Finden")]))?.Label);
    }

    [Theory]
    [InlineData(null, true, "Gefährliche Personen", "Gefährliche Organisationen")]
    [InlineData("Gefährder", true, "Gefährder: Personen", "Gefährder: Organisationen")]
    [InlineData("Gefährder", false, "Gefährder")]
    public void An_own_name_of_the_hazard_lists_is_kept(string? own, bool organisations, params string[] expected)
    {
        var snapshot = new PublicModuleSnapshot(false,
        [
            State(PublicModules.Find(PublicModules.HazardLists)!, true, own),
            State(PublicModules.Find(PublicModules.Wanted)!, true),
            State(PublicModules.Find(PublicModules.Organisations)!, organisations),
        ]);

        Assert.Equal(expected, Menu(snapshot).SelectMany(a => a.Links)
            .Where(l => l.Href.StartsWith("/gefahr/", StringComparison.Ordinal)).Select(l => l.Label));
    }

    [Fact]
    public void The_own_area_only_comes_with_its_entries()
    {
        Assert.DoesNotContain(Menu(Everything()), a => a.Label == "Mein Bereich");

        var areas = PublicMenu.Build(Everything(), "/buerger/hinweise", CitizenNav.Citizen);
        Assert.Equal(["/buerger/hinweise"], areas.Last().Links.Where(l => l.Current).Select(l => l.Href));
    }
}
