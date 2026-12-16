using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Record pages log their views only through the open service.</summary>
public sealed class RecordPageScanTests
{
    private static string Page(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", relative)));

    [Fact]
    public void Person_detail_logs_only_through_the_open_service()
    {
        var text = Page(Path.Combine("Components", "Pages", "People", "PersonDetail.razor"));

        Assert.DoesNotContain("LogViewAsync(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("new Timer(", text, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(text, Regex.Escape("OpenAsync(")));
        var interactive = text.IndexOf("RendererInfo.IsInteractive", StringComparison.Ordinal);
        Assert.True(interactive >= 0, "no prerender guard");
        Assert.True(interactive < text.IndexOf("OpenAsync(", StringComparison.Ordinal), "loads before the prerender guard");
    }
}
