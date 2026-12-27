using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Navigation;

public sealed class QuickCreateRulesTests
{
    [Theory]
    [InlineData("/personen", true)]
    [InlineData("/personen/abc", true)]
    [InlineData("/personen/abc?tab=historie", true)]
    [InlineData("/personen/neu", false)]
    [InlineData("/personen/zusammenfuehren", false)]
    [InlineData("/personen/abc/bearbeiten", false)]
    [InlineData("/personen/abc/druck", false)]
    [InlineData("/dashboard", false)]
    public void Shows_on_lists_and_records_only(string path, bool shows)
        => Assert.Equal(shows, QuickCreateRules.Shows(path));

    [Theory]
    [InlineData("fraktionen", true)]
    [InlineData("vorgaenge/abc", true)]
    [InlineData("/Operationen/ABC/", true)]
    [InlineData("/personen#steckbrief", true)]
    [InlineData("/fraktionen/papierkorb", false)]
    [InlineData("/vorgaenge/neu?vorlage=1", false)]
    [InlineData("/operationen/abc/druck?x=1", false)]
    [InlineData("/personengruppen", false)]
    [InlineData("/urkunden/ehrung/abc", false)]
    [InlineData("/", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Shows_ignores_query_case_and_slashes(string? path, bool shows)
        => Assert.Equal(shows, QuickCreateRules.Shows(path));
}
