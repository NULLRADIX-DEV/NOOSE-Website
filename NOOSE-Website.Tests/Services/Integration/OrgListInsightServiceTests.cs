using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Counts and row details of the organisation lists, under the viewer's rights.</summary>
public sealed class OrgListInsightServiceTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static ViewerScope Partner() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee).AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static OrgListInsightService Build(Microsoft.EntityFrameworkCore.IDbContextFactory<NOOSE_Website.Data.AppDbContext> factory,
        IPartnerVisibilityPolicyService? policy = null)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        policy ??= new PartnerVisibilityPolicyService(factory, new PartnerUnitService(factory, cache), cache,
            new PartnerReleaseGeneration());
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new RecencySettings(30, 90, false));
        return new OrgListInsightService(factory, policy, recency, new ThreatTrendService(factory), cache);
    }

    private static Faction F(string id, Action<Faction>? configure = null)
        => Seed.Faction(id, $"Fraktion {id}", f =>
        {
            f.CaseNumber = $"FIB-F-{id}";
            f.CreatedAt = Now.AddDays(-3);
            configure?.Invoke(f);
        });

    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.People.Add(Seed.Person("p1", "Carlos"));
        db.Factions.AddRange(
            F("f1", f => { f.Description = "Alte Bande. Mehr folgt."; f.IsBadFaction = true; }),
            F("f2", f => f.SecrecyLevel = DocumentClassification.Leadership),
            F("f3", f => f.IsArchived = true));
        db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p1", IsLead = true });
        db.Followups.Add(new Followup { EntityType = nameof(Faction), EntityId = "f1", DueAt = Now.AddDays(-1) });
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Faction), EntityId = "f1", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    private static readonly string[] Ids = ["f1", "f2", "f3"];

    [Fact]
    public async Task Counts_and_extras_hide_what_the_viewer_may_not_see()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var service = Build(ctx.Factory);

        var leader = await service.GetPresetCountsAsync(nameof(Faction), Leader());
        Assert.Equal(2, leader["alle"]);
        Assert.Equal(1, leader["badfrak"]);
        Assert.Equal(1, leader["archiv"]);
        var rows = await service.GetExtrasAsync(nameof(Faction), Ids, Leader());
        Assert.Equal("Alte Bande.", rows["f1"].Summary);
        Assert.Equal("Carlos", rows["f1"].Lead);
        Assert.Equal("Wiedervorlage seit gestern fällig", rows["f1"].Urgent);

        Assert.DoesNotContain("f2", (await service.GetExtrasAsync(nameof(Faction), Ids, Junior())).Keys);
        Assert.Equal(1, (await service.GetPresetCountsAsync(nameof(Faction), Junior()))["alle"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Partner_rows_carry_text_and_leaders_only_with_their_sections(bool shown)
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var policy = Substitute.For<IPartnerVisibilityPolicyService>();
        IReadOnlySet<string> tabs = shown ? new HashSet<string> { "stammdaten", "mitglieder" } : new HashSet<string>();
        policy.GetVisibleTabsManyAsync(default, default, default!, default!, default)
            .ReturnsForAnyArgs(new Dictionary<string, IReadOnlySet<string>?> { ["f1"] = tabs });

        var row = Assert.Single(await Build(ctx.Factory, policy).GetExtrasAsync(nameof(Faction), Ids, Partner())).Value;

        Assert.Equal(shown ? "Alte Bande." : null, row.Summary);
        // the person itself is not released
        Assert.Equal(shown ? string.Empty : null, row.Lead);
        Assert.Null(row.Urgent);
        Assert.Null(row.PhotoId);
    }

    [Fact]
    public async Task Extras_take_no_query_per_row()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            for (var i = 0; i < 50; i++)
            {
                db.Factions.Add(F($"n{i}"));
            }
            await db.SaveChangesAsync();
        }
        var counter = new QueryCounter();
        var service = Build(counter.FactoryFor(ctx));

        await service.GetExtrasAsync(nameof(Faction), ["n0"], Leader());
        var one = counter.Commands;
        counter.Reset();
        var rows = await service.GetExtrasAsync(nameof(Faction), Enumerable.Range(0, 50).Select(i => $"n{i}").ToList(), Leader());

        Assert.Equal(50, rows.Count);
        Assert.Equal(one, counter.Commands);
        // factions, leaders, follow-ups, scores
        Assert.InRange(counter.Commands, 1, 4);
    }

    private static async Task SeedPlainAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.People.Add(Seed.Person("p1", "Carlos"));
        db.PersonGroups.AddRange(
            new PersonGroup { Id = "g1", CaseNumber = "G-1", Name = "Hafen", Kind = GroupsKind.Grouping, Description = "Lose Runde. Mehr folgt." },
            new PersonGroup { Id = "g2", CaseNumber = "G-2", Name = "Verschluss", SecrecyLevel = DocumentClassification.Leadership },
            new PersonGroup { Id = "g3", CaseNumber = "G-3", Name = "Umfeld", Kind = GroupsKind.PersonOfInterest });
        db.Parties.AddRange(
            new Party { Id = "t1", CaseNumber = "PT-1", Name = "Liste", Targets = "Mehr Parkplätze." },
            new Party { Id = "t2", CaseNumber = "PT-2", Name = "Alt", IsArchived = true });
        db.PersonGroupMembers.Add(new PersonGroupMember { PersonGroupId = "g1", PersonId = "p1", IsLead = true });
        db.PartyMembers.Add(new PartyMember { PartyId = "t1", PersonId = "p1", IsLead = true });
        db.Followups.Add(new Followup { EntityType = nameof(Party), EntityId = "t1", DueAt = Now.AddDays(-1) });
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(PersonGroup), EntityId = "g1", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Group_and_party_counts_and_extras_hide_what_the_viewer_may_not_see()
    {
        using var ctx = new SqliteTestContext();
        await SeedPlainAsync(ctx);
        var service = Build(ctx.Factory);

        var groups = await service.GetPresetCountsAsync(nameof(PersonGroup), Leader());
        Assert.Equal(3, groups["alle"]);
        Assert.Equal(1, groups[nameof(GroupsKind.PersonOfInterest)]);
        Assert.Equal(2, (await service.GetPresetCountsAsync(nameof(PersonGroup), Junior()))["alle"]);
        var parties = await service.GetPresetCountsAsync(nameof(Party), Leader());
        Assert.Equal(1, parties["alle"]);
        Assert.Equal(1, parties["archiv"]);

        var group = (await service.GetExtrasAsync(nameof(PersonGroup), ["g1", "g2"], Junior()));
        Assert.Equal("g1", Assert.Single(group).Key);
        Assert.Equal("Lose Runde.", group["g1"].Summary);
        Assert.Equal("Carlos", group["g1"].Lead);
        var party = (await service.GetExtrasAsync(nameof(Party), ["t1"], Leader()))["t1"];
        Assert.Equal("Mehr Parkplätze.", party.Summary);
        Assert.Equal("Carlos", party.Lead);
        Assert.Equal("Wiedervorlage seit gestern fällig", party.Urgent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Partner_group_rows_carry_text_only_with_their_sections(bool shown)
    {
        using var ctx = new SqliteTestContext();
        await SeedPlainAsync(ctx);
        var policy = Substitute.For<IPartnerVisibilityPolicyService>();
        IReadOnlySet<string> tabs = shown ? new HashSet<string> { "stammdaten" } : new HashSet<string>();
        policy.GetVisibleTabsManyAsync(default, default, default!, default!, default)
            .ReturnsForAnyArgs(new Dictionary<string, IReadOnlySet<string>?> { ["g1"] = tabs });

        var row = Assert.Single(await Build(ctx.Factory, policy).GetExtrasAsync(nameof(PersonGroup), ["g1", "g2", "g3"], Partner())).Value;

        Assert.Equal(shown ? "Lose Runde." : null, row.Summary);
        Assert.Null(row.Lead);
        Assert.Null(row.Urgent);
    }

    [Theory]
    [InlineData(nameof(PersonGroup))]
    [InlineData(nameof(Party))]
    public async Task Plain_extras_take_no_query_per_row(string type)
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            for (var i = 0; i < 50; i++)
            {
                if (type == nameof(Party))
                {
                    db.Parties.Add(new Party { Id = $"n{i}", CaseNumber = $"PT-{i}", Name = $"Liste {i}" });
                }
                else
                {
                    db.PersonGroups.Add(new PersonGroup { Id = $"n{i}", CaseNumber = $"G-{i}", Name = $"Gruppe {i}" });
                }
            }
            await db.SaveChangesAsync();
        }
        var counter = new QueryCounter();
        var service = Build(counter.FactoryFor(ctx));

        await service.GetExtrasAsync(type, ["n0"], Leader());
        var one = counter.Commands;
        counter.Reset();
        var rows = await service.GetExtrasAsync(type, Enumerable.Range(0, 50).Select(i => $"n{i}").ToList(), Leader());

        Assert.Equal(50, rows.Count);
        Assert.Equal(one, counter.Commands);
        // records, leaders, follow-ups
        Assert.InRange(counter.Commands, 1, 3);
    }
}
