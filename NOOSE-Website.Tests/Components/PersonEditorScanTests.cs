using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Components;

/// <summary>The rebuilt editor and merge page keep their checks and save paths.</summary>
public sealed class PersonEditorScanTests
{
    private static string Components([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components"));

    private static string Source(params string[] parts)
        => File.ReadAllText(Path.Combine([Components(), .. parts])).ReplaceLineEndings("\n");

    private static string Editor() => Source("Pages", "People", "PersonEditor.razor");

    [Theory]
    [InlineData("PersonService.FindDuplicatesAsync(")]
    [InlineData("DuplicateDialog.ShowAsync(")]
    [InlineData("PersonService.CreateAsync(")]
    [InlineData("PersonService.RefreshAsync(Id!, _input, _loaded, _user)")]
    [InlineData("PersonFieldFormat.Rebase(")]
    [InlineData("_clearance.LosesAccess(")]
    [InlineData("TextDraft.DiscardScopeAsync(")]
    [InlineData("DraftKeys.In(DraftScope, \"beschreibung\")")]
    [InlineData("MaySave=\"@(!IsEdit || _user.MayWrite())\"")]
    [InlineData("<UnsavedGuard ")]
    public void The_editor_keeps_its_helpers(string part)
        => Assert.Contains(part, Editor(), StringComparison.Ordinal);

    // Enter must not send anything
    [Fact]
    public void The_editor_has_no_form_to_submit()
        => Assert.DoesNotContain("<form", Editor(), StringComparison.Ordinal);

    [Fact]
    public void The_merge_page_asks_before_it_calls_the_service()
    {
        var page = Source("Pages", "People", "PersonMerge.razor");

        Assert.Contains("@attribute [Authorize(Policy = Policies.LeadershipWrite)]", page, StringComparison.Ordinal);
        var asked = page.IndexOf("ConfirmDialog.ShowAsync(", StringComparison.Ordinal);
        Assert.True(asked > 0 && asked < page.IndexOf("MergeService.MergeAsync(", StringComparison.Ordinal));
    }

    [Fact]
    public void Lists_and_leads_link_the_page_only_for_who_may_merge()
    {
        Assert.Contains("PeoplePages.For(_leadership, _mayMerge)", Source("Pages", "People", "PeopleList.razor"),
            StringComparison.Ordinal);
        Assert.Matches(@"_mayMerge && lead\.SecondaryId is not null\)[\s\S]{0,500}PeoplePages\.MergeHref\(",
            Source("Pages", "Leads", "LeadFeed.razor"));
    }
}
