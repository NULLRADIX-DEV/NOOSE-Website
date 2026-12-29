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
        // organisations, cases and drug routes share one frame
        { "../Common/Nr/RecordEditorFrame.razor", "../Common/Nr/RecordEditorFrame.razor" },
        { "Operations/OperationEditor.razor", "Operations/OperationEditor.razor" },
        { "People/PersonEditor.razor", "People/PersonEditor.razor" },
        { "Documents/DocumentEditor.razor", "Documents/DocumentEditor.razor" },
        { "Documents/Shared/LibraryFileDialog.razor", "Documents/Shared/LibraryFileDialog.razor" },
        { "Documents/Shared/GoogleImportDialog.razor", "Documents/Shared/GoogleImportDialog.razor" },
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
        // the person record writes the level as a fact and edits it under "Mehr"
        Assert.Matches(@"@if \(_mayInline\)[\s\S]{0,400}@onclick=""EditClearanceAsync""", Page("People/PersonDetail.razor"));
        Assert.Contains("InlineRecord.EditClearanceAsync(", Page("People/PersonDetail.razor"), StringComparison.Ordinal);
        // the organisation, case and route records the same way, through the shared head actions
        Assert.Matches(@"@if \(MayInline\)[\s\S]{0,400}@onclick=""EditClearance""", Page("../Common/Nr/RecordActions.razor"));
        foreach (var frame in new[] { "../Organisations/Nr/OrgRecordFrame.razor", "../Records/Nr/FileRecordFrame.razor" })
        {
            Assert.Matches(@"MayInline=""_mayInline""[\s\S]{0,600}EditClearance=""EditClearanceAsync""", Page(frame));
        }
        Assert.Contains("InlineRecord.EditClearanceAsync(", Page("Cases/CaseDetail.razor"), StringComparison.Ordinal);
        Assert.Contains("InlineRecord.EditClearanceAsync(", Page("DrugRoutes/DrugRouteDetail.razor"), StringComparison.Ordinal);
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
    [InlineData("Cases/CasesList.razor")]
    [InlineData("DrugRoutes/DrugRoutesList.razor")]
    public void The_record_lists_offer_only_readable_levels_and_filter_in_their_query(string list)
    {
        var text = Page(list);

        Assert.Contains("ClearanceFilter.Readable(QueryState.ReadEnum<DocumentClassification>(query, \"freigabe\"), user)", text,
            StringComparison.Ordinal);
        Assert.Contains("(\"freigabe\", filter.Secrecy?.ToString())", text, StringComparison.Ordinal);
        Assert.Contains("ClearanceScope.From(user).ReadableOptions()", text, StringComparison.Ordinal);
        Assert.Contains("filter.Query(request)", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("../Library/Nr/DocumentList.razor", "DocumentRules")]
    [InlineData("Documents/Shared/LibraryPanel.razor", "FileRules")]
    public void The_library_lists_filter_their_loaded_rows(string list, string rules)
    {
        var text = Page(list);

        Assert.Contains("ClearanceFilter.Readable(QueryState.ReadEnum<DocumentClassification>(query, \"freigabe\"), User)", text,
            StringComparison.Ordinal);
        Assert.Contains("(\"freigabe\", filter.Level?.ToString())", text, StringComparison.Ordinal);
        Assert.Contains("ClearanceScope.From(User).ReadableOptions()", text, StringComparison.Ordinal);
        Assert.Contains($"{rules}.Matches(", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("People/PersonDetail.razor", "Person")]
    [InlineData("Operations/OperationDetail.razor", "Operation")]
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
    public void A_file_record_shows_the_list_only_on_sap()
    {
        var text = Page("../Records/Nr/FileRecordFrame.razor");

        Assert.Single(Regex.Matches(text, "<SapMembersPanel "));
        Assert.Matches(@"@if \(_record\.SecrecyLevel == DocumentClassification\.Sap\)\s*\{\s*<SapMembersPanel EntityType=""@Kind\.EntityType""[^>]*Changed=""NewLoadAsync""",
            text);
    }

    [Fact]
    public void A_library_file_opens_its_list_only_on_sap()
        => Assert.Matches(@"@if \(file\.SecrecyLevel == DocumentClassification\.Sap\)[\s\S]{0,300}OpenSapListAsync\(file\)",
            Page("Documents/Shared/LibraryPanel.razor"));

    [Fact]
    public void Chips_are_drawn_in_one_place()
        // rebuilt pages write the level as plain text
        => Assert.Equal(["PeopleList.razor"], AllRazor()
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

    [GeneratedRegex(@"<MudSelect(Item)?\b[^>]*T=""DocumentClassification""|<option value=""@level"">@DocumentClassificationDisplay\.")]
    private static partial Regex LevelSelect();
}
