using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Edit, print and trash pages never reach the recently visited list.</summary>
public class RecentsRulesTests
{
    [Theory]
    [InlineData("personen/abc/bearbeiten")]
    [InlineData("personen/abc/druck")]
    [InlineData("personen/abc/papierkorb")]
    [InlineData("personen/neu")]
    [InlineData("personen/zusammenfuehren")]
    [InlineData("suche")]
    [InlineData("admin/x")]
    [InlineData("")]
    public void Skipped_pages(string path) => Assert.True(RecentsRules.ShouldSkip(path));

    [Theory]
    [InlineData("personen")]
    [InlineData("personen/abc")]
    public void Kept_pages(string path) => Assert.False(RecentsRules.ShouldSkip(path));
}
