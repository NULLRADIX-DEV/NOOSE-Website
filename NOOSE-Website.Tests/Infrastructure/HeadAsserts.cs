using System.Reflection;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Property-by-property comparison of a detail entity and a head completed with its body.</summary>
public static class HeadAsserts
{
    public static void SameProperties(object expected, object actual, params string[] skip)
    {
        foreach (var prop in expected.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0 || skip.Contains(prop.Name))
            {
                continue;
            }
            var left = prop.GetValue(expected);
            var right = prop.GetValue(actual);
            if (left is System.Collections.IEnumerable lists && left is not string)
            {
                var a = lists.Cast<object>().OrderBy(o => ((dynamic)o).Id).ToList();
                var b = ((System.Collections.IEnumerable)right!).Cast<object>().OrderBy(o => ((dynamic)o).Id).ToList();
                Assert.True(a.Count == b.Count, $"{expected.GetType().Name}.{prop.Name} count {a.Count} vs {b.Count}");
                for (var i = 0; i < a.Count; i++)
                {
                    SameProperties(a[i], b[i], skip);
                }
            }
            else
            {
                Assert.True(Equals(left, right), $"{expected.GetType().Name}.{prop.Name}: {left} vs {right}");
            }
        }
    }

    /// <summary>
    /// Every scalar property of the entity carries a non-default value, and so does every column of each kind of child row
    /// in at least one row, so a dropped column cannot hide. Children are pooled because a list legitimately mixes rows
    /// (a deleted photo, one without a focal point). A list that is empty fails, unless the caller names it in skip as one
    /// the detail does not carry.
    /// </summary>
    public static void AllScalarsSeeded(object entity, params string[] skip)
    {
        var missing = new List<string>();
        CollectUnseeded([entity], skip, missing, new HashSet<object>(ReferenceEqualityComparer.Instance));
        Assert.True(missing.Count == 0, "not seeded: " + string.Join(", ", missing.Distinct()));
    }

    private static void CollectUnseeded(IReadOnlyList<object> rows, string[] skip, List<string> missing, HashSet<object> seen)
    {
        if (!rows.Aggregate(false, (any, r) => seen.Add(r) | any))
        {
            return;
        }
        foreach (var prop in rows[0].GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0 || skip.Contains(prop.Name))
            {
                continue;
            }
            var type = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
            var values = rows.Select(prop.GetValue).ToList();
            if (values.Any(v => v is System.Collections.IEnumerable and not string))
            {
                var children = values.OfType<System.Collections.IEnumerable>().SelectMany(c => c.Cast<object>()).ToList();
                if (children.Count == 0)
                {
                    // an unseeded list would let a dropped child column pass unnoticed
                    missing.Add($"{rows[0].GetType().Name}.{prop.Name} (empty list)");
                }
                else
                {
                    CollectUnseeded(children, skip, missing, seen);
                }
                continue;
            }
            var scalar = type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(DateTime) || type == typeof(decimal)
                || type == typeof(Guid) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan)
                || type == typeof(DateOnly) || type == typeof(TimeOnly);
            if (scalar && values.All(v => IsEmpty(v, type)))
            {
                missing.Add($"{rows[0].GetType().Name}.{prop.Name}");
            }
        }
    }

    private static bool IsEmpty(object? value, Type type)
        => value is null || value is string { Length: 0 } || (type != typeof(string) && Equals(value, Activator.CreateInstance(type)));
}
