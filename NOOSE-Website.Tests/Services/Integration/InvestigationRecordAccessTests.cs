using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Counts, preview texts, urgency and the search of the record page follow what the service returned to this viewer.</summary>
public sealed class InvestigationRecordAccessTests : IDisposable
{
    private const string Tf = "tf-1";
    private const string Inv = "inv-1";

    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    private readonly SqliteTestContext _ctx = new();
    private readonly InvestigationService _svc;

    public InvestigationRecordAccessTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_ctx.Connection).Options;
        _svc = new InvestigationService(new TestDbContextFactory(options), Substitute.For<ICaseNumberService>(),
            Substitute.For<INotificationService>(), Substitute.For<IInvestigationPhotoStorageService>());

        using var db = _ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent("lead", Rank.SpecialAgent),
            Seed.Agent("tasks-only", Rank.SpecialAgent),
            Seed.Agent("observer", Rank.SpecialAgent),
            Seed.Agent("sid", configure: a =>
            {
                a.PartnerAgency = PartnerAgency.DoJ;
                a.PartnerUnitId = PartnerUnits.DojSid;
            }));
        db.Taskforces.Add(new Taskforce { Id = Tf, Name = "TF", CaseNumber = "FIB-TF-2026-0001", Scope = TaskforceScope.CrossAgency });
        db.TaskforcePartnerAgencies.Add(new TaskforcePartnerAgency { TaskforceId = Tf, Agency = PartnerAgency.DoJ });
        db.Investigations.Add(new Investigation
        {
            Id = Inv, TaskforceId = Tf, Title = "Akte", CaseNumber = "FIB-ER-2026-0001", NarrativeHtml = "<p>Geheimhergang</p>",
        });
        db.InvestigationParticipants.AddRange(
            new InvestigationParticipant { InvestigationId = Inv, AgentId = "lead", Role = InvestigationRole.Lead },
            new InvestigationParticipant
            {
                InvestigationId = Inv, AgentId = "tasks-only", Role = InvestigationRole.Investigator,
                TabAccessJson = """{"tatvorwurf":0,"tathergang":0,"personen":0,"beweismittel":0,"vernehmungen":0,"notizen":0,"anordnungen":0,"beteiligte":0}""",
            },
            new InvestigationParticipant { InvestigationId = Inv, AgentId = "observer", Role = InvestigationRole.Observer },
            new InvestigationParticipant
            {
                InvestigationId = Inv, AgentId = "sid", Role = InvestigationRole.Investigator,
                TabAccessJson = """{"tatvorwurf":0,"tathergang":0,"personen":1,"beweismittel":0,"vernehmungen":0,"aufgaben":0,"notizen":0,"anordnungen":0,"beteiligte":0}""",
            });
        db.InvestigationCharges.Add(new InvestigationCharge { InvestigationId = Inv, Paragraph = "§ 1", Description = "Geheimvorwurf" });
        db.InvestigationPeople.Add(new InvestigationPerson { InvestigationId = Inv, Name = "Geheimperson", Role = "Beschuldigter" });
        db.InvestigationEvidence.Add(new InvestigationEvidence { InvestigationId = Inv, Number = 1, Name = "Geheimbeweis" });
        db.InvestigationInterrogations.Add(new InvestigationInterrogation { InvestigationId = Inv, Name = "Geheimzeuge" });
        db.InvestigationNotes.Add(new InvestigationNote { InvestigationId = Inv, Text = "Geheimnotiz" });
        db.InvestigationTasks.Add(new InvestigationTask { Id = "open", InvestigationId = Inv, Text = "Offene Spur", DueAt = Now.AddDays(-5) });
        db.InvestigationTasks.Add(new InvestigationTask { Id = "limited", InvestigationId = Inv, Text = "Geheimauftrag", DueAt = Now.AddDays(-5) });
        db.InvestigationItemRestrictions.Add(new InvestigationItemRestriction
        {
            InvestigationId = Inv, ItemType = nameof(InvestigationTask), ItemId = "limited", AgentId = "lead",
        });
        db.SaveChanges();
    }

    public void Dispose() => _ctx.Dispose();

    private static ClaimsPrincipal Internal(string id) => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).Build();

    // every word the page could show or carry in an attribute
    private static string Everything(InvestigationDetail detail, bool partner)
    {
        var links = InvestigationSections.For(detail);
        var entries = InvestigationRecord.BySection(detail, links, partner, Now).SelectMany(s => s.Entries)
            .Concat(InvestigationRecord.Chapters(detail, links, partner, Now).SelectMany(c => c.Entries ?? []));
        var words = entries.Select(e => string.Join(' ', e.Title, e.Meta, e.Sub, e.More, e.Scene?.ToAttribute()))
            .Concat(InvestigationRecord.Urgent(detail, Now).Select(u => $"{u.Title} {u.Sub}"))
            .Concat(InvestigationRecord.Facts(detail).Select(f => f.Value))
            .Append(InvestigationRecord.Sentence(detail))
            .Append(InvestigationRecord.Picture(detail, partner).ToAttribute());
        return string.Join(' ', words);
    }

    [Fact]
    public async Task One_section_shows_one_section()
    {
        var detail = (await _svc.GetAsync(Inv, Internal("tasks-only")))!;
        var links = InvestigationSections.For(detail);

        Assert.Equal(
            ["alle-akten", "", "suche", "uebersicht", "bearbeiten", "verknuepfungen", "aufgaben"],
            links.Select(l => l.Slug));
        var counts = InvestigationRecord.Counts(detail, links);
        Assert.Equal("aufgaben", Assert.Single(counts).Key);
        Assert.Equal(1, counts["aufgaben"]);
        Assert.Equal("aufgaben", Assert.Single(InvestigationRecord.Chapters(detail, links, false, Now)).Links[0].Slug);
        Assert.Equal("Offene Spur", Assert.Single(InvestigationRecord.Urgent(detail, Now)).Sub);
        Assert.DoesNotContain("Geheim", Everything(detail, false), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_partner_gets_what_was_released()
    {
        var viewer = ClaimsPrincipalBuilder.Agent("sid").AsPartnerUnit(PartnerAgency.DoJ, PartnerUnits.DojSid, false).Build();
        var detail = (await _svc.GetAsync(Inv, viewer))!;
        var links = InvestigationSections.For(detail);

        Assert.Contains(links, l => l.Slug == "personen");
        Assert.DoesNotContain(links, l => l.Slug is "tatvorwurf" or "beweismittel" or "vernehmungen" or "aufgaben" or "notizen" or "verlauf");
        var everything = Everything(detail, true);
        Assert.Contains("Geheimperson", everything, StringComparison.Ordinal);
        foreach (var hidden in new[] { "Geheimvorwurf", "Geheimhergang", "Geheimbeweis", "Geheimzeuge", "Geheimnotiz", "Geheimauftrag", "Offene Spur" })
        {
            Assert.DoesNotContain(hidden, everything, StringComparison.Ordinal);
        }
        Assert.Empty(InvestigationRecord.Urgent(detail, Now));
    }

    [Fact]
    public async Task Who_only_reads_gets_no_editor_and_no_limited_entry()
    {
        var detail = (await _svc.GetAsync(Inv, Internal("observer")))!;
        var links = InvestigationSections.For(detail);

        Assert.DoesNotContain(links, l => l.Slug == InvestigationSections.Edit);
        Assert.Equal("Nur lesen", InvestigationRecord.AccessWord(detail.Access));
        Assert.Equal(1, InvestigationRecord.Counts(detail, links)["aufgaben"]);
        Assert.DoesNotContain("Geheimauftrag", Everything(detail, false), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_lead_sees_the_limited_entry_and_its_mark()
    {
        var detail = (await _svc.GetAsync(Inv, Internal("lead")))!;

        Assert.Equal(2, InvestigationRecord.Counts(detail, InvestigationSections.For(detail))["aufgaben"]);
        Assert.StartsWith("Nur sichtbar für:", InvestigationEntries.LimitNote(detail, "limited"));
        Assert.Null(InvestigationEntries.LimitNote(detail, "open"));
    }
}
