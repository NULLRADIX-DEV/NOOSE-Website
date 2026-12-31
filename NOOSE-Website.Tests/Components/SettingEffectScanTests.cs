using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Components;

/// <summary>No sheet asks for a symbol or colour that no page draws; what is stored stays.</summary>
public sealed class SettingEffectScanTests
{
    private static string Read(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components", relative)));

    [Theory]
    [InlineData("Setup/Nr/PublicModuleSheet.razor")]
    [InlineData("Setup/Nr/TagSheet.razor")]
    [InlineData("Pages/Admin/Shared/PublicFaqRubrikDialog.razor")]
    [InlineData("Pages/Admin/Shared/PublicPagesPanel.razor")]
    [InlineData("Pages/Admin/Shared/SystemSettingsPanel.razor")]
    [InlineData("Pages/Handbook/Shared/HandbookChapterDialog.razor")]
    public void No_field_without_effect(string file)
    {
        var text = Read(file);

        Assert.DoesNotContain("IconChoices", text, StringComparison.Ordinal);
        Assert.DoesNotContain(">Symbol", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Label=\"Symbol\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Label=\"Farbe\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("type=\"color\"", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Pages/Admin/Shared/PublicFaqRubrikDialog.razor", "IconName = Value?.IconName")]
    [InlineData("Pages/Admin/Shared/PublicPagesPanel.razor", "IconName = row.IconName")]
    [InlineData("Pages/Admin/Shared/SystemSettingsPanel.razor", "ThemePrimary = _configuration.ThemePrimary")]
    [InlineData("Pages/Admin/Shared/TagsPanel.razor", "RefreshAsync(entry.Tag.Id, name, entry.Tag.Colour, User)")]
    [InlineData("Pages/Handbook/Shared/HandbookChapterDialog.razor", "_description, Preset?.IconName,")]
    public void Saving_keeps_what_is_stored(string file, string kept)
        => Assert.Contains(kept, Read(file), StringComparison.Ordinal);

    [Fact]
    public void The_colour_of_a_warning_names_where_it_shows()
        => Assert.Contains("Label=\"Farbe des Punkts in Discord\"", Read("Common/Shared/WarnhinweisDialog.razor"), StringComparison.Ordinal);
}
