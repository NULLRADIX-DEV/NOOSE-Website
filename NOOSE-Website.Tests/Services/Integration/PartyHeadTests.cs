using System.Reflection;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for the party head and part loaders on SQLite.</summary>
public sealed class PartyHeadTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private PartyService NewService()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IProfileSuggestionService>(),
            Substitute.For<IPersonService>(),
            Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>(),
            Substitute.For<IPartyPhotoStorageService>(), Substitute.For<IRecencyService>(), new SapGrantService(_ctx.Factory));

    private void SeedFull(string id, Action<Party>? configure = null)
    {
        using var db = _ctx.NewContext();
        var party = new Party
        {
            Id = id,
            Name = "Full Party",
            CaseNumber = "FIB-PT-" + id,
            Description = "Lange Beschreibung",
            Targets = "Ziele",
            Remarks = "Bemerkung",
            Classification = Classification.SuspicionCase,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        party.Photos.Add(new PartyPhoto { Id = id + "-f1", PartyId = id, FileNameSaved = "a.png", OriginalName = "a.png", ContentType = "image/png", SizeBytes = 10, IsTitleImage = true, CreatedAt = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), CreatedById = "creator", ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc), ModifiedById = "modifier" });
        party.Photos.Add(new PartyPhoto { Id = id + "-f2", PartyId = id, FileNameSaved = "b.png", OriginalName = "b.png", ContentType = "image/png", SizeBytes = 20, IsDeleted = true });
        configure?.Invoke(party);
        db.Parties.Add(party);
        db.SaveChanges();
    }

    private static void Everything(Party p)
    {
        p.SecrecyLevel = DocumentClassification.Tru;
        p.AgingDisabled = true;
        p.CreatedById = "creator";
        p.ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
        p.ModifiedById = "modifier";
        p.IsArchived = true;
        p.ArchivedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        p.ArchivedById = "archiver";
        p.ArchiveReason = "Grund";
    }

    private void SeedShare(string id, PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Party), EntityId = id, Agency = agency });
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
        SeedFull("p-visible");
        SeedFull("p-vs", x => x.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("p-vs-tru", x => x.SecrecyLevel = DocumentClassification.Tru);
        SeedFull("p-vs-hrb", x => x.SecrecyLevel = DocumentClassification.Hrb);
        SeedFull("p-deleted", x => x.IsDeleted = true);
        SeedShare("p-visible", PartnerAgency.LSPD);
        SeedShare("p-vs", PartnerAgency.LSPD);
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
        return (scope, kind == "unknown" ? "p-missing" : "p-" + kind);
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
        SeedFull("p-vs", x => x.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("p-deleted", x => x.IsDeleted = true);
        SeedFull("p-open");
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead-1"));
            db.People.Add(Seed.Person("pm"));
            foreach (var id in new[] { "p-vs", "p-deleted", "p-open" })
            {
                db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(Party), EntityId = id, Timestamp = DateTime.UtcNow });
                db.PartyMembers.Add(new PartyMember { Id = "m-" + id, PartyId = id, PersonId = "pm" });
                db.PartyAgents.Add(new PartyAgent { Id = "a-" + id, PartyId = id, AgentId = "lead-1", IsInvestigationLead = true });
            }
            db.SaveChanges();
        }
        var (scope, id2) = kind switch
        {
            "vs" => (Rank2(), "p-vs"),
            "deleted" => (Leadership(), "p-deleted"),
            "unknown" => (Leadership(), "p-missing"),
            _ => (Partner(), "p-open"),
        };
        var svc = NewService();

        Assert.Null(await svc.GetHeadAsync(id2, scope));
        Assert.Null(await svc.GetBodyAsync(id2, scope));
        Assert.Empty(await svc.GetClassificationHistoryAsync(id2, scope));
        Assert.Empty(await svc.GetMembersAsync(id2, scope));
        Assert.Empty(await svc.GetInvestigationLeadAsync(id2, scope));
    }

    [Fact]
    public async Task Head_carries_no_long_text()
    {
        SeedFull("p-open");

        var head = await NewService().GetHeadAsync("p-open", Leadership());

        Assert.NotNull(head);
        Assert.Null(head.Description);
        Assert.Null(head.Targets);
        Assert.Single(head.Photos);
        Assert.Equal("Full Party", head.Name);
        Assert.Null(head.Remarks);
    }

    [Fact]
    public async Task Head_plus_body_equals_detail()
    {
        SeedFull("p-open", Everything);
        var svc = NewService();
        var scope = Leadership();

        var detail = (await svc.GetDetailAsync("p-open", scope))!;
        HeadAsserts.AllScalarsSeeded(detail, nameof(Party.IsDeleted), nameof(Party.DeletedAt), nameof(Party.DeletedById), nameof(Party.Members), nameof(Party.Agents));
        var head = (await svc.GetHeadAsync("p-open", scope))!;
        var body = (await svc.GetBodyAsync("p-open", scope))!;
        head.Description = body.Description;
        head.Targets = body.Targets;
        head.Remarks = body.Remarks;

        AssertSameProperties(detail, head);
        Assert.NotNull(detail.Description);
    }

    private static void AssertSameProperties(object expected, object actual)
    {
        foreach (var prop in expected.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0 || (prop.Name == nameof(Party) && expected is not Party))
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
