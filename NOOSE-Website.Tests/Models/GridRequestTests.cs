using MudBlazor;
using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Models;

/// <summary>Grid state to list request; a TemplateColumn sorts by a random Guid, so pages use PropertyColumns.</summary>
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
