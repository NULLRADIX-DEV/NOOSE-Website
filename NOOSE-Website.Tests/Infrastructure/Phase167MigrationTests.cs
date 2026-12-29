using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Migrations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The first posting keeps the career page open and takes over its requirements.</summary>
public sealed class Phase167MigrationTests
{
    [Fact]
    public async Task Up_turns_the_old_requirements_into_the_first_posting()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.SystemSettings.Add(new SystemSetting
            {
                Key = "KarriereAnforderungen",
                Value = """{"Items":[{"Text":"Visum","Alternatives":["Ausweis"]},{"Text":"Anwaltslizenz","Alternatives":[]}]}""",
            });
            await db.SaveChangesAsync();
            foreach (var step in new Phase167_Stellenausschreibungen().UpOperations.OfType<SqlOperation>())
            {
                await db.Database.ExecuteSqlRawAsync(step.Sql);
            }
        }

        await using var read = ctx.NewContext();
        var posting = await read.JobPostings.SingleAsync();
        Assert.True(JobPostingRules.IsOpen(posting, DateTime.Now));
        Assert.Equal(JobAudience.External, posting.Audience);
        Assert.Equal(["Visum", "Anwaltslizenz"], JobPostingRules.Requirements(posting.RequirementsJson).Select(r => r.Text));
        Assert.Equal(["Bewerbung", "Sicherheitsüberprüfung", "Eignungstest", "Gespräch", "Entscheidung"], JobPostingRules.Lines(posting.Steps));
        Assert.Null(JobPostingRules.Problem(JobPostingRules.Editable(posting)));
    }

    [Fact]
    public void The_old_build_still_writes_applications()
        => Assert.All(new Phase167_Stellenausschreibungen().UpOperations.OfType<AddColumnOperation>(),
            c => Assert.True(c.IsNullable || c.DefaultValue is not null));

    [Fact]
    public void Down_takes_back_everything()
    {
        var down = new Phase167_Stellenausschreibungen().DownOperations;

        Assert.Equal(new[] { "IstIntern", "StelleId", "StelleTitel" }, down.OfType<DropColumnOperation>().Select(c => c.Name).Order(StringComparer.Ordinal));
        Assert.Equal("Stellenausschreibungen", Assert.Single(down.OfType<DropTableOperation>()).Name);
    }
}
