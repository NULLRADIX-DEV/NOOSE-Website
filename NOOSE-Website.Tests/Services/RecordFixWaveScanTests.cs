using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Record page loading order: score, banner, lead cells and chat badge.</summary>
public sealed class RecordFixWaveScanTests
{
    public static TheoryData<string> LeadPages => new()
    {
        Path.Combine("Components", "Pages", "Factions", "FactionDetail.razor"),
        Path.Combine("Components", "Pages", "Groups", "GroupDetail.razor"),
        Path.Combine("Components", "Pages", "Parties", "PartyDetail.razor"),
        Path.Combine("Components", "Pages", "Cases", "CaseDetail.razor"),
        Path.Combine("Components", "Pages", "Operations", "OperationDetail.razor"),
        Path.Combine("Components", "Pages", "Taskforces", "TaskforceDetail.razor"),
    };

    public static TheoryData<string> HistoryPages => new()
    {
        PageOf("People", "PersonDetail"),
        PageOf("Factions", "FactionDetail"),
        PageOf("Groups", "GroupDetail"),
        PageOf("Parties", "PartyDetail"),
        PageOf("Cases", "CaseDetail"),
        PageOf("Operations", "OperationDetail"),
        PageOf("DrugRoutes", "DrugRouteDetail"),
    };

    public static TheoryData<string> NoHeaderForPartnerPages => new()
    {
        PageOf("Parties", "PartyDetail"),
        PageOf("Cases", "CaseDetail"),
        PageOf("DrugRoutes", "DrugRouteDetail"),
        PageOf("Taskforces", "TaskforceDetail"),
    };

    private static string PageOf(string folder, string page) => Path.Combine("Components", "Pages", folder, page + ".razor");

    private static readonly string PersonPage = Path.Combine("Components", "Pages", "People", "PersonDetail.razor");

    private static readonly string FactionPage = Path.Combine("Components", "Pages", "Factions", "FactionDetail.razor");

    public static TheoryData<string> BannerPages => new() { PersonPage, FactionPage };

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Page(string relative)
        => File.ReadAllText(Path.Combine(Root(), relative)).ReplaceLineEndings("\n");

