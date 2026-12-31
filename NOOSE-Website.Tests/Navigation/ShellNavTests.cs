using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Navigation;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The two header rows: areas, bundles, preferences and the partner view.</summary>
public class ShellNavTests
{
    private static ShellNav Nav(Func<NavEntry, bool>? allowed = null, NavPreferences? prefs = null,
        IReadOnlyList<NavEntry>? partner = null)
        => new(allowed ?? (_ => true), prefs ?? new NavPreferences(), partner ?? []);

    private static ShellNavState At(string path)
    {
        var state = new ShellNavState();
        state.Navigate(path);
        return state;
    }

    private static string[] Labels(IEnumerable<ShellTab> tabs) => tabs.Select(t => t.Label).ToArray();

    private static string[] Selected(IEnumerable<ShellTab> tabs) => Labels(tabs.Where(t => t.Selected));

    [Fact]
    public void First_row_lists_primary_links_then_areas()
    {
        var row = Nav().FirstRow(At("/dashboard"));

        Assert.Equal(
            ["Dashboard", "Meine Schicht", "Akten", "Ermittlung & Einsatz", "Analyse", "Dienststelle", "Leitung"],
            Labels(row));
        Assert.Equal(["Dashboard"], Selected(row));
        Assert.Empty(Nav().SecondRow(At("/dashboard")));
    }

    [Fact]
    public void Opening_an_area_selects_it_without_leaving_the_page()
    {
        var state = At("/personen");
        state.Toggle(NavArea.Leitung);

        Assert.Equal(["Leitung"], Selected(Nav().FirstRow(state)));
        var second = Nav().SecondRow(state);
        Assert.Contains("Agenten-Verwaltung", Labels(second));
        Assert.Empty(Selected(second));
        Assert.Equal("personen", state.CurrentKey);
    }

    [Fact]
    public void Second_click_on_the_open_area_returns_to_the_page()
    {
        var state = At("/personen");
        state.Toggle(NavArea.Leitung);
        state.Toggle(NavArea.Leitung);

        Assert.Null(state.Opened);
        Assert.Equal(["Akten"], Selected(Nav().FirstRow(state)));
        Assert.Equal(["Personen-Akten"], Selected(Nav().SecondRow(state)));

        state.Toggle(NavArea.Leitung);
        state.Toggle(NavArea.Akten);
        Assert.Null(state.Opened);
    }

    [Fact]
    public void A_bundle_leads_to_its_first_allowed_page()
    {
        var tab = Nav().SecondRow(At("/personen")).Single(t => t.Label == "Organisationen");
        Assert.Equal("/fraktionen", tab.Href);

        var without = Nav(e => e.Key != "fraktionen").SecondRow(At("/personen"))
            .Single(t => t.Label == "Organisationen");
        Assert.Equal("/personengruppen", without.Href);
    }

    [Fact]
    public void A_bundle_with_one_allowed_page_shows_that_page()
    {
        var row = Nav(e => e.Key is not ("fraktionen" or "parteien")).SecondRow(At("/personengruppen"));

        Assert.DoesNotContain("Organisationen", Labels(row));
        Assert.Equal(["Personengruppen"], Selected(row));
    }

    [Fact]
    public void A_member_selects_its_bundle()
    {
        Assert.Equal(["Organisationen"], Selected(Nav().SecondRow(At("/parteien"))));
    }

    [Fact]
    public void A_record_route_selects_its_list()
    {
        Assert.Equal(["Personen-Akten"], Selected(Nav().SecondRow(At("/personen/abc?tab=doks"))));
        Assert.Equal(["Organisationen"], Selected(Nav().SecondRow(At("/personengruppen/abc"))));
    }

    [Fact]
    public void Hidden_and_reordered_entries_follow_the_preferences()
    {
        var prefs = new NavPreferences { HiddenKeys = ["drogenrouten"], Order = ["vorgaenge", "personen"] };

        Assert.Equal(["Vorgänge", "Personen-Akten", "Organisationen"],
            Labels(Nav(prefs: prefs).SecondRow(At("/personen"))));
    }

    [Fact]
    public void A_partner_sees_dashboard_and_released_records_only()
    {
        var released = NavCatalog.PartnerRecordEntries(new HashSet<string> { "Person", "PersonGroup" });
        var nav = Nav(e => e.Section == NavSection.Partner, partner: released);
        var state = At("/personengruppen/abc");

        Assert.Equal(["Dashboard", "Freigegebene Akten"], Labels(nav.FirstRow(state)));
        Assert.Equal(["Freigegebene Akten"], Selected(nav.FirstRow(state)));
        Assert.Equal(["Personen-Akten", "Personengruppen"], Labels(nav.SecondRow(state)));
        Assert.Equal(["Personengruppen"], Selected(nav.SecondRow(state)));
    }
}
