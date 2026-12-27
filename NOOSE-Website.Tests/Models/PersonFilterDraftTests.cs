using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Tests.Models;

/// <summary>"Genauer filtern" opened and confirmed unchanged.</summary>
public sealed class PersonFilterDraftTests
{
    private static IEnumerable<T?> OrNone<T>() where T : struct, Enum
        => Enum.GetValues<T>().Select(v => (T?)v).Prepend(null);

    [Fact]
    public void Every_filter_of_an_internal_viewer_survives_the_sheet()
    {
        var filters =
            from classification in OrNone<Classification>()
            from recency in OrNone<RecencyLevel>()
            from archive in Enum.GetValues<ArchiveFilter>()
            from secrecy in OrNone<DocumentClassification>()
            from keeper in OrNone<KeeperFilter>()
            from wanted in new[] { false, true }
            select new PersonListFilter(classification, recency, archive, secrecy, keeper, wanted);

        Assert.All(filters, f => Assert.Equal(f, PersonFilterDraft.From(f).ToFilter(partner: false)));
    }

    [Fact]
    public void Partners_get_neither_keeper_nor_wanted_back()
    {
        var draft = PersonFilterDraft.From(new PersonListFilter(Keeper: KeeperFilter.Mine, Wanted: true));

        Assert.Equal(new PersonListFilter(), draft.ToFilter(partner: true));
    }
}
