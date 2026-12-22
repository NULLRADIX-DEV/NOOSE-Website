using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Holds every read on the clearance level; the three legacy flags exist for a rollback only.</summary>
public sealed partial class LegacySecrecyScanTests
{
    private static readonly string[] Allowed =
    [
        "Data/Entities/", "Data/AppDbContext.cs", "Data/Migrations/", "Services/SecrecyMirror.cs",
        "Infrastructure/ClearanceLegacyReconciler.cs", "obj/", "bin/",
    ];

    [Fact]
    public void No_code_reads_the_legacy_flags()
    {
        var root = AppRoot();
        var files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".razor", StringComparison.Ordinal))
            .Select(f => (Path: f, Name: Path.GetRelativePath(root, f).Replace('\\', '/')))
            .Where(f => !Allowed.Any(a => f.Name.StartsWith(a, StringComparison.Ordinal)))
            .ToList();

        // guards the path
        Assert.True(files.Count > 500, $"only {files.Count} files found");
        Assert.Empty(files.Where(f => LegacyFlag().IsMatch(File.ReadAllText(f.Path))).Select(f => f.Name));
    }

    [Theory]
    [InlineData("People/Person.cs")]
    [InlineData("Factions/Faction.cs")]
    [InlineData("Groups/PersonGroup.cs")]
    [InlineData("Parties/Party.cs")]
    [InlineData("Operations/Operation.cs")]
    [InlineData("Cases/Case.cs")]
    [InlineData("DrugRoutes/DrugRoute.cs")]
    [InlineData("Common/Document.cs")]
    [InlineData("Common/LibraryFile.cs")]
    public void The_flags_are_written_by_the_level_alone(string entity)
    {
        var text = File.ReadAllText(Path.Combine(AppRoot(), "Data", "Entities", entity));

        Assert.Equal(3, PrivateFlag().Count(text));
        // declaration plus mirror
        Assert.Equal(6, LegacyFlag().Count(text));
    }

    private static string AppRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    [GeneratedRegex(@"\bLegacy(Tru|Hrb)?Classified\b")]
    private static partial Regex LegacyFlag();

    [GeneratedRegex(@"public bool Legacy(Tru|Hrb)?Classified \{ get; private set; \}")]
    private static partial Regex PrivateFlag();
}
