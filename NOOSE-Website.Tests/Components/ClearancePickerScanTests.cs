using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>Every place that sets, shows or filters a clearance level goes through the shared parts.</summary>
/// <remarks>Reads the source.</remarks>
public sealed partial class ClearancePickerScanTests
{
    /// <summary>Markup files with a level field, each with the file that saves it.</summary>
    public static TheoryData<string, string> Editors => new()
    {
        { "Cases/Shared/CaseForm.razor", "Cases/CaseEditor.razor" },
        // factions, person groups and parties share one frame
        { "../Organisations/Nr/OrgEditorFrame.razor", "../Organisations/Nr/OrgEditorFrame.razor" },
        { "Operations/OperationEditor.razor", "Operations/OperationEditor.razor" },
        { "DrugRoutes/Shared/DrugRouteForm.razor", "DrugRoutes/DrugRouteEditor.razor" },
        { "People/PersonEditor.razor", "People/PersonEditor.razor" },
        { "Documents/DocumentEditor.razor", "Documents/DocumentEditor.razor" },
        { "Documents/Shared/LibraryFileDialog.razor", "Documents/Shared/LibraryFileDialog.razor" },
        { "Documents/Shared/GoogleImportDialog.razor", "Documents/Shared/GoogleImportDialog.razor" },
    };

    public static TheoryData<string> ServerLists => new()
    {
        "Cases/CasesList.razor", "DrugRoutes/DrugRoutesList.razor",
    };

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components"));

    private static string Page(string name) => File.ReadAllText(Path.Combine(Root(), "Pages", name));

    private static List<(string Name, string Text)> AllRazor()
    {
        var files = Directory.EnumerateFiles(Root(), "*.razor", SearchOption.AllDirectories)
            .Select(f => (Path.GetFileName(f), File.ReadAllText(f))).ToList();
        // guards the path
        Assert.True(files.Count > 300, $"only {files.Count} files found");
        return files;
    }

