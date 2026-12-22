using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Authorization;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.WebPush;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Notifications stay out of the change log; the service stamps and bulk-writes them itself.</summary>
public sealed class NotificationAuditTests
{
    private const string Me = "agent-me";
    private const string Other = "agent-other";

    private sealed class FixedUser(CurrentUserInfo info) : ICurrentUserService
    {
        public Task<CurrentUserInfo> GetAsync() => Task.FromResult(info);

        public CurrentUserInfo Get() => info;
    }

    private sealed class Factory(SqliteTestContext ctx, ICurrentUserService user, CountingCommandInterceptor counter)
        : IDbContextFactory<AppDbContext>
    {
        public int Saves { get; private set; }

        public AppDbContext CreateDbContext()
        {
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(ctx.Connection)
                .AddInterceptors(new ReadOnlyBarrierInterceptor(user), new AuditSaveChangesInterceptor(user), counter)
                .Options);
            db.SavedChanges += (_, _) => Saves++;
            return db;
        }
    }

    private static CurrentUserInfo Agent() => new(Me, "Falcon", false, false, false);

    private static NotificationService NewService(Factory factory)
        => new(factory, new NotificationBroadcaster(), Substitute.For<IDiscordWebhookService>(),
            Substitute.For<IDiscordDmService>(), Substitute.For<IDiscordDmQueue>(), Substitute.For<IWebPushQueue>(),
            DbFanOutGate.Unbounded, TestCache.Empty());

    private static ClaimsPrincipal Principal(string id = Me) => ClaimsPrincipalBuilder.Agent(id).Build();

    private static Notification Row(string recipient, DateTime? readAt = null, string? href = "/x", bool deleted = false)
        => new()
        {
            RecipientId = recipient,
            Type = NotificationType.Account,
            Title = "t",
            Href = href,
            ReadAt = readAt,
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            IsDeleted = deleted,
        };

    private static void Seed(SqliteTestContext ctx, params Notification[] rows)
    {
        using var db = ctx.NewContext();
        db.Notifications.AddRange(rows);
        db.SaveChanges();
    }

    [Fact]
    public void Notification_is_not_auditable()
    {
        Assert.False(typeof(IAuditable).IsAssignableFrom(typeof(Notification)));
        Assert.True(typeof(ISoftDelete).IsAssignableFrom(typeof(Notification)));
    }

    [Fact]
    public async Task Notifying_writes_no_audit_row_and_one_save()
    {
        using var ctx = new SqliteTestContext();
        var factory = new Factory(ctx, new FixedUser(Agent()), new CountingCommandInterceptor());

        await NewService(factory).NotifyAsync(Me, NotificationType.Account, "Hallo", "/a");

        Assert.Equal(1, factory.Saves);
        using var db = ctx.NewContext();
        Assert.Single(db.Notifications);
        Assert.Empty(db.AuditLogs);
    }

    [Fact]
    public async Task Fold_marks_read_and_delete_write_no_audit_row()
    {
        using var ctx = new SqliteTestContext();
        var factory = new Factory(ctx, new FixedUser(Agent()), new CountingCommandInterceptor());
        var svc = NewService(factory);

        await svc.NotifyOnceAsync(Me, NotificationType.Account, "eins", "/a");
        await svc.NotifyOnceAsync(Me, NotificationType.Account, "zwei", "/a");
        await svc.AsReadMarkAsync(Single(ctx).Id, Principal());
        await svc.AllAsReadAsync(Principal());
        await svc.TargetAsReadMarkAsync(Principal(), NotificationType.Account, "/a", DateTime.UtcNow.AddMinutes(1));
        await using (var db = factory.CreateDbContext())
        {
            db.Notifications.Remove(await db.Notifications.SingleAsync());
            await db.SaveChangesAsync();
        }

        using var check = ctx.NewContext();
        Assert.Empty(check.AuditLogs);
        Assert.True(check.Notifications.IgnoreQueryFilters().Single().IsDeleted);
    }

    private static Notification Single(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        return db.Notifications.Single();
    }

    [Fact]
    public async Task Created_at_is_set_by_the_service()
    {
        using var ctx = new SqliteTestContext();
        var factory = new Factory(ctx, new FixedUser(Agent()), new CountingCommandInterceptor());

        await NewService(factory).NotifyAsync(Me, NotificationType.Account, "Hallo", "/a");

        var row = Single(ctx);
        Assert.InRange(row.CreatedAt, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
        Assert.Null(row.CreatedById);
    }

    [Fact]
    public async Task Fold_bumps_created_at_and_sets_modified_at()
    {
        using var ctx = new SqliteTestContext();
        var factory = new Factory(ctx, new FixedUser(Agent()), new CountingCommandInterceptor());
        var old = DateTime.UtcNow.AddDays(-2);
        Seed(ctx, new Notification
        {
            RecipientId = Me, Type = NotificationType.Account, Title = "alt", Href = "/a", CreatedAt = old,
        });

        await NewService(factory).NotifyOnceAsync(Me, NotificationType.Account, "neu", "/a");

        var row = Single(ctx);
        Assert.Equal("neu", row.Title);
        Assert.InRange(row.CreatedAt, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
        Assert.NotNull(row.ModifiedAt);
        Assert.InRange(row.ModifiedAt!.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task All_as_read_updates_n_rows_in_one_command()
    {
        using var ctx = new SqliteTestContext();
        var counter = new CountingCommandInterceptor();
        var factory = new Factory(ctx, new FixedUser(Agent()), counter);
        Seed(ctx, Enumerable.Range(0, 50).Select(_ => Row(Me))
            .Append(Row(Other)).ToArray());

        await NewService(factory).AllAsReadAsync(Principal());

        Assert.Single(counter.Commands, c => c.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, factory.Saves);
        using var db = ctx.NewContext();
        Assert.All(db.Notifications.Where(n => n.RecipientId == Me), n =>
        {
            Assert.NotNull(n.ReadAt);
            Assert.NotNull(n.ModifiedAt);
        });
        var foreign = db.Notifications.Single(n => n.RecipientId == Other);
        Assert.Null(foreign.ReadAt);
        Assert.Null(foreign.ModifiedAt);
    }

    [Fact]
    public async Task Target_as_read_touches_only_own_matching_open_rows()
    {
        using var ctx = new SqliteTestContext();
        var counter = new CountingCommandInterceptor();
        var factory = new Factory(ctx, new FixedUser(Agent()), counter);
        var earlier = DateTime.UtcNow.AddMinutes(-5);
        Seed(ctx, Row(Me, href: "/a"), Row(Me, href: "/b"), Row(Other, href: "/a"), Row(Me, readAt: earlier, href: "/a"));

        await NewService(factory).TargetAsReadMarkAsync(Principal(), NotificationType.Account, "/a", DateTime.UtcNow);

        Assert.Single(counter.Commands, c => c.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase));
        using var db = ctx.NewContext();
        Assert.Null(db.Notifications.Single(n => n.RecipientId == Me && n.Href == "/b").ReadAt);
        Assert.Null(db.Notifications.Single(n => n.RecipientId == Other).ReadAt);
        var keptRead = db.Notifications.Single(n => n.RecipientId == Me && n.Href == "/a" && n.ModifiedAt == null);
        Assert.Equal(earlier, keptRead.ReadAt);
        Assert.Equal(1, db.Notifications.Count(n => n.RecipientId == Me && n.Href == "/a" && n.ModifiedAt != null));
    }

    [Fact]
    public async Task Bulk_read_skips_soft_deleted_rows()
    {
        using var ctx = new SqliteTestContext();
        var factory = new Factory(ctx, new FixedUser(Agent()), new CountingCommandInterceptor());
        Seed(ctx, Row(Me, deleted: true), Row(Me));

        await NewService(factory).AllAsReadAsync(Principal());

        using var db = ctx.NewContext();
        Assert.Null(db.Notifications.IgnoreQueryFilters().Single(n => n.IsDeleted).ReadAt);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public async Task Read_only_supervision_may_still_mark_own_notifications_read(bool onlyReader, bool partner, bool demo)
    {
        using var ctx = new SqliteTestContext();
        var user = new FixedUser(new CurrentUserInfo(Me, "Falcon", onlyReader, partner, demo));
        var factory = new Factory(ctx, user, new CountingCommandInterceptor());
        var svc = NewService(factory);
        var first = Row(Me, href: "/a");
        Seed(ctx, first, Row(Me, href: "/b"), Row(Me, href: "/c"), Row(Other));

        await svc.AsReadMarkAsync(first.Id, Principal());
        await svc.TargetAsReadMarkAsync(Principal(), NotificationType.Account, "/b", DateTime.UtcNow);
        await svc.AllAsReadAsync(Principal());

        using var db = ctx.NewContext();
        Assert.All(db.Notifications.Where(n => n.RecipientId == Me), n => Assert.NotNull(n.ReadAt));
        Assert.Null(db.Notifications.Single(n => n.RecipientId == Other).ReadAt);
    }

    [Fact]
    public async Task Read_only_supervision_still_cannot_write_other_content()
    {
        using var ctx = new SqliteTestContext();
        var user = new FixedUser(new CurrentUserInfo(Me, "Falcon", true, false, false));
        var factory = new Factory(ctx, user, new CountingCommandInterceptor());

        await using var db = factory.CreateDbContext();
        db.Documents.Add(new NOOSE_Website.Data.Entities.Common.Document { Id = "d", Title = "x" });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Soft_delete_still_hides_the_row()
    {
        using var ctx = new SqliteTestContext();
        var factory = new Factory(ctx, new FixedUser(Agent()), new CountingCommandInterceptor());
        Seed(ctx, Row(Me));

        await using (var db = factory.CreateDbContext())
        {
            db.Notifications.Remove(await db.Notifications.SingleAsync());
            await db.SaveChangesAsync();
        }

        using var check = ctx.NewContext();
        Assert.Empty(check.Notifications);
        Assert.Single(check.Notifications.IgnoreQueryFilters());
        Assert.Equal(0, await NewService(factory).GetUnreadCountAsync(Principal()));
    }

    [Fact]
    public void Old_audit_rows_keep_their_label()
        => Assert.Equal("Benachrichtigung", AuditEntityDisplay.Label("Notification"));
}
