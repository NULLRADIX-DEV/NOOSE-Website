using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Models.DrugRoutes;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

/// <summary>Pictures, facts and presets of the case and drug route pages.</summary>
public sealed class FileRecordModelTests
{
    private static SectionLink Section(string slug) => new(slug, slug, "Akte", slug, $"/x?tab={slug}");

    private static readonly DrugRoute Route = new() { Id = "r1", CaseNumber = "R-1", Designation = "Route", Substance = "Ware" };

    private static RouteRecordData Data() => new()
    {
        Stations = [new DrugRouteStation { Location = "Steg" }, new DrugRouteStation { Location = "Lager" }],
        People = [],
    };

    [Fact]
    public void A_route_without_stations_is_a_figure_and_with_them_a_path()
    {
        Assert.Equal(RouteScenes.Way([]).Kind, RouteScenes.Way([], 3).Kind);
        Assert.NotEqual(RouteScenes.Way([]).Kind, RouteScenes.Way(["Steg", "Lager"]).Kind);
        Assert.Equal(2, RouteScenes.Way(["Steg", "Lager"], 1).Labels!.Count);
    }

    [Fact]
    public void Only_shown_sections_reach_the_picture()
    {
        var picture = RoutePicture.For(Route, null, [Section(RouteSections.Master)], Data());

        Assert.Null(picture.Stations);
        Assert.Null(picture.People);
        Assert.Null(picture.Sightings);
        Assert.Null(picture.Links);
        Assert.Empty(picture.StationNames);
    }

    [Fact]
    public void A_partner_never_learns_the_numbers_of_a_route()
    {
        var picture = RoutePicture.For(Route, null, [Section(RouteSections.Stations), Section(RouteSections.People)], Data());

        var labels = RouteFacts.For(Route, picture, null, true, DateTime.UtcNow).Select(f => f.Label).ToList();

        Assert.Contains("Ware", labels);
        Assert.DoesNotContain("Stationen", labels);
        Assert.DoesNotContain("Personen", labels);
        Assert.Contains("Stationen", RouteFacts.For(Route, picture, null, false, DateTime.UtcNow).Select(f => f.Label));
    }

    [Fact]
    public void Unknown_orders_fall_back_to_the_first()
    {
        Assert.Equal(CaseListOrders.Default, CaseListOrders.Known("nope"));
        Assert.Equal(DrugRouteListOrders.Default, DrugRouteListOrders.Known(null));
        Assert.Equal(DrugRouteListOrders.CategoryKey, DrugRouteListOrders.Sorts(DrugRouteListOrders.Default)[0].Key);
        Assert.Equal(DrugRouteListOrders.GroupedKey, DrugRouteListOrders.Sorts("ware")[0].Key);
    }
}
