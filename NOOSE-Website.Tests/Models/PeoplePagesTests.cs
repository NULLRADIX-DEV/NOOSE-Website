using NOOSE_Website.Models.People;

namespace NOOSE_Website.Tests.Models;

/// <summary>Pages beside the people list and the merge page's words.</summary>
public sealed class PeoplePagesTests
{
    private static string[] Names(bool leadership, bool mayMerge)
        => PeoplePages.For(leadership, mayMerge).Select(p => p.Name).ToArray();

    [Fact]
    public void Each_viewer_gets_the_pages_they_may_open()
    {
        Assert.Equal(["Personen", "Papierkorb", "Zusammenführen"], Names(leadership: true, mayMerge: true));
        // the demo account leads but only reads
        Assert.Equal(["Personen", "Papierkorb"], Names(leadership: true, mayMerge: false));
        Assert.Equal(["Personen"], Names(leadership: false, mayMerge: false));
    }

    [Theory]
    [InlineData(null, null, "/personen/zusammenfuehren")]
    [InlineData("a", "b", "/personen/zusammenfuehren?von=a&nach=b")]
    [InlineData("a", null, "/personen/zusammenfuehren?von=a")]
    [InlineData(" ", "b&c", "/personen/zusammenfuehren?nach=b%26c")]
    public void The_merge_address_carries_the_chosen_records(string? source, string? target, string expected)
        => Assert.Equal(expected, PeoplePages.MergeHref(source, target));

    [Fact]
    public void The_sentence_names_who_goes_and_who_stays()
        => Assert.Equal(
            "Silas wird zum Decknamen von Dante. Alle Einträge ziehen um, die alte Akte liegt danach im Papierkorb.",
            MergeWording.Happens("Silas", "Dante"));
}
