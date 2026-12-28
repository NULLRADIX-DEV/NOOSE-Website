using NOOSE_Website.Models.Lists;
using MudBlazor;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Tests.Models;

/// <summary>Grid state to list request.</summary>
public class GridRequestTests
{
    private sealed record Row(string Name);

    private static SortDefinition<Row> Sort(string by, bool desc, int index)
        => new(by, desc, index, _ => 0);

    [Fact]
    public void GridRequest_maps_page_size_sorts_in_index_order()
    {
        var state = new GridState<Row>
        {
            Page = 3,
            PageSize = 25,
            SortDefinitions = [Sort("b", true, 1), Sort("a", false, 0)],
        };

        var request = GridRequest.From(state, "x");

        Assert.Equal(3, request.Page);
        Assert.Equal(25, request.PageSize);
        Assert.Equal("x", request.Search);
        Assert.Equal(["a", "b"], request.Sorts.Select(s => s.Key));
        Assert.Equal([false, true], request.Sorts.Select(s => s.Descending));
    }

    [Fact]
    public void GridRequest_clamps_page_size()
    {
        var request = GridRequest.From(new GridState<Row> { PageSize = 500 }, null);
        Assert.Equal(200, request.PageSize);
    }

    [Fact]
    public void GridRequest_maps_property_names_to_keys()
    {
        var state = new GridState<Row> { SortDefinitions = [Sort("CaseNumber", false, 0), Sort("Other", true, 1)] };
        var map = new Dictionary<string, string> { ["CaseNumber"] = "aktenzeichen" };

        var request = GridRequest.From(state, null, map);

        Assert.Equal(["aktenzeichen", "Other"], request.Sorts.Select(s => s.Key));
    }
}

internal static class SortKeyScan
{
    public static void EveryPropertyColumnHasKey(string folder, string page, string rowType)
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "NOOSE-Website", "Components", "Pages", folder, page)))
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir!, "NOOSE-Website", "Components", "Pages", folder, page));

        var props = System.Text.RegularExpressions.Regex.Matches(text, @"<PropertyColumn Property=""x => x\.(\w+)""(?![^>]*Sortable=""false"")")
            .Select(m => m.Groups[1].Value).ToList();

        Assert.NotEmpty(props);
        foreach (var prop in props)
        {
            Assert.Contains($"[nameof({rowType}.{prop})] =", text);
        }
        Assert.DoesNotContain("<TemplateColumn", text);
    }
}

public class CasesListSortKeyTests
{
    [Fact]
    public void Every_order_names_a_key_of_the_list_query()
        => OrderKeyScan.Check("CaseService.cs", CaseListOrders.All.SelectMany(o => CaseListOrders.Sorts(o.Key)));
}

public class GroupsListSortKeyTests
{
    [Fact]
    public void Every_order_names_a_key_of_the_list_query()
        => OrderKeyScan.Check("PersonGroupService.cs", OrgListOrders.All.SelectMany(o => OrgListOrders.Sorts(o.Key)));
}

public class PartiesListSortKeyTests
{
    [Fact]
    public void Every_order_names_a_key_of_the_list_query()
        => OrderKeyScan.Check("PartyService.cs", OrgListOrders.All.SelectMany(o => OrgListOrders.Sorts(o.Key)));
}

internal static class OrderKeyScan
{
    // the rebuilt lists have orders instead of sortable columns
    public static void Check(string service, IEnumerable<ListSort> sorts)
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "NOOSE-Website", "Services", service)))
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir!, "NOOSE-Website", "Services", service));

        var keys = sorts.Select(s => s.Key).ToList();

        Assert.NotEmpty(keys);
        Assert.All(keys, key => Assert.Contains($".Add(\"{key}\",", text));
    }
}

public class DrugRoutesListSortKeyTests
{
    [Fact]
    public void Every_order_names_a_key_of_the_list_query()
        => OrderKeyScan.Check("DrugRouteService.cs", DrugRouteListOrders.All.SelectMany(o => DrugRouteListOrders.Sorts(o.Key)));
}

public class AgentActivityListSortKeyTests
{
    [Fact]
    public void Every_sortable_property_column_has_a_sort_key()
        => SortKeyScan.EveryPropertyColumnHasKey("Activities", "AgentActivityList.razor", "ActivityListRow");
}
