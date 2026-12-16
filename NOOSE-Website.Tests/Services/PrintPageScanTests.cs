using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>
/// Print and certificate pages run InteractiveServer with prerender (App.razor Routes rendermode, no opt-out),
/// so the circuit pass follows the prerender pass. The one access row belongs to the circuit pass.
/// </summary>
public sealed class PrintPageScanTests
{
    public static TheoryData<string> Pages => new(LoggingPages().Select(p => p.Name));

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static List<(string Name, string Text)> LoggingPages()
    {
        var pages = Path.Combine(Root(), "Components", "Pages");
        return Directory.EnumerateFiles(pages, "*.razor", SearchOption.AllDirectories)
            .Where(f => f.EndsWith("Print.razor", StringComparison.Ordinal) || f.EndsWith("Certificate.razor", StringComparison.Ordinal))
            .Select(f => (Name: Path.GetRelativePath(Root(), f), Text: File.ReadAllText(f)))
            .Where(p => p.Text.Contains("LogViewAsync(", StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>Body of the single load method, up to its closing brace at member indent.</summary>
    private static string LoadMethod(string text)
    {
        var match = Regex.Match(text, @"protected override async Task (OnInitializedAsync|OnParametersSetAsync)\(\)\s*\{.*?\n    \}", RegexOptions.Singleline);
        return match.Success ? match.Value : string.Empty;
    }

    /// <summary>The guard returns before anything is awaited, and the row is written in the same method after it.</summary>
    private static bool LogsOnlyInTheCircuit(string text)
    {
        var method = LoadMethod(text);
        var guard = method.IndexOf("if (!RendererInfo.IsInteractive)", StringComparison.Ordinal);
        var firstAwait = method.IndexOf("await ", StringComparison.Ordinal);
        var log = method.IndexOf("LogViewAsync(", StringComparison.Ordinal);
        return guard >= 0 && firstAwait > guard && log > firstAwait;
    }

    [Fact]
    public void All_fifteen_logging_print_pages_are_found()
    {
        Assert.Equal(15, LoggingPages().Count);
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Page_writes_its_single_row_only_in_the_circuit_pass(string page)
    {
        var text = LoggingPages().Single(p => p.Name == page).Text;

        Assert.Single(Regex.Matches(text, Regex.Escape("LogViewAsync(")));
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
    public void Guard_check_fails_without_the_guard(string page)
    {
        var text = LoggingPages().Single(p => p.Name == page).Text;
        var mutant = text.Replace("if (!RendererInfo.IsInteractive)", "if (false)", StringComparison.Ordinal);

        Assert.False(LogsOnlyInTheCircuit(mutant));
    }
}
