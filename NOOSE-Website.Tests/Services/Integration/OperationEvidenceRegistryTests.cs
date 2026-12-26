using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Evidence protocols, their lines and pictures belong to the operation and are never more open than it.</summary>
public sealed class OperationEvidenceRegistryTests
{
    private static readonly string[] Types =
        [nameof(OperationEvidenceProtocol), nameof(OperationEvidenceLine), nameof(OperationEvidencePhoto)];

    /// <summary>One operation with one protocol; every row of it carries the operation's id as suffix.</summary>
    private static async Task SeedAsync(SqliteTestContext ctx, string id, DocumentClassification level = DocumentClassification.None,
        string? personId = null, bool deleted = false)
    {
        await using var db = ctx.NewContext();
        db.Operations.Add(new Operation { Id = id, CaseNumber = "FIB-OP-" + id, Title = "Operation " + id, SecrecyLevel = level });
        db.OperationEvidenceProtocols.Add(new OperationEvidenceProtocol
        {
            Id = nameof(OperationEvidenceProtocol) + id,
            OperationId = id,
            Number = 1,
            PersonId = personId,
            IsDeleted = deleted,
            Lines = [new OperationEvidenceLine { Id = nameof(OperationEvidenceLine) + id, Name = "Onigiri", Quantity = 127 }],
            Photos =
            [
                new OperationEvidencePhoto
                {
                    Id = nameof(OperationEvidencePhoto) + id, FileNameSaved = "a.png", OriginalName = "a.png", ContentType = "image/png",
                },
            ],
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task EveryRow_ResolvesToItsOperation_EvenFromATrashedProtocol()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, "op", deleted: true);

        await using var db = ctx.NewContext();
        var map = await ChronikParentResolver.ResolveAsync(db, Types.Select(t => (t, t + "op")).ToList());
        var children = TimelineService.AuditChildren(db, nameof(Operation), "op");

        foreach (var type in Types)
        {
            Assert.True(ChronikParentResolver.IsChild(type));
            Assert.Equal(new ChronikParentResolver.ParentRef(nameof(Operation), "op"), map[(type, type + "op")]);
        }
        // record timeline
        var own = Assert.Single(children, c => Types.Contains(c.Type));
        Assert.Equal(nameof(OperationEvidenceProtocol), own.Type);
        Assert.Equal(nameof(OperationEvidenceProtocol) + "op", Assert.Single(await own.Ids.ToListAsync()));
    }

    [Fact]
    public async Task AHiddenHolder_IsNamedOnlyToWhoMayOpenTheFile()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, "op", personId: "closed");
        var now = DateTime.UtcNow;
        await using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("closed", "Jane Roe", p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.AuditLogs.Add(new AuditLog
            {
                Timestamp = now.AddHours(-1), EntityType = nameof(OperationEvidenceProtocol), EntityId = nameof(OperationEvidenceProtocol) + "op",
                Action = AuditAction.Modified, ChangesJson = """{"PersonName":["Jane Roe",null]}""",
            });
            await db.SaveChangesAsync();
        }
        var leader = ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();
        var junior = ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.SpecialAgent).Build();

        var timeline = new TimelineService(ctx.Factory);
        var named = Assert.Single(await timeline.GetTimelineAsync(nameof(Operation), "op", leader));
        Assert.Contains("Jane Roe", named.Title, StringComparison.Ordinal);
        Assert.Equal("/personen/closed", named.Href);
        var masked = Assert.Single(await timeline.GetTimelineAsync(nameof(Operation), "op", junior));
        Assert.EndsWith(": nicht verfügbare Person", masked.Title);
        Assert.Null(masked.Href);
        Assert.Null(masked.Changes);

        var chronik = new GlobalChronikService(ctx.Factory, DbFanOutGate.Unbounded);
        var window = new ChronikQuery(now.AddDays(-2), now.AddDays(1));
        var seen = Assert.Single((await chronik.GetEventsAsync(window, leader)).Events);
        Assert.StartsWith("Nr. 1 · Jane Roe", seen.Detail);
        var covered = Assert.Single((await chronik.GetEventsAsync(window, junior)).Events);
        Assert.Equal("Nr. 1 · nicht sichtbare Akte", covered.Detail);
        Assert.Null(covered.Changes);
    }

    [Fact]
    public async Task EveryRow_IsAsOpenAsItsOperation()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, "open");
        await SeedAsync(ctx, "eap", DocumentClassification.Leadership);
        await SeedAsync(ctx, "trash", deleted: true);

        await using var db = ctx.NewContext();
        foreach (var type in Types)
        {
            Assert.True(await Visibility.IsRecordVisibleAsync(db, type, type + "open", TestScopes.Junior));
            Assert.False(await Visibility.IsRecordVisibleAsync(db, type, type + "eap", TestScopes.Junior));
            Assert.True(await Visibility.IsRecordVisibleAsync(db, type, type + "eap", TestScopes.Leader));
            Assert.False(await Visibility.IsRecordVisibleAsync(db, type, type + "trash", TestScopes.Leader));
        }
    }

    [Fact]
    public async Task TheChangeLog_HidesRowsOfAClosedOperationOrPerson()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("closed", configure: p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.AuditLogs.AddRange(new[] { "open", "eap", "holder", "trash" }.SelectMany(id => Types.Select(type => new AuditLog
            {
                Timestamp = new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc), EntityType = type, EntityId = type + id,
                Action = AuditAction.Modified,
            })));
            await db.SaveChangesAsync();
        }
        await SeedAsync(ctx, "open");
        await SeedAsync(ctx, "eap", DocumentClassification.Leadership);
        await SeedAsync(ctx, "holder", personId: "closed");
        await SeedAsync(ctx, "trash", deleted: true);

        await using var read = ctx.NewContext();
        var hidden = await LogVisibility.HiddenAsync(read, TestScopes.Junior);
        var ids = await read.AuditLogs.OnlyReadable(read, hidden).Select(a => a.EntityId).ToListAsync();

        var expected = Types.SelectMany(type => new[] { type + "open", type + "trash" })
            .Append(nameof(OperationEvidenceLine) + "holder").Append(nameof(OperationEvidencePhoto) + "holder");
        Assert.Equal(expected.Order(StringComparer.Ordinal), ids.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void FollowersOfTheOperation_HearOfEveryRow()
    {
        var protocol = new OperationEvidenceProtocol { OperationId = "op" };
        object[] rows = [protocol, new OperationEvidenceLine { Protocol = protocol }, new OperationEvidencePhoto { Protocol = protocol }];

        foreach (var row in rows)
        {
            Assert.Equal((nameof(Operation), "op"), Assert.Single(WatchlistRecordRollup.Map(row, NullLogger.Instance)));
        }
    }

    [Fact]
    public void AChangedProtocol_ReadsInGerman()
    {
        var changes = AuditDisplay.Parse("""{"Origin":[0,1],"SecuredById":["a","b"],"ProtocolId":["a","b"],"Cash":[0,12500],"SecuredAt":["2026-01-10T18:00:00Z","2026-01-11T18:00:00Z"]}""",
            entityType: nameof(OperationEvidenceProtocol));

        Assert.Equal(3, changes.Count);
        Assert.Equal(new AuditDisplay.FieldChange("Herkunft", "Fahrzeug", "Person"), changes[0]);
        Assert.Equal(new AuditDisplay.FieldChange("Bargeld", "0", "12500"), changes[1]);
        Assert.Equal("Gesichert am", changes[2].Field);
    }
}
