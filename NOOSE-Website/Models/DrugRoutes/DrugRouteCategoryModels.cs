namespace NOOSE_Website.Models.DrugRoutes;

/// <summary>One category of routes with the routes this viewer sees in it.</summary>
/// <param name="Routes">Routes in the stock.</param>
/// <param name="Archived">Routes in the archive.</param>
public sealed record DrugRouteCategoryRow(string Id, string Name, int Routes, int Archived);

/// <summary>The categories in their order; what a partner may not see is not in it.</summary>
/// <param name="Without">Routes in the stock without a category.</param>
public sealed record DrugRouteCategoryList(IReadOnlyList<DrugRouteCategoryRow> Categories, int Without)
{
    public static DrugRouteCategoryList Empty { get; } = new([], 0);
}
