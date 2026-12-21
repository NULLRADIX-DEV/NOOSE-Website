using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.RegularExpressions;
using NOOSE_Website.Data.Entities.Administration;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Structural guard: the by-id clearance guard must know every record type the panels hand it.</summary>
/// <remarks>
/// It refuses a type it does not know. A record page that gains a comment, tag, link or field panel without an
/// entry in <see cref="RecordVisibility.IsLevelFree"/> would refuse every write there, and only at runtime.
/// </remarks>
public sealed partial class RecordTypeGuardScanTests
{
    [Fact]
    public async Task Every_type_the_panels_pass_is_known_to_the_guard()
    {
        var scanned = Scanned();
        // else the guard went blind
        Assert.Contains("KassenBuchung", scanned);

        using var ctx = new SqliteTestContext();
        using var db = ctx.NewContext();
        ClaimsPrincipal agent = ClaimsPrincipalBuilder.Agent().WithRank(Rank.Trainee);
        var refused = new List<string>();
        foreach (var type in scanned
                     .Concat(LinkService.KnownTypes)
                     .Concat(QuickCapture.CommentTargets)
                     .Concat(RecordBatch.Taggable)
                     // passed through a constant or in code
                     .Append(nameof(AdministrationWorkspace)).Append(nameof(Appointment))
                     .Distinct().Order(StringComparer.Ordinal))
        {
            if (await Record.ExceptionAsync(() => Permission.RequireMaySeeClassifiedAsync(db, agent, type, "missing")) is not null)
            {
                refused.Add(type);
            }
        }

        Assert.True(refused.Count == 0,
            "RecordVisibility.IsLevelFree kennt diese Aktentypen nicht, jedes Schreiben an ihnen würde abgelehnt: "
            + string.Join(", ", refused));
    }

    /// <summary>CLR type names wired to a panel whose service asks the guard.</summary>
    private static HashSet<string> Scanned()
    {
        var root = SourceRoot();
        Assert.True(Directory.Exists(root), $"Quellordner nicht gefunden: {root}");

        return Directory
            .EnumerateFiles(root, "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(f => GuardedPanel().Matches(File.ReadAllText(f)))
            .Select(m => m.Groups["clr"].Value)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>A panel that writes links, tags, comments or fields, and the record type it is wired to.</summary>
    [GeneratedRegex(@"<(?:CommentPanel|TagChips|CustomFieldsPanel|RecordLinksPanel|OrgRelationsPanel|LinkSuggestionPanel)\b[^>]*?EntityType=""@nameof\((?<clr>[A-Za-z0-9_]+)\)""", RegexOptions.Singleline)]
    private static partial Regex GuardedPanel();

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));
}
