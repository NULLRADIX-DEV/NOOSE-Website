using MudBlazor.Utilities;
using NOOSE_Website.Theme;

namespace NOOSE_Website.Tests.Services;

/// <summary>The internal theme holds the design tokens and no status colours.</summary>
public class NullradixThemeTests
{
    private static string Hex(MudColor colour) => colour.ToString(MudColorOutputFormats.Hex).ToLowerInvariant();

    [Fact]
    public void Palette_uses_the_tokens_and_no_status_colours()
    {
        var p = NullradixTheme.Theme.PaletteDark;

        Assert.Equal("#0c0c0d", Hex(p.Background));
        Assert.Equal("#fafafb", Hex(p.Primary));
        Assert.Equal("#0c0c0d", Hex(p.PrimaryContrastText));
        Assert.Equal(Hex(p.Primary), Hex(p.Error));
        Assert.Equal(Hex(p.Primary), Hex(p.Warning));
        Assert.Equal(Hex(p.Primary), Hex(p.Success));
    }
}
