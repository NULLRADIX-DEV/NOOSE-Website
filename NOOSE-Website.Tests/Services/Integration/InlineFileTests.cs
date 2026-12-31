using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Cases;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.DrugRoutes;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Groups;
using NOOSE_Website.Models.Parties;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Saving cases, person groups, parties and drug routes field by field.</summary>
public sealed class InlineFileTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();
    private readonly INotificationService _bell = Substitute.For<INotificationService>();

    public InlineFileTests() => SeedFiles(DocumentClassification.Fap);

    public void Dispose() => _ctx.Dispose();

    private static ClaimsPrincipal Agent(string id = "me") => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).Build();

    private static ClaimsPrincipal Reader() => ClaimsPrincipalBuilder.Agent("tl").AsTeamLead().Build();

    private static ClaimsPrincipal Director() => ClaimsPrincipalBuilder.Agent("boss").WithRank(Rank.Director).Build();

    private CaseService Cases()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IProfileSuggestionService>(), _bell,
            Substitute.For<IRecencyService>(), new SapGrantService(_ctx.Factory));

    private PersonGroupService Groups()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IPersonService>(), Substitute.For<IThreatScoreService>(),
            _bell, Substitute.For<IPersonGroupPhotoStorageService>(), Substitute.For<IRecencyService>(), new SapGrantService(_ctx.Factory));

    private PartyService Parties()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IProfileSuggestionService>(), Substitute.For<IPersonService>(),
            Substitute.For<IThreatScoreService>(), _bell, Substitute.For<IPartyPhotoStorageService>(), Substitute.For<IRecencyService>(),
            new SapGrantService(_ctx.Factory));

    private DrugRouteService Routes()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IPersonService>(), Substitute.For<IThreatScoreService>(),
            _bell, Substitute.For<IDrugRoutePhotoStorageService>(), new SapGrantService(_ctx.Factory));

    private void SeedFiles(DocumentClassification level)
    {
        using var db = _ctx.NewContext();
        db.Users.AddRange(Seed.Agent(id: "me", rank: Rank.SpecialAgent), Seed.Agent(id: "boss", rank: Rank.Director));
        db.Factions.AddRange(Seed.Faction(id: "f1", name: "Ballas"), Seed.Faction(id: "f2", name: "Vagos"));
        db.Cases.Add(new Case { Id = "c", CaseNumber = "FIB-V-1", Title = "Alt", Description = "Text", SecrecyLevel = level });
        db.PersonGroups.Add(new PersonGroup { Id = "g", CaseNumber = "FIB-G-1", Name = "Alt", Description = "Text", SecrecyLevel = level });
        db.Parties.Add(new Party { Id = "p", CaseNumber = "FIB-PA-1", Name = "Alt", Description = "Text", SecrecyLevel = level });
        db.DrugRoutes.AddRange(
            new DrugRoute { Id = "r", CaseNumber = "FIB-DR-1", Designation = "Alt", Description = "Text", FactionId = "f1", SecrecyLevel = level },
            new DrugRoute { Id = "r2", CaseNumber = "FIB-DR-2", Designation = "Kokain Nord", SecrecyLevel = level });
        db.SaveChanges();
    }

    private T Load<T>(string id) where T : class
    {
        using var db = _ctx.NewContext();
        return db.Set<T>().Find(id)!;
    }

    private Task<FieldPatchResult<CaseField>> CaseAsync(CaseField field, string? expected, string? value, ClaimsPrincipal? actor = null)
        => Cases().PatchFieldAsync("c", new FieldPatch<CaseField>(field, expected, value), null, actor ?? Agent());

    private Task<FieldPatchResult<PersonGroupField>> GroupAsync(PersonGroupField field, string? expected, string? value, ClaimsPrincipal? actor = null)
        => Groups().PatchFieldAsync("g", new FieldPatch<PersonGroupField>(field, expected, value), null, actor ?? Agent());

    private Task<FieldPatchResult<PartyField>> PartyAsync(PartyField field, string? expected, string? value, ClaimsPrincipal? actor = null)
        => Parties().PatchFieldAsync("p", new FieldPatch<PartyField>(field, expected, value), null, actor ?? Agent());

    private Task<FieldPatchResult<DrugRouteField>> RouteAsync(DrugRouteField field, string? expected, string? value, ClaimsPrincipal? actor = null)
        => Routes().PatchFieldAsync("r", new FieldPatch<DrugRouteField>(field, expected, value), null, actor ?? Agent());

    [Fact]
    public async Task One_field_changes_only_itself()
    {
        Assert.True((await CaseAsync(CaseField.Title, "Alt", " Neu ")).Saved);
        Assert.True((await GroupAsync(PersonGroupField.EstimatedMemberCount, null, "12")).Saved);
        Assert.True((await PartyAsync(PartyField.Remarks, null, "Notiz")).Saved);
        Assert.True((await RouteAsync(DrugRouteField.Substance, null, "Kokain")).Saved);

        var @case = Load<Case>("c");
        Assert.Equal(("Neu", "Text"), (@case.Title, @case.Description));
        var group = Load<PersonGroup>("g");
        Assert.Equal((12, "Alt", "Text"), (group.EstimatedMemberCount, group.Name, group.Description));
        var party = Load<Party>("p");
        Assert.Equal(("Notiz", "Alt", "Text"), (party.Remarks, party.Name, party.Description));
        var route = Load<DrugRoute>("r");
        Assert.Equal(("Kokain", "Alt", "Text", "f1"), (route.Substance, route.Designation, route.Description, route.FactionId));
    }

    [Fact]
    public async Task A_field_changed_meanwhile_is_reported_and_kept()
    {
        Assert.Equal("Alt", Assert.Single((await CaseAsync(CaseField.Title, "Vorher", "Neu")).Conflicts).Current);
        Assert.Equal("Alt", Assert.Single((await GroupAsync(PersonGroupField.Name, "Vorher", "Neu")).Conflicts).Current);
        Assert.Equal("Alt", Assert.Single((await PartyAsync(PartyField.Name, "Vorher", "Neu")).Conflicts).Current);
        Assert.Equal("Alt", Assert.Single((await RouteAsync(DrugRouteField.Designation, "Vorher", "Neu")).Conflicts).Current);

        Assert.Equal("Alt", Load<Case>("c").Title);
        Assert.Equal("Alt", Load<PersonGroup>("g").Name);
        Assert.Equal("Alt", Load<Party>("p").Name);
        Assert.Equal("Alt", Load<DrugRoute>("r").Designation);
    }

    [Fact]
    public async Task Supervision_and_foreign_levels_are_refused()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CaseAsync(CaseField.Title, "Alt", "X", Reader()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => GroupAsync(PersonGroupField.Name, "Alt", "X", Reader()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => PartyAsync(PartyField.Name, "Alt", "X", Reader()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => RouteAsync(DrugRouteField.Designation, "Alt", "X", Reader()));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CaseAsync(CaseField.SecrecyLevel, "Fap", "Leadership"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => GroupAsync(PersonGroupField.SecrecyLevel, "Fap", "Leadership"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => PartyAsync(PartyField.SecrecyLevel, "Fap", "Leadership"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => RouteAsync(DrugRouteField.SecrecyLevel, "Fap", "Leadership"));
    }

    [Fact]
    public async Task A_file_above_the_clearance_stays_closed()
    {
        using (var db = _ctx.NewContext())
        {
            db.Cases.Single().SecrecyLevel = DocumentClassification.Leadership;
            db.PersonGroups.Single().SecrecyLevel = DocumentClassification.Leadership;
            db.Parties.Single().SecrecyLevel = DocumentClassification.Leadership;
            db.DrugRoutes.Single(r => r.Id == "r").SecrecyLevel = DocumentClassification.Leadership;
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CaseAsync(CaseField.Title, "Alt", "X"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => GroupAsync(PersonGroupField.Name, "Alt", "X"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => PartyAsync(PartyField.Name, "Alt", "X"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => RouteAsync(DrugRouteField.Designation, "Alt", "X"));
    }

    [Fact]
    public async Task Empty_titles_and_broken_values_are_refused()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => CaseAsync(CaseField.Title, "Alt", " "));
        await Assert.ThrowsAsync<ArgumentException>(() => GroupAsync(PersonGroupField.Name, "Alt", null));
        await Assert.ThrowsAsync<ArgumentException>(() => PartyAsync(PartyField.Name, "Alt", " "));
        await Assert.ThrowsAnyAsync<Exception>(() => RouteAsync(DrugRouteField.Designation, "Alt", " "));
        await Assert.ThrowsAsync<ArgumentException>(() => CaseAsync(CaseField.Status, "Open", "Unfug"));
        await Assert.ThrowsAsync<ArgumentException>(() => GroupAsync(PersonGroupField.EstimatedMemberCount, null, "-3"));

        Assert.Equal("Alt", Load<DrugRoute>("r").Designation);
    }

    [Fact]
    public async Task A_text_longer_than_its_column_is_named()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => CaseAsync(CaseField.Type, null, new string('x', 101)));

        Assert.Equal("Typ: höchstens 100 Zeichen, eingegeben sind 101.", ex.Message);
        Assert.True((await CaseAsync(CaseField.Type, null, new string('x', 100))).Saved);
    }

    [Fact]
    public void Text_limits_match_the_columns()
    {
        using var db = _ctx.NewContext();
        Check<Case, CaseField>(CaseFieldFormat.MaxLength);
        Check<PersonGroup, PersonGroupField>(PersonGroupFieldFormat.MaxLength);
        Check<Party, PartyField>(PartyFieldFormat.MaxLength);
        Check<DrugRoute, DrugRouteField>(DrugRouteFieldFormat.MaxLength);

        void Check<TEntity, TField>(Func<TField, int?> limit) where TField : struct, Enum
        {
            foreach (var property in db.Model.FindEntityType(typeof(TEntity))!.GetProperties().Where(p => p.GetMaxLength() is not null))
            {
                if (Enum.TryParse<TField>(property.Name, out var field))
                {
                    Assert.Equal(property.GetMaxLength(), limit(field));
                }
            }
        }
    }

    [Fact]
    public async Task Closing_and_reopening_a_case_moves_the_completion_time()
    {
        await CaseAsync(CaseField.Status, nameof(CaseStatus.Open), nameof(CaseStatus.Completed));
        var completed = Load<Case>("c").CompletedAt;
        Assert.NotNull(completed);

        await CaseAsync(CaseField.Title, "Alt", "Neu");
        Assert.Equal(completed, Load<Case>("c").CompletedAt);

        await CaseAsync(CaseField.Status, nameof(CaseStatus.Completed), nameof(CaseStatus.Open));
        Assert.Null(Load<Case>("c").CompletedAt);
    }

    [Fact]
    public async Task A_taken_route_name_is_refused()
    {
        await Assert.ThrowsAsync<DrugRouteDuplicateException>(() => RouteAsync(DrugRouteField.Designation, "Alt", "kokain  nord"));

        Assert.Equal("Alt", Load<DrugRoute>("r").Designation);
    }

    [Fact]
    public async Task Loosening_needs_a_reason_and_lands_on_the_record()
    {
        using (var db = _ctx.NewContext())
        {
            db.Parties.Single().SecrecyLevel = DocumentClassification.Leadership;
            db.SaveChanges();
        }
        var patch = new FieldPatch<PartyField>(PartyField.SecrecyLevel, "Leadership", "Fap");

        await Assert.ThrowsAnyAsync<Exception>(() => Parties().PatchFieldAsync("p", patch, null, Director()));
        Assert.True((await Parties().PatchFieldAsync("p", patch, "Fall abgeschlossen", Director())).Saved);

        Assert.Equal(DocumentClassification.Fap, Load<Party>("p").SecrecyLevel);
    }

    [Fact]
    public async Task Choosing_sap_saves_the_list_with_it()
    {
        var patch = new FieldPatch<CaseField>(CaseField.SecrecyLevel, "Fap", "Sap");

        Assert.True((await Cases().PatchFieldAsync("c", patch, null, Director(), ["me"])).Saved);

        using var db = _ctx.NewContext();
        Assert.Equal(["boss", "me"], db.SapGrants.Where(g => g.EntityId == "c").Select(g => g.AgentId).Order().ToList());
    }

    [Fact]
    public async Task The_form_keeps_foreign_changes_and_reports_collisions()
    {
        var loaded = CaseInput.From(Load<Case>("c"));
        var input = CaseInput.From(Load<Case>("c"));
        await CaseAsync(CaseField.Summary, null, "fremd");
        input.Description = "eigen";

        Assert.True((await Cases().RefreshAsync("c", input, loaded, Agent())).Saved);
        var saved = Load<Case>("c");
        Assert.Equal(("eigen", "fremd"), (saved.Description, saved.Summary));

        input.Summary = "auch eigen";
        input.Title = "Neu";
        var result = await Cases().RefreshAsync("c", input, loaded, Agent());
        Assert.Equal(CaseField.Summary, Assert.Single(result.Conflicts).Field);
        Assert.Equal("Alt", Load<Case>("c").Title);
    }

    [Fact]
    public async Task The_form_still_hands_a_route_over()
    {
        var loaded = DrugRouteInput.From(Load<DrugRoute>("r"));
        var input = DrugRouteInput.From(Load<DrugRoute>("r"));
        input.FactionId = "f2";

        Assert.True((await Routes().RefreshAsync("r", input, loaded, Agent())).Saved);

        Assert.Equal("f2", Load<DrugRoute>("r").FactionId);
    }

    [Fact]
    public void Rebase_takes_the_foreign_faction_with_its_name()
    {
        var loaded = new DrugRouteInput { Designation = "Alt", FactionId = "f1", FactionName = "Ballas" };
        var input = new DrugRouteInput { Designation = "Mein", FactionId = "f1", FactionName = "Ballas" };

        DrugRouteFieldFormat.Rebase(input, loaded, new DrugRouteInput { Designation = "Fremd", FactionId = "f2", FactionName = "Vagos" });

        Assert.Equal(("Mein", "f2", "Vagos"), (input.Designation, input.FactionId, input.FactionName));
    }

    [Fact]
    public void Every_field_survives_a_round_trip()
    {
        Trip(CaseFieldFormat.All, CaseFieldFormat.Of, CaseFieldFormat.Set, new CaseInput(), new CaseInput
        {
            Title = "A", Type = "B", Status = CaseStatus.Completed, Description = "C", Summary = "D", ClosingNote = "E", SecrecyLevel = DocumentClassification.Tru,
        });
        Trip(PersonGroupFieldFormat.All, PersonGroupFieldFormat.Of, PersonGroupFieldFormat.Set, new PersonGroupInput(), new PersonGroupInput
        {
            Name = "A", Kind = GroupsKind.PersonOfInterest, Targets = "B", Description = "C", EstimatedMemberCount = 7, SecrecyLevel = DocumentClassification.Hrb,
        });
        Trip(PartyFieldFormat.All, PartyFieldFormat.Of, PartyFieldFormat.Set, new PartyInput(), new PartyInput
        {
            Name = "A", Targets = "B", Description = "C", Remarks = "D", SecrecyLevel = DocumentClassification.None,
        });
        Trip(DrugRouteFieldFormat.All, DrugRouteFieldFormat.Of, DrugRouteFieldFormat.Set, new DrugRouteInput(), new DrugRouteInput
        {
            Designation = "A", Substance = "B", CategoryId = "k", Description = "C", Findings = "D", Remarks = "E", FactionId = "f", SecrecyLevel = DocumentClassification.Fap,
        });

        static void Trip<TField, TInput>(IEnumerable<TField> all, Func<TField, TInput, string?> of, Action<TInput, TField, string?> set, TInput empty, TInput full)
        {
            foreach (var field in all)
            {
                Assert.NotNull(of(field, full));
                set(empty, field, of(field, full));
                Assert.Equal(of(field, full), of(field, empty));
            }
        }
    }
}
