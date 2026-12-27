using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Tests.Infrastructure;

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

    /// <summary>Every record page with the section rail, found by scanning.</summary>
    public static TheoryData<string> RailPages => new(RecordRailPages().Select(p => p.Name));

    /// <summary>Rail record pages allowed to skip the phases, each with its reason.</summary>
    private static readonly Dictionary<string, string> PhaseExceptions = new(StringComparer.Ordinal);

    /// <summary>Rail record pages allowed to call LogViewAsync, each with its reason.</summary>
    private static readonly Dictionary<string, string> LogViewExceptions = new(StringComparer.Ordinal);

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Page(string relative) => File.ReadAllText(Path.Combine(Root(), relative));

    private static List<(string Name, string Text)> DetailPages()
    {
        var root = Root();
        return Directory
            .EnumerateFiles(Path.Combine(root, "Components", "Pages"), "*Detail.razor", SearchOption.AllDirectories)
            .Select(f => (Name: Path.GetRelativePath(root, f), Text: File.ReadAllText(f)))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Pages with the rail and a route to one record; list pages are excluded.</summary>
    private static List<(string Name, string Text)> RecordRailPages()
    {
        var root = Root();
        return Directory
            .EnumerateFiles(Path.Combine(root, "Components", "Pages"), "*.razor", SearchOption.AllDirectories)
            .Select(f => (Name: Path.GetRelativePath(root, f), Text: File.ReadAllText(f)))
            .Where(p => p.Text.Contains("<RecordSectionRail", StringComparison.Ordinal)
                && Regex.IsMatch(p.Text, @"@page ""[^""]*\{[A-Za-z]*Id[}:]"))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The prerender guard comes before the first await of the parameter load.</summary>
    private static bool GuardsBeforeFirstAwait(string text)
    {
        var load = text.IndexOf("OnParametersSetAsync()", StringComparison.Ordinal);
        if (load < 0)
        {
            return false;
        }
        var guard = text.IndexOf("RendererInfo.IsInteractive", load, StringComparison.Ordinal);
        var firstAwait = text.IndexOf("await ", load, StringComparison.Ordinal);
        return guard >= 0 && firstAwait >= 0 && guard < firstAwait;
    }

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
    public void Record_page_takes_its_head_through_the_prefetch_cache(string page)
    {
        var text = Page(page);
        var type = Regex.Match(text, @"OpenAsync\(nameof\((\w+)\)").Groups[1].Value;

        Assert.NotEmpty(type);
        Assert.Contains($"RecordHeadPrefetcher.KeyFor(nameof({type}), id)", text, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(text, Regex.Escape("TakeOrLoadAsync(")));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Record_page_runs_its_parts_under_the_open_proof(string page)
    {
        var text = Page(page);
        var load = text[text.IndexOf("private async Task LoadAsync()", StringComparison.Ordinal)..];
        load = load[..load.IndexOf("private async Task NewLoadAsync()", StringComparison.Ordinal)];

        var enter = load.IndexOf("using var proven = result.Proof?.Enter();", StringComparison.Ordinal);
        Assert.True(enter > load.IndexOf("var result = await opened;", StringComparison.Ordinal));
        Assert.True(enter < load.IndexOf("_phases.RunAsync(run", StringComparison.Ordinal));
        Assert.DoesNotContain("Proof", text[text.IndexOf("private async Task NewLoadAsync()", StringComparison.Ordinal)..], StringComparison.Ordinal);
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
    [MemberData(nameof(RailPages))]
    public void Record_page_shows_the_skeleton_while_loading(string page)
    {
        var branch = LoadBranch(Page(page));

        Assert.Contains("<RecordHeadSkeleton />", branch, StringComparison.Ordinal);
        Assert.DoesNotContain("MudProgressLinear", branch, StringComparison.Ordinal);
    }

    [Fact]
    public void Skeleton_check_looks_only_at_the_load_branch()
    {
        const string page = "@if (_load)\n{\n    <MudProgressLinear />\n}\nelse\n{\n    <MudProgressLinear Value=\"3\" />\n}";
        const string fine = "@if (_load)\n{\n    <RecordHeadSkeleton />\n}\nelse\n{\n    <MudProgressLinear Value=\"3\" />\n}";

        Assert.Contains("MudProgressLinear", LoadBranch(page), StringComparison.Ordinal);
        Assert.DoesNotContain("MudProgressLinear", LoadBranch(fine), StringComparison.Ordinal);
    }

    /// <summary>The markup from <c>@if (_load)</c> to its <c>else</c>.</summary>
    private static string LoadBranch(string razor)
    {
        var start = razor.IndexOf("@if (_load)", StringComparison.Ordinal);
        Assert.True(start >= 0, "no @if (_load) branch");
        var end = razor.IndexOf("else", start, StringComparison.Ordinal);
        Assert.True(end > start, "@if (_load) has no else");
        return razor[start..end];
    }

    [Fact]
    public void No_rail_detail_page_calls_LogViewAsync_directly()
    {
        var pages = DetailPages();
        var rail = RecordRailPages();
        var opening = pages.Where(p => p.Text.Contains("IRecordOpenService", StringComparison.Ordinal)).ToList();

        Assert.Empty(pages.Where(p => p.Text.Contains("LogViewAsync(", StringComparison.Ordinal)).Select(p => p.Name));
        Assert.Empty(rail
            .Where(p => !LogViewExceptions.ContainsKey(Path.GetFileName(p.Name)))
            .Where(p => p.Text.Contains("LogViewAsync(", StringComparison.Ordinal))
            .Select(p => p.Name));
        Assert.Subset(opening.Select(p => Path.GetFileName(p.Name)).ToHashSet(),
            new HashSet<string>
            {
                "InformantDetail.razor", "RegulationParagraphDetail.razor", "AppointmentDetail.razor",
                "JobDetail.razor", "MeetingDetail.razor", "PresentationDetail.razor",
            });
        Assert.All(opening, p =>
        {
            Assert.Single(Regex.Matches(p.Text, Regex.Escape("OpenAsync(")));
            Assert.True(LoadsOnlyInTheCircuit(p.Text), $"{p.Name} loads before the prerender guard");
        });
    }

    [Fact]
    public void Every_rail_detail_page_uses_phases()
    {
        var rail = RecordRailPages();

        // person, operation and faction records have their own frame
        Assert.True(rail.Count >= 18, $"only {rail.Count} rail record pages found");
        Assert.Contains(rail, p => p.Name.EndsWith("InvestigationFile.razor", StringComparison.Ordinal));
        Assert.Empty(rail
            .Where(p => !PhaseExceptions.ContainsKey(Path.GetFileName(p.Name)))
            .Where(p => !p.Text.Contains("new RecordPhases(", StringComparison.Ordinal))
            .Select(p => p.Name));
    }

    [Theory]
    [MemberData(nameof(RailPages))]
    public void Rail_page_loads_nothing_while_prerendering(string page)
    {
        var text = Page(page);

        Assert.True(GuardsBeforeFirstAwait(text), "awaits before the prerender guard");
        Assert.False(GuardsBeforeFirstAwait(text.Replace("!RendererInfo.IsInteractive || ", "", StringComparison.Ordinal)),
            "guard check passes without the guard");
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
    [InlineData("Parties", "PartyDetail", "PartyMembersPanel")]
    public void Members_are_loaded_by_the_page_once(string folder, string page, string panel)
    {
        var text = Page(Path.Combine("Components", "Pages", folder, page + ".razor"));
        var panelText = Page(Path.Combine("Components", "Pages", folder, "Shared", panel + ".razor"));

        Assert.Contains($"<{panel} ", text, StringComparison.Ordinal);
        Assert.Contains("Preloaded=\"", text[text.IndexOf($"<{panel} ", StringComparison.Ordinal)..], StringComparison.Ordinal);
        Assert.Contains("PreloadedList.OrLoadAsync(Preloaded,", panelText, StringComparison.Ordinal);
        Assert.True(LoadsMembersOnlyThroughOrLoad(panelText), $"{panel}: OnInitializedAsync calls GetMembersAsync outside OrLoadAsync");
    }

    [Fact]
    public void Faction_members_are_loaded_by_the_page_once()
    {
        var view = Page(Path.Combine("Components", "Factions", "Nr", "FactionSectionView.razor"));
        var section = Page(Path.Combine("Components", "Factions", "Nr", "FactionMembersSection.razor"));

        Assert.Contains("Preloaded=\"Data.Members\"", view, StringComparison.Ordinal);
        Assert.Contains("PreloadedList.OrLoadAsync(Preloaded, LoadMembersAsync)", section, StringComparison.Ordinal);
    }

    [Fact]
    public void Members_check_fails_on_a_second_direct_load()
    {
        const string good = "@code {\n protected override async Task OnInitializedAsync()\n {\n _m = await PreloadedList.OrLoadAsync(Preloaded, () => S.GetMembersAsync(Id, v));\n }\n}";
        const string bad = "@code {\n protected override async Task OnInitializedAsync()\n {\n _m = await PreloadedList.OrLoadAsync(Preloaded, () => S.GetMembersAsync(Id, v));\n var again = await S.GetMembersAsync(Id, v);\n }\n}";

        Assert.True(LoadsMembersOnlyThroughOrLoad(good));
        Assert.False(LoadsMembersOnlyThroughOrLoad(bad));
    }

    [Theory]
    [InlineData("Parties", "PartyMembersPanel")]
    public void Members_check_fails_when_OnInitializedAsync_also_calls_a_loading_helper(string folder, string panel)
    {
        var panelText = Page(Path.Combine("Components", "Pages", folder, "Shared", panel + ".razor"));
        const string line = "_adopted = Preloaded;";
        Assert.Contains(line, panelText, StringComparison.Ordinal);
        Assert.Contains("GetMembersAsync(", panelText, StringComparison.Ordinal);
        var helper = RazorCode.SplitMembers(panelText)
            .Where(m => m.Contains("GetMembersAsync(", StringComparison.Ordinal) && !m.Contains("OnInitializedAsync", StringComparison.Ordinal))
            .Select(RazorCode.MemberName).First(n => n.Length > 0);

        var mutant = panelText.Replace(line, $"await {helper}();\n        {line}", StringComparison.Ordinal);

        Assert.True(LoadsMembersOnlyThroughOrLoad(panelText));
        Assert.False(LoadsMembersOnlyThroughOrLoad(mutant));
    }

    /// <summary>OnInitializedAsync minus the OrLoadAsync call must not reach GetMembersAsync.</summary>
    private static bool LoadsMembersOnlyThroughOrLoad(string panelText)
    {
        var members = RazorCode.SplitMembers(panelText);
        var init = members.Single(m => m.Contains("OnInitializedAsync", StringComparison.Ordinal));
        var body = init;
        var call = body.IndexOf("OrLoadAsync(", StringComparison.Ordinal);
        while (call >= 0)
        {
            var parens = 0;
            var stop = call + "OrLoadAsync".Length;
            for (; stop < body.Length; stop++)
            {
                parens += body[stop] == '(' ? 1 : body[stop] == ')' ? -1 : 0;
                if (parens == 0)
                {
                    break;
                }
            }
            body = body.Remove(call, stop + 1 - call);
            call = body.IndexOf("OrLoadAsync(", StringComparison.Ordinal);
        }

        // members that load
        var loading = new HashSet<string>();
        var grew = true;
        while (grew)
        {
            grew = false;
            foreach (var m in members.Where(m => !ReferenceEquals(m, init)))
            {
                var name = RazorCode.MemberName(m);
                if (name.Length > 0 && !loading.Contains(name)
                    && (m.Contains("GetMembersAsync(", StringComparison.Ordinal)
                        || loading.Any(l => Regex.IsMatch(m, $@"\b{l}\s*\("))))
                {
                    loading.Add(name);
                    grew = true;
                }
            }
        }
        return !body.Contains("GetMembersAsync(", StringComparison.Ordinal)
            && !loading.Any(l => Regex.IsMatch(body, $@"\b{l}\s*\("));
    }
}
