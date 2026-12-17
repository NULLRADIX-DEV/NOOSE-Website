using MudBlazor;
using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Navigation;

public sealed class ActionDropToneTests
{
    [Theory]
    [InlineData(nameof(Icons.Material.Filled.Delete), Color.Error)]
    [InlineData(nameof(Icons.Material.Filled.Close), Color.Error)]
    [InlineData(nameof(Icons.Material.Filled.RestoreFromTrash), Color.Success)]
    [InlineData(nameof(Icons.Material.Filled.Edit), Color.Primary)]
    public void Known_icons_keep_their_colour(string icon, Color expected)
    {
        var svg = (string)typeof(Icons.Material.Filled).GetField(icon)!.GetValue(null)!;

        Assert.Equal(expected, ActionDrop.Tones[svg]);
    }

    [Fact]
    public void Neutral_icons_stay_default()
    {
        Assert.False(ActionDrop.Tones.ContainsKey(Icons.Material.Filled.Print));
        Assert.False(ActionDrop.Tones.ContainsKey(Icons.Material.Filled.Archive));
    }
}
