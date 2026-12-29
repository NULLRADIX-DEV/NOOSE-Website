using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>The create link of a record list shows only to who may write.</summary>
public sealed class CreateLinkScanTests
{
    private static string Pages([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components", "Pages"));

    [Theory]
    [InlineData("People/PeopleList.razor", "personen")]
    [InlineData("Factions/FactionsList.razor", "fraktionen")]
    [InlineData("Groups/GroupsList.razor", "personengruppen")]
    [InlineData("Parties/PartiesList.razor", "parteien")]
    [InlineData("DrugRoutes/DrugRoutesList.razor", "drogenrouten")]
    [InlineData("Operations/OperationsList.razor", "operationen")]
    [InlineData("Cases/CasesList.razor", "vorgaenge")]
    [InlineData("Jobs/JobsList.razor", "aufgaben")]
    public void The_create_link_sits_behind_write_access(string page, string route)
    {
        var text = File.ReadAllText(Path.Combine(Pages(), page));

        Assert.Single(Regex.Matches(text, $"href=\"/{route}/neu\""));
        Assert.Matches($@"<AuthorizeView Policy=""@Policies\.WriteAccess""[^>]*>\s*<a class=""[^""]*"" href=""/{route}/neu"">", text);
    }
}
