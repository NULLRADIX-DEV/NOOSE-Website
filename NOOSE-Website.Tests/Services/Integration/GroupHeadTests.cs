using System.Reflection;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Groups;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for the group head and part loaders on SQLite.</summary>
public sealed class GroupHeadTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private PersonGroupService NewService()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IPersonService>(),
            Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>(),
            Substitute.For<IPersonGroupPhotoStorageService>(), Substitute.For<IRecencyService>(), new SapGrantService(_ctx.Factory));

    private void SeedFull(string id, Action<PersonGroup>? configure = null)
    {
        using var db = _ctx.NewContext();
        var group = new PersonGroup
        {
            Id = id,
            Name = "Full Group",
            CaseNumber = "FIB-G-" + id,
            Description = "Lange Beschreibung",
            Targets = "Ziele",
            Classification = Classification.SuspicionCase,
            EstimatedMemberCount = 8,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        group.Photos.Add(new PersonGroupPhoto { Id = id + "-f1", PersonGroupId = id, FileNameSaved = "a.png", OriginalName = "a.png", ContentType = "image/png", SizeBytes = 10, IsTitleImage = true, CreatedAt = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), CreatedById = "creator", ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc), ModifiedById = "modifier" });
        group.Photos.Add(new PersonGroupPhoto { Id = id + "-f2", PersonGroupId = id, FileNameSaved = "b.png", OriginalName = "b.png", ContentType = "image/png", SizeBytes = 20, IsDeleted = true });
        configure?.Invoke(group);
        db.PersonGroups.Add(group);
        db.SaveChanges();
    }

    private static void Everything(PersonGroup g)
    {
        g.SecrecyLevel = DocumentClassification.Tru;
        g.AgingDisabled = true;
        g.CreatedById = "creator";
        g.ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
        g.ModifiedById = "modifier";
        g.IsArchived = true;
        g.ArchivedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        g.ArchivedById = "archiver";
        g.ArchiveReason = "Grund";
        g.Kind = GroupsKind.Personality;
    }

    private void SeedShare(string id, PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(PersonGroup), EntityId = id, Agency = agency });
        db.SaveChanges();
    }

    private static ViewerScope Rank2() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("r2").WithRank(Rank.SpecialAgent).Build());
    private static ViewerScope Leadership() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());
    private static ViewerScope Aufsicht() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").AsTeamLead().WithRank(Rank.Trainee).Build());
    private static ViewerScope Partner() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("pa").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build());
    private static ViewerScope Tru() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("tru").WithRank(Rank.Trainee).AsTru().Build());
    private static ViewerScope Hrb() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("hrb").WithRank(Rank.Trainee).AsHrb().Build());

    public static TheoryData<string, string> Matrix()
    {
        var data = new TheoryData<string, string>();
        foreach (var viewer in new[] { "rank2", "leadership", "aufsicht", "partner-released", "partner-unreleased", "tru", "hrb" })
        {
            foreach (var kind in new[] { "visible", "vs", "vs-tru", "vs-hrb", "deleted", "unknown" })
            {
                data.Add(viewer, kind);
            }
        }
        return data;
    }

    private (ViewerScope Scope, string Id) Arrange(string viewer, string kind)
    {
        SeedFull("g-visible");
        SeedFull("g-vs", g => g.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("g-vs-tru", g => g.SecrecyLevel = DocumentClassification.Tru);
        SeedFull("g-vs-hrb", g => g.SecrecyLevel = DocumentClassification.Hrb);
        SeedFull("g-deleted", g => g.IsDeleted = true);
        SeedShare("g-visible", PartnerAgency.LSPD);
        SeedShare("g-vs", PartnerAgency.LSPD);
        var scope = viewer switch
        {
            "rank2" => Rank2(),
            "leadership" => Leadership(),
            "aufsicht" => Aufsicht(),
            "tru" => Tru(),
            "hrb" => Hrb(),
            "partner-unreleased" => ViewerScope.From(ClaimsPrincipalBuilder.Agent("pb").AsPartner(PartnerAgency.LSMD, PartnerRank.Member).Build()),
            _ => Partner(),
        };
        return (scope, kind == "unknown" ? "g-missing" : "g-" + kind);
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Head_is_null_exactly_when_detail_is_null(string viewer, string kind)
    {
        var (scope, id) = Arrange(viewer, kind);
        var svc = NewService();

        var detail = await svc.GetDetailAsync(id, scope);
        var head = await svc.GetHeadAsync(id, scope);

        Assert.Equal(detail is null, head is null);
        if (head is not null)
        {
            Assert.Equal(detail!.Id, head.Id);
        }
    }

    [Theory]
    [InlineData("vs")]
    [InlineData("deleted")]
    [InlineData("unknown")]
    [InlineData("partner-unreleased")]
    public async Task Hidden_record_yields_nothing_from_every_part(string kind)
    {
        SeedFull("g-vs", g => g.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("g-deleted", g => g.IsDeleted = true);
        SeedFull("g-open");
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead-1"));
            db.People.Add(Seed.Person("pm"));
            foreach (var id in new[] { "g-vs", "g-deleted", "g-open" })
            {
                db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(PersonGroup), EntityId = id, Timestamp = DateTime.UtcNow });
                db.PersonGroupMembers.Add(new PersonGroupMember { Id = "m-" + id, PersonGroupId = id, PersonId = "pm" });
                db.PersonGroupAgents.Add(new PersonGroupAgent { Id = "a-" + id, PersonGroupId = id, AgentId = "lead-1", IsInvestigationLead = true });
            }
            db.SaveChanges();
        }
        var (scope, id2) = kind switch
        {
            "vs" => (Rank2(), "g-vs"),
            "deleted" => (Leadership(), "g-deleted"),
            "unknown" => (Leadership(), "g-missing"),
            _ => (Partner(), "g-open"),
        };
        var svc = NewService();

        Assert.Null(await svc.GetHeadAsync(id2, scope));
        Assert.Null(await svc.GetBodyAsync(id2, scope));
        Assert.Empty(await svc.GetClassificationHistoryAsync(id2, scope));
        Assert.Empty(await svc.GetMembersAsync(id2, scope));
        Assert.Empty(await svc.GetInvestigationLeadAsync(id2, scope));
        Assert.Equal(new PersonGroupProgress(0, null), await svc.GetProgressAsync(id2, scope));
    }

    [Fact]
    public async Task Head_carries_no_long_text()
    {
        SeedFull("g-open");

        var head = await NewService().GetHeadAsync("g-open", Leadership());

        Assert.NotNull(head);
        Assert.Null(head.Description);
        Assert.Null(head.Targets);
        Assert.Single(head.Photos);
        Assert.Equal("Full Group", head.Name);
        Assert.Equal(8, head.EstimatedMemberCount);
    }

    [Fact]
    public async Task Head_plus_body_equals_detail()
    {
        SeedFull("g-open", Everything);
        var svc = NewService();
        var scope = Leadership();

        var detail = (await svc.GetDetailAsync("g-open", scope))!;
        HeadAsserts.AllScalarsSeeded(detail, nameof(PersonGroup.IsDeleted), nameof(PersonGroup.DeletedAt), nameof(PersonGroup.DeletedById), nameof(PersonGroup.Members), nameof(PersonGroup.Agents));
        var head = (await svc.GetHeadAsync("g-open", scope))!;
        var body = (await svc.GetBodyAsync("g-open", scope))!;
        head.Description = body.Description;
        head.Targets = body.Targets;

        AssertSameProperties(detail, head);
        Assert.NotNull(detail.Description);
    }

    private static void AssertSameProperties(object expected, object actual)
    {
        foreach (var prop in expected.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0 || (prop.Name == nameof(PersonGroup) && expected is not PersonGroup))
            {
                continue;
            }
            var left = prop.GetValue(expected);
            var right = prop.GetValue(actual);
            if (left is System.Collections.IEnumerable lists && left is not string)
            {
                var a = lists.Cast<object>().OrderBy(o => ((dynamic)o).Id).ToList();
                var b = ((System.Collections.IEnumerable)right!).Cast<object>().OrderBy(o => ((dynamic)o).Id).ToList();
                Assert.True(a.Count == b.Count, $"{expected.GetType().Name}.{prop.Name} count {a.Count} vs {b.Count}");
                for (var i = 0; i < a.Count; i++)
                {
                    AssertSameProperties(a[i], b[i]);
                }
            }
            else
            {
                Assert.True(Equals(left, right), $"{expected.GetType().Name}.{prop.Name}: {left} vs {right}");
            }
        }
    }
}
