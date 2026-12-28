using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Regulation;

namespace NOOSE_Website.Tests.Models;

/// <summary>Addresses and lists of the service regulation.</summary>
public sealed class RegulationPagesTests
{
    private const string First = "11111111aaaa";
    private const string Second = "22222222bbbb";

    private static readonly DateOnly Today = new(2026, 12, 28);

    private static RegulationParagraphRow Row(string id, string section, bool open = false, bool repealed = false, int from = -5, int? valid = 2)
        => new(id, section, $"Absatz {id}", RegulationAudience.Bureau, 2, 1, 2, "<p>Eins</p><p>Zwei</p>", Today.AddDays(from),
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), valid, open, repealed, null, null, false);

    private static readonly RegulationDocument Document = new(
        [
            new(First, null, "Vorwort", true, [Row("p1", First)]),
            new(Second, 1, "Im Dienst", false, [Row("p2", Second, open: true), Row("p3", Second)]),
        ],
        [Row("alt", Second, repealed: true)], new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), false, false);

    [Theory]
    [InlineData(null, null, null, RegulationShow.Overview, null)]
    // links of before
    [InlineData("vorschriften", null, null, RegulationShow.Overview, null)]
    [InlineData("vorschriften", null, "p3", RegulationShow.Section, Second)]
    [InlineData("a-11111111", null, null, RegulationShow.Section, First)]
    [InlineData(null, "a-22222222", null, RegulationShow.Section, Second)]
    [InlineData("aufgehoben", null, null, RegulationShow.Repealed, null)]
    [InlineData(null, null, "alt", RegulationShow.Repealed, null)]
    [InlineData("a-99999999", null, "weg", RegulationShow.Overview, null)]
    public void Every_address_leads_to_its_place(string? tab, string? section, string? paragraph, RegulationShow show, string? expected)
    {
        var place = RegulationPages.Find(Document, tab, section, paragraph, mayTrash: false);

        Assert.Equal(show, place.Show);
        Assert.Equal(expected, place.Section?.Id);
    }

    [Fact]
    public void The_trash_opens_only_for_those_who_may_see_it()
    {
        Assert.Equal(RegulationShow.Trash, RegulationPages.Find(Document, RegulationPages.Trash, null, null, mayTrash: true).Show);
        Assert.Equal(RegulationShow.Overview, RegulationPages.Find(Document, RegulationPages.Trash, null, null, mayTrash: false).Show);
    }

    [Fact]
    public void A_paragraph_is_linked_where_it_stands()
    {
        Assert.Equal("/dienstverordnung?abschnitt=a-22222222&absatz=p2", RegulationPages.InPlace(Document.Sections[1].Paragraphs[0]));
        Assert.Equal("/dienstverordnung?tab=aufgehoben&absatz=alt&q=im%20Dienst", RegulationPages.InPlace(Document.Repealed[0], " im Dienst "));
    }

    [Theory]
    [InlineData(-5, 2, "Fassung 2, gilt seit dem 23.12.2026.")]
    [InlineData(3, 1, "Fassung 2, gilt ab dem 31.12.2026. Bis dahin gilt Fassung 1.")]
    [InlineData(3, null, "Fassung 2, gilt ab dem 31.12.2026. Bis dahin gilt keine Fassung.")]
    public void A_version_says_when_it_holds(int from, int? valid, string expected)
        => Assert.Equal(expected, RegulationPages.Validity(Row("x", First, from: from, valid: valid), Today));

    [Fact]
    public void The_overview_lists_what_waits_and_what_changed()
    {
        Assert.Equal("/dienstverordnung/absatz/p2", Assert.Single(RegulationPages.Open(Document)).Href);
        Assert.Equal(3, RegulationPages.Changed(Document).Count);
        Assert.DoesNotContain(RegulationPages.Changed(Document), e => e.Href!.EndsWith("alt", StringComparison.Ordinal));
        Assert.Equal(["1 Absatz", "1 neu"], RegulationPages.Sections(Document).Select(e => e.Sub));
        Assert.Equal("Ein Absatz wartet auf deine Kenntnisnahme.", RegulationPages.Waiting(1));
        Assert.Equal("12 Absätze warten auf deine Kenntnisnahme.", RegulationPages.Waiting(12));
        Assert.Equal("Gerade wartet nichts auf dich.", RegulationPages.Waiting(0));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    // nobody owes a repealed paragraph
    [InlineData(true, true, false)]
    public void Who_has_read_it_is_listed_only_for_those_allowed(bool quota, bool repealed, bool listed)
    {
        var view = new RegulationParagraphView(Row("p2", Second, repealed: repealed), 1, "Im Dienst", 2, "<p>x</p>", [], false, null, null, null, null, quota);

        var links = RegulationPages.Of(view, quota);

        Assert.Equal(listed, links.Any(l => l.Slug == RegulationPages.Receipts));
        Assert.Equal(listed ? "Kenntnisnahme" : "Lesen", RegulationPages.Find(links, RegulationPages.Receipts).Name);
    }
}
