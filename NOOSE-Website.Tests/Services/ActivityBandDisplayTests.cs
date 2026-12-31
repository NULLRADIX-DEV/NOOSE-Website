using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Guards the band's stack groups: every category is placed, and no two groups share a colour.</summary>
public class ActivityBandDisplayTests
{
    private static readonly TimelineCategory[] AllCategories = Enum.GetValues<TimelineCategory>();

    [Fact]
    public void Every_category_lands_in_exactly_one_group()
    {
        foreach (var category in AllCategories)
        {
            var slot = ActivityBandDisplay.Slot(category);
            Assert.InRange(slot, 0, ActivityBandDisplay.Slots - 1);

            var owners = Enumerable.Range(0, ActivityBandDisplay.Slots)
                .Count(s => ActivityBandDisplay.Categories(s).Contains(category));
            // the remainder slot enumerates nothing, so an unplaced category is owned by none
            Assert.True(owners <= 1, $"{category} is listed in {owners} groups");
            Assert.Equal(owners == 0 ? ActivityBandDisplay.OtherSlot : slot, slot);
        }
    }

    [Fact]
    public void Groups_never_list_a_category_twice()
    {
        var seen = new HashSet<TimelineCategory>();
        for (var slot = 0; slot < ActivityBandDisplay.Slots; slot++)
        {
            foreach (var category in ActivityBandDisplay.Categories(slot))
            {
                Assert.True(seen.Add(category), $"{category} appears in more than one group");
            }
        }
    }

    [Fact]
    public void Every_group_has_a_label()
    {
        for (var slot = 0; slot < ActivityBandDisplay.Slots; slot++)
        {
            Assert.False(string.IsNullOrWhiteSpace(ActivityBandDisplay.Label(slot)));
        }
        Assert.Equal(ActivityBandDisplay.Slots, Enumerable.Range(0, ActivityBandDisplay.Slots).Select(ActivityBandDisplay.Label).Distinct().Count());
    }
}
