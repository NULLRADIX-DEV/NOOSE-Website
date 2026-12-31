using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Models;

public class RowViewTests
{
    [Theory]
    [InlineData("Treffen am Hafen", "Fuchs", "Treffen am Hafen", null)]
    [InlineData("Dachs", "26 Ereignisse.", "26 Ereignisse.", null)]
    [InlineData("Dachs", "Reminder angelegt, System", "Reminder angelegt", null)]
    [InlineData("Dachs", "Fuchs", "Am Hafen gesehen", "Am Hafen gesehen")]
    [InlineData("Dachs", "Fuchs", "", "")]
    public void The_phone_line_repeats_nothing(string name, string place, string summary, string? expected)
    {
        var row = new RowView("1", "/a", name, null, place, null, null, false, null, Scenes.Figure("schrift"), new PreviewView(summary, null, []));

        Assert.Equal(expected, row.Under);
    }
}
