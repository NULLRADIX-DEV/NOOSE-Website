using MudBlazor;
using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Models;

/// <summary>Grid state to list request; a TemplateColumn sorts by a random Guid.</summary>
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

public class PeopleListSortKeyTests
{
    [Fact]
    public void Every_property_column_has_a_sort_key()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "NOOSE-Website", "Components", "Pages", "People", "PeopleList.razor")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir!, "NOOSE-Website", "Components", "Pages", "People", "PeopleList.razor"));

        var props = System.Text.RegularExpressions.Regex.Matches(text, @"<PropertyColumn Property=""x => x\.(\w+)""")
            .Select(m => m.Groups[1].Value).ToList();

        Assert.NotEmpty(props);
        foreach (var prop in props)
        {
            Assert.Contains($"[nameof(PersonListRow.{prop})] =", text);
        }
    }
}

public class FactionsListSortKeyTests
{
    [Fact]
    public void Every_property_column_has_a_sort_key()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "NOOSE-Website", "Components", "Pages", "Factions", "FactionsList.razor")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir!, "NOOSE-Website", "Components", "Pages", "Factions", "FactionsList.razor"));

        var props = System.Text.RegularExpressions.Regex.Matches(text, @"<PropertyColumn Property=""x => x\.(\w+)""")
            .Select(m => m.Groups[1].Value).ToList();

        Assert.NotEmpty(props);
        foreach (var prop in props)
        {
            Assert.Contains($"[nameof(FactionListRow.{prop})] =", text);
        }
    }
}

public class CasesListSortKeyTests
{
    [Fact]
    public void Every_property_column_has_a_sort_key()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "NOOSE-Website", "Components", "Pages", "Cases", "CasesList.razor")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir!, "NOOSE-Website", "Components", "Pages", "Cases", "CasesList.razor"));

        var props = System.Text.RegularExpressions.Regex.Matches(text, @"<PropertyColumn Property=""x => x\.(\w+)""")
            .Select(m => m.Groups[1].Value).ToList();

        Assert.NotEmpty(props);
        foreach (var prop in props)
        {
            Assert.Contains($"[nameof(CaseListRow.{prop})] =", text);
        }
        Assert.DoesNotContain("<TemplateColumn", text);
    }
}

public class OperationsListSortKeyTests
{
    [Fact]
    public void Every_property_column_has_a_sort_key()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "NOOSE-Website", "Components", "Pages", "Operations", "OperationsList.razor")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir!, "NOOSE-Website", "Components", "Pages", "Operations", "OperationsList.razor"));

        var props = System.Text.RegularExpressions.Regex.Matches(text, @"<PropertyColumn Property=""x => x\.(\w+)""")
            .Select(m => m.Groups[1].Value).ToList();

        Assert.NotEmpty(props);
        foreach (var prop in props)
        {
            Assert.Contains($"[nameof(OperationListRow.{prop})] =", text);
        }
        Assert.DoesNotContain("<TemplateColumn", text);
    }
}
