using NOOSE_Website.Models.Activities;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Tests.Models;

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
    public void Every_order_names_a_key_of_the_list_query()
        => OrderKeyScan.Check("AgentActivityService.cs", ActivityRecord.Orders.SelectMany(o => ActivityRecord.Sorts(o.Key)));
}
