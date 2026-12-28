using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Migrations;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Adds time and lead of a reminder to a table that already has rows.</summary>
public sealed class Phase164MigrationTests
{
    [Fact]
    public async Task ExistingRowsStayWholeDaysAndKeepTheirDate()
    {
        using var ctx = new SqliteTestContext();
        var due = new DateTime(2026, 12, 30, 17, 0, 0, DateTimeKind.Utc);
        await using (var db = ctx.NewContext())
        {
            db.Followups.Add(new Followup { Id = "old", EntityType = "Person", EntityId = "p1", DueAt = due, Note = "Rückruf", NotifiedAt = due });
            await db.SaveChangesAsync();
            // the older table
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Wiedervorlagen\" DROP COLUMN \"MitUhrzeit\"");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Wiedervorlagen\" DROP COLUMN \"VorlaufMinuten\"");
            foreach (var column in Columns())
            {
                var add = $"ALTER TABLE \"{column.Table}\" ADD COLUMN \"{column.Name}\" INTEGER NOT NULL DEFAULT {Convert.ToInt32(column.DefaultValue)}";
                await db.Database.ExecuteSqlRawAsync(add);
            }
        }

        await using var read = ctx.NewContext();
        var row = await read.Followups.AsNoTracking().SingleAsync();
        Assert.False(row.HasTime);
        Assert.Equal(ReminderLead.None, row.Lead);
        Assert.Equal((due, "Rückruf", due), (row.DueAt, row.Note, row.NotifiedAt));
    }

    // older builds insert without
    [Fact]
    public void BothColumnsHaveADefault()
    {
        Assert.Equal(["MitUhrzeit", "VorlaufMinuten"], Columns().Select(c => c.Name));
        Assert.All(Columns(), c => Assert.NotNull(c.DefaultValue));
    }

    private static List<AddColumnOperation> Columns()
        => new Phase164_ReminderMitUhrzeit().UpOperations.Select(o => Assert.IsType<AddColumnOperation>(o)).ToList();
}
