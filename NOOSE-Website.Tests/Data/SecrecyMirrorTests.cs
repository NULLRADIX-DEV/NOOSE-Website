using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Infrastructure; // avoids Data shadowing

/// <summary>The clearance level and the three legacy flags it writes for a rollback build.</summary>
public class SecrecyMirrorTests
{
    private static readonly Type[] NineTypes =
    [
        typeof(Person), typeof(Faction), typeof(PersonGroup), typeof(Party), typeof(Operation),
        typeof(Case), typeof(DrugRoute), typeof(Document), typeof(LibraryFile),
    ];

    [Theory]
    [InlineData(DocumentClassification.None)]
    [InlineData(DocumentClassification.Leadership)]
    [InlineData(DocumentClassification.Tru)]
    [InlineData(DocumentClassification.Hrb)]
    public void Mirror_round_trips_old_levels(DocumentClassification level)
    {
        var (classified, tru, hrb) = SecrecyMirror.ForRecord(level);
        Assert.Equal(level, SecrecyMirror.FromLegacyRecord(classified, tru, hrb));

        (classified, tru, hrb) = SecrecyMirror.ForDocument(level);
        Assert.Equal(level, SecrecyMirror.FromLegacyDocument(classified, tru, hrb));
    }

    [Theory]
    [InlineData(DocumentClassification.Sap, true)]
    [InlineData(DocumentClassification.DepartmentDoa, true)]
    [InlineData(DocumentClassification.DepartmentGiu, true)]
    [InlineData(DocumentClassification.DepartmentCiu, true)]
    [InlineData(DocumentClassification.Fap, false)]
    public void New_levels_mirror_as_expected(DocumentClassification level, bool classified)
    {
        // an old build sees leadership-only, FAP as open
        Assert.Equal((classified, false, false), SecrecyMirror.ForRecord(level));
        Assert.Equal((classified, false, false), SecrecyMirror.ForDocument(level));
    }

    [Fact]
    public void Each_legacy_reading_keeps_its_own_order()
    {
        Assert.Equal(DocumentClassification.Tru, SecrecyMirror.FromLegacyRecord(true, true, true));
        Assert.Equal(DocumentClassification.Hrb, SecrecyMirror.FromLegacyRecord(false, false, true));
        Assert.Equal(DocumentClassification.Leadership, SecrecyMirror.FromLegacyRecord(true, false, false));

        // on documents the leadership flag wins
        Assert.Equal(DocumentClassification.Leadership, SecrecyMirror.FromLegacyDocument(true, true, false));
        Assert.Equal(DocumentClassification.Tru, SecrecyMirror.FromLegacyDocument(false, true, true));
        Assert.Equal(DocumentClassification.None, SecrecyMirror.FromLegacyDocument(false, false, false));
    }

    [Fact]
    public void Only_the_nine_types_count_as_legacy_flags()
    {
        Assert.True(SecrecyMirror.IsLegacyFlag(new Person(), "LegacyClassified"));
        Assert.True(SecrecyMirror.IsLegacyFlag(new Case(), "LegacyHrbClassified"));
        Assert.True(SecrecyMirror.IsLegacyFlag(new Document(), "LegacyTruClassified"));
        Assert.True(SecrecyMirror.IsLegacyFlag(new LibraryFile(), "LegacyClassified"));
        Assert.False(SecrecyMirror.IsLegacyFlag(new Person(), nameof(Person.SecrecyLevel)));

        // keeps its own meaning
        Assert.False(SecrecyMirror.IsLegacyFlag(new Taskforce(), "IsClassified"));
    }

    [Fact]
    public void Level_is_read_through_its_field_from_its_own_column()
    {
        using var ctx = new SqliteTestContext();
        using var db = ctx.NewContext();

        foreach (var type in NineTypes)
        {
            var entity = db.Model.FindEntityType(type)!;
            var level = entity.FindProperty(nameof(Person.SecrecyLevel));
            Assert.NotNull(level);
            Assert.Equal("Freigabe", level.GetColumnName());
            // loading must not run the mirror
            Assert.Equal("_secrecyLevel", level.FieldInfo?.Name);
            Assert.Equal(PropertyAccessMode.PreferField, level.GetPropertyAccessMode());
        }

        Assert.Null(db.Model.FindEntityType(typeof(Document))!.FindProperty("Classification"));
        Assert.Null(db.Model.FindEntityType(typeof(LibraryFile))!.FindProperty("Classification"));
    }

    [Fact]
    public async Task Setting_the_level_writes_the_legacy_columns()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", configure: p => p.SecrecyLevel = DocumentClassification.Hrb));
            db.Factions.Add(Seed.Faction("f1", configure: f => f.SecrecyLevel = DocumentClassification.Sap));
            db.Documents.Add(new Document { Id = "d1", Title = "Vermerk", SecrecyLevel = DocumentClassification.Tru });
            db.LibraryFiles.Add(new LibraryFile
            {
                Id = "l1", Title = "Plan", OriginalName = "plan.pdf", FileNameSaved = "l1.pdf",
                ContentType = "application/pdf", SecrecyLevel = DocumentClassification.Leadership,
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal((1L, 0L, 1L, 3L), Columns(ctx, "Personen", "p1"));
        Assert.Equal((1L, 0L, 0L, 5L), Columns(ctx, "Fraktionen", "f1"));
        Assert.Equal((0L, 1L, 0L, 2L), Columns(ctx, "Dokumente", "d1"));
        Assert.Equal((1L, 0L, 0L, 1L), Columns(ctx, "BibliothekDateien", "l1"));
    }

    [Fact]
    public async Task A_level_change_is_logged_once_as_the_level()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = NewAuditedContext(ctx))
        {
            db.People.Add(Seed.Person("p1"));
            await db.SaveChangesAsync();

            var person = await db.People.SingleAsync();
            person.SecrecyLevel = DocumentClassification.Tru;
            await db.SaveChangesAsync();
        }

        await using var read = ctx.NewContext();
        var row = await read.AuditLogs.SingleAsync(a => a.EntityType == nameof(Person) && a.Action == AuditAction.Modified);
        Assert.NotNull(row.ChangesJson);
        Assert.Contains(nameof(Person.SecrecyLevel), row.ChangesJson);
        Assert.DoesNotContain("LegacyClassified", row.ChangesJson);
        Assert.DoesNotContain("LegacyTruClassified", row.ChangesJson);
        Assert.DoesNotContain("LegacyHrbClassified", row.ChangesJson);
    }

    private static (long Classified, long Tru, long Hrb, long Level) Columns(SqliteTestContext ctx, string table, string id)
    {
        using var command = ctx.Connection.CreateCommand();
        command.CommandText =
            $"SELECT IstVerschlusssache, IstVerschlusssacheTRU, IstVerschlusssacheHRB, Freigabe FROM {table} WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3));
    }

    private static AppDbContext NewAuditedContext(SqliteTestContext ctx)
        => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(ctx.Connection)
            .AddInterceptors(new AuditSaveChangesInterceptor(new FixedUser()))
            .Options);

    private sealed class FixedUser : ICurrentUserService
    {
        public Task<CurrentUserInfo> GetAsync() => Task.FromResult(Get());

        public CurrentUserInfo Get() => new("lead", "Falcon", true, false, false);
    }
}
