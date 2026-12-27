using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Navigation;

public sealed class ShellPageStateTests
{
    [Fact]
    public void Column_carries_the_view_until_disposed()
    {
        var state = new ShellPageState();
        var changes = 0;
        state.Changed += () => changes++;

        Assert.Null(state.View);
        using (state.UseColumn(ShellPageState.RecordView))
        {
            Assert.True(state.UsesColumn);
            Assert.Equal("akte", state.View);
        }

        Assert.False(state.UsesColumn);
        Assert.Null(state.View);
        Assert.Equal(2, changes);
    }
}
