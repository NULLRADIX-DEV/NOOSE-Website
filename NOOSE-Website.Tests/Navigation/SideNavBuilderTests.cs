using NOOSE_Website.Navigation;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The side list: bundle siblings, page sections and their blocks.</summary>
public class SideNavBuilderTests
{
    private static NavEntry Entry(string key) => NavCatalog.ByKey(key)!;

    private static IReadOnlyList<PageSection> Sections(params string[] slugs)
        => slugs.Select(s => new PageSection(s, s.ToUpperInvariant(), null, null)).ToList();

    [Fact]
    public void Bundle_members_come_before_the_page_sections()
    {
        var siblings = NavAreaCatalog.Members(Entry("eingang"), _ => true);

        var blocks = SideNavBuilder.Build(Entry("bewerbungen"), siblings, "/bewerbungen?tab=sperren",
            Sections("eingang", "sperren"), "sperren", _ => 0);

        Assert.Equal(["Eingang", "Bewerbungen"], blocks.Select(b => b.Title));
        Assert.Equal(["Freigaben", "Bewerbungen", "Tickets"], blocks[0].Links.Select(l => l.Label));
        Assert.Equal("Bewerbungen", Assert.Single(blocks[0].Links, l => l.Current).Label);
        // every member has a badge key
        Assert.All(blocks[0].Links, l => Assert.Equal(0, l.Count));
        Assert.Equal("/bewerbungen?tab=sperren", Assert.Single(blocks[1].Links, l => l.Current).Href);
    }

    [Fact]
    public void Entries_without_a_badge_key_have_no_count()
    {
        var siblings = NavAreaCatalog.Members(Entry("organisationen"), _ => true);

        var block = Assert.Single(SideNavBuilder.Build(Entry("parteien"), siblings, "/parteien", [], null, _ => 7));

        Assert.All(block.Links, l => Assert.Null(l.Count));
    }

    [Fact]
    public void A_single_block_has_no_title()
    {
        var blocks = SideNavBuilder.Build(Entry("personal"), [], "/personal",
            Sections("agenten", "organigramm"), null, _ => 0);

        Assert.Null(Assert.Single(blocks).Title);
    }

    [Fact]
    public void Many_grouped_sections_get_one_block_per_group()
    {
        var sections = Enumerable.Range(0, 45)
            .Select(i => new PageSection($"s{i}", $"S{i}", $"G{i * 10 / 45}", null))
            .ToList();

        var blocks = SideNavBuilder.Build(Entry("einstellungen"), [], "/einstellungen", sections, "s44", _ => 0);

        Assert.Equal(10, blocks.Count);
        Assert.All(blocks, b => Assert.NotNull(b.Title));
        Assert.Equal(45, blocks.Sum(b => b.Links.Count));
        Assert.Equal("S44", Assert.Single(blocks.SelectMany(b => b.Links), l => l.Current).Label);
    }

    [Fact]
    public void An_unknown_slug_marks_the_first_section()
    {
        var block = Assert.Single(SideNavBuilder.Build(Entry("personal"), [], "/personal",
            Sections("agenten", "organigramm"), "nope", _ => 0));

        Assert.True(block.Links[0].Current);
        Assert.False(block.Links[1].Current);
    }
}
