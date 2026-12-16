using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>
/// Print and certificate pages run InteractiveServer with prerender (App.razor Routes rendermode, no opt-out),
/// so the circuit pass follows the prerender pass. The one access row belongs to the circuit pass.
/// </summary>
public sealed class PrintPageScanTests
{
    /// <summary>
    /// Every service file that writes access-log rows. PageCall is how a page reaches the row (null when no page
    /// can), so the drift test and the page scan share one list.
    /// </summary>
    private static readonly (string File, string? PageCall)[] Writers =
    [
        ("AccessLogService.cs", "LogViewAsync("),
        ("RecordOpenService.cs", "OpenAsync("),
        // the service ID card read logs the agent whose card is opened
        ("ServiceIdService.cs", "ServiceIds.GetAsync("),
        ("ChannelShareService.cs", null),
        (Path.Combine("Discord", "Bot", "BotCall.cs"), null),
        (Path.Combine("Export", "RecordExportService.cs"), null),
        (Path.Combine("Llm", "Tools", "ReadRecordTool.cs"), null),
        // one row per day for a calendar feed fetch, an endpoint no page calls
        ("CalendarFeedService.cs", null),
    ];

    private static readonly string[] LoggingCalls = Writers.Where(w => w.PageCall is not null).Select(w => w.PageCall!).ToArray();

    public static TheoryData<string> Pages => new(LoggingPages().Select(p => p.Name));

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    /// <summary>Every page that is a print or certificate page by what it is: the print layout or a print route.</summary>
    private static List<(string Name, string Text)> PrintPages()
    {
        var pages = Path.Combine(Root(), "Components", "Pages");
        return Directory.EnumerateFiles(pages, "*.razor", SearchOption.AllDirectories)
            .Select(f => (Name: Path.GetRelativePath(Root(), f), Text: File.ReadAllText(f)))
            .Where(p => p.Text.Contains("@layout PrintLayout", StringComparison.Ordinal)
                || Regex.IsMatch(p.Text, @"@page ""[^""]*/(druck|urkunden)[/""]"))
            .ToList();
    }

    private static List<(string Name, string Text)> LoggingPages()
        => PrintPages().Where(p => LoggingCalls.Any(c => p.Text.Contains(c, StringComparison.Ordinal))).ToList();

    /// <summary>Body of the single load method, up to its closing brace at member indent.</summary>
    private static string LoadMethod(string text)
    {
        var match = Regex.Match(text, @"protected override async Task (OnInitializedAsync|OnParametersSetAsync)\(\)\s*\{.*?\n    \}", RegexOptions.Singleline);
        return match.Success ? match.Value : string.Empty;
    }

    private static int FirstCall(string method)
        => LoggingCalls.Select(c => method.IndexOf(c, StringComparison.Ordinal)).Where(i => i >= 0).DefaultIfEmpty(-1).Min();

    /// <summary>
    /// The guard is the first statement and returns, nothing is loaded or awaited before it, and the row is
    /// written in the same method after it.
    /// </summary>
    private static bool LogsOnlyInTheCircuit(string text)
    {
        var method = LoadMethod(text);
        var guard = Regex.Match(method,
            @"\A[^{]*\{\s*(//[^\n]*\s*)*if \(!RendererInfo\.IsInteractive\)\s*\{\s*return;\s*\}");
        var firstAwait = method.IndexOf("await ", StringComparison.Ordinal);
        var log = FirstCall(method);
        return guard.Success && firstAwait >= guard.Length && log >= firstAwait;
    }

    [Fact]
    public void All_sixteen_logging_print_pages_are_found()
    {
        Assert.Equal(16, LoggingPages().Count);
        Assert.Contains(LoggingPages(), p => p.Name.EndsWith("ServiceIdPrint.razor", StringComparison.Ordinal));
    }

    [Fact]
    public void Print_pages_never_export_or_share()
    {
        Assert.Empty(PrintPages()
            .Where(p => p.Text.Contains("IRecordExportService", StringComparison.Ordinal)
                || p.Text.Contains("IChannelShareService", StringComparison.Ordinal))
            .Select(p => p.Name));
    }

    [Fact]
    public void No_unlisted_service_writes_access_log_rows()
    {
        var services = Path.Combine(Root(), "Services");
        var found = Directory.EnumerateFiles(services, "*.cs", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f) is var s && (s.Contains("IAccessLogService", StringComparison.Ordinal)
                || s.Contains("AccessLogs.Add", StringComparison.Ordinal)))
            .Select(f => Path.GetRelativePath(services, f))
            .Where(f => f != "IAccessLogService.cs")
            .ToHashSet(StringComparer.Ordinal);

        var listed = Writers.Select(w => w.File).ToHashSet(StringComparer.Ordinal);

