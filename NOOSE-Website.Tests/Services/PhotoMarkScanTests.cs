using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Marks stay inside the agency: nothing that faces outwards or shows slides may name them.</summary>
public sealed class PhotoMarkScanTests
{
    private static readonly Regex Marks = new(@"PhotoMark|IMarkedPhoto|MarkedPrint|MarkedThumb|Scenes\.Marked|Markierungen", RegexOptions.Compiled);

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static IEnumerable<string> Files(params string[] parts)
        => Directory.EnumerateFiles(Path.Combine([Root(), .. parts]), "*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".cs" or ".razor");

    [Theory]
    [InlineData("Services/Public")]
    [InlineData("Models/Public")]
    [InlineData("Components/Public")]
    [InlineData("Components/Pages/Public")]
    [InlineData("Components/Pages/Portal")]
    [InlineData("Components/Pages/Presentations")]
    [InlineData("Models/Presentations")]
    [InlineData("Services/Discord")]
    [InlineData("Infrastructure/Discord")]
    public void Nothing_that_faces_outwards_knows_marks(string folder)
    {
        var files = Files(folder.Split('/')).ToList();

        Assert.NotEmpty(files);
        Assert.Empty(files.Where(f => Marks.IsMatch(File.ReadAllText(f))).Select(f => Path.GetRelativePath(Root(), f)));
    }

    [Fact]
    public void Picture_addresses_send_the_file_and_nothing_else()
        => Assert.Empty(Files("Components").Where(f => f.EndsWith("FileEndpointRouteBuilderExtensions.cs", StringComparison.Ordinal))
            .Where(f => Marks.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName));

    [Fact]
    public void Every_place_that_draws_marks_is_known()
    {
        var known = new[]
        {
            Path.Combine("Components", "Common", "Nr", "Entry.razor"), Path.Combine("Components", "Common", "Nr", "MarkedPrint.razor"),
            Path.Combine("Components", "Common", "Nr", "MarkedThumb.razor"),
            Path.Combine("Components", "Layout", "Shell", "ShellStage.razor"), Path.Combine("Components", "Pages", "People", "PersonDetail.razor"),
            Path.Combine("Components", "Pages", "People", "PersonPrint.razor"),
        };

        Assert.Equal(known.Order(StringComparer.Ordinal), Files("Components").Where(f => Marks.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(Root(), f)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_stage_wires_the_layer_and_its_tools()
    {
        string Script(string name) => File.ReadAllText(Path.Combine(Root(), "wwwroot", "nr", name));
        var stage = File.ReadAllText(Path.Combine(Root(), "Components", "Layout", "Shell", "ShellStage.razor"));

        Assert.Contains("from './marken.js'", Script("buehne.js"), StringComparison.Ordinal);
        // the swarm also draws the public pages, so it only gets the layer handed in
        Assert.Contains("schwarm($('schwarm'), stage, calm, malen)", Script("buehne.js"), StringComparison.Ordinal);
        Assert.Contains("overlay?.(g, marken", Script("schwarm.js"), StringComparison.Ordinal);
        Assert.DoesNotContain("marken.js", Script("schwarm.js"), StringComparison.Ordinal);
        Assert.Contains("SaveMarksAsync", Script("buehne.js"), StringComparison.Ordinal);
        foreach (Match id in Regex.Matches(Script("marken.js"), "'((?:marke|marken)-[a-z]+)'"))
        {
            Assert.Contains($"id=\"{id.Groups[1].Value}\"", stage, StringComparison.Ordinal);
        }
    }
}
