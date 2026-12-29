using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>Words the owner replaced stay out of everything a person can read.</summary>
public sealed class RenamedWordsScanTests
{
    private static readonly Regex OldLead = new(@"Fallf(ü|ue|\\u00fc)hr(er|ung)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex OldRoute = new("Drogenroute", RegexOptions.CultureInvariant);

    private static readonly Regex OldNotice = new(@"Ankündigung|[Qq]uittier(?!enAsync)", RegexOptions.CultureInvariant);

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    /// <summary>Every source line outside the migrations, with its file.</summary>
    private static IEnumerable<(string File, string Line)> Lines()
    {
        var root = Root();
        foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (Path.GetExtension(file) is not (".cs" or ".razor" or ".js") || name.StartsWith("bin/", StringComparison.Ordinal)
                || name.StartsWith("obj/", StringComparison.Ordinal) || name.StartsWith("wwwroot/lib/", StringComparison.Ordinal)
                || name.StartsWith("Data/Migrations/", StringComparison.Ordinal))
            {
                continue;
            }
            foreach (var line in File.ReadLines(file))
            {
                yield return (name, line);
            }
        }
    }

    // stored names stay
    private static bool Stored(string line) => line.Contains("[Column(", StringComparison.Ordinal) || line.Contains("[Table(", StringComparison.Ordinal);

    [Fact]
    public void The_lead_of_a_case_is_called_Vorgangsleitung()
        => Assert.Empty(Lines().Where(l => !Stored(l.Line) && OldLead.IsMatch(l.Line)).Select(l => $"{l.File}: {l.Line.Trim()}"));

    [Fact]
    public void Routes_of_every_kind_are_called_Routen()
    {
        string[] kept = ["Infrastructure/Changelog/ChangelogContent.cs", "Infrastructure/Handbook/Content/GlossaryContent.cs",
            "Services/Llm/HiddenNames.cs"];

        Assert.Empty(Lines().Where(l => !Stored(l.Line) && !kept.Contains(l.File) && OldRoute.IsMatch(l.Line)).Select(l => $"{l.File}: {l.Line.Trim()}"));
    }

    [Fact]
    public void A_notice_is_called_Aushang_and_is_confirmed()
    {
        // banner, print, old texts
        string[] kept = ["Infrastructure/Changelog/ChangelogContent.cs", "Infrastructure/Handbook/Content/GlossaryContent.cs",
            "Services/Llm/HiddenNames.cs", "Navigation/SettingsPages.cs", "Components/Pages/Admin/Shared/SystemSettingsPanel.razor",
            "Components/Pages/Board/AnnouncementPrint.razor"];
        static bool Silent(string line) => line.TrimStart().StartsWith("//", StringComparison.Ordinal)
            || line.TrimStart().StartsWith("@*", StringComparison.Ordinal) || line.Contains("\"quittieren\"", StringComparison.Ordinal);

        Assert.Empty(Lines().Where(l => !Stored(l.Line) && !Silent(l.Line) && !kept.Contains(l.File) && OldNotice.IsMatch(l.Line))
            .Select(l => $"{l.File}: {l.Line.Trim()}"));
    }

    [Theory]
    [InlineData("\"Fallführer\"", true)]
    [InlineData("<h2>Fallführung</h2>", true)]
    [InlineData("\"Fallf\\u00fchrer\"", true)]
    [InlineData("\"Vorgangsleitung\"", false)]
    public void The_scan_finds_the_old_word(string line, bool found) => Assert.Equal(found, OldLead.IsMatch(line));
}
