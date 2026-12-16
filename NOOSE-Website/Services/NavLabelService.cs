using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="INavLabelService" />
public class NavLabelService(IDbContextFactory<AppDbContext> dbFactory) : INavLabelService
{
    public async Task<NavLocation> ResolveAsync(string? relativePath, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        var clean = (relativePath ?? string.Empty).Split('?')[0].Split('#')[0].Trim('/');
        var section = NavCatalog.ByRoute(clean);
        var segments = clean.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var sectionOnly = new NavLocation(section, null, null, null, section?.Icon ?? string.Empty, "/" + clean);

        // list/static route: section only
        if (segments.Length < 2 || INavLabelService.RecordTypeForPrefix(segments[0].ToLowerInvariant()) is not { } rt)
        {
            return sectionOnly;
        }

        var id = segments[1];
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            // never leak a name the viewer cannot see
            if (!await Visibility.IsRecordVisibleAsync(db, rt.TypeKey, id, scope, cancellationToken))
            {
                return sectionOnly;
            }
            var name = await ResolveNameAsync(db, rt.TypeKey, id, cancellationToken);
            if (name is null)
            {
                return sectionOnly;
            }
            return new NavLocation(section, rt.TypeKey, id, name, rt.Icon, $"/{segments[0].ToLowerInvariant()}/{id}");
        }
        catch
        {
            /* best effort */
            return sectionOnly;
        }
    }

    // compiled PK lookup
    private static async Task<string?> ResolveNameAsync(AppDbContext db, string typeKey, string id, CancellationToken cancellationToken)
        => CompiledQueries.RecordName.TryGetValue(typeKey, out var lookup)
            ? await lookup(db, id, cancellationToken)
            : null;
}