    [Theory]
    [MemberData(nameof(Editors))]
    public void Every_editor_uses_the_one_picker_and_sends_through_its_draft(string form, string editor)
    {
        Assert.Single(Regex.Matches(Page(form), "<ClearancePicker "));
        Assert.Contains("ListToSend(", Page(editor), StringComparison.Ordinal);
        if (!editor.EndsWith("GoogleImportDialog.razor", StringComparison.Ordinal))
        {
            // imports start new
            Assert.Contains("ClearancePrompt.BeforeSaveAsync(", Page(editor), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void No_level_select_is_left_outside_the_picker()
    {
        var hits = AllRazor().Where(f => LevelSelect().IsMatch(f.Text)).Select(f => f.Name);

        Assert.Equal(["ClearancePicker.razor"], hits);
    }

    [Fact]
    public void Options_and_legal_note_come_from_the_shared_parts()
    {
        var files = AllRazor();

        Assert.Empty(files.Where(f => f.Text.Contains("AssignableOptions(", StringComparison.Ordinal)).Select(f => f.Name));
        Assert.Equal(["ClearancePicker.razor"], files
            .Where(f => f.Text.Contains("DocumentClassificationDisplay.ViolationHint", StringComparison.Ordinal)).Select(f => f.Name));
    }

    [Fact]
    public void Inline_editing_opens_the_same_picker()
    {
        foreach (var (card, page) in new[]
                 {
                     ("Cases/Shared/CaseCard.razor", "Cases/CaseDetail.razor"),
                     ("DrugRoutes/Shared/DrugRouteCard.razor", "DrugRoutes/DrugRouteDetail.razor"),
                 })
        {
            Assert.DoesNotContain("Field.SecrecyLevel", Page(card), StringComparison.Ordinal);
            Assert.Contains("<InlineClearance ", Page(card), StringComparison.Ordinal);
            Assert.Contains("InlineRecord.EditClearanceAsync(", Page(page), StringComparison.Ordinal);
        }
        // the person record writes the level as a fact and edits it under "Mehr"
        Assert.Matches(@"@if \(_mayInline\)[\s\S]{0,400}@onclick=""EditClearanceAsync""", Page("People/PersonDetail.razor"));
        Assert.Contains("InlineRecord.EditClearanceAsync(", Page("People/PersonDetail.razor"), StringComparison.Ordinal);
        // the organisation records the same way, through their shared frame
        Assert.Matches(@"@if \(_mayInline\)[\s\S]{0,400}@onclick=""EditClearanceAsync""", Page("../Organisations/Nr/OrgRecordFrame.razor"));
        Assert.Contains("InlineRecord.EditClearanceAsync(", Page("Factions/FactionDetail.razor"), StringComparison.Ordinal);
        Assert.Contains("InlineRecord.EditClearanceAsync(", Page("../Organisations/Nr/PlainOrgRecord.razor"), StringComparison.Ordinal);
        // the operation record the same way
        Assert.Matches(@"@if \(_mayInline\)[\s\S]{0,400}@onclick=""EditClearanceAsync""", Page("Operations/OperationDetail.razor"));
        Assert.Contains("InlineRecord.EditClearanceAsync(", Page("Operations/OperationDetail.razor"), StringComparison.Ordinal);
        Assert.Contains("ClearanceDialog.ShowAsync(", File.ReadAllText(Path.Combine(Root(), "Common", "Shared", "InlineRecord.cs")),
            StringComparison.Ordinal);
        Assert.Contains("<ClearancePicker ", File.ReadAllText(Path.Combine(Root(), "Common", "Shared", "ClearanceDialog.razor")),
            StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(ServerLists))]
    public void Every_server_list_filters_in_its_query(string list)
    {
        var text = Page(list);

        Assert.Single(Regex.Matches(text, "<ClearanceFilter "));
        Assert.Matches(@"new \w+ListQuery\([^;]*Secrecy: _secrecy\);", text);
        if (text.Contains("QueryState.", StringComparison.Ordinal))
        {
            Assert.Contains("(\"freigabe\", _secrecy?.ToString())", text, StringComparison.Ordinal);
            Assert.Contains("ClearanceFilter.Readable(QueryState.ReadEnum<DocumentClassification>(query, \"freigabe\"), _user)", text,
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_people_list_offers_only_readable_levels_and_filters_in_its_query()
    {
        var text = Page("People/PeopleList.razor");

        Assert.Contains("ClearanceFilter.Readable(QueryState.ReadEnum<DocumentClassification>(query, \"freigabe\"), _user)", text,
            StringComparison.Ordinal);
        Assert.Contains("(\"freigabe\", _filter.Secrecy?.ToString())", text, StringComparison.Ordinal);
        Assert.Contains("ClearanceScope.From(_user).ReadableOptions()", text, StringComparison.Ordinal);
        Assert.Contains("_filter.Query(request, _meId)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_operation_list_offers_only_readable_levels_and_filters_in_its_query()
    {
        var text = Page("Operations/OperationsList.razor");

        Assert.Contains("ClearanceFilter.Readable(QueryState.ReadEnum<DocumentClassification>(query, \"freigabe\"), _user)", text,
            StringComparison.Ordinal);
        Assert.Contains("(\"freigabe\", _filter.Secrecy?.ToString())", text, StringComparison.Ordinal);
        Assert.Contains("ClearanceScope.From(_user).ReadableOptions()", text, StringComparison.Ordinal);
        Assert.Contains("_filter.Query(request, _meId)", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Factions/FactionsList.razor")]
    [InlineData("Groups/GroupsList.razor")]
    [InlineData("Parties/PartiesList.razor")]
    public void The_organisation_lists_offer_only_readable_levels_and_filter_in_their_query(string list)
    {
        var text = Page(list);

        Assert.Contains("ClearanceFilter.Readable(QueryState.ReadEnum<DocumentClassification>(query, \"freigabe\"), user)", text,
            StringComparison.Ordinal);
        Assert.Contains("(\"freigabe\", filter.Secrecy?.ToString())", text, StringComparison.Ordinal);
        Assert.Contains("ClearanceScope.From(user).ReadableOptions()", text, StringComparison.Ordinal);
        Assert.Contains("filter.Query(request)", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Documents/Documents.razor")]
    [InlineData("Documents/Shared/LibraryPanel.razor")]
    public void The_library_lists_filter_their_loaded_rows(string list)
    {
        var text = Page(list);

        Assert.Single(Regex.Matches(text, "<ClearanceFilter "));
        Assert.Contains("ClearanceFilter.Matches(_secrecy,", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("People/PersonDetail.razor", "Person")]
    [InlineData("Cases/CaseDetail.razor", "Case")]
    [InlineData("Operations/OperationDetail.razor", "Operation")]
    [InlineData("DrugRoutes/DrugRouteDetail.razor", "DrugRoute")]
    [InlineData("Documents/DocumentView.razor", "Document")]
    public void A_record_page_shows_the_list_only_on_sap(string page, string type)
    {
        var text = Page(page);

        Assert.Single(Regex.Matches(text, "<SapMembersPanel "));
        Assert.Matches(@"@if \(_\w+\.SecrecyLevel == DocumentClassification\.Sap\)\s*\{\s*<SapMembersPanel EntityType=""@nameof\("
            + type + @"\)""[^>]*Changed=""\w+""", text);
    }

    [Fact]
    public void An_organisation_record_shows_the_list_only_on_sap()
    {
        var text = Page("../Organisations/Nr/OrgRecordFrame.razor");

        Assert.Single(Regex.Matches(text, "<SapMembersPanel "));
        Assert.Matches(@"@if \(_record\.SecrecyLevel == DocumentClassification\.Sap\)\s*\{\s*<SapMembersPanel EntityType=""@Kind\.EntityType""[^>]*Changed=""NewLoadAsync""",
            text);
    }

    [Fact]
    public void A_library_file_opens_its_list_only_on_sap()
        => Assert.Matches(@"@if \(context\.SecrecyLevel == DocumentClassification\.Sap\)[\s\S]{0,300}OpenSapListAsync\(context\)",
            Page("Documents/Shared/LibraryPanel.razor"));

    [Fact]
    public void Chips_are_drawn_in_one_place()
        // rebuilt pages write the level as plain text
        => Assert.Equal(["ClearanceChip.razor", "ClearanceFilter.razor", "PeopleList.razor"], AllRazor()
            .Where(f => f.Text.Contains("DocumentClassificationDisplay.ChipLabel(", StringComparison.Ordinal))
            .Select(f => f.Name).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("People/PersonPrint.razor")]
    [InlineData("Factions/FactionPrint.razor")]
    [InlineData("Groups/GroupPrint.razor")]
    [InlineData("Parties/PartyPrint.razor")]
    [InlineData("Cases/CasePrint.razor")]
    [InlineData("Operations/OperationPrint.razor")]
    [InlineData("DrugRoutes/DrugRoutePrint.razor")]
    [InlineData("Documents/DocumentPrint.razor")]
    public void Every_print_names_the_level(string page)
        => Assert.Matches(@"SecrecyLevel=""_\w+\.SecrecyLevel""|druck-vs"">@DocumentClassificationDisplay\.Label\(", Page(page));

    [GeneratedRegex(@"<MudSelect(Item)?\b[^>]*T=""DocumentClassification""")]
    private static partial Regex LevelSelect();
}