        Assert.True(found.SetEquals(listed),
            $"logging services changed: {string.Join(", ", found.Except(listed).Concat(listed.Except(found)))}");
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Page_writes_its_single_row_only_in_the_circuit_pass(string page)
    {
        var text = LoggingPages().Single(p => p.Name == page).Text;

        Assert.Equal(1, LoggingCalls.Sum(c => Regex.Matches(text, Regex.Escape(c)).Count));
        Assert.True(LogsOnlyInTheCircuit(text), $"{page} loads or logs before the prerender guard");
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Page_shows_a_placeholder_until_the_row_is_written(string page)
    {
        var text = LoggingPages().Single(p => p.Name == page).Text;

        Assert.Matches(@"private bool _(load|loading) = true;", text);
        Assert.True(text.Contains("MudProgressLinear", StringComparison.Ordinal) || text.Contains("Loading=\"_load\"", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Parameter_load_skips_an_unchanged_id(string page)
    {
        var text = LoggingPages().Single(p => p.Name == page).Text;
        if (!text.Contains("OnParametersSetAsync()", StringComparison.Ordinal))
        {
            return;
        }
        var method = LoadMethod(text);
        var skip = Regex.Match(method, @"if \(_loadedId == Id\)\s*\{\s*return;\s*\}");

        // a second parameter set with the same id must not write a second row
        Assert.True(skip.Success && skip.Index < method.IndexOf("await ", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Check_fails_for_each_way_the_guard_can_break(string page)
    {
        var text = LoggingPages().Single(p => p.Name == page).Text;
        const string guard = "if (!RendererInfo.IsInteractive)";

        Assert.True(LogsOnlyInTheCircuit(text));
        Assert.False(LogsOnlyInTheCircuit(text.Replace(guard, "if (false)", StringComparison.Ordinal)));
        Assert.False(LogsOnlyInTheCircuit(text.Replace("            return;", "            _load = false;", StringComparison.Ordinal)));
        Assert.False(LogsOnlyInTheCircuit(Regex.Replace(text, @"(protected override async Task On\w+\(\)\s*\{)",
            "$1 await Task.Yield();", RegexOptions.None)));
    }

    /// <summary>The flag that gates the record output; it is cleared only after the row is written.</summary>
    private static string LoadFlag(string text) => Regex.Match(text, @"private bool (_load|_loading) = true;").Groups[1].Value;

    /// <summary>The flag falls only on the success path after the row: not in a finally, not before the call.</summary>
    private static bool ClearsOnlyAfterTheRow(string text)
    {
        var method = LoadMethod(text);
        var clear = method.IndexOf($"{LoadFlag(text)} = false;", StringComparison.Ordinal);
        return !method.Contains("finally", StringComparison.Ordinal) && clear > FirstCall(method) && FirstCall(method) >= 0;
    }

    /// <summary>Every expression in a title waits for the flag; a pure literal title is fine.</summary>
    private static bool TitlesAreGated(string text)
    {
        var flag = LoadFlag(text);
        return Regex.Matches(text, @"<PageTitle>(.*?)</PageTitle>", RegexOptions.Singleline)
            .All(m => !m.Groups[1].Value.Contains('@') || (Regex.Matches(m.Groups[1].Value, "@").Count == 1
                && m.Groups[1].Value.Contains($"@({flag} || ", StringComparison.Ordinal)));
    }

    /// <summary>
    /// No record markup before the gate opens. The title is checked on its own; the system logo is no record.
    /// </summary>
    private static bool NoRecordBeforeTheGate(string text)
    {
        var flag = LoadFlag(text);
        var markup = text[..text.IndexOf("@code", StringComparison.Ordinal)];
        var gate = markup.IndexOf($"@if ({flag})", StringComparison.Ordinal);
        var before = gate >= 0 ? markup[..gate] : markup;
        before = Regex.Replace(before, @"<PageTitle>.*?</PageTitle>", "", RegexOptions.Singleline);
        before = Regex.Replace(before, @"@\*.*?\*@", "", RegexOptions.Singleline);
        before = Regex.Replace(before, @"^@(page|attribute|layout|inject|using|implements|inherits)\b.*$", "", RegexOptions.Multiline);
        before = before.Replace("@_logo", "", StringComparison.Ordinal);
        // a child that gets the record while loading takes only expressions that wait for the flag
        before = Regex.Replace(before, $@"@\({flag} \|\| [^""]*", "", RegexOptions.None);
        return !before.Contains('@');
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Flag_falls_only_after_the_row_and_nothing_shows_a_record_before(string page)
    {
        var text = LoggingPages().Single(p => p.Name == page).Text;
        var flag = LoadFlag(text);

        Assert.True(ClearsOnlyAfterTheRow(text), $"{page} clears {flag} outside the success path after the row");
        Assert.True(TitlesAreGated(text), $"{page} title shows the record early");
        Assert.True(NoRecordBeforeTheGate(text), $"{page} renders record markup before the gate");
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Record_checks_fail_for_each_mutant(string page)
    {
        var text = LoggingPages().Single(p => p.Name == page).Text;
        var flag = LoadFlag(text);
        var clear = $"{flag} = false;";

        Assert.False(ClearsOnlyAfterTheRow(text.Replace(clear, $"try {{ }} finally {{ {clear} }}", StringComparison.Ordinal)));
        Assert.False(ClearsOnlyAfterTheRow(Regex.Replace(text, @"(protected override async Task On\w+\(\)\s*\{)", $"$1 {clear}")));
        Assert.False(TitlesAreGated(text.Replace("</PageTitle>", " @Title</PageTitle>", StringComparison.Ordinal)));
        Assert.False(TitlesAreGated(text.Replace("<PageTitle>", "<PageTitle>\n  @_record.Name ", StringComparison.Ordinal)));
        Assert.False(TitlesAreGated(text.Replace($"@({flag} || ", "@(", StringComparison.Ordinal).Replace("<PageTitle>", "<PageTitle>@_x", StringComparison.Ordinal)));
        Assert.False(NoRecordBeforeTheGate(text.Replace("<PageTitle>", "<p>@_record.Name</p><PageTitle>", StringComparison.Ordinal)));
        Assert.False(NoRecordBeforeTheGate(text.Replace("<PageTitle>", "<p>@Title</p><PageTitle>", StringComparison.Ordinal)));
    }

    [Fact]
    public void Presentation_auto_print_waits_for_the_row()
    {
        var text = LoggingPages().Single(p => p.Name.EndsWith("PresentationPrint.razor", StringComparison.Ordinal)).Text;
        var after = text[text.IndexOf("OnAfterRenderAsync", StringComparison.Ordinal)..];

        Assert.Contains("_loading ||", after, StringComparison.Ordinal);
    }
}
