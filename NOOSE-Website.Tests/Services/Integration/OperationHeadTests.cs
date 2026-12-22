using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for the operation head and part loaders on SQLite.</summary>
public sealed class OperationHeadTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private OperationService NewService()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IProfileSuggestionService>(),
            Substitute.For<INotificationService>(), Substitute.For<IRecencyService>(),
            new MemoryCache(new MemoryCacheOptions()), new SapGrantService(_ctx.Factory));

    private int _seq;

    private void SeedFull(string id, Action<Operation>? configure = null)
    {
        using var db = _ctx.NewContext();
        var operation = new Operation
        {
            Id = id,
            CaseNumber = "FIB-O-2026-" + (++_seq).ToString("0000"),
            Title = "Volle Operation",
            Type = "Zugriff",
            Location = "Vinewood",
            Start = new DateTime(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc),
            Expiry = "Ablauf",
            Result = "Ergebnis",
            Remarks = "Bemerkung",
            Legitimation = "Beschluss",
            InvolvedAgencies = "LSPD",
            Evidence = "Beweis",
            Classification = Classification.SuspicionCase,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        configure?.Invoke(operation);
        db.Operations.Add(operation);
        db.SaveChanges();
    }

    private void SeedShare(string id, PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Operation), EntityId = id, Agency = agency });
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
        SeedFull("o-visible");
        SeedFull("o-vs", x => x.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("o-vs-tru", x => x.SecrecyLevel = DocumentClassification.Tru);
        SeedFull("o-vs-hrb", x => x.SecrecyLevel = DocumentClassification.Hrb);
        SeedFull("o-deleted", x => x.IsDeleted = true);
        SeedShare("o-visible", PartnerAgency.LSPD);
        SeedShare("o-vs", PartnerAgency.LSPD);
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
        return (scope, kind == "unknown" ? "o-missing" : "o-" + kind);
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
        SeedFull("o-vs", x => x.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("o-deleted", x => x.IsDeleted = true);
        SeedFull("o-open");
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead-1"));
            foreach (var id in new[] { "o-vs", "o-deleted", "o-open" })
            {
                db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(Operation), EntityId = id, Timestamp = DateTime.UtcNow });
                db.OperationAgents.Add(new OperationAgent { Id = "a-" + id, OperationId = id, AgentId = "lead-1", IsInvestigationLead = true });
            }
            db.SaveChanges();
        }
        var (scope, id2) = kind switch
        {
            "vs" => (Rank2(), "o-vs"),
            "deleted" => (Leadership(), "o-deleted"),
            "unknown" => (Leadership(), "o-missing"),
            _ => (Partner(), "o-open"),
        };
        var svc = NewService();

        Assert.Null(await svc.GetHeadAsync(id2, scope));
        Assert.Null(await svc.GetBodyAsync(id2, scope));
        Assert.Empty(await svc.GetClassificationHistoryAsync(id2, scope));
        Assert.Empty(await svc.GetInvestigationLeadAsync(id2, scope));
    }

    [Theory]
    [InlineData("tru", "visible")]
    [InlineData("tru", "vs")]
    [InlineData("tru", "vs-tru")]
    [InlineData("tru", "vs-hrb")]
    [InlineData("hrb", "visible")]
    [InlineData("hrb", "vs")]
    [InlineData("hrb", "vs-tru")]
    [InlineData("hrb", "vs-hrb")]
    public async Task Secrecy_audience_gets_parts_only_when_head_visible(string viewer, string kind)
    {
        var (scope, id) = Arrange(viewer, kind);
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead-1"));
            db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(Operation), EntityId = id, Timestamp = DateTime.UtcNow });
            db.OperationAgents.Add(new OperationAgent { Id = "a-" + id, OperationId = id, AgentId = "lead-1", IsInvestigationLead = true });
            db.SaveChanges();
        }
        var svc = NewService();

        var head = await svc.GetHeadAsync(id, scope);
        var body = await svc.GetBodyAsync(id, scope);
        var history = await svc.GetClassificationHistoryAsync(id, scope);
        var lead = await svc.GetInvestigationLeadAsync(id, scope);

        // parts follow head
        Assert.Equal(head is null, body is null);
        Assert.Equal(head is null, history.Count == 0);
        Assert.Equal(head is null, lead.Count == 0);
        if (kind == "visible")
        {
            Assert.NotNull(head);
        }
    }

    [Fact]
    public async Task Visible_record_yields_every_part()
    {
        SeedFull("o-open");
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead-1"));
            db.OperationAgents.Add(new OperationAgent { OperationId = "o-open", AgentId = "lead-1", IsInvestigationLead = true });
            db.SaveChanges();
        }
        var svc = NewService();

        Assert.Single(await svc.GetInvestigationLeadAsync("o-open", Leadership()));
        Assert.Single(await svc.GetInvestigationLeadAsync("o-open", Rank2()));
    }

    [Fact]
    public async Task Head_carries_no_long_text()
    {
        SeedFull("o-open");

        var head = await NewService().GetHeadAsync("o-open", Leadership());

        Assert.NotNull(head);
        Assert.Null(head.Expiry);
        Assert.Null(head.Result);
        Assert.Null(head.Remarks);
        Assert.Null(head.Legitimation);
        Assert.Null(head.InvolvedAgencies);
        Assert.Null(head.Evidence);
        Assert.Equal("Volle Operation", head.Title);
        Assert.Equal("Vinewood", head.Location);
    }

    [Fact]
    public async Task Head_plus_body_equals_detail()
    {
        SeedFull("o-open", x =>
        {
            x.IsArchived = true;
            x.ArchivedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
            x.ArchivedById = "arch";
            x.ArchiveReason = "Grund";
            x.ModifiedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            x.ModifiedById = "mod";
            x.CreatedById = "cre";
            x.AgingDisabled = true;
            x.SecrecyLevel = DocumentClassification.Tru;
            x.Status = OperationStatus.Running;
            x.End = new DateTime(2026, 3, 2, 8, 0, 0, DateTimeKind.Utc);
        });
        var svc = NewService();
        var scope = Leadership();

        var detail = (await svc.GetDetailAsync("o-open", scope))!;
        var head = (await svc.GetHeadAsync("o-open", scope))!;
        var body = (await svc.GetBodyAsync("o-open", scope))!;
        head.Expiry = body.Expiry;
        head.Result = body.Result;
        head.Remarks = body.Remarks;
        head.Legitimation = body.Legitimation;
        head.InvolvedAgencies = body.InvolvedAgencies;
        head.Evidence = body.Evidence;

        HeadAsserts.AllScalarsSeeded(detail, nameof(Operation.IsDeleted), nameof(Operation.DeletedAt), nameof(Operation.DeletedById), nameof(Operation.Agents));
        HeadAsserts.SameProperties(detail, head);
        Assert.NotNull(detail.Expiry);
    }
}
