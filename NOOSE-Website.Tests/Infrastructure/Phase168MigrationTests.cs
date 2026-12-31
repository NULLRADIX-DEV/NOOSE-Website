using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Data.Migrations;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>One table keeps the earlier wordings; lines the system wrote are marked.</summary>
public sealed class Phase168MigrationTests
{
    private static readonly DateTime Opened = new(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc);

    private static readonly Phase168_NachrichtFassungen Step = new();

    [Fact]
    public async Task Up_marks_what_the_system_wrote_and_nothing_else()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.BewerbungMessages.AddRange(
                new BewerbungMessage { Id = "spur", BewerbungId = "b", Audience = BewerbungMessageAudience.Intern, Text = "Bewerbung wieder geöffnet (Abgelehnt → Eingereicht)." },
                new BewerbungMessage { Id = "notiz", BewerbungId = "b", Audience = BewerbungMessageAudience.Intern, Text = "Wird wieder geöffnet." });
            db.TicketNachrichten.AddRange(
                new TicketNachricht { Id = "frage", TicketId = "t", Audience = TicketMessageAudience.Buerger, AuthorIsCitizen = true, CreatedAt = Opened },
                new TicketNachricht { Id = "eingang", TicketId = "t", Audience = TicketMessageAudience.Buerger, CreatedAt = Opened },
                new TicketNachricht { Id = "antwort", TicketId = "t", Audience = TicketMessageAudience.Buerger, CreatedAt = Opened.AddHours(1) },
                new TicketNachricht { Id = "fremd", TicketId = "anderes", Audience = TicketMessageAudience.Buerger, CreatedAt = Opened });
            db.Hinweise.Add(new Hinweis { Id = "h", CaseNumber = "FIB-H-1", CitizenProfileId = "p", CreatedAt = Opened });
            db.HinweisNachrichten.AddRange(
                new HinweisNachricht { Id = "h-eingang", HinweisId = "h", Audience = TipMessageAudience.Buerger, CreatedAt = Opened },
                new HinweisNachricht { Id = "h-frage", HinweisId = "h", Audience = TipMessageAudience.Buerger, Text = "Nennen Sie das Kennzeichen.", CreatedAt = Opened.AddHours(1) },
                new HinweisNachricht { Id = "h-lohn", HinweisId = "h", Audience = TipMessageAudience.Buerger, Text = "Ihr Hinweis hat zur Ergreifung geführt. Belohnung: 500 $", CreatedAt = Opened.AddDays(1) },
                new HinweisNachricht { Id = "h-notiz", HinweisId = "h", Audience = TipMessageAudience.Intern, CreatedAt = Opened });
            await db.SaveChangesAsync();
            foreach (var sql in Step.UpOperations.OfType<SqlOperation>())
            {
                await db.Database.ExecuteSqlRawAsync(sql.Sql);
            }
        }

        await using var read = ctx.NewContext();
        Assert.Equal(["spur"], await read.BewerbungMessages.Where(m => m.IsAutomatic).Select(m => m.Id).ToListAsync());
        Assert.Equal(["eingang"], await read.TicketNachrichten.Where(m => m.IsAutomatic).Select(m => m.Id).ToListAsync());
        Assert.Equal(["h-eingang", "h-lohn"], await read.HinweisNachrichten.Where(m => m.IsAutomatic).OrderBy(m => m.Id).Select(m => m.Id).ToListAsync());
    }

    [Fact]
    public void The_old_build_still_writes_messages()
        => Assert.All(Step.UpOperations.OfType<AddColumnOperation>(), c => Assert.False(Assert.IsType<bool>(c.DefaultValue)));

    [Fact]
    public async Task The_table_is_the_one_the_model_reads_and_goes_with_every_message()
    {
        using var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
        var entity = db.Model.FindEntityType(typeof(MessageVersion))!;
        var table = Assert.Single(Step.UpOperations.OfType<CreateTableOperation>());

        Assert.Equal(entity.GetTableName(), table.Name);
        Assert.Equal(entity.GetProperties().Select(p => p.GetColumnName()).Order(StringComparer.Ordinal), table.Columns.Select(c => c.Name).Order(StringComparer.Ordinal));
        Assert.Equal(entity.GetForeignKeys().Select(k => k.PrincipalEntityType.GetTableName()).Order(StringComparer.Ordinal),
            table.ForeignKeys.Select(k => k.PrincipalTable).Order(StringComparer.Ordinal));
        Assert.Equal(6, table.ForeignKeys.Count);
        Assert.All(entity.GetForeignKeys(), k => Assert.Equal(DeleteBehavior.Cascade, k.DeleteBehavior));
        Assert.All(table.ForeignKeys, k => Assert.Equal(Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.Cascade, k.OnDelete));
    }

    [Fact]
    public void Down_takes_back_everything()
    {
        Assert.Equal(["BewerbungNachrichten", "HinweisNachrichten", "TicketNachrichten"],
            Step.DownOperations.OfType<DropColumnOperation>().Select(c => c.Table).Order(StringComparer.Ordinal));
        Assert.Equal("NachrichtFassungen", Assert.Single(Step.DownOperations.OfType<DropTableOperation>()).Name);
    }
}
