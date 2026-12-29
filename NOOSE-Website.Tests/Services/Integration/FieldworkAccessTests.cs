using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Warrants;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Rows, sentences and sections of warrants and the evidence room follow what the services returned to this viewer.</summary>
public sealed class FieldworkAccessTests : IDisposable
{
    private const string Inv = "inv-1";

    private readonly SqliteTestContext _ctx = new();
    private readonly WarrantService _warrants;
    private readonly EvidenceService _evidence;

    public FieldworkAccessTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_ctx.Connection).Options;
        var factory = new TestDbContextFactory(options);
        _warrants = new WarrantService(factory, Substitute.For<ICaseNumberService>(), Substitute.For<INotificationService>());
        _evidence = new EvidenceService(factory, Substitute.For<ICaseNumberService>(), Substitute.For<IEvidenceImageStorageService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<IPersonService>());

        using var db = _ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent("lead", Rank.SpecialAgent),
            Seed.Agent("sta", configure: a =>
            {
                a.PartnerAgency = PartnerAgency.DoJ;
                a.PartnerUnitId = PartnerUnits.DojStateAttorney;
            }));
        db.People.Add(Seed.Person("p-open", "Otto Offen"));
        db.People.Add(Seed.Person("p-vs", "Vera Verschluss", p => p.SecrecyLevel = DocumentClassification.Leadership));
        db.Taskforces.Add(new Taskforce { Id = "tf", Name = "TF", CaseNumber = "FIB-TF-2026-0001", Scope = TaskforceScope.CrossAgency });
        db.TaskforcePartnerAgencies.Add(new TaskforcePartnerAgency { TaskforceId = "tf", Agency = PartnerAgency.DoJ });
        db.Investigations.Add(new Investigation { Id = Inv, TaskforceId = "tf", Title = "Akte", CaseNumber = "FIB-ER-2026-0001" });
        db.InvestigationParticipants.AddRange(
            new InvestigationParticipant { InvestigationId = Inv, AgentId = "lead", Role = InvestigationRole.Lead },
            new InvestigationParticipant { InvestigationId = Inv, AgentId = "sta", Role = InvestigationRole.Prosecutor });
        db.Warrants.AddRange(Requested("w-inv", Inv), Requested("w-own", null));
        db.EvidenceItems.Add(new EvidenceItem { Id = "i1", Name = "Funkgerät" });
        db.EvidenceEntries.Add(new EvidenceEntry
        {
            Id = "e1", CaseNumber = "FIB-ASS-2026-0001", Type = EvidenceEntryType.Withdrawal, OwnerType = "Person", OwnerId = "p-vs",
            HandlerAgentId = "lead", Timestamp = DateTime.UtcNow,
        });
        db.EvidenceEntryLines.Add(new EvidenceEntryLine { EntryId = "e1", ItemId = "i1", Quantity = 2 });
        db.SaveChanges();
    }

    public void Dispose() => _ctx.Dispose();

    private static Warrant Requested(string id, string? investigation) => new()
    {
        Id = id, CaseNumber = $"FIB-AN-{id}", Type = WarrantType.Search, Status = WarrantStatus.Requested, PersonId = "p-open",
        Subject = "Wohnung", Justification = "Grund", LegalBasis = "§ 1", ValidityDays = 3, RequesterName = "Wolf",
        InvestigationId = investigation, CreatedById = "lead",
    };

    private static ClaimsPrincipal Prosecutor()
        => ClaimsPrincipalBuilder.Agent("sta").AsPartnerUnit(PartnerAgency.DoJ, PartnerUnits.DojStateAttorney, false).Build();

    private static ClaimsPrincipal Reader()
        => ClaimsPrincipalBuilder.Agent("tl").WithRank(Rank.Director).AsTeamLead().Build();

    private static ClaimsPrincipal Junior()
        => ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build();

    [Fact]
    public async Task The_signing_prosecutor_gets_the_warrant_of_the_investigation_and_no_other()
    {
        var rows = await _warrants.GetListAsync(null, Prosecutor());

        var view = Assert.Single(rows);
        Assert.Equal("w-inv", view.Warrant.Id);
        Assert.True(view.MaySign);
        Assert.Null(await _warrants.GetAsync("w-own", Prosecutor()));
        var links = WarrantSections.For(view.Warrant, partner: true);
        Assert.DoesNotContain(links, l => l.Slug == WarrantSections.Links);
        Assert.DoesNotContain(links, l => l.Href == WarrantSections.ListAddress);
    }

    [Fact]
    public async Task Who_only_reads_is_offered_no_signature()
    {
        var rows = await _warrants.GetListAsync(null, Reader());

        Assert.Contains(rows, r => r.Warrant.Id == "w-own");
        Assert.All(rows, r => Assert.False(r.MaySign));
        Assert.DoesNotContain("darfst du", WarrantListRules.Sentence(rows), StringComparison.Ordinal);
        Assert.All(rows, r => Assert.False(WarrantListRules.View(r, true).StatusUrgent));
    }

    [Fact]
    public async Task A_hidden_owner_is_named_in_no_row_and_no_sentence()
    {
        var scope = ViewerScope.From(Junior());
        var entry = Assert.Single(await _evidence.GetEntriesAsync(scope));
        var row = EvidenceLedger.View(entry);
        Assert.Equal(string.Empty, row.Short);
        var item = (await _evidence.GetItemDisplayAsync("i1"))!;

        var said = string.Join(' ', row.Place, row.Preview.ToAttribute(), EvidenceRecords.Sentence(entry),
            EvidenceRecords.Sentence(item, [entry]), string.Join(' ', EvidenceRecords.Moves([entry], "i1").Select(m => m.Sub)));

        Assert.DoesNotContain("Vera", said, StringComparison.Ordinal);
        Assert.False(EvidenceLedger.Matches(entry, new(), "Vera"));
        Assert.Null(EvidenceRecords.Facts(entry).Single(f => f.Label == "Besitzer").Href);
        Assert.Contains(EvidenceRoomSections.ForEntry("e1"), l => l.Slug == OrgSections.Overview);
    }

    [Fact]
    public async Task The_room_names_no_hidden_owner_and_draws_only_what_the_list_shows()
    {
        using (var db = _ctx.NewContext())
        {
            db.EvidenceItems.Add(new EvidenceItem { Id = "leer", Name = "Leere Kiste" });
            db.EvidenceItems.Add(new EvidenceItem { Id = "weg", Name = "Gelöschte Kiste", IsDeleted = true });
            db.EvidenceEntries.Add(new EvidenceEntry
            {
                Id = "e2", CaseNumber = "FIB-ASS-2026-0002", Type = EvidenceEntryType.Deposit, OwnerType = "Person", OwnerId = "p-vs",
                HandlerAgentId = "lead", Timestamp = DateTime.UtcNow.AddDays(-1),
            });
            db.EvidenceEntryLines.Add(new EvidenceEntryLine { EntryId = "e2", ItemId = "i1", Quantity = 5 });
            db.SaveChanges();
        }
        var rows = await _evidence.GetItemsAsync();
        var shelves = EvidenceVault.Arrange(rows, showZero: false);
        var drawing = EvidenceVault.Drawing(shelves);

        Assert.Equal(rows.Where(r => EvidenceStock.Matches(r, new(), null)).Select(r => r.Item.Id), shelves.SelectMany(s => s.Items).Select(i => i.Item.Id));
        Assert.DoesNotContain("Kiste", drawing, StringComparison.Ordinal);
        Assert.DoesNotContain("Vera", drawing, StringComparison.Ordinal);
        Assert.DoesNotContain("weg", EvidenceVault.Drawing(EvidenceVault.Arrange(rows, showZero: true)), StringComparison.Ordinal);

        // the leadership reads the name, a trainee neither name nor link
        var seen = EvidenceRecords.Origin(await _evidence.GetEntriesForItemAsync("i1", ViewerScope.From(Reader())))!;
        var hidden = EvidenceRecords.Origin(await _evidence.GetEntriesForItemAsync("i1", ViewerScope.From(Junior())))!;
        Assert.Contains("Vera", seen.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("Vera", hidden.Value, StringComparison.Ordinal);
        Assert.Null(hidden.Href);
    }
}
