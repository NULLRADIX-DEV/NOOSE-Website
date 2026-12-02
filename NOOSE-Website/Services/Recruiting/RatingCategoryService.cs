using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IRatingCategoryService" />
public class RatingCategoryService(IDbContextFactory<AppDbContext> dbFactory, IMemoryCache cache) : IRatingCategoryService
{
    public const string SettingKey = "BewertungsKategorien";
    public const string AuditType = "RatingCategories";
    public const int MaxNameLength = 60;
    private const string CacheKey = "bewertung:kategorien";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(10);

    public async Task<IReadOnlyList<RatingCategory>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (cache.TryGetValue(CacheKey, out IReadOnlyList<RatingCategory>? cached) && cached is not null)
        {
            return cached;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var list = await LoadAsync(db, cancellationToken);
        cache.Set(CacheKey, list, CacheDuration);
        return list;
    }

    public async Task SaveAsync(IReadOnlyList<RatingCategory> categories, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireRecruitingDecision(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var current = await LoadAsync(db, cancellationToken);
        var cleaned = Clean(categories, current);
        var json = JsonSerializer.Serialize(cleaned);

        var row = await db.SystemSettings.FirstOrDefaultAsync(e => e.Key == SettingKey, cancellationToken);
        if (row is null)
        {
            db.SystemSettings.Add(new SystemSetting { Key = SettingKey, Value = json });
        }
        else
        {
            row.Value = json;
        }
        // settings carry no audit
        db.AuditLogs.Add(ManualAudit.Row(AuditType, "global", AuditAction.Modified, actor,
            ManualAudit.Change("Bewertungskategorien", Summarise(current), Summarise(cleaned))));
        await db.SaveChangesAsync(cancellationToken);
        cache.Remove(CacheKey);
    }

    private static async Task<IReadOnlyList<RatingCategory>> LoadAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var raw = (await db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Key == SettingKey, cancellationToken))?.Value;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return RatingRules.Defaults;
        }
        try
        {
            var list = JsonSerializer.Deserialize<List<RatingCategory>>(raw);
            return list is { Count: > 0 } ? list.OrderBy(c => c.Order).ToList() : RatingRules.Defaults;
        }
        catch (JsonException)
        {
            return RatingRules.Defaults;
        }
    }

    private static List<RatingCategory> Clean(IReadOnlyList<RatingCategory> input, IReadOnlyList<RatingCategory> current)
    {
        var result = new List<RatingCategory>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var order = 0;
        foreach (var category in input.OrderBy(c => c.Order))
        {
            var name = category.Name?.Trim() ?? string.Empty;
            if (name.Length == 0)
            {
                throw new InvalidOperationException("Jede Kategorie braucht einen Namen.");
            }
            if (name.Length > MaxNameLength)
            {
                throw new InvalidOperationException($"Ein Kategoriename darf höchstens {MaxNameLength} Zeichen haben.");
            }
            if (!names.Add(name))
            {
                throw new InvalidOperationException($"Die Kategorie „{name}“ gibt es schon.");
            }
            var id = string.IsNullOrWhiteSpace(category.Id) ? Guid.NewGuid().ToString("N") : category.Id.Trim();
            result.Add(new RatingCategory(id, name, order++, category.Archived));
        }

        if (current.Any(c => result.All(r => r.Id != c.Id)))
        {
            throw new InvalidOperationException("Kategorien lassen sich nur archivieren, nicht löschen.");
        }
        if (result.Count != result.Select(r => r.Id).Distinct().Count())
        {
            throw new InvalidOperationException("Eine Kategorie steht doppelt in der Liste.");
        }
        if (result.All(r => r.Archived))
        {
            throw new InvalidOperationException("Mindestens eine Kategorie muss aktiv bleiben.");
        }
        return result;
    }

    private static string Summarise(IReadOnlyList<RatingCategory> list)
        => string.Join(", ", list.Select(c => c.Archived ? $"{c.Name} (archiviert)" : c.Name));
}
