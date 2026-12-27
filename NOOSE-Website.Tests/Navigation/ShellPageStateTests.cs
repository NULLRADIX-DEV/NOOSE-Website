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

    [Fact]
    public void Layout_marks_are_restored_on_dispose()
    {
        var state = new ShellPageState();
        Assert.True(state.Wide);
        Assert.False(state.LargeStage);
        Assert.False(state.Public);

        using (state.UseLargeStage())
        {
            Assert.True(state.LargeStage);
            Assert.False(state.Wide);
            Assert.Equal(ShellPageState.RecordView, state.View);
        }
        using (state.UsePublic())
        {
            Assert.True(state.Public);
        }
        using (state.UseColumn())
        {
            Assert.False(state.Wide);
            using (state.UseWide())
            {
                Assert.True(state.Wide);
            }
            Assert.False(state.Wide);
        }

        Assert.True(state.Wide);
        Assert.False(state.LargeStage);
        Assert.False(state.Public);
        Assert.Null(state.View);
    }
}
