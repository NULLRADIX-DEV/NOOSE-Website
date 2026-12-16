using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Record pages log their views only through the open service.</summary>
public sealed class RecordPageScanTests
{
    private static string Page(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", relative)));

    private static string PersonDetail() => Page(Path.Combine("Components", "Pages", "People", "PersonDetail.razor"));

    /// <summary>The prerender guard of the parameter load comes before the open call.</summary>
    private static bool LoadsOnlyInTheCircuit(string text)
    {
        var load = text.IndexOf("OnParametersSetAsync()", StringComparison.Ordinal);
        if (load < 0)
        {
            return false;
        }
        var guard = text.IndexOf("RendererInfo.IsInteractive", load, StringComparison.Ordinal);
        var open = text.IndexOf("OpenAsync(", StringComparison.Ordinal);
        return guard >= 0 && open >= 0 && guard < open;
    }

    [Fact]
    public void Person_detail_logs_only_through_the_open_service()
    {
        var text = PersonDetail();

        Assert.DoesNotContain("LogViewAsync(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("new Timer(", text, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(text, Regex.Escape("OpenAsync(")));
        Assert.True(LoadsOnlyInTheCircuit(text), "loads before the prerender guard");
    }

    [Fact]
    public void Guard_check_fails_without_the_load_guard()
    {
        const string guarded = "!RendererInfo.IsInteractive || _loadedId == Id";
        var text = PersonDetail();
        Assert.Contains(guarded, text, StringComparison.Ordinal);

        Assert.False(LoadsOnlyInTheCircuit(text.Replace(guarded, "_loadedId == Id", StringComparison.Ordinal)));
    }
}