    private static string Method(string text, string signature)
    {
        var start = text.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"{signature} not found");
        var end = text.IndexOf("\n    }\n", start, StringComparison.Ordinal);
        return text[start..end];
    }

    [Fact]
    public void Person_always_loads_the_score_part()
    {
        var parts = Method(Page(PersonPage), "private RecordPart[] Parts(");

        Assert.Matches(@"RecordPart\.Of\(c => PersonService\.GetScoreAsync\(id, scope, c\), ApplyScore\)", parts);
    }

    [Theory]
    [MemberData(nameof(BannerPages))]
    public void Banner_loads_with_the_head_not_as_an_opening_part(string page)
    {
        var text = Page(page);
        var load = Method(text, "private async Task LoadAsync()");
        var parts = Method(text, "private RecordPart[] Parts(");

        var banner = Regex.Match(load, @"var banner = (_isPartner \? null : )?await");
        var shown = load.IndexOf("_load = false", StringComparison.Ordinal);
        Assert.True(banner.Success, "banner not loaded in LoadAsync");
        Assert.True(banner.Index < shown, "banner loads after the head is shown");
        Assert.DoesNotContain("BannerAsync", parts, StringComparison.Ordinal);
        Assert.DoesNotContain("BannerPart", parts, StringComparison.Ordinal);
    }

    [Fact]
    public void Faction_banner_stays_internal_only()
    {
        var load = Method(Page(FactionPage), "private async Task LoadAsync()");

        Assert.Contains("var banner = _isPartner ? null : await", load, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(LeadPages))]
    public void Lead_cell_waits_for_the_lead_part(string page)
    {
        var text = Page(page);

        Assert.Contains("private bool _leadLoaded;", text, StringComparison.Ordinal);
        Assert.Contains("_leadLoaded = false;", Method(text, "protected override async Task OnParametersSetAsync()"), StringComparison.Ordinal);
        Assert.Matches(@"_leadLoaded = true;", text);
        var loading = Regex.IsMatch(text, @"(Loading|LeadLoading)=""@\(!_isPartner && !_leadLoaded\)""");
        Assert.True(loading, "card does not get the loading flag");
    }

    [Fact]
    public void Lead_display_renders_a_still_skeleton_while_loading()
    {
        var text = Page(Path.Combine("Components", "Common", "Shared", "InvestigationLeadDisplay.razor"));
        var card = Page(Path.Combine("Components", "Pages", "Taskforces", "Shared", "TaskforceCard.razor"));

        Assert.Contains("[Parameter] public bool Loading", text, StringComparison.Ordinal);
        Assert.Contains("Animation=\"Animation.False\"", text, StringComparison.Ordinal);
        Assert.Contains("[Parameter] public bool LeadLoading", card, StringComparison.Ordinal);
        Assert.Contains("Animation=\"Animation.False\"", card, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Factions", "FactionCard", "Loading")]
    [InlineData("Groups", "GroupCard", "Loading")]
    [InlineData("Parties", "PartyCard", "Loading")]
    [InlineData("Cases", "CaseCard", "Loading")]
    [InlineData("Operations", "OperationCard", "Loading")]
    public void Card_passes_the_flag_to_the_lead_display(string folder, string card, string flag)
    {
        var text = Page(Path.Combine("Components", "Pages", folder, "Shared", card + ".razor"));

        Assert.Matches($@"<InvestigationLeadDisplay [^>]*{flag}=""LeadLoading""", text);
        Assert.Contains("[Parameter] public bool LeadLoading", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Taskforce_chat_state_never_overwrites_a_read_badge()
    {
        var text = Page(Path.Combine("Components", "Pages", "Taskforces", "TaskforceDetail.razor"));

        Assert.Contains("private bool _chatRead;", text, StringComparison.Ordinal);
        Assert.Contains("_chatRead = false;", text, StringComparison.Ordinal);
        Assert.Matches(@"state =>\s*\{\s*if \(!_chatRead\)", text);
    }

    [Fact]
    public void Taskforce_chat_read_callback_only_applies_to_the_shown_taskforce()
    {
        var text = Page(Path.Combine("Components", "Pages", "Taskforces", "TaskforceDetail.razor"));

        Assert.Contains("var chatId = _taskforce.Id;", text, StringComparison.Ordinal);
        Assert.Contains("Read=\"@(() => ChatRead(chatId))\"", text, StringComparison.Ordinal);
        var callback = Method(text, "private void ChatRead(string taskforceId)");
        Assert.True(text.IndexOf("private int _chatUnread;", StringComparison.Ordinal) < text.IndexOf("private void ChatRead(", StringComparison.Ordinal));
        Assert.Matches(@"if \(_taskforce\?\.Id != taskforceId\)\s*\{\s*return;", callback);
        Assert.True(callback.IndexOf("return;", StringComparison.Ordinal) < callback.IndexOf("_chatRead = true;", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(BannerPages))]
    public void Banner_is_assigned_only_after_the_cancel_check(string page)
    {
        var load = Method(Page(page), "private async Task LoadAsync()");

        Assert.DoesNotMatch(@"_publicBanner = [^;]*await", load);
        // both results are assigned only after the cancel check; the banner runs beside the since-visit preload; both are awaited before the cancel check
        Assert.Matches(@"bannerTask = [^;]*BannerAsync\(id, run\);\s*await Task\.WhenAll\(sinceTask, bannerTask\);\s*if \(run\.IsCancellationRequested\)\s*\{\s*return;\s*\}\s*_sinceEntries = await sinceTask;\s*var banner = [^;]*await bannerTask;\s*_publicBanner = banner;", load);
    }

    [Theory]
    [InlineData("ParliamentDetail.razor", new[] { "OnClick=\"WithdrawAsync\" Disabled=\"_reloads\"", "OnClick=\"AssignMeAsync\" Disabled=\"_reloads\"", "_saves || _reloads" })]
    [InlineData("DisciplinaryDetail.razor", new[] { "OnClick=\"ToggleSuspendAsync\" Disabled=\"_reloads\"", "OnClick=\"DeleteAsync\" Disabled=\"_reloads\"", "_saves || _reloads", "Disabled=\"_reloads\">Abschließen" })]
    public void Action_buttons_are_off_while_the_record_reloads(string file, string[] disabled)
    {
        var text = Page(Path.Combine("Components", "Pages", "Administration", file));
        var load = Method(text, "private async Task LoadAsync()");

        foreach (var marker in disabled)
        {
            Assert.Contains(marker, text, StringComparison.Ordinal);
        }
        Assert.Contains("private bool _reloads;", text, StringComparison.Ordinal);
        Assert.True(load.IndexOf("_reloads = true;", StringComparison.Ordinal) < load.IndexOf("GetAsync(", StringComparison.Ordinal));
        Assert.Contains("_reloads = false;", load, StringComparison.Ordinal);
        Assert.Contains("catch when (!run.IsCancellationRequested)", load, StringComparison.Ordinal);
    }

    [Fact]
    public void Onboarding_pill_loads_with_the_personnel_head()
    {
        var text = Page(Path.Combine("Components", "Pages", "Personnel", "PersonnelFileDetail.razor"));
        var load = Method(text, "protected override async Task OnParametersSetAsync()");

        var started = load.IndexOf("OnboardingAsync(id, run)", StringComparison.Ordinal);
        Assert.True(started >= 0 && started < load.IndexOf("AgentService.FindAsync(", StringComparison.Ordinal), "onboarding does not start with the head");
        Assert.True(load.IndexOf("AgentSelection.IsSelectable(agent)", StringComparison.Ordinal) < load.IndexOf("_load = false;", StringComparison.Ordinal));
        Assert.True(load.IndexOf("_onboardingTotal = progress.Total;", StringComparison.Ordinal) < load.IndexOf("_load = false;", StringComparison.Ordinal));
        Assert.DoesNotContain("RunAsync", load, StringComparison.Ordinal);
    }

    [Fact]
    public void Evidence_food_link_loads_with_the_entry_head()
    {
        var text = Page(Path.Combine("Components", "Pages", "Evidence", "EvidenceEntryDetail.razor"));
        var load = Method(text, "protected override async Task OnParametersSetAsync()");

        Assert.Matches(@"Task\.WhenAll\(head, link\)", load);
        Assert.True(load.IndexOf("_foodRequest = display is null ? null : food;", StringComparison.Ordinal) < load.IndexOf("_load = false;", StringComparison.Ordinal));
    }

    [Fact]
    public void Regulation_version_change_never_cancels_the_opening_run()
    {
        var text = Page(Path.Combine("Components", "Pages", "Regulation", "RegulationParagraphDetail.razor"));
        var parameters = Method(text, "protected override async Task OnParametersSetAsync()");
        var first = Method(text, "private async Task FirstLoadAsync()");

        Assert.Matches(@"else if \(_opening\.ShouldLoad\(\)\)\s*\{\s*await LoadAsync\(\);", parameters);
        Assert.True(first.IndexOf("_opening.StartOpen();", StringComparison.Ordinal) < first.IndexOf("OpenAsync(", StringComparison.Ordinal));
        Assert.Matches(@"_opening\.Finished\(run\)\)\s*\{\s*return;\s*\}[^}]*\}\s*if \(Version != version\)\s*\{\s*await \(wrote \? LoadAsync\(\) : FirstLoadAsync\(\)\);", first);
        Assert.Contains("catch when (!run.IsCancellationRequested)", first, StringComparison.Ordinal);
        var load = Method(text, "private async Task LoadAsync()");
        Assert.Matches(@"_phases\.Begin\(\);\s*(//[^\n]*\s*)?_opening\.Supersede\(\);", load);
    }

    [Fact]
    public void Regulation_unknown_version_opens_nothing()
    {
        var text = Page(Path.Combine("Components", "Pages", "Regulation", "RegulationParagraphDetail.razor"));
        var first = Method(text, "private async Task FirstLoadAsync()");

        // the version check sits in front of the open, which is what writes the row
        var check = first.IndexOf("VersionExistsAsync(", StringComparison.Ordinal);
        Assert.True(check >= 0 && check < first.IndexOf("OpenService.OpenAsync(", StringComparison.Ordinal));
        Assert.Matches(@"if \(version is \{ \} v && !await RegulationService\.VersionExistsAsync\(id, v, _user, run\)\)", first);
    }

    private static string PartsOf(string path)
    {
        var text = Page(path);
        var start = text.IndexOf("private RecordPart[] Parts(", StringComparison.Ordinal);
        Assert.True(start >= 0, "Parts() not found");
        return text[start..text.IndexOf("\n    }\n", start, StringComparison.Ordinal)];
    }

    [Theory]
    [MemberData(nameof(HistoryPages))]
    public void Partner_history_loads_only_when_released(string path)
    {
        var parts = PartsOf(path);

        // the service is not the page's concern here: the part must not exist for a partner without the tab
        Assert.DoesNotMatch(@"(?m)^\s+RecordPart\.Of\(c => \w+\.GetClassificationHistoryAsync", parts);
        Assert.Matches(@"if \(!_isPartner \|\| TabOn\(""einstufung""\)\)\s*\{\s*parts\.Add\(RecordPart\.Of\(c => \w+\.GetClassificationHistoryAsync\(id, scope, c\)", parts);
    }

    [Theory]
    [MemberData(nameof(NoHeaderForPartnerPages))]
    public void Header_part_skipped_for_partners_without_header_blocks(string path)
    {
        var parts = PartsOf(path);

        Assert.DoesNotMatch(@"(?m)^\s+HeaderPart\(id\),", parts);
        Assert.Matches(@"if \(!_isPartner\)\s*\{?\s*parts\.Add\(HeaderPart\(id\)(\.Keyed\(""header""\))?\);", parts);
    }

    [Fact]
    public void Faction_routes_load_through_the_faction_service()
    {
        var parts = PartsOf(FactionPage);

        Assert.Contains("FactionService.GetRoutesAsync(id, scope, c)", parts, StringComparison.Ordinal);
        Assert.DoesNotContain("DrugRouteService.GetForFactionAsync", parts, StringComparison.Ordinal);
    }

    [Fact]
    public void Record_pages_reload_only_through_RunLatestAsync()
    {
        var pages = Path.Combine(Root(), "Components", "Pages");
        var offenders = Directory.EnumerateFiles(pages, "*.razor", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("_phases.RunAsync(_run,", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();

        // only a phase run with its own fresh token from Begin() may use RunAsync
        Assert.Empty(offenders);
    }

    [Fact]
    public void Person_score_refresh_shares_the_threat_key_with_the_threat_section()
    {
        var text = Page(PersonPage);
        var refresh = Method(text, "private async Task RefreshScoreAsync(string personId)");

        Assert.Contains("RunLatestAsync(\"score\", _run,", refresh, StringComparison.Ordinal);
        Assert.Contains("RunLatestAsync(\"threat\", _run, ThreatPart(", refresh, StringComparison.Ordinal);
        Assert.Contains("RunLatestAsync(\"threat\", _run, ThreatPart(", Method(text, "private async Task ThreatShownAsync()"), StringComparison.Ordinal);
    }

    [Fact]
    public void Regulation_version_switch_after_unknown_version_still_logs()
    {
        var text = Page(Path.Combine("Components", "Pages", "Regulation", "RegulationParagraphDetail.razor"));
        var parameters = Method(text, "protected override async Task OnParametersSetAsync()");
        var first = Method(text, "private async Task FirstLoadAsync()");

        // an id counts as opened only once OpenAsync ran, not when the page merely saw the id
        Assert.Contains("_opening.NeedsOpen(", parameters, StringComparison.Ordinal);
        Assert.DoesNotContain("firstOfId = _loadedId != Id;", parameters, StringComparison.Ordinal);
        Assert.Matches(@"ran = true;\s*opened = await OpenService\.OpenAsync\(", first);
        Assert.Matches(@"if \(wrote\)\s*\{\s*_opening\.MarkOpened\(\);", first);
        // a version change during the check must open (with its row), never load without one
        Assert.Matches(@"if \(Version != version\)\s*\{\s*await \(wrote \? LoadAsync\(\) : FirstLoadAsync\(\)\);", first);
    }

    [Fact]
    public void Regulation_marks_opened_only_when_a_row_was_written()
    {
        var text = Page(Path.Combine("Components", "Pages", "Regulation", "RegulationParagraphDetail.razor"));
        var first = Method(text, "private async Task FirstLoadAsync()");

        // a null head means the paragraph was hidden at open time: no row, so no "opened"
        Assert.Matches(@"var wrote = ran && opened\.Head is not null;\s*if \(wrote\)\s*\{\s*_opening\.MarkOpened\(\);", first);
        Assert.Matches(@"await \(wrote \? LoadAsync\(\) : FirstLoadAsync\(\)\);", first);
    }

    [Theory]
    [InlineData("private async Task AcknowledgeAsync()")]
    [InlineData("private async Task RepealAsync()")]
    public void Regulation_reload_after_a_write_never_follows_a_navigation(string signature)
    {
        var text = Page(Path.Combine("Components", "Pages", "Regulation", "RegulationParagraphDetail.razor"));
        var method = Method(text, signature);

        // a reload for the old id would cancel the open of the paragraph the agent moved to
        Assert.Matches(@"var id = Id;\s*var open = _opening\.Generation;", method);
        // X -> Y -> X keeps the id but not the open: the reload would cancel X's re-open and its row
        Assert.Matches(@"if \(Id != id \|\| !_opening\.IsCurrent\(open\)\)\s*\{\s*return;\s*\}\s*await LoadAsync\(\);", method);
    }

    [Fact]
    public void Person_score_refresh_with_closed_threat_panel_invalidates_the_threat_turn()
    {
        var refresh = Method(Page(PersonPage), "private async Task RefreshScoreAsync(string personId)");

        Assert.Matches(@"_threatLoaded = false;\s*(//[^\n]*\s*)?_phases\.Invalidate\(""threat""\);", refresh);
    }
}
