using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The startup pass that lifts the clearance level to what the legacy flags say.</summary>
public sealed class ClearanceLegacyReconcilerTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    [Fact]
    public async Task Backfills_old_rows()
    {
        await SeedAsync(db =>
        {
            db.People.Add(Seed.Person("p1"));
            db.Documents.Add(new Document { Id = "d1", Title = "Vermerk" });
        });
        Execute("UPDATE Personen SET IstVerschlusssacheTRU = 1, IstVerschlusssache = 1 WHERE Id = 'p1'");
        Execute("UPDATE Dokumente SET IstVerschlusssache = 1 WHERE Id = 'd1'");

        Assert.Equal(2, await RunAsync());
        Assert.Equal(DocumentClassification.Tru, Level("Personen", "p1"));
        Assert.Equal(DocumentClassification.Leadership, Level("Dokumente", "d1"));
    }

    [Fact]
    public async Task Never_loosens()
    {
        await SeedAsync(db => db.People.Add(Seed.Person("p1", configure: p => p.SecrecyLevel = DocumentClassification.Sap)));
        Execute("UPDATE Personen SET IstVerschlusssache = 0, IstVerschlusssacheTRU = 0, IstVerschlusssacheHRB = 0");

        Assert.Equal(0, await RunAsync());
        Assert.Equal(DocumentClassification.Sap, Level("Personen", "p1"));
    }

    [Fact]
    public async Task Second_run_changes_nothing()
    {
        await SeedAsync(db =>
        {
            db.People.Add(Seed.Person("p1"));
            db.Factions.Add(Seed.Faction("f1"));
        });
        // flag combinations the mirror never writes
        Execute("UPDATE Personen SET IstVerschlusssacheHRB = 1");
        Execute("UPDATE Fraktionen SET IstVerschlusssache = 1, IstVerschlusssacheTRU = 1, IstVerschlusssacheHRB = 1");

        Assert.Equal(2, await RunAsync());
        Assert.Equal(0, await RunAsync());
        Assert.Equal(DocumentClassification.Hrb, Level("Personen", "p1"));
        Assert.Equal(DocumentClassification.Tru, Level("Fraktionen", "f1"));
    }

    [Fact]
    public async Task Leaves_fap_alone()
    {
        await SeedAsync(db =>
        {
            db.People.Add(Seed.Person("p1", configure: p => p.SecrecyLevel = DocumentClassification.Fap));
            db.LibraryFiles.Add(new LibraryFile
            {
                Id = "l1", Title = "Plan", OriginalName = "plan.pdf", FileNameSaved = "l1.pdf",
                ContentType = "application/pdf", SecrecyLevel = DocumentClassification.Fap,
            });
        });

        Assert.Equal(0, await RunAsync());
        Assert.Equal(DocumentClassification.Fap, Level("Personen", "p1"));
        Assert.Equal(DocumentClassification.Fap, Level("BibliothekDateien", "l1"));
    }

    [Fact]
    public async Task Keeps_a_mirrored_new_level()
    {
        await SeedAsync(db =>
        {
            db.Cases.Add(Seed.Case("c1", configure: c => c.SecrecyLevel = DocumentClassification.Sap));
            db.Documents.Add(new Document { Id = "d1", Title = "Vermerk", SecrecyLevel = DocumentClassification.DepartmentCiu });
        });

        Assert.Equal(0, await RunAsync());
        Assert.Equal(DocumentClassification.Sap, Level("Vorgaenge", "c1"));
        Assert.Equal(DocumentClassification.DepartmentCiu, Level("Dokumente", "d1"));
    }

    [Fact]
    public async Task Follows_a_rollback_build_that_wrote_only_the_flags()
    {
        await SeedAsync(db => db.Operations.Add(new Operation
        {
            Id = "o1", CaseNumber = "FIB-O-2026-0001", Title = "Nachtfalke", SecrecyLevel = DocumentClassification.Tru,
        }));
        Execute("UPDATE Operationen SET IstVerschlusssacheTRU = 0, IstVerschlusssacheHRB = 1 WHERE Id = 'o1'");

        Assert.Equal(1, await RunAsync());
        Assert.Equal(DocumentClassification.Hrb, Level("Operationen", "o1"));
    }

    private async Task SeedAsync(Action<AppDbContext> add)
    {
        await using var db = _ctx.NewContext();
        add(db);
        await db.SaveChangesAsync();
    }

    private async Task<int> RunAsync()
    {
        await using var db = _ctx.NewContext();
        return await ClearanceLegacyReconciler.RunAsync(db, CancellationToken.None);
    }

    private void Execute(string sql)
    {
        using var command = _ctx.Connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private DocumentClassification Level(string table, string id)
    {
        using var command = _ctx.Connection.CreateCommand();
        command.CommandText = $"SELECT Freigabe FROM {table} WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        return (DocumentClassification)Convert.ToInt32(command.ExecuteScalar());
    }
}
