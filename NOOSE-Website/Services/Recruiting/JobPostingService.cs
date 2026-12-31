using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IJobPostingService" />
public class JobPostingService(IDbContextFactory<AppDbContext> dbFactory, IPublicModuleService modules, IMemoryCache cache)
    : IJobPostingService
{
    private const string CacheKey = "karriere:stellen";
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(10);

    public async Task<IReadOnlyList<PublicJobPosting>> GetOpenAsync(CancellationToken cancellationToken = default)
    {
        if (!await modules.IsEnabledAsync(PublicModules.Careers, cancellationToken))
        {
            return [];
        }
        if (!cache.TryGetValue(CacheKey, out List<JobPosting>? published) || published is null)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            published = await db.JobPostings.AsNoTracking()
                .Where(p => p.Status == JobPostingStatus.Published)
                .OrderBy(p => p.Sorting).ThenBy(p => p.Title)
                .ToListAsync(cancellationToken);
            cache.Set(CacheKey, published, CacheFor);
        }
        // the day may turn while cached
        return published.Where(p => JobPostingRules.IsOpen(p, DateTime.Now))
            .Select(p => JobPostingRules.Outward(p, DateTime.UtcNow)).ToList();
    }

    public async Task<PublicJobPosting?> GetOpenAsync(string? slug, CancellationToken cancellationToken = default)
        => string.IsNullOrWhiteSpace(slug) ? null
            : (await GetOpenAsync(cancellationToken)).FirstOrDefault(p => string.Equals(p.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public async Task<IReadOnlyList<(JobPosting Posting, int Applications)>> ListAsync(ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var postings = await db.JobPostings.AsNoTracking().OrderBy(p => p.Sorting).ThenBy(p => p.Title).ToListAsync(cancellationToken);
        var counts = await db.Bewerbungen.AsNoTracking().Where(b => b.PostingId != null)
            .GroupBy(b => b.PostingId!).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        return postings.Select(p => (p, counts.GetValueOrDefault(p.Id))).ToList();
    }

    public async Task<JobPosting?> GetAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.JobPostings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<string> SaveAsync(string? id, JobPostingInput input, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        if (JobPostingRules.Problem(input) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        JobPosting posting;
        if (string.IsNullOrEmpty(id))
        {
            posting = new JobPosting { Slug = await FreeSlugAsync(db, input.Title, cancellationToken), Sorting = await NextAsync(db, cancellationToken) };
            db.JobPostings.Add(posting);
        }
        else
        {
            posting = await FindAsync(db, id, cancellationToken);
        }
        posting.Title = input.Title.Trim();
        posting.Summary = Trim(input.Summary);
        posting.Kind = input.Kind;
        posting.Audience = input.Audience;
        posting.Unit = Trim(input.Unit);
        posting.Location = Trim(input.Location);
        posting.Duration = Trim(input.Duration);
        posting.Pay = Trim(input.Pay);
        posting.Deadline = input.Deadline?.Date;
        posting.Tasks = Joined(input.Tasks);
        posting.Steps = Joined(input.Steps);
        posting.Offer = Joined(input.Offer);
        var requirements = JobPostingRules.ReadRequirements(input.Requirements);
        posting.RequirementsJson = requirements.Count == 0 ? null : JsonSerializer.Serialize(requirements);
        await SaveAsync(db, cancellationToken);
        return posting.Id;
    }

    public async Task SetStatusAsync(string id, JobPostingStatus status, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var posting = await FindAsync(db, id, cancellationToken);
        if (posting.Status == status)
        {
            return;
        }
        if (status == JobPostingStatus.Published)
        {
            if (posting.Deadline is { } last && last.Date < DateTime.Now.Date)
            {
                throw new InvalidOperationException("Die Frist ist abgelaufen. Bitte zuerst eine neue Frist eintragen.");
            }
            posting.PublishedAt = DateTime.UtcNow;
        }
        posting.Status = status;
        await SaveAsync(db, cancellationToken);
    }

    public async Task<string> CopyAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var source = await FindAsync(db, id, cancellationToken);
        const string suffix = " (Kopie)";
        var title = (source.Title.Length + suffix.Length > JobPostingRules.MaxTitle
            ? source.Title[..(JobPostingRules.MaxTitle - suffix.Length)].TrimEnd() : source.Title) + suffix;
        var copy = new JobPosting
        {
            Slug = await FreeSlugAsync(db, source.Title, cancellationToken),
            Sorting = await NextAsync(db, cancellationToken),
            Title = title,
            Summary = source.Summary,
            Kind = source.Kind,
            Audience = source.Audience,
            Unit = source.Unit,
            Location = source.Location,
            Duration = source.Duration,
            Pay = source.Pay,
            Deadline = source.Deadline,
            Tasks = source.Tasks,
            Steps = source.Steps,
            Offer = source.Offer,
            RequirementsJson = source.RequirementsJson,
        };
        db.JobPostings.Add(copy);
        await SaveAsync(db, cancellationToken);
        return copy.Id;
    }

    public async Task MoveAsync(string id, int step, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await db.JobPostings.OrderBy(p => p.Sorting).ThenBy(p => p.Title).ToListAsync(cancellationToken);
        var at = all.FindIndex(p => p.Id == id);
        var to = at + Math.Sign(step);
        if (at < 0 || to == at || to < 0 || to >= all.Count)
        {
            return;
        }
        (all[at], all[to]) = (all[to], all[at]);
        for (var i = 0; i < all.Count; i++)
        {
            all[i].Sorting = i;
        }
        await SaveAsync(db, cancellationToken);
    }

    public async Task RemoveAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var posting = await FindAsync(db, id, cancellationToken);
        if (posting.Status == JobPostingStatus.Published)
        {
            throw new InvalidOperationException("Eine ausgeschriebene Stelle bitte zuerst schließen.");
        }
        db.JobPostings.Remove(posting);
        await SaveAsync(db, cancellationToken);
    }

    private async Task SaveAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        await db.SaveChangesAsync(cancellationToken);
        cache.Remove(CacheKey);
    }

    private static async Task<JobPosting> FindAsync(AppDbContext db, string id, CancellationToken cancellationToken)
        => await db.JobPostings.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Diese Stelle gibt es nicht mehr.");

    private static async Task<int> NextAsync(AppDbContext db, CancellationToken cancellationToken)
        => (await db.JobPostings.MaxAsync(p => (int?)p.Sorting, cancellationToken) ?? -1) + 1;

    private static async Task<string> FreeSlugAsync(AppDbContext db, string title, CancellationToken cancellationToken)
    {
        var stem = PublicPageSlug.Normalize(title);
        stem = stem.Length < PublicPageSlug.MinLength ? "stelle" : stem.Length > 58 ? stem[..58].Trim('-') : stem;
        var taken = (await db.JobPostings.Where(p => p.Slug.StartsWith(stem)).Select(p => p.Slug).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var slug = stem;
        for (var i = 2; taken.Contains(slug); i++)
        {
            slug = $"{stem}-{i}";
        }
        return slug;
    }

    private static string? Joined(string? text) => Trim(string.Join('\n', JobPostingRules.Lines(text)));

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
