using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using NOOSE_Website.Data.Entities.People;

namespace NOOSE_Website.Services.Lists;

/// <summary>Adds the words of the look to a people search.</summary>
public static class LookSearch
{
    /// <summary>The match, or a look holding one of the fragments; without fragments the match itself.</summary>
    public static Expression<Func<Person, bool>> Or(Expression<Func<Person, bool>> match, IReadOnlyList<string> fragments)
    {
        if (fragments.Count == 0)
        {
            return match;
        }

        var person = match.Parameters[0];
        Expression<Func<Person, string?>> look = p => p.Look;
        var column = ReplacingExpressionVisitor.Replace(look.Parameters[0], person, look.Body);
        var contains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
        var body = fragments.Aggregate(match.Body,
            (rest, fragment) => Expression.OrElse(rest, Expression.Call(column, contains, Expression.Constant(fragment))));
        return Expression.Lambda<Func<Person, bool>>(body, person);
    }
}
