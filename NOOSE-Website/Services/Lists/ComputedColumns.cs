using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Services.Lists;

/// <summary>Recency cutoff times.</summary>
public readonly record struct RecencyCutoffs(bool TypeExempt, DateTime WarnBefore, DateTime StaleBefore)
{
    public static RecencyCutoffs From(RecencySettings settings, bool typeExempt, DateTime now)
        => new(typeExempt || settings.AgingDisabled, now.AddDays(-settings.WarningDays), now.AddDays(-settings.StaleDays));

    /// <summary>Secrecy level of a record from its three flags.</summary>
    public static DocumentClassification SecrecyOf(bool classified, bool tru, bool hrb)
        => !classified ? DocumentClassification.None
            : tru ? DocumentClassification.Tru
            : hrb ? DocumentClassification.Hrb
            : DocumentClassification.Leadership;

    /// <summary>In-memory twin of the SQL recency level.</summary>
    public RecencyLevel LevelOf(bool recordExempt, bool isArchived, DateTime reference)
        => TypeExempt || RecencyAssessment.NeverAges(recordExempt, isArchived) ? RecencyLevel.Fresh
            : reference <= StaleBefore ? RecencyLevel.Stale
            : reference <= WarnBefore ? RecencyLevel.Warning
            : RecencyLevel.Fresh;
}

/// <summary>Computed list columns as expressions EF can turn into SQL.</summary>
public static class ComputedColumns
{
    public static Expression<Func<T, RecencyLevel>> RecencyLevelOf<T>(
        RecencyCutoffs c,
        Expression<Func<T, DateTime>> reference,
        Expression<Func<T, bool>> recordExempt,
        Expression<Func<T, bool>> isArchived)
    {
        var p = Expression.Parameter(typeof(T), "x");
        var fresh = Expression.Constant(RecencyLevel.Fresh);
        if (c.TypeExempt)
            return Expression.Lambda<Func<T, RecencyLevel>>(fresh, p);

        var refDate = ReplacingExpressionVisitor.Replace(reference.Parameters[0], p, reference.Body);
        var neverAges = Expression.OrElse(
            ReplacingExpressionVisitor.Replace(recordExempt.Parameters[0], p, recordExempt.Body),
            ReplacingExpressionVisitor.Replace(isArchived.Parameters[0], p, isArchived.Body));
        var level = Expression.Condition(
            Expression.LessThanOrEqual(refDate, Param(c.StaleBefore)),
            Expression.Constant(RecencyLevel.Stale),
            Expression.Condition(
                Expression.LessThanOrEqual(refDate, Param(c.WarnBefore)),
                Expression.Constant(RecencyLevel.Warning),
                fresh));
        return Expression.Lambda<Func<T, RecencyLevel>>(Expression.Condition(neverAges, fresh, level), p);
    }

    /// <summary>Filter on one recency level.</summary>
    public static Expression<Func<T, bool>> Is<T>(Expression<Func<T, RecencyLevel>> level, RecencyLevel wanted)
        => Expression.Lambda<Func<T, bool>>(Expression.Equal(level.Body, Expression.Constant(wanted)), level.Parameters);

    /// <summary>Rank of the effective status by its display name, alphabetically.</summary>
    public static Expression<Func<T, int>> LifeStatusRank<T>(
        Expression<Func<T, LifeStatus>> saved,
        Expression<Func<T, DateTime?>> deadUntil,
        DateTime now)
    {
        var p = Expression.Parameter(typeof(T), "x");
        var status = ReplacingExpressionVisitor.Replace(saved.Parameters[0], p, saved.Body);
        var until = ReplacingExpressionVisitor.Replace(deadUntil.Parameters[0], p, deadUntil.Body);

        var ranks = Enum.GetValues<LifeStatus>()
            .OrderBy(s => LifeStatusDisplay.Name(s), StringComparer.CurrentCulture)
            .Select((s, i) => (Status: s, Rank: i))
            .ToDictionary(x => x.Status, x => x.Rank);

        Expression chain = Expression.Constant(ranks.Count);
        foreach (var (s, rank) in ranks.OrderByDescending(x => x.Value))
        {
            chain = Expression.Condition(
                Expression.Equal(status, Expression.Constant(s)),
                Expression.Constant(rank),
                chain);
        }

        var expired = Expression.AndAlso(
            Expression.Equal(status, Expression.Constant(LifeStatus.Dead)),
            Expression.LessThanOrEqual(until, Expression.Convert(Param(now), typeof(DateTime?))));
        var body = Expression.Condition(expired, Expression.Constant(ranks[LifeStatus.Alive]), chain);
        return Expression.Lambda<Func<T, int>>(body, p);
    }

    /// <summary>Splice an argument expression into the second parameter of a shape.</summary>
    public static Expression<Func<T, TResult>> Splice<T, TArg, TResult>(
        Expression<Func<T, TArg, TResult>> shape,
        Expression<Func<T, TArg>> arg)
    {
        var p = Expression.Parameter(typeof(T), "x");
        var argBody = ReplacingExpressionVisitor.Replace(arg.Parameters[0], p, arg.Body);
        var body = new ReplacingExpressionVisitor(
            [shape.Parameters[0], shape.Parameters[1]], [p, argBody]).Visit(shape.Body);
        return Expression.Lambda<Func<T, TResult>>(body, p);
    }

    private static MemberExpression Param(DateTime value)
        => Expression.Property(Expression.Constant(new Box(value)), nameof(Box.Value));

    private sealed record Box(DateTime Value);
}
