using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Authorization;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Infrastructure.Search;
using NOOSE_Website.Infrastructure.Storage;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Builds context options with the save interceptors in production order.</summary>
public static class AuditChain
{
    /// <summary>Acting user stub with an optional delay, so parallel saves interleave.</summary>
    public sealed class FixedUser(CurrentUserInfo info, int delayMs = 0) : ICurrentUserService
    {
        public async Task<CurrentUserInfo> GetAsync()
        {
            if (delayMs > 0)
            {
                await Task.Delay(delayMs);
            }
            return info;
        }

        public CurrentUserInfo Get() => info;
    }

    private sealed class NoStorage : ITextImageStorageService
    {
        public long MaxBytes => 8 * 1024 * 1024;

        public bool IsAllowedType(string contentType) => true;

        public Task<string> SaveAsync(Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult($"{Guid.NewGuid():N}.png");

        public Stream OpenRead(string fileNameSaved) => new MemoryStream();

        public void Delete(string fileNameSaved)
        {
        }
    }

    /// <summary>Barrier, rich text, audit, watchlist and search index, as Program.cs registers them.</summary>
    public static DbContextOptions<AppDbContext> Options(SqliteTestContext ctx, ICurrentUserService user,
        AuditSaveChangesInterceptor? audit = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITextImageStorageService>(new NoStorage());
        var provider = services.BuildServiceProvider();
        var dispatcher = new WatchlistDispatcher(provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<WatchlistDispatcher>.Instance);

        return new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(ctx.Connection)
            .AddInterceptors(
                new ReadOnlyBarrierInterceptor(user),
                new RichTextHtmlInterceptor(provider.GetRequiredService<IServiceScopeFactory>()),
                audit ?? new AuditSaveChangesInterceptor(user),
                new WatchlistChangeInterceptor(user, dispatcher, NullLogger<WatchlistChangeInterceptor>.Instance),
                new SearchIndexInterceptor())
            .Options;
    }
}
