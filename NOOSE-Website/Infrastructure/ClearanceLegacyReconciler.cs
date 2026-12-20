using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure;

/// <summary>Sets the clearance level to what the legacy flags say where only the flags were written.</summary>
/// <remarks>
/// Runs at startup. The first run fills the new column from the old flags; later runs catch a rollback build that
/// wrote only the flags. A row whose flags read as open is never touched, so FAP and an unmirrored SAP stay put.
/// </remarks>
public static class ClearanceLegacyReconciler
{
#pragma warning disable CS0618 // legacy mirror
    private const string Classified = nameof(Person.IsClassified);
    private const string Tru = nameof(Person.IsTRUClassified);
    private const string Hrb = nameof(Person.IsHRBClassified);
#pragma warning restore CS0618
    private const string Level = nameof(Person.SecrecyLevel);
    private const string Key = nameof(Person.Id);
    private const int ChunkSize = 500;

    internal sealed record Row(string Id, bool Classified, bool Tru, bool Hrb, DocumentClassification Level);

    /// <summary>Reconciles the nine record types; returns the rows changed.</summary>
    public static async Task<int> RunAsync(AppDbContext db, CancellationToken ct)
    {
        var changed = 0;
        changed += await ReconcileAsync(db.People, document: false, ct);
        changed += await ReconcileAsync(db.Factions, document: false, ct);
        changed += await ReconcileAsync(db.PersonGroups, document: false, ct);
        changed += await ReconcileAsync(db.Parties, document: false, ct);
        changed += await ReconcileAsync(db.Operations, document: false, ct);
        changed += await ReconcileAsync(db.Cases, document: false, ct);
        changed += await ReconcileAsync(db.DrugRoutes, document: false, ct);
        changed += await ReconcileAsync(db.Documents, document: true, ct);
        changed += await ReconcileAsync(db.LibraryFiles, document: true, ct);
        return changed;
    }

    /// <summary>Level the row has to take; None when it stays as it is.</summary>
    private static DocumentClassification Target(Row row, bool document)
    {
        var legacy = document
            ? SecrecyMirror.FromLegacyDocument(row.Classified, row.Tru, row.Hrb)
            : SecrecyMirror.FromLegacyRecord(row.Classified, row.Tru, row.Hrb);
        var mirror = document ? SecrecyMirror.ForDocument(row.Level) : SecrecyMirror.ForRecord(row.Level);
        var inStep = mirror == (row.Classified, row.Tru, row.Hrb);
        return legacy == DocumentClassification.None || inStep || row.Level == legacy
            ? DocumentClassification.None
            : legacy;
    }

    /// <summary>Rows whose legacy flags say restricted, trashed ones included.</summary>
    internal static IQueryable<Row> LoadQuery<T>(DbSet<T> set)
        where T : class
        => set.IgnoreQueryFilters().AsNoTracking()
            .Where(x => EF.Property<bool>(x, Classified) || EF.Property<bool>(x, Tru) || EF.Property<bool>(x, Hrb))
            .Select(x => new Row(EF.Property<string>(x, Key), EF.Property<bool>(x, Classified),
                EF.Property<bool>(x, Tru), EF.Property<bool>(x, Hrb), EF.Property<DocumentClassification>(x, Level)));

    private static async Task<int> ReconcileAsync<T>(DbSet<T> set, bool document, CancellationToken ct)
        where T : class
    {
        var rows = await LoadQuery(set).ToListAsync(ct);

        var changed = 0;
        var targets = rows
            .Select(r => (r.Id, Target: Target(r, document)))
            .Where(r => r.Target != DocumentClassification.None)
            .GroupBy(r => r.Target, r => r.Id);
        foreach (var group in targets)
        {
            var target = group.Key;
            foreach (var chunk in group.Chunk(ChunkSize))
            {
                var ids = chunk.ToList();
                changed += await set.IgnoreQueryFilters()
                    .Where(x => ids.Contains(EF.Property<string>(x, Key)))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => EF.Property<DocumentClassification>(x, Level), target), ct);
            }
        }
        return changed;
    }
}
