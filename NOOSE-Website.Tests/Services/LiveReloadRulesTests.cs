using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Which events reload the tip and ticket lists.</summary>
public class LiveReloadRulesTests
{
    private static readonly IReadOnlySet<string> Listed = new HashSet<string> { "a", "b" };

    [Fact]
    public void Known_row_event_affects_the_list()
    {
        Assert.True(LiveReloadRules.Affects(Listed, "a", true, TipMessageAudience.Buerger));
        Assert.True(LiveReloadRules.Affects(Listed, "a", false, TicketMessageAudience.Buerger));
    }

    [Fact]
    public void Unknown_row_event_affects_the_list()
    {
        Assert.True(LiveReloadRules.Affects(Listed, "new", false, TipMessageAudience.Intern));
        Assert.True(LiveReloadRules.Affects(Listed, "new", false, TicketMessageAudience.Intern));
    }

    [Fact]
    public void Event_without_audience_affects_the_list()
    {
        Assert.True(LiveReloadRules.Affects(Listed, "a", false, (TipMessageAudience?)null));
        Assert.True(LiveReloadRules.Affects(Listed, "new", false, (TicketMessageAudience?)null));
    }

    [Fact]
    public void Internal_note_event_never_hides_a_listed_change()
    {
        // Intern tags real changes
        Assert.True(LiveReloadRules.Affects(Listed, "a", false, TipMessageAudience.Intern));
        Assert.True(LiveReloadRules.Affects(Listed, "a", false, TicketMessageAudience.Intern));
    }
}
