using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Tests.Models;

/// <summary>The page of one dok opens nothing the viewer's list does not hold.</summary>
public sealed class PersonDocPageTests
{
    private static PersonDocDisplay Doc(string id, string personId)
        => new(new PersonDoc { Id = id, PersonId = personId }, null, null, null, null);

    private static readonly IReadOnlyList<PersonDocDisplay> Mine = [Doc("d1", "p1")];

    [Fact]
    public void An_own_dok_opens()
        => Assert.Equal("d1", PersonDocPage.Find(Mine, "p1", "d1")!.Doc.Id);

    [Theory]
    [InlineData("gibt-es-nicht")]
    [InlineData("")]
    [InlineData(null)]
    public void An_unknown_dok_is_refused(string? id)
        => Assert.Null(PersonDocPage.Find(Mine, "p1", id));

    [Fact]
    public void Another_persons_dok_is_refused()
        => Assert.Null(PersonDocPage.Find([.. Mine, Doc("d2", "p2")], "p1", "d2"));

    [Fact]
    public void A_withheld_dok_is_refused()
        => Assert.Null(PersonDocPage.Find([], "p1", "d1"));

    [Fact]
    public void Entries_lead_to_the_page_of_their_dok()
    {
        var entry = Assert.Single(PersonEntries.Docs("p 1", [Doc("d1", "p 1")]));

        Assert.Equal("/personen/p%201?tab=doks&dok=d1", entry.Href);
        Assert.Equal("/personen/p%201?tab=doks", PersonDocPage.List("p 1"));
    }

    [Fact]
    public void The_list_says_which_means_were_used()
    {
        var marked = Doc("d1", "p1");
        marked.Doc.TruthSerum = true;
        marked.Doc.MemoryDeleted = true;

        var entries = PersonEntries.Docs("p1", [marked, Doc("d2", "p1")]);

        Assert.EndsWith(", mit Wahrheitsserum, mit Gedächtnisverlust", entries[0].Sub, StringComparison.Ordinal);
        Assert.DoesNotContain("mit ", entries[1].Sub, StringComparison.Ordinal);
    }
}
