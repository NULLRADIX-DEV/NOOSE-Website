using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The section fade only plays after the first real switch.</summary>
public sealed class RailSwitchStateTests
{
    [Fact]
    public void Section_fade_class_is_only_set_after_a_switch()
    {
        var state = new RailSwitchState();
        Assert.False(state.Switched);

        state.Observe("akte");
        Assert.False(state.Switched);

        state.Observe("akte");
        Assert.False(state.Switched);

        state.Observe("notizen");
        Assert.True(state.Switched);

        state.Observe("notizen");
        Assert.True(state.Switched);
    }

    [Fact]
    public void Missing_key_never_counts_as_a_switch()
    {
        var state = new RailSwitchState();

        state.Observe(null);
        state.Observe(null);

        Assert.False(state.Switched);
    }

    [Fact]
    public void Seeded_default_then_other_key_is_a_switch()
    {
        var state = new RailSwitchState();

        state.Observe("erste");
        state.Observe("erste");
        Assert.False(state.Switched);

        state.Observe("zweite");
        Assert.True(state.Switched);
    }

    [Fact]
    public void Direction_follows_the_section_order()
    {
        var state = new RailSwitchState();
        state.Observe("a", 0);

        state.Observe("c", 2);
        Assert.False(state.Backwards);

        state.Observe("b", 1);
        Assert.True(state.Backwards);
    }

    [Fact]
    public void Unknown_index_is_never_backwards()
    {
        var state = new RailSwitchState();
        state.Observe("a", 3);
        state.Observe("b", -1);
        Assert.False(state.Backwards);

        var other = new RailSwitchState();
        other.Observe("a", -1);
        other.Observe("b", 1);
        Assert.False(other.Backwards);
    }
}
