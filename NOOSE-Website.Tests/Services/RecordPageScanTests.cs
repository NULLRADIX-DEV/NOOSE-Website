using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Record pages log their views only through the open service.</summary>
public sealed class RecordPageScanTests
{
    public static TheoryData<string> Pages => new()
    {
        Path.Combine("Components", "Pages", "People", "PersonDetail.razor"),
        Path.Combine("Components", "Pages", "Factions", "FactionDetail.razor"),
        Path.Combine("Components", "Pages", "Groups", "GroupDetail.razor"),
        Path.Combine("Components", "Pages", "Parties", "PartyDetail.razor"),
        Path.Combine("Components", "Pages", "Cases", "CaseDetail.razor"),
        Path.Combine("Components", "Pages", "Operations", "OperationDetail.razor"),
        Path.Combine("Components", "Pages", "DrugRoutes", "DrugRouteDetail.razor"),
        Path.Combine("Components", "Pages", "Taskforces", "TaskforceDetail.razor"),
    };

    private static string Page(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", relative)));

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

    [Theory]
    [MemberData(nameof(Pages))]
    public void Record_page_logs_only_through_the_open_service(string page)
    {
        var text = Page(page);

        Assert.DoesNotContain("LogViewAsync(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("new Timer(", text, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(text, Regex.Escape("OpenAsync(")));
        Assert.True(LoadsOnlyInTheCircuit(text), "loads before the prerender guard");
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Guard_check_fails_without_the_load_guard(string page)
    {
        const string guarded = "!RendererInfo.IsInteractive || _loadedId == Id";
        var text = Page(page);
        Assert.Contains(guarded, text, StringComparison.Ordinal);

        Assert.False(LoadsOnlyInTheCircuit(text.Replace(guarded, "_loadedId == Id", StringComparison.Ordinal)));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Record_page_shows_the_skeleton_while_loading(string page)
    {
        var text = Page(page);

        Assert.Contains("<RecordHeadSkeleton />", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MudProgressLinear", text, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Header_blocks_take_the_preloaded_state(string page)
    {
        var text = Page(page);
        var blocks = Regex.Matches(text, @"<(TagChips|FollowButton|ChannelShareButton|CompromisedBadge)\b[^>]*>");

        Assert.NotEmpty(blocks);
        Assert.All(blocks, block => Assert.Contains("Preloaded=\"_header\"", block.Value, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Cases", "CaseDetail", "_case", "Description,Summary,ClosingNote")]
    [InlineData("Operations", "OperationDetail", "_operation", "Expiry,Result,Remarks,Legitimation,InvolvedAgencies,Evidence")]
    [InlineData("DrugRoutes", "DrugRouteDetail", "_route", "Description,Findings,Remarks")]
    [InlineData("Taskforces", "TaskforceDetail", "_taskforce", "Purpose,Remarks")]
    public void Long_texts_come_from_the_body_not_the_head(string folder, string page, string field, string names)
    {
        var text = Page(Path.Combine("Components", "Pages", folder, page + ".razor"));

        Assert.Contains("_bodyLoaded", text, StringComparison.Ordinal);
        Assert.All(names.Split(','), name =>
            Assert.DoesNotContain($"{field}.{name}", text, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Factions", "FactionDetail", "MembersPanel")]
    [InlineData("Parties", "PartyDetail", "PartyMembersPanel")]
    public void Members_are_loaded_by_the_page_once(string folder, string page, string panel)
    {
        var text = Page(Path.Combine("Components", "Pages", folder, page + ".razor"));
        var panelText = Page(Path.Combine("Components", "Pages", folder, "Shared", panel + ".razor"));

        Assert.Contains($"<{panel} ", text, StringComparison.Ordinal);
        Assert.Contains("Preloaded=\"", text[text.IndexOf($"<{panel} ", StringComparison.Ordinal)..], StringComparison.Ordinal);
        Assert.Contains("PreloadedList.OrLoadAsync(Preloaded,", panelText, StringComparison.Ordinal);
    }
}
