using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Abstractions;

namespace NOOSE_Website.Services;

/// <summary>Names and case numbers of the records one viewer may not open, to look for in stored FIBI text.</summary>
/// <remarks>
/// A stored answer or brief outlives the rights and levels it was written under, and the names in it are plain text.
/// Matched as whole words, case included. A hidden record with an everyday word for a title withholds a little too
/// much, never too little; names of up to three letters are not looked for.
/// </remarks>
public sealed class HiddenNames
{
    private const int MinLength = 4;

    private readonly List<string> _names;

    private HiddenNames(IEnumerable<string?> names)
        => _names = names.Select(n => n?.Trim() ?? string.Empty).Where(n => n.Length >= MinLength)
            .Distinct(StringComparer.Ordinal).ToList();

    /// <summary>Loads them, trash included; nothing and no query for a viewer who reads every level.</summary>
    public static async Task<HiddenNames> LoadAsync(AppDbContext db, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        var names = new List<string?>();
        if (scope.Clearance.SeesAll)
        {
            return new HiddenNames(names);
        }

        async Task Add<T>(IQueryable<T> open, Expression<Func<T, Label>> label) where T : class, IClassifiableRecord
        {
            var readable = open.Select(x => x.Id);
            foreach (var row in await db.Set<T>().AsNoTracking().IgnoreQueryFilters()
                .Where(x => !readable.Contains(x.Id)).Select(label).ToListAsync(cancellationToken))
            {
                names.Add(row.Name);
                names.Add(row.CaseNumber);
            }
        }
        Task Record<T>(Expression<Func<T, Label>> label) where T : class, IClassifiableRecord
            => Add(db.Set<T>().IgnoreQueryFilters().OnlyVisible(db, scope.Clearance), label);

        await Record<Data.Entities.People.Person>(x => new Label { Name = x.Name, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Factions.Faction>(x => new Label { Name = x.Name, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Groups.PersonGroup>(x => new Label { Name = x.Name, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Parties.Party>(x => new Label { Name = x.Name, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.DrugRoutes.DrugRoute>(x => new Label { Name = x.Designation, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Operations.Operation>(x => new Label { Name = x.Title, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Cases.Case>(x => new Label { Name = x.Title, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Common.LibraryFile>(x => new Label { Name = x.Title });
        // all three layers
        await Add(db.Documents.IgnoreQueryFilters().OnlyVisible(db, scope), x => new Label { Name = x.Title });
        return new HiddenNames(names);
    }

    /// <summary>True if the text names one of them.</summary>
    public bool In(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }
        foreach (var name in _names)
        {
            for (var at = text.IndexOf(name, StringComparison.Ordinal); at >= 0; at = text.IndexOf(name, at + 1, StringComparison.Ordinal))
            {
                var end = at + name.Length;
                if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private sealed class Label
    {
        public string? Name { get; init; }
        public string? CaseNumber { get; init; }
    }
}
