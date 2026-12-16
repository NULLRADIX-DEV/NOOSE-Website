using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Lookups that run on every navigation or circuit tick, compiled once; each keeps its source for translation tests.</summary>
internal static class CompiledQueries
{
    /// <summary>Display-name query per nav record type; the soft-delete filter applies.</summary>
    internal static readonly IReadOnlyDictionary<string, Expression<Func<AppDbContext, string, IQueryable<string?>>>> RecordNameSource =
        new Dictionary<string, Expression<Func<AppDbContext, string, IQueryable<string?>>>>(StringComparer.Ordinal)
        {
            ["Person"] = (db, id) => db.People.Where(x => x.Id == id).Select(x => x.Name),
            ["Faction"] = (db, id) => db.Factions.Where(x => x.Id == id).Select(x => x.Name),
            ["PersonGroup"] = (db, id) => db.PersonGroups.Where(x => x.Id == id).Select(x => x.Name),
            ["Party"] = (db, id) => db.Parties.Where(x => x.Id == id).Select(x => x.Name),
            ["DrugRoute"] = (db, id) => db.DrugRoutes.Where(x => x.Id == id).Select(x => x.Designation),
            ["Operation"] = (db, id) => db.Operations.Where(x => x.Id == id).Select(x => x.Title),
            ["Case"] = (db, id) => db.Cases.Where(x => x.Id == id).Select(x => x.Title),
            ["Document"] = (db, id) => db.Documents.Where(x => x.Id == id).Select(x => x.Title),
            ["Law"] = (db, id) => db.Laws.Where(x => x.Id == id).Select(x => x.Title),
            ["Taskforce"] = (db, id) => db.Taskforces.Where(x => x.Id == id).Select(x => x.Name),
        };

    /// <summary>Display name of one record, null when missing or deleted; one delegate per type key.</summary>
    internal static readonly IReadOnlyDictionary<string, Func<AppDbContext, string, CancellationToken, Task<string?>>> RecordName =
        RecordNameSource.ToDictionary(p => p.Key, p => First(p.Value), StringComparer.Ordinal);

    /// <summary>Unread notifications of one recipient.</summary>
    internal static readonly Expression<Func<AppDbContext, string, IQueryable<Notification>>> UnreadSource =
        (db, agentId) => db.Notifications.Where(n => n.RecipientId == agentId && n.ReadAt == null);

    internal static readonly Func<AppDbContext, string, CancellationToken, Task<int>> UnreadCount = Count(UnreadSource);

    /// <summary>Started, not handed in and inside the grace, joined to a test that locks pages.</summary>
    internal static readonly Expression<Func<AppDbContext, string, DateTime, IQueryable<TestLockService.RunningAttempt>>> RunningTestsSource =
        (db, agentId, openFrom) => db.AgentTestAssignments.AsNoTracking()
            .Where(a => a.AgentId == agentId && a.StartedAt != null && a.CompletedAt == null
                && (a.DeadlineAt == null || a.DeadlineAt > openFrom))
            .Join(db.BewerbungTests.Where(t => t.BlockedPages != null), a => a.TestId, t => t.Id,
                (a, t) => new TestLockService.RunningAttempt(a.Id, a.StartedAt, t.Title, t.BlockedPages, a.DeadlineAt));

    internal static readonly Func<AppDbContext, string, DateTime, IAsyncEnumerable<TestLockService.RunningAttempt>> RunningTests =
        PerModel(() => EF.CompileAsyncQuery(RunningTestsSource));

    /// <summary>Status and security stamp of one agent, untracked.</summary>
    internal static readonly Expression<Func<AppDbContext, string, IQueryable<SessionState>>> SessionRowSource =
        (db, agentId) => db.Users.AsNoTracking()
            .Where(a => a.Id == agentId)
            .Select(a => new SessionState(a.Status, a.SecurityStamp));

    internal static readonly Func<AppDbContext, string, CancellationToken, Task<SessionState?>> SessionRow = First(SessionRowSource);

    /// <summary>What the circuit check reads of an agent.</summary>
    internal sealed record SessionState(AgentStatus Status, string? SecurityStamp);

    private static Func<AppDbContext, string, CancellationToken, Task<TResult?>> First<TResult>(
        Expression<Func<AppDbContext, string, IQueryable<TResult>>> source)
        => PerModel(() => EF.CompileAsyncQuery(Terminal<TResult?>(source, nameof(Queryable.FirstOrDefault), typeof(TResult))));

    private static Func<AppDbContext, string, CancellationToken, Task<int>> Count<TResult>(
        Expression<Func<AppDbContext, string, IQueryable<TResult>>> source)
        => PerModel(() => EF.CompileAsyncQuery(Terminal<int>(source, nameof(Queryable.Count), typeof(TResult))));

    /// <summary>Compiles once per model: EF refuses a compiled query on any model but its first.</summary>
    private static Func<AppDbContext, T1, T2, TResult> PerModel<T1, T2, TResult>(Func<Func<AppDbContext, T1, T2, TResult>> compile)
    {
        var byModel = new ConditionalWeakTable<IModel, Func<AppDbContext, T1, T2, TResult>>();
        return (db, first, second) => byModel.GetValue(db.Model, _ => compile())(db, first, second);
    }

    /// <summary>Ends a source query with a single-value operator and adds the cancellation parameter.</summary>
    private static Expression<Func<AppDbContext, string, CancellationToken, TOut>> Terminal<TOut>(
        LambdaExpression source, string method, Type element)
        => Expression.Lambda<Func<AppDbContext, string, CancellationToken, TOut>>(
            Expression.Call(typeof(Queryable), method, [element], source.Body),
            source.Parameters[0], source.Parameters[1], Expression.Parameter(typeof(CancellationToken), "cancellationToken"));
}
