using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for the case head and part loaders over in-memory SQLite.</summary>
public sealed class CaseHeadTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private CaseService NewService()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IProfileSuggestionService>(),
            Substitute.For<INotificationService>(), Substitute.For<IRecencyService>());

    private void SeedFull(string id, Action<Case>? configure = null)
    {
        using var db = _ctx.NewContext();
        var @case = Seed.Case(id, "Voller Vorgang", c =>
        {
            c.Description = "Sachverhalt";
            c.Summary = "Stand";
            c.ClosingNote = "Abschluss";
            c.Type = "Raub";
            c.Classification = Classification.SuspicionCase;
            c.CompletedAt = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
            configure?.Invoke(c);
        });
        db.Cases.Add(@case);
        db.SaveChanges();
    }

    private void SeedShare(string id, PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Case), EntityId = id, Agency = agency });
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
        SeedFull("c-visible");
        SeedFull("c-vs", x => x.IsClassified = true);
        SeedFull("c-vs-tru", x => { x.IsClassified = true; x.IsTRUClassified = true; });
        SeedFull("c-vs-hrb", x => { x.IsClassified = true; x.IsHRBClassified = true; });
        SeedFull("c-deleted", x => x.IsDeleted = true);
        SeedShare("c-visible", PartnerAgency.LSPD);
        SeedShare("c-vs", PartnerAgency.LSPD);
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
        return (scope, kind == "unknown" ? "c-missing" : "c-" + kind);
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
        SeedFull("c-vs", x => x.IsClassified = true);
        SeedFull("c-deleted", x => x.IsDeleted = true);
        SeedFull("c-open");
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead-1"));
            foreach (var id in new[] { "c-vs", "c-deleted", "c-open" })
            {
                db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(Case), EntityId = id, Timestamp = DateTime.UtcNow });
                db.CaseAgents.Add(new CaseAgent { Id = "a-" + id, CaseId = id, AgentId = "lead-1", IsCaseLead = true });
            }
            db.SaveChanges();
        }
        var (scope, id2) = kind switch
        {
            "vs" => (Rank2(), "c-vs"),
            "deleted" => (Leadership(), "c-deleted"),
            "unknown" => (Leadership(), "c-missing"),
            _ => (Partner(), "c-open"),
        };
        var svc = NewService();

        Assert.Null(await svc.GetHeadAsync(id2, scope));
        Assert.Null(await svc.GetBodyAsync(id2, scope));
        Assert.Empty(await svc.GetClassificationHistoryAsync(id2, scope));
        Assert.Empty(await svc.GetCaseLeadAsync(id2, scope));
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
            db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(Case), EntityId = id, Timestamp = DateTime.UtcNow });
            db.CaseAgents.Add(new CaseAgent { Id = "a-" + id, CaseId = id, AgentId = "lead-1", IsCaseLead = true });
            db.SaveChanges();
        }
        var svc = NewService();

        var head = await svc.GetHeadAsync(id, scope);
        var body = await svc.GetBodyAsync(id, scope);
        var history = await svc.GetClassificationHistoryAsync(id, scope);
        var lead = await svc.GetCaseLeadAsync(id, scope);

        // the matrix elsewhere pins which audience sees which record; here every part must follow the head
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
        SeedFull("c-open");
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead-1"));
            db.CaseAgents.Add(new CaseAgent { CaseId = "c-open", AgentId = "lead-1", IsCaseLead = true });
            db.SaveChanges();
        }
        var svc = NewService();

        Assert.Single(await svc.GetCaseLeadAsync("c-open", Leadership()));
        Assert.Single(await svc.GetCaseLeadAsync("c-open", Rank2()));
    }

    [Fact]
    public async Task Head_carries_no_long_text()
    {
        SeedFull("c-open");

        var head = await NewService().GetHeadAsync("c-open", Leadership());

        Assert.NotNull(head);
        Assert.Null(head.Description);
        Assert.Null(head.Summary);
        Assert.Null(head.ClosingNote);
        Assert.Equal("Voller Vorgang", head.Title);
        Assert.Equal("Raub", head.Type);
    }

    [Fact]
    public async Task Head_plus_body_equals_detail()
    {
        SeedFull("c-open", x =>
        {
            x.IsArchived = true;
            x.ArchivedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
            x.ArchivedById = "arch";
            x.ArchiveReason = "Grund";
            x.ModifiedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            x.ModifiedById = "mod";
            x.CreatedById = "cre";
            x.AgingDisabled = true;
            x.IsClassified = true;
            x.IsTRUClassified = true;
            x.IsHRBClassified = true;
            x.Status = CaseStatus.Dormant;
        });
        var svc = NewService();
        var scope = Leadership();

        var detail = (await svc.GetDetailAsync("c-open", scope))!;
        var head = (await svc.GetHeadAsync("c-open", scope))!;
        var body = (await svc.GetBodyAsync("c-open", scope))!;
        head.Description = body.Description;
        head.Summary = body.Summary;
        head.ClosingNote = body.ClosingNote;

        HeadAsserts.AllScalarsSeeded(detail, nameof(Case.IsDeleted), nameof(Case.DeletedAt), nameof(Case.DeletedById), nameof(Case.Agents));
        HeadAsserts.SameProperties(detail, head);
        Assert.NotNull(detail.Description);
    }

    [Fact]
    public async Task Case_secrecy_level_audience_matrix()
    {
        SeedFull("c-open");
        SeedFull("c-lead", x => x.IsClassified = true);
        SeedFull("c-tru", x => { x.IsClassified = true; x.IsTRUClassified = true; });
        SeedFull("c-hrb", x => { x.IsClassified = true; x.IsHRBClassified = true; });
        var viewers = new (string Name, ViewerScope Scope, string[] Sees)[]
        {
            ("rank2", Rank2(), ["c-open"]),
            ("tru", Tru(), ["c-open", "c-tru"]),
            ("hrb", Hrb(), ["c-open", "c-hrb"]),
            ("leadership", Leadership(), ["c-open", "c-lead", "c-tru", "c-hrb"]),
        };
        var svc = NewService();

        foreach (var (name, scope, sees) in viewers)
        {
            foreach (var id in new[] { "c-open", "c-lead", "c-tru", "c-hrb" })
            {
                var open = new RecordOpenService(new AccessLogService(_ctx.Factory, User(name)), _ctx.Factory, new RecordOpenOptions(MaxConcurrency: 1));

                var result = await open.OpenAsync(nameof(Case), id, scope, c => svc.GetHeadAsync(id, scope, c));

                Assert.True(sees.Contains(id) == (result.Head is not null), $"{name} opening {id}");
            }
        }
        using var check = _ctx.NewContext();
        var rows = await check.AccessLogs.ToListAsync();
        Assert.Equal(viewers.Sum(v => v.Sees.Length), rows.Count);
        Assert.All(rows, r => Assert.Contains(r.EntityId, viewers.First(v => v.Name == r.AgentId).Sees));
    }

    private static ICurrentUserService User(string name)
    {
        var svc = Substitute.For<ICurrentUserService>();
        svc.GetAsync().Returns(new CurrentUserInfo(name, name, false, false, false));
        return svc;
    }
}
