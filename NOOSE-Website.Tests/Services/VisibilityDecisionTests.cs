using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>The central check answers every table by a rule, and no for what it does not know.</summary>
public sealed partial class VisibilityDecisionTests
{
    private static string Source([CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Services", "Visibility.cs")));

    [GeneratedRegex(@"nameof\((?:[\w.]+\.)?(\w+)\)")]
    private static partial Regex Named();

    [Fact]
    public void Every_table_is_decided_exactly_once()
    {
        using var ctx = new SqliteTestContext();
        using var db = ctx.NewContext();
        var tables = db.Model.GetEntityTypes().Select(t => t.ClrType.Name)
            .Where(n => !n.StartsWith("Identity", StringComparison.Ordinal)).Distinct().ToList();
        var own = Named().Matches(Source()).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(nameof(Person), own);

        int Rules(string table) => (own.Contains(table) ? 1 : 0) + (ChildRecords.ByType.ContainsKey(table) ? 1 : 0)
            + (ChildRecords.NeverAddressed.Contains(table) ? 1 : 0);

        // a new table needs a rule in Visibility or ChildRecords
        var undecided = tables.Where(t => Rules(t) != 1).ToList();
        Assert.Empty(undecided);
        Assert.Empty(ChildRecords.NeverAddressed.Except(tables));
        Assert.Empty(ChildRecords.ByType.Keys.Except(tables));
    }

    [Theory]
    [InlineData("Widget")]
    [InlineData("person")]
    [InlineData("")]
    [InlineData("AuditLog")]
    [InlineData(nameof(SapGrant))]
    public async Task What_has_no_rule_is_closed_to_everyone(string type)
    {
        using var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
        db.People.Add(Seed.Person("p"));
        await db.SaveChangesAsync();

        Assert.False(await Visibility.IsRecordVisibleAsync(db, type, "p", TestScopes.Leader));
    }

    [Fact]
    public async Task An_entry_is_as_open_as_every_record_it_names()
    {
        using var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
        db.People.AddRange(Seed.Person("open"), Seed.Person("eap", configure: p => p.SecrecyLevel = DocumentClassification.Leadership));
        db.Factions.Add(Seed.Faction("f"));
        db.PersonAliases.AddRange(
            new PersonAlias { Id = "a-open", PersonId = "open", AliasName = "x" },
            new PersonAlias { Id = "a-eap", PersonId = "eap", AliasName = "x" });
        db.FactionMembers.AddRange(
            new FactionMember { Id = "m-open", FactionId = "f", PersonId = "open" },
            new FactionMember { Id = "m-eap", FactionId = "f", PersonId = "eap" });
        db.Comments.AddRange(
            new Comment { Id = "c-eap", EntityType = nameof(Person), EntityId = "eap", Text = "x" },
            // an entry of an entry
            new Comment { Id = "c-nested", EntityType = nameof(Comment), EntityId = "c-eap", Text = "x" });
        await db.SaveChangesAsync();

        async Task<bool> Opens(string type, string id, ViewerScope scope) => await Visibility.IsRecordVisibleAsync(db, type, id, scope);

        Assert.True(await Opens(nameof(PersonAlias), "a-open", TestScopes.Junior));
        Assert.True(await Opens(nameof(FactionMember), "m-open", TestScopes.Junior));
        foreach (var (type, id) in new[] { (nameof(PersonAlias), "a-eap"), (nameof(FactionMember), "m-eap"), (nameof(Comment), "c-eap") })
        {
            Assert.False(await Opens(type, id, TestScopes.Junior));
            Assert.True(await Opens(type, id, TestScopes.Leader));
        }
        Assert.False(await Opens(nameof(Comment), "c-nested", TestScopes.Leader));
        Assert.False(await Opens(nameof(PersonAlias), "gibt-es-nicht", TestScopes.Leader));
    }
}
