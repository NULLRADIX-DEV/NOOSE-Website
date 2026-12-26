using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Images;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Evidence protocols of an operation: who reads and writes them, their content and their pictures.</summary>
public sealed class OperationEvidenceServiceTests : IDisposable
{
    private const string Op = "op";
    private static readonly DateTime T0 = new(2026, 1, 10, 18, 0, 0, DateTimeKind.Utc);

    private readonly SqliteTestContext _ctx = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "noose-evidence-tests", Guid.NewGuid().ToString("N"));
    private readonly ActingUser _acting = new();
    private readonly OperationEvidencePhotoStorageService _store;
    private readonly OperationEvidenceService _svc;
    private int _entries;

    public OperationEvidenceServiceTests()
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.ContentRootPath.Returns(_root);
        _store = new OperationEvidencePhotoStorageService(env, Options.Create(new FileUploadOptions()), Substitute.For<IImageVariantService>());
        _svc = Build();

        using var db = _ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent("author", Rank.SpecialAgent),
            Seed.Agent("other", Rank.SpecialAgent),
            Seed.Agent("gone", Rank.SpecialAgent, AgentStatus.Terminated));
        db.Operations.AddRange(
            new Operation { Id = Op, CaseNumber = "FIB-OP-2026-0001", Title = "Hafen" },
            new Operation { Id = "eap", CaseNumber = "FIB-OP-2026-0002", Title = "Verschlossen", SecrecyLevel = DocumentClassification.Leadership },
            new Operation { Id = "old", CaseNumber = "FIB-OP-2026-0003", Title = "Archiviert", IsArchived = true });
        db.People.AddRange(
            Seed.Person("open", "John Doe", p => p.CaseNumber = "FIB-P-2025-0123"),
            Seed.Person("closed", "Jane Roe", p => p.SecrecyLevel = DocumentClassification.Leadership));
        db.EvidenceItems.Add(new EvidenceItem { Id = "onigiri", Name = "Onigiri" });
        db.SaveChanges();
    }

    public void Dispose()
    {
        _ctx.Dispose();
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best effort */ }
    }

    private sealed class ActingUser : ICurrentUserService
    {
        public string Id { get; set; } = "author";
        public Task<CurrentUserInfo> GetAsync() => Task.FromResult(Get());
        public CurrentUserInfo Get() => new(Id, Id, false, false, false);
    }

    /// <summary>Adds a protocol with the same number to the first saves.</summary>
    private sealed class Rival(int times) : SaveChangesInterceptor
    {
        public int Saves { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var mine = eventData.Context!.ChangeTracker.Entries<OperationEvidenceProtocol>()
                .First(e => e.State == EntityState.Added).Entity;
            if (++Saves <= times)
            {
                eventData.Context.Add(new OperationEvidenceProtocol { OperationId = mine.OperationId, Number = mine.Number });
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class FailingSave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
            => throw new DbUpdateException("disk full");
    }

    /// <summary>What the watchlist would hear about each changed row.</summary>
    private sealed class Listener : SaveChangesInterceptor
    {
        public List<(string Row, (string, string)[] Records)> Heard { get; } = [];

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            eventData.Context!.ChangeTracker.DetectChanges();
            foreach (var entry in eventData.Context.ChangeTracker.Entries()
                .Where(e => e.State != EntityState.Unchanged && e.Entity is OperationEvidenceLine or OperationEvidencePhoto).ToList())
            {
                Heard.Add((entry.Entity.GetType().Name, WatchlistRecordRollup.Map(entry.Entity, NullLogger.Instance).ToArray()));
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    /// <summary>Marks each transaction start in a command list.</summary>
    private sealed class BeginMarker(List<string> commands) : DbTransactionInterceptor
    {
        public const string Begin = "BEGIN";

        public override ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection, TransactionEndEventData eventData,
            DbTransaction result, CancellationToken cancellationToken = default)
        {
            commands.Add(Begin);
            return base.TransactionStartedAsync(connection, eventData, result, cancellationToken);
        }
    }

    private DbContextOptions<AppDbContext> ContextOptions(params IInterceptor[] extra)
        => new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_ctx.Connection)
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.AmbientTransactionWarning))
            .AddInterceptors(new IInterceptor[] { new AuditSaveChangesInterceptor(_acting) }.Concat(extra))
            .Options;

    private OperationEvidenceService Build(params IInterceptor[] extra)
        => new(new TestDbContextFactory(ContextOptions(extra)), _store);

    private static ClaimsPrincipal Agent(string id) => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Author = Agent("author");
    private static readonly ClaimsPrincipal Other = Agent("other");
    private static readonly ClaimsPrincipal Boss = ClaimsPrincipalBuilder.Agent("boss").WithRank(Rank.Director).Build();
    private static readonly ClaimsPrincipal Partner
        = ClaimsPrincipalBuilder.Agent("partner").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build();
    private static readonly ClaimsPrincipal Supervision
        = ClaimsPrincipalBuilder.Agent("tl").WithRank(Rank.Director).AsTeamLead().Build();

    private static EvidenceLineInput Line(string name, int quantity, string? itemId = null)
        => new() { ItemName = name, Quantity = quantity, ItemId = itemId };

    private static EvidenceProtocolInput Trunk(params EvidenceLineInput[] lines) => new()
    {
        LicensePlate = "TRNS PRT",
        SecuredAt = T0,
        Lines = lines.Length > 0 ? [.. lines] : [Line("Onigiri", 127)],
    };

    private Task<List<EvidenceProtocolView>> ReadAsync(ClaimsPrincipal who, string operationId = Op)
        => _svc.GetAsync(operationId, ViewerScope.From(who), who);

    private async Task<string> AddAsync(string operationId, EvidenceProtocolInput input, ClaimsPrincipal who)
        => (await _svc.CreateAsync(operationId, input, who)).Id;

    private async Task<EvidenceProtocolView> OnlyAsync(ClaimsPrincipal who) => Assert.Single(await ReadAsync(who));

    private Task<string> AddPhotoAsync(string protocolId, OperationEvidenceService? service = null)
        => (service ?? _svc).AddPhotoAsync(protocolId, new MemoryStream([1, 2, 3]), "ordner/trunk.png", "image/png", 3, Author);

    private string StoreEntry(string protocolId, bool deleted = false)
    {
        var entry = new EvidenceEntry
        {
            CaseNumber = "FIB-ASS-" + Guid.NewGuid().ToString("N")[..8], OwnerType = EvidenceService.NooseOwner, Timestamp = T0,
            ProtocolId = protocolId, IsDeleted = deleted,
        };
        using var db = _ctx.NewContext();
        db.EvidenceEntries.Add(entry);
        db.SaveChanges();
        return entry.Id;
    }

    // ---- reading ----

    [Fact]
    public async Task Partners_AndUnclearedViewers_ReadNothing()
    {
        var open = await AddAsync(Op, Trunk(), Author);
        var closed = await AddAsync("eap", Trunk(), Boss);
        var openPhoto = await AddPhotoAsync(open);
        var closedPhoto = await _svc.AddPhotoAsync(closed, new MemoryStream([1]), "a.png", "image/png", 1, Boss);

        Assert.Empty(await ReadAsync(Partner));
        Assert.Null(await _svc.GetPhotoAsync(openPhoto, Partner));
        Assert.Empty(await ReadAsync(Author, "eap"));
        Assert.Null(await _svc.GetPhotoAsync(closedPhoto, Author));

        Assert.Single(await ReadAsync(Author));
        Assert.NotNull(await _svc.GetPhotoAsync(openPhoto, Author));
        Assert.NotNull(await _svc.GetPhotoAsync(closedPhoto, Boss));
    }

    [Fact]
    public async Task TheSupervision_ReadsButMayNotEdit()
    {
        await AddAsync(Op, Trunk(), Author);

        var view = await OnlyAsync(Supervision);

        Assert.False(view.MayEdit);
        Assert.False(view.MayDelete);
    }

    [Fact]
    public async Task AVisiblePerson_IsNamedAndLinked()
    {
        var input = Trunk();
        input.PersonId = "open";
        input.PersonName = "egal";
        await AddAsync(Op, input, Author);

        var view = await OnlyAsync(Author);

        Assert.Equal("open", view.PersonId);
        Assert.Equal("John Doe (FIB-P-2025-0123)", view.PersonDisplay);
        Assert.Equal("/personen/open", view.PersonHref);
        Assert.False(view.PersonHidden);
        // no copied name
        await using var db = _ctx.NewContext();
        Assert.Null(db.OperationEvidenceProtocols.Single().PersonName);
    }

    [Fact]
    public async Task AHiddenHolder_IsMasked_ButPlateAndItemsStay()
    {
        var input = Trunk();
        input.PersonId = "closed";
        await AddAsync(Op, input, Boss);

        var view = await OnlyAsync(Author);

        Assert.True(view.PersonHidden);
        Assert.Equal("nicht einsehbar", view.PersonDisplay);
        Assert.Null(view.PersonId);
        Assert.Null(view.PersonHref);
        Assert.Equal("TRNS PRT", view.LicensePlate);
        Assert.Equal(127, Assert.Single(view.Items).Quantity);
        Assert.StartsWith("Jane Roe (", (await OnlyAsync(Boss)).PersonDisplay);
    }

    [Fact]
    public async Task OnlyALiveEntry_ShowsAsStored()
    {
        var id = await AddAsync(Op, Trunk(), Author);
        StoreEntry(id, deleted: true);
        Assert.Null((await OnlyAsync(Author)).EntryId);

        var entryId = StoreEntry(id);

        var view = await OnlyAsync(Author);
        Assert.Equal(entryId, view.EntryId);
        Assert.StartsWith("FIB-ASS-", view.EntryCaseNumber);
    }

    // ---- depositing ----

    /// <summary>The real evidence room over the same database.</summary>
    private EvidenceService Room(params IInterceptor[] extra)
    {
        var factory = new TestDbContextFactory(ContextOptions(extra));
        var numbers = Substitute.For<ICaseNumberService>();
        numbers.NextAsync(Arg.Any<AppDbContext>(), "ASS", Arg.Any<CancellationToken>()).Returns(_ => $"FIB-ASS-2026-{++_entries:0000}");
        return new EvidenceService(factory, numbers, Substitute.For<IEvidenceImageStorageService>(),
            new ProfileSuggestionService(factory, RareDataTests.Fresh()), Substitute.For<IPersonService>());
    }

    private async Task<EvidenceEntry> DepositAsync(string protocolId, ClaimsPrincipal? who = null)
        => await Room().CreateEntryAsync(await _svc.GetDepositDraftAsync(protocolId, who ?? Author), who ?? Author);

    /// <summary>The global recycle bin with only the evidence room real.</summary>
    private static TrashService TrashOver(IEvidenceService room)
    {
        var constructor = typeof(TrashService).GetConstructors().Single();
        return (TrashService)constructor.Invoke(constructor.GetParameters()
            .Select(p => p.ParameterType == typeof(IEvidenceService) ? room : Substitute.For([p.ParameterType], []))
            .ToArray());
    }

    private void SetOperation(string id, Action<Operation> change)
    {
        using var db = _ctx.NewContext();
        change(db.Operations.Single(o => o.Id == id));
        db.SaveChanges();
    }

    private int LiveEntries()
    {
        using var db = _ctx.NewContext();
        return db.EvidenceEntries.Count();
    }

    [Fact]
    public async Task Draft_IsADepositWithAllItems_AndWithoutMoney()
    {
        var input = Trunk(Line("Onigiri", 127, "onigiri"), Line("Ramune", 125));
        input.Cash = 12_500;
        input.BlackMoney = 777;
        var id = await AddAsync(Op, input, Author);

        var draft = await _svc.GetDepositDraftAsync(id, Other);

        Assert.Equal(EvidenceEntryType.Deposit, draft.Type);
        Assert.Equal(id, draft.ProtocolId);
        Assert.Equal(new DepositSource(Op, "FIB-OP-2026-0001", 1), draft.Source);
        Assert.Equal(EvidenceService.NooseOwner, draft.OwnerType);
        Assert.Null(draft.OwnerId);
        Assert.Equal("other", draft.HandlerAgentId);
        Assert.Equal(new (string?, string, int)[] { ("onigiri", "Onigiri", 127), (null, "Ramune", 125) },
            draft.Lines.Select(l => (l.ItemId, l.ItemName, l.Quantity)).ToArray());
        // no money anywhere
        Assert.Equal("Operation FIB-OP-2026-0001, Beweismittelprotokoll #1", draft.Notes);
    }

    [Fact]
    public async Task Draft_TakesThePersonFileAsOwner_ButAFreeNameOnlyAsNote()
    {
        var file = Trunk();
        file.PersonId = "open";
        var name = Trunk();
        name.PersonName = "Unbekannter";

        var byFile = await _svc.GetDepositDraftAsync(await AddAsync(Op, file, Author), Author);
        var byName = await _svc.GetDepositDraftAsync(await AddAsync(Op, name, Author), Author);

        Assert.Equal((nameof(Person), "open"), (byFile.OwnerType, byFile.OwnerId));
        Assert.Equal("John Doe (FIB-P-2025-0123)", byFile.OwnerDisplay);
        Assert.Equal("Operation FIB-OP-2026-0001, Beweismittelprotokoll #1", byFile.Notes);
        Assert.Equal(EvidenceService.NooseOwner, byName.OwnerType);
        Assert.Null(byName.NewOwnerName);
        Assert.Equal("Operation FIB-OP-2026-0001, Beweismittelprotokoll #2 · Halter laut Protokoll: Unbekannter", byName.Notes);
    }

    [Theory]
    [InlineData(DocumentClassification.None, true)]
    [InlineData(DocumentClassification.Fap, true)]
    [InlineData(DocumentClassification.Leadership, false)]
    public async Task Draft_NamesTheOperation_OnlyWhenItIsNotRestricted(DocumentClassification level, bool named)
    {
        SetOperation(Op, o => o.SecrecyLevel = level);
        var input = Trunk();
        input.PersonName = "Unbekannter";
        var id = await AddAsync(Op, input, Boss);

        var draft = await _svc.GetDepositDraftAsync(id, Boss);

        Assert.Equal(named, draft.Notes is not null);
        Assert.Equal(!named, draft.Source!.Restricted);
        Assert.Equal(id, draft.ProtocolId);
    }

    [Fact]
    public async Task Draft_OfMoneyAlone_IsRefused()
    {
        var input = Trunk(Line(" ", 1));
        input.Cash = 100;
        var id = await AddAsync(Op, input, Author);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.GetDepositDraftAsync(id, Author));

        Assert.Contains("keine Items", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHiddenPerson_IsNotDeposited_NorSilentlyReplaced()
    {
        var input = Trunk();
        input.PersonId = "closed";
        var id = await AddAsync(Op, input, Boss);
        var draft = await _svc.GetDepositDraftAsync(id, Boss);
        draft.OwnerType = EvidenceService.NooseOwner;
        draft.OwnerId = null;

        var read = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.GetDepositDraftAsync(id, Author));
        var save = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().CreateEntryAsync(draft, Author));

        Assert.Equal("Einlagern muss jemand mit Zugriff auf die Personenakte.", read.Message);
        Assert.Equal(read.Message, save.Message);
        Assert.Equal(0, LiveEntries());
        Assert.Equal("closed", (await DepositAsync(id, Boss)).OwnerId);
    }

    [Fact]
    public async Task Store_LinksTheEntry_AndLocksTheProtocol()
    {
        var id = await AddAsync(Op, Trunk(Line("Onigiri", 127, "onigiri"), Line("Ramune", 125)), Author);
        var draft = await _svc.GetDepositDraftAsync(id, Author);
        // some got destroyed
        draft.Lines[0].Quantity = 100;
        draft.Lines.RemoveAt(1);
        draft.Notes = "Rest vernichtet";

        var entry = await Room().CreateEntryAsync(draft, Author);

        Assert.Equal("Rest vernichtet", entry.Notes);
        var view = await OnlyAsync(Author);
        Assert.Equal((entry.Id, entry.CaseNumber), (view.EntryId, view.EntryCaseNumber));
        Assert.Equal([127, 125], view.Items.Select(i => i.Quantity));
        Assert.Equal(100, await Room().GetOnHandAsync("onigiri"));
        var locked = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.UpdateAsync(id, Trunk(Line("Onigiri", 1)), Author));
        Assert.Equal(OperationEvidenceRules.Locked, locked.Message);
    }

    [Theory]
    [MemberData(nameof(Edits))]
    public async Task Store_FromAnOutdatedDraft_BooksNothing(Action<EvidenceProtocolInput> other)
    {
        var id = await AddAsync(Op, Trunk(), Author);
        var draft = await _svc.GetDepositDraftAsync(id, Author);
        var changed = Trunk();
        other(changed);
        await _svc.UpdateAsync(id, changed, Other);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().CreateEntryAsync(draft, Author));

        Assert.Equal(OperationEvidenceRules.Changed, error.Message);
        Assert.Equal(0, LiveEntries());
        Assert.Null((await OnlyAsync(Author)).EntryId);
        // fresh draft works
        await DepositAsync(id);
        Assert.Equal(1, LiveEntries());
    }

    [Fact]
    public async Task Store_AfterTheOperationWasRestricted_NamesItNowhere()
    {
        var input = Trunk();
        input.PersonName = "Unbekannter";
        var id = await AddAsync(Op, input, Author);
        var draft = await _svc.GetDepositDraftAsync(id, Boss);
        Assert.NotNull(draft.Notes);
        SetOperation(Op, o => o.SecrecyLevel = DocumentClassification.Leadership);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().CreateEntryAsync(draft, Boss));

        Assert.Equal(OperationEvidenceRules.Changed, error.Message);
        Assert.Equal(0, LiveEntries());
        Assert.Null((await DepositAsync(id, Boss)).Notes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Store_WithoutAFingerprint_IsRefused(string? version)
    {
        var id = await AddAsync(Op, Trunk(), Author);
        var draft = await _svc.GetDepositDraftAsync(id, Author);
        draft.ProtocolVersion = version;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().CreateEntryAsync(draft, Author));

        Assert.Equal(OperationEvidenceRules.Changed, error.Message);
        Assert.Equal(0, LiveEntries());
    }

    [Fact]
    public async Task Store_Twice_IsRefused()
    {
        var id = await AddAsync(Op, Trunk(Line("Onigiri", 127, "onigiri")), Author);
        // two open tabs
        var first = await _svc.GetDepositDraftAsync(id, Author);
        var second = await _svc.GetDepositDraftAsync(id, Other);
        var entry = await Room().CreateEntryAsync(first, Author);

        var save = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().CreateEntryAsync(second, Other));
        var read = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.GetDepositDraftAsync(id, Other));

        Assert.Equal($"Dieses Protokoll ist schon eingelagert ({entry.CaseNumber}).", save.Message);
        Assert.Equal(save.Message, read.Message);
        Assert.Equal(1, LiveEntries());
        Assert.Equal(127, await Room().GetOnHandAsync("onigiri"));
    }

    [Fact]
    public async Task DeletedEntry_ReopensTheProtocol()
    {
        var id = await AddAsync(Op, Trunk(Line("Onigiri", 127, "onigiri")), Author);
        var first = await DepositAsync(id);

        await Room().DeleteEntryAsync(first.Id, Boss);

        Assert.Null((await OnlyAsync(Author)).EntryId);
        await _svc.UpdateAsync(id, Trunk(Line("Onigiri", 120, "onigiri")), Author);
        var second = await DepositAsync(id);
        Assert.Equal(second.Id, (await OnlyAsync(Author)).EntryId);
        Assert.Equal(120, await Room().GetOnHandAsync("onigiri"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Restore_IsRefused_WhenStoredAgain(bool fromTheGlobalBin)
    {
        var id = await AddAsync(Op, Trunk(Line("Onigiri", 127, "onigiri")), Author);
        var first = await DepositAsync(id);
        await Room().DeleteEntryAsync(first.Id, Boss);
        var second = await DepositAsync(id);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => fromTheGlobalBin
            ? TrashOver(Room()).RestoreAsync("asservate-eintraege", first.Id, Boss)
            : Room().RestoreEntryAsync(first.Id, Boss));

        Assert.Equal($"Dieser Eintrag wurde inzwischen durch {second.CaseNumber} ersetzt.", error.Message);
        Assert.Equal(1, LiveEntries());
        Assert.Equal(127, await Room().GetOnHandAsync("onigiri"));
    }

    [Fact]
    public async Task Restore_WithoutASecondEntry_Works()
    {
        var id = await AddAsync(Op, Trunk(Line("Onigiri", 127, "onigiri")), Author);
        var entry = await DepositAsync(id);
        await Room().DeleteEntryAsync(entry.Id, Boss);
        Assert.Equal(0, await Room().GetOnHandAsync("onigiri"));
        // neither blocks it
        await _svc.DeleteAsync(id, Author);
        SetOperation(Op, o => o.IsArchived = true);

        await Room().RestoreEntryAsync(entry.Id, Boss);

        Assert.Equal(127, await Room().GetOnHandAsync("onigiri"));
        await using var db = _ctx.NewContext();
        Assert.Equal(id, db.EvidenceEntries.Single().ProtocolId);
    }

    [Fact]
    public async Task Store_WithoutAccessToTheOperation_IsRefused()
    {
        var id = await AddAsync("eap", Trunk(), Boss);
        var draft = await _svc.GetDepositDraftAsync(id, Boss);

        var hidden = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().CreateEntryAsync(draft, Author));
        var read = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.GetDepositDraftAsync(id, Author));
        draft.ProtocolId = "missing";
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().CreateEntryAsync(draft, Author));

        Assert.Equal(missing.Message, hidden.Message);
        Assert.Equal(missing.Message, read.Message);
        foreach (var who in new[] { Partner, Supervision })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.GetDepositDraftAsync(id, who));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Room().CreateEntryAsync(draft, who));
        }
        Assert.Equal(0, LiveEntries());
    }

    [Fact]
    public async Task Store_OfADeletedProtocolOrAnArchivedOperation_IsRefused()
    {
        var gone = await AddAsync(Op, Trunk(), Author);
        var kept = await AddAsync(Op, Trunk(), Author);
        var goneDraft = await _svc.GetDepositDraftAsync(gone, Author);
        var keptDraft = await _svc.GetDepositDraftAsync(kept, Author);
        await _svc.DeleteAsync(gone, Author);
        SetOperation(Op, o => o.IsArchived = true);

        var deleted = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().CreateEntryAsync(goneDraft, Author));
        var archived = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().CreateEntryAsync(keptDraft, Author));

        Assert.Equal("Dieses Beweismittelprotokoll gibt es nicht mehr.", deleted.Message);
        Assert.Contains("archiviert", archived.Message, StringComparison.Ordinal);
        Assert.Equal(0, LiveEntries());
    }

    [Fact]
    public async Task StoringAndRestoring_LockTheProtocolFirst()
    {
        var id = await AddAsync(Op, Trunk(), Author);
        var draft = await _svc.GetDepositDraftAsync(id, Author);
        var commands = new CountingCommandInterceptor();
        var room = Room(commands, new BeginMarker(commands.Commands));

        var entry = await room.CreateEntryAsync(draft, Author);
        AssertLockedFirst(commands.Commands);

        await Room().DeleteEntryAsync(entry.Id, Boss);
        commands.Commands.Clear();
        await room.RestoreEntryAsync(entry.Id, Boss);
        AssertLockedFirst(commands.Commands);
    }

    private static void AssertLockedFirst(List<string> commands)
    {
        Assert.Single(commands, c => c == BeginMarker.Begin);
        Assert.StartsWith("UPDATE \"OperationBeweisprotokolle\"", commands[commands.IndexOf(BeginMarker.Begin) + 1]);
    }

    [Fact]
    public async Task ALinkedEntry_StaysADeposit_AndKeepsItsLink()
    {
        var id = await AddAsync(Op, Trunk(Line("Onigiri", 127, "onigiri")), Author);
        var other = await AddAsync(Op, Trunk(), Author);
        var entry = await DepositAsync(id);
        var edit = new EvidenceEntryInput
        {
            Type = EvidenceEntryType.Withdrawal, Timestamp = T0, ProtocolId = other, Lines = [Line("Onigiri", 5, "onigiri")],
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Room().UpdateEntryAsync(entry.Id, edit, Boss));
        Assert.Equal("Diese Einlagerung lässt sich nicht in eine Herausnahme ändern. Lösch sie und buch neu.", error.Message);

        edit.Type = EvidenceEntryType.Deposit;
        await Room().UpdateEntryAsync(entry.Id, edit, Boss);

        await using var db = _ctx.NewContext();
        Assert.Equal(id, db.EvidenceEntries.Single().ProtocolId);
        Assert.Equal(5, await Room().GetOnHandAsync("onigiri"));
    }

    // ---- creating ----

    [Fact]
    public async Task Numbers_Run_AndADeletedOneIsNotReused()
    {
        await AddAsync(Op, Trunk(), Author);
        await AddAsync(Op, Trunk(), Author);
        var third = await AddAsync(Op, Trunk(), Author);
        Assert.Equal([1, 2, 3], (await ReadAsync(Author)).Select(p => p.Number));

        await _svc.DeleteAsync(third, Author);
        await AddAsync(Op, Trunk(), Author);

        Assert.Equal([1, 2, 4], (await ReadAsync(Author)).Select(p => p.Number));
        await AddAsync("eap", Trunk(), Boss);
        Assert.Equal(1, Assert.Single(await ReadAsync(Boss, "eap")).Number);
    }

    [Fact]
    public async Task ATakenNumber_IsTriedAgain_ThenRefusedInGerman()
    {
        var once = new Rival(1);
        await Build(once).CreateAsync(Op, Trunk(), Author);
        Assert.Equal(2, once.Saves);
        Assert.Equal(1, (await OnlyAsync(Author)).Number);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Build(new Rival(100)).CreateAsync(Op, Trunk(), Author));

        Assert.StartsWith("Die Nummer des Protokolls", error.Message);
        Assert.Single(await ReadAsync(Author));
    }

    public static TheoryData<string, Action<EvidenceProtocolInput>> Refusals() => new()
    {
        { "Kennzeichen oder eine Bezeichnung", i => i.LicensePlate = "  " },
        { "Personenakte oder einen Namen", i => i.Origin = EvidenceOrigin.Person },
        { "mindestens ein Item", i => i.Lines = [Line(" ", 1)] },
        { "eine Menge, aber keinen Gegenstand", i => i.Lines.Add(Line(" ", 127)) },
        { "zwischen 1 und 1.000.000", i => i.Lines[0].Quantity = 0 },
        { "zwischen 1 und 1.000.000", i => i.Lines[0].Quantity = 1_000_001 },
        { "zwischen 1 und 1.000.000", i => i.Lines = [Line("Ramune", 600_000), Line("ramune ", 600_000)] },
        { "höchstens 200", i => i.Lines[0].ItemName = new string('x', 201) },
        { "höchstens 32", i => i.LicensePlate = new string('x', 33) },
        { "höchstens 200", i => i.VehicleName = new string('x', 201) },
        { "höchstens 200", i => i.PersonName = new string('x', 201) },
        { "höchstens 2000", i => i.Notes = new string('x', 2001) },
        { "zwischen 0 $ und 1.000.000.000.000 $", i => i.Cash = -1 },
        { "zwischen 0 $ und 1.000.000.000.000 $", i => i.BlackMoney = 1_000_000_000_001 },
        { "in der Zukunft", i => i.SecuredAt = DateTime.UtcNow.AddDays(2) },
        { "nicht auswählbar", i => i.SecuredById = "gone" },
        { "Personenakte wurde nicht gefunden", i => i.PersonId = "closed" },
        { "Personenakte wurde nicht gefunden", i => i.PersonId = "missing" },
        { "Unbekannte Herkunft", i => i.Origin = (EvidenceOrigin)7 },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task BadInput_IsRefusedInGerman(string message, Action<EvidenceProtocolInput> spoil)
    {
        var input = Trunk();
        spoil(input);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.CreateAsync(Op, input, Author));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.Empty(await ReadAsync(Author));
    }

    [Fact]
    public async Task MoneyAlone_AndAFreeName_AreEnough()
    {
        await AddAsync(Op, new EvidenceProtocolInput
        {
            Origin = EvidenceOrigin.Person, PersonName = " Unbekannter ", Cash = 12_500, SecuredAt = T0, SecuredById = "other",
            LicensePlate = "ALT",
        }, Author);

        var view = await OnlyAsync(Author);

        Assert.Equal("Unbekannter", view.PersonDisplay);
        Assert.Null(view.PersonId);
        Assert.False(view.PersonHidden);
        Assert.Equal(12_500, view.Cash);
        Assert.Empty(view.Items);
        Assert.Equal("Codename-other", view.SecuredBy);
        // belongs to vehicles
        Assert.Null(view.LicensePlate);
    }

    [Fact]
    public async Task SameItems_AreAddedUp_AndOnlyAFittingCatalogIdStays()
    {
        await AddAsync(Op, Trunk(Line("Onigiri", 100), Line(" onigiri ", 27, "onigiri"), Line("Ramune", 5, "onigiri"),
            Line("Dango", 17, "missing")), Author);

        var items = (await OnlyAsync(Author)).Items;

        Assert.Equal(new[] { new ScannedItem("Onigiri", "onigiri", 127), new ScannedItem("Ramune", null, 5), new ScannedItem("Dango", null, 17) },
            items.ToArray());
    }

    // ---- rights ----

    [Fact]
    public async Task AnArchivedOperation_IsReadOnly()
    {
        using (var db = _ctx.NewContext())
        {
            db.OperationEvidenceProtocols.Add(new OperationEvidenceProtocol { Id = "p", OperationId = "old", Number = 1, SecuredAt = T0, CreatedById = "author" });
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.CreateAsync("old", Trunk(), Author));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.UpdateAsync("p", Trunk(), Author));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.DeleteAsync("p", Boss));
        await Assert.ThrowsAsync<InvalidOperationException>(() => AddPhotoAsync("p"));
        var view = Assert.Single(await ReadAsync(Boss, "old"));
        Assert.False(view.MayEdit);
        Assert.False(view.MayDelete);
    }

    [Fact]
    public async Task PartnerSupervisionAndUncleared_MayNotWrite()
    {
        var id = await AddAsync(Op, Trunk(), Author);
        var photo = await AddPhotoAsync(id);
        foreach (var who in new[] { Partner, Supervision })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.CreateAsync(Op, Trunk(), who));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.UpdateAsync(id, Trunk(), who));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.DeleteAsync(id, who));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.RestoreAsync(id, who));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.RemovePhotoAsync(photo, who));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.MarkReadAsync([photo], who));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => _svc.AddPhotoAsync(id, new MemoryStream(), "a.png", "image/png", 1, who));
        }

        var closed = await AddAsync("eap", Trunk(), Boss);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.CreateAsync("eap", Trunk(), Author));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.UpdateAsync(closed, Trunk(), Author));
    }

    [Fact]
    public async Task Everyone_MayEdit_ButOnlyCreatorAndLeadershipDelete()
    {
        var first = await AddAsync(Op, Trunk(), Author);
        var second = await AddAsync(Op, Trunk(), Author);

        var forOther = (await ReadAsync(Other))[0];
        Assert.True(forOther.MayEdit);
        Assert.False(forOther.MayDelete);
        await _svc.UpdateAsync(first, Trunk(Line("Onigiri", 1)), Other);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.DeleteAsync(first, Other));

        Assert.True((await ReadAsync(Author))[0].MayDelete);
        await _svc.DeleteAsync(first, Author);
        await _svc.DeleteAsync(second, Boss);
        Assert.Empty(await ReadAsync(Boss));
    }

    // ---- trash ----

    [Fact]
    public async Task Restoring_BringsItemsAndPicturesBack()
    {
        var id = await AddAsync(Op, Trunk(), Author);
        var photo = await AddPhotoAsync(id);
        await _svc.DeleteAsync(id, Author);

        await using (var db = _ctx.NewContext())
        {
            Assert.False(db.OperationEvidenceLines.IgnoreQueryFilters().Single().IsDeleted);
            Assert.False(db.OperationEvidencePhotos.IgnoreQueryFilters().Single().IsDeleted);
        }
        Assert.Null(await _svc.GetPhotoAsync(photo, Boss));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.RestoreAsync(id, Author));

        await _svc.RestoreAsync(id, Boss);

        var view = await OnlyAsync(Author);
        Assert.Equal(1, view.Number);
        Assert.Single(view.Items);
        Assert.Equal($"/dateien/operationen/beweis/{photo}", Assert.Single(view.Photos).Url);
    }

    [Fact]
    public async Task TheTrash_FollowsTheOperation_AndNamesNoPerson()
    {
        var input = Trunk();
        input.PersonId = "closed";
        var open = await AddAsync(Op, input, Boss);
        var closed = await AddAsync("eap", Trunk(), Boss);
        await _svc.DeleteAsync(open, Boss);
        await _svc.DeleteAsync(closed, Boss);

        Assert.Equal(2, (await _svc.GetTrashAsync(TestScopes.Leader)).Count);
        Assert.Empty(await _svc.GetTrashAsync(TestScopes.Partner(PartnerAgency.LSPD)));
        var item = TrashProjection.OperationEvidence(Assert.Single(await _svc.GetTrashAsync(TestScopes.Junior)));

        Assert.Equal("beweismittelprotokolle", item.Kind);
        Assert.Equal("FIB-OP-2026-0001", item.Reference);
        Assert.Equal("Beweismittelprotokoll #1", item.Title);
        Assert.Equal("Fahrzeug · TRNS PRT", item.Detail);
    }

    // ---- changing ----

    [Fact]
    public async Task AnUpdate_TouchesOnlyWhatDiffers()
    {
        var id = await AddAsync(Op, Trunk(Line("Mizuki Ramen", 160), Line("Onigiri", 127), Line("Dango", 17)), Author);
        Dictionary<string, string> before;
        await using (var db = _ctx.NewContext())
        {
            before = db.OperationEvidenceLines.ToDictionary(l => l.Name, l => l.Id);
        }

        await _svc.UpdateAsync(id, Trunk(Line("Onigiri", 120), Line("Dango", 17), Line("Ramune", 125)), Author);

        Assert.Equal(["Onigiri", "Dango", "Ramune"], (await OnlyAsync(Author)).Items.Select(i => i.Name));
        await using var read = _ctx.NewContext();
        Assert.Equal(before["Onigiri"], read.OperationEvidenceLines.Single(l => l.Name == "Onigiri").Id);
        var log = read.AuditLogs.Where(a => a.EntityType == nameof(OperationEvidenceLine) && a.Action != AuditAction.Created).ToList();
        Assert.Equal(before["Onigiri"], Assert.Single(log, a => a.Action == AuditAction.Modified).EntityId);
        Assert.Equal(before["Mizuki Ramen"], Assert.Single(log, a => a.Action == AuditAction.Deleted).EntityId);
        Assert.Equal(2, log.Count);
        Assert.False(read.AuditLogs.Any(a => a.EntityType == nameof(OperationEvidenceProtocol) && a.Action == AuditAction.Modified));
    }

    [Fact]
    public async Task AStoredProtocol_LocksItemsAndMoney_NotTheNote()
    {
        var id = await AddAsync(Op, Trunk(Line("Onigiri", 127, "onigiri")), Author);
        var entryId = StoreEntry(id);
        await using (var db = _ctx.NewContext())
        {
            // renamed since
            db.EvidenceItems.Single().Name = "Reisball";
            db.SaveChanges();
        }

        var money = Trunk();
        money.BlackMoney = 1;
        foreach (var changed in new[] { Trunk(Line("Onigiri", 126)), Trunk(Line("Onigiri", 127), Line("Dango", 1)), money })
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.UpdateAsync(id, changed, Author));
            Assert.Equal("Items und Geld sind nach dem Einlagern gesperrt.", error.Message);
        }
        var note = Trunk(Line("Onigiri", 127, "onigiri"));
        note.Notes = "Im Beisein von John";
        await _svc.UpdateAsync(id, note, Author);

        var view = await OnlyAsync(Author);
        Assert.Equal("Im Beisein von John", view.Notes);
        Assert.Equal(new ScannedItem("Onigiri", "onigiri", 127), Assert.Single(view.Items));

        await using (var db = _ctx.NewContext())
        {
            db.EvidenceEntries.Single(e => e.Id == entryId).IsDeleted = true;
            db.SaveChanges();
        }
        await _svc.UpdateAsync(id, Trunk(Line("Onigiri", 1)), Author);
        Assert.Equal(1, Assert.Single((await OnlyAsync(Author)).Items).Quantity);
    }

    [Fact]
    public async Task AHiddenPerson_SurvivesAnEditOfSomeoneElse()
    {
        var input = Trunk();
        input.Origin = EvidenceOrigin.Person;
        input.PersonId = "closed";
        var id = await AddAsync(Op, input, Boss);

        // form comes empty
        var edit = Trunk();
        edit.Origin = EvidenceOrigin.Person;
        edit.Notes = "ergänzt";
        await _svc.UpdateAsync(id, edit, Author);
        edit.PersonName = "Jemand";
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.UpdateAsync(id, edit, Author));

        await using (var db = _ctx.NewContext())
        {
            var stored = db.OperationEvidenceProtocols.Single();
            Assert.Equal("closed", stored.PersonId);
            Assert.Null(stored.PersonName);
            Assert.Equal("ergänzt", stored.Notes);
        }

        // may open it
        await _svc.UpdateAsync(id, edit, Boss);
        Assert.Equal("Jemand", (await OnlyAsync(Author)).PersonDisplay);
    }

    [Fact]
    public async Task AHiddenPerson_CannotBeReplaced_AndTheRefusalChangesNothing()
    {
        var input = Trunk();
        input.PersonId = "closed";
        input.Notes = "vorher";
        var id = await AddAsync(Op, input, Boss);

        var edit = Trunk(Line("Dango", 1));
        edit.PersonId = "open";
        edit.Notes = "nachher";
        edit.Cash = 5;
        var byFile = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.UpdateAsync(id, edit, Author));
        edit.PersonId = null;
        edit.PersonName = "Jemand";
        var byName = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.UpdateAsync(id, edit, Author));

        Assert.StartsWith("Der Halter ist für dich nicht einsehbar", byFile.Message);
        Assert.Equal(byFile.Message, byName.Message);
        var untouched = await OnlyAsync(Boss);
        Assert.Equal("closed", untouched.PersonId);
        Assert.Equal("vorher", untouched.Notes);
        Assert.Equal(0, untouched.Cash);
        Assert.Equal(new ScannedItem("Onigiri", null, 127), Assert.Single(untouched.Items));

        edit.PersonName = null;
        await _svc.UpdateAsync(id, edit, Author);
        var saved = await OnlyAsync(Boss);
        Assert.Equal("closed", saved.PersonId);
        Assert.Equal("nachher", saved.Notes);
        Assert.Equal(new ScannedItem("Dango", null, 1), Assert.Single(saved.Items));

        edit.PersonId = "open";
        await _svc.UpdateAsync(id, edit, Boss);
        Assert.Equal("open", (await OnlyAsync(Author)).PersonId);
    }

    [Fact]
    public async Task ARenamedCatalogItem_KeepsItsStoredLine_ButTakesNoNewOne()
    {
        var id = await AddAsync(Op, Trunk(Line("Onigiri", 127, "onigiri")), Author);
        await using (var db = _ctx.NewContext())
        {
            db.EvidenceItems.Single().Name = "Reisball";
            db.SaveChanges();
        }

        await _svc.UpdateAsync(id, Trunk(Line("Onigiri", 100, "onigiri"), Line("Dango", 1, "onigiri")), Author);
        Assert.Equal(new[] { new ScannedItem("Onigiri", "onigiri", 100), new ScannedItem("Dango", null, 1) },
            (await OnlyAsync(Author)).Items.ToArray());

        // same catalog item
        await _svc.UpdateAsync(id, Trunk(Line("Onigiri", 100, "onigiri"), Line("Reisball", 5, "onigiri")), Author);
        Assert.Equal(new ScannedItem("Onigiri", "onigiri", 105), Assert.Single((await OnlyAsync(Author)).Items));

        // no stored line
        await AddAsync(Op, Trunk(Line("Onigiri", 1, "onigiri")), Author);
        Assert.Null(Assert.Single((await ReadAsync(Author))[1].Items).ItemId);
    }

    [Fact]
    public async Task AnAgentWhoLeft_MayStayAsSecuredBy()
    {
        var input = Trunk();
        input.SecuredById = "other";
        var id = await AddAsync(Op, input, Author);
        await using (var db = _ctx.NewContext())
        {
            db.Users.Single(u => u.Id == "other").Status = AgentStatus.Terminated;
            db.SaveChanges();
        }

        input.Notes = "neu";
        await _svc.UpdateAsync(id, input, Author);

        var view = await OnlyAsync(Author);
        Assert.Equal("other", view.SecuredById);
        Assert.Equal("Codename-other", view.SecuredBy);
    }

    [Fact]
    public async Task TheLock_SendsAnUpdate_WithoutATrace()
    {
        var id = await AddAsync(Op, Trunk(), Author);
        var commands = new CountingCommandInterceptor();
        await using (var db = new AppDbContext(ContextOptions(commands)))
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await OperationEvidenceRules.LockAsync(db, id, CancellationToken.None);
            await tx.CommitAsync();
        }

        Assert.StartsWith("UPDATE", Assert.Single(commands.Commands));
        await using var read = _ctx.NewContext();
        Assert.Null(read.OperationEvidenceProtocols.Single().ModifiedAt);
        Assert.Single(read.AuditLogs.Where(a => a.EntityType == nameof(OperationEvidenceProtocol)));
    }

    [Fact]
    public async Task FollowersOfTheOperation_HearOfItemsAndPictures()
    {
        var listener = new Listener();
        var svc = Build(listener);
        var id = (await svc.CreateAsync(Op, Trunk(), Author)).Id;
        await svc.UpdateAsync(id, Trunk(Line("Dango", 1)), Author);
        await svc.RemovePhotoAsync(await AddPhotoAsync(id, svc), Author);

        Assert.Equal(5, listener.Heard.Count);
        Assert.All(listener.Heard, h => Assert.Equal((nameof(Operation), Op), Assert.Single(h.Records)));
    }

    // ---- pictures ----

    [Fact]
    public async Task TheDialogForm_SavesEditsAndDrops_ThroughTheRealService()
    {
        var form = EvidenceProtocolForm.New(Op, "author", T0.ToLocalTime());
        form.AddPicture("trunk.png", "image/png", [1, 2, 3], null);
        form.Apply([new ScannedInventory("Kofferraum (TRNS PRT)", "TRNS PRT", [new ScannedItem("Onigiri", "onigiri", 127)],
            null, null, 0, 900, 0, 0, [])], false, [form.Pictures[0].Key]);
        Assert.Empty((await form.SaveAsync(_svc, Author))!);

        var stored = await OnlyAsync(Author);
        Assert.Equal(("TRNS PRT", 900L, "Codename-author", T0), (stored.LicensePlate, stored.Cash, stored.SecuredBy, stored.SecuredAt));
        Assert.True(Assert.Single(stored.Photos).WasRead);

        var edit = EvidenceProtocolForm.From(Op, stored);
        Assert.False(edit.HasChanges);
        edit.RemovePicture(edit.Pictures[0]);
        edit.Notes = "geprüft";
        Assert.Empty((await edit.SaveAsync(_svc, Other))!);

        var after = await OnlyAsync(Author);
        Assert.Equal((stored.Id, "geprüft"), (after.Id, after.Notes));
        Assert.Empty(after.Photos);
        Assert.Equal(new ScannedItem("Onigiri", "onigiri", 127), Assert.Single(after.Items));
    }

    public static TheoryData<Action<EvidenceProtocolInput>> Edits() => new()
    {
        i => i.Lines[0].Quantity = 100,
        i => i.Lines.Add(Line("Dango", 1)),
        i => i.Notes = "ergänzt",
        i => i.Cash = 5,
        i => i.VehicleName = "Bison",
        i => i.PersonName = "Unbekannter",
        i => i.PersonId = "open",
        i => i.SecuredAt = T0.AddMinutes(1),
        i => i.SecuredById = "other",
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public async Task AnOutdatedEdit_IsRefused_AndChangesNothing(Action<EvidenceProtocolInput> other)
    {
        var id = await AddAsync(Op, Trunk(), Author);
        var seen = await OnlyAsync(Author);
        var faster = Trunk();
        other(faster);
        faster.Version = seen.Version;
        await _svc.UpdateAsync(id, faster, Other);
        var stored = await OnlyAsync(Author);

        var mine = Trunk(Line("Ramune", 1));
        mine.Version = seen.Version;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.UpdateAsync(id, mine, Author));

        Assert.Equal("Das Protokoll wurde inzwischen geändert. Bitte neu laden.", error.Message);
        Assert.Equal(stored.Version, (await OnlyAsync(Author)).Version);

        // null skips it
        mine.Version = null;
        var version = await _svc.UpdateAsync(id, mine, Author);
        Assert.Equal(version, (await OnlyAsync(Author)).Version);
    }

    [Fact]
    public async Task PicturesAlone_AreNoConflict()
    {
        var created = await _svc.CreateAsync(Op, Trunk(), Author);
        var seen = await OnlyAsync(Author);
        Assert.Equal(created.Version, seen.Version);
        var photo = await AddPhotoAsync(created.Id);
        await _svc.MarkReadAsync([photo], Author);
        await AddPhotoAsync(created.Id);
        await _svc.RemovePhotoAsync(photo, Author);

        var edit = Trunk();
        edit.Notes = "ergänzt";
        edit.Version = seen.Version;
        await _svc.UpdateAsync(created.Id, edit, Other);

        Assert.Equal("ergänzt", (await OnlyAsync(Author)).Notes);
    }

    [Fact]
    public async Task TheVersion_TellsNothingAboutAHiddenPerson()
    {
        var input = Trunk();
        input.PersonId = "closed";
        var id = await AddAsync(Op, input, Boss);
        var before = (await OnlyAsync(Author)).Version;
        using (var db = _ctx.NewContext())
        {
            db.People.Add(Seed.Person("closed2", "Jim Poe", p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.SaveChanges();
        }
        Assert.NotEqual(before, (await OnlyAsync(Boss)).Version);

        input.PersonId = "closed2";
        await _svc.UpdateAsync(id, input, Boss);

        Assert.Equal(before, (await OnlyAsync(Author)).Version);
    }

    [Fact]
    public async Task ARetryAfterAFailedUpload_IsNoConflict()
    {
        var form = EvidenceProtocolForm.New(Op, "author", T0.ToLocalTime());
        form.LicensePlate = "TRNS PRT";
        form.Lines.Add(Line("Onigiri", 127));
        form.AddPicture("notiz.txt", "text/plain", [1, 2, 3], null);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            form.Notes = $"Versuch {attempt}";
            Assert.Single((await form.SaveAsync(_svc, Author))!);
        }

        Assert.Equal("Versuch 2", (await OnlyAsync(Author)).Notes);
    }

    [Fact]
    public async Task TheDialogForm_KeepsAPersonTheEditorMayNotSee()
    {
        var input = Trunk();
        input.PersonId = "closed";
        await AddAsync(Op, input, Boss);

        var form = EvidenceProtocolForm.From(Op, await OnlyAsync(Author));
        form.Notes = "ergänzt";
        Assert.Empty((await form.SaveAsync(_svc, Author))!);

        var seen = await OnlyAsync(Boss);
        Assert.Equal(("closed", "ergänzt"), (seen.PersonId, seen.Notes));
    }

    [Fact]
    public async Task TheEleventhPicture_IsRefused()
    {
        var id = await AddAsync(Op, Trunk(), Author);
        var last = string.Empty;
        for (var i = 0; i < IOperationEvidenceService.MaxPhotos; i++)
        {
            last = await AddPhotoAsync(id);
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => AddPhotoAsync(id));
        Assert.Contains("höchstens 10 Bilder", error.Message, StringComparison.Ordinal);
        Assert.Equal(10, FileCount());

        await _svc.RemovePhotoAsync(last, Author);
        await AddPhotoAsync(id);
        Assert.Equal(10, (await OnlyAsync(Author)).Photos.Count);
    }

    [Fact]
    public async Task OnlyImagesWithinTheLimit_AreTaken()
    {
        var id = await AddAsync(Op, Trunk(), Author);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _svc.AddPhotoAsync(id, new MemoryStream([1]), "a.pdf", "application/pdf", 1, Author));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _svc.AddPhotoAsync(id, new MemoryStream([1]), "a.png", "image/png", _store.MaxBytes + 1, Author));
        Assert.Equal(0, FileCount());
    }

    [Fact]
    public async Task AFailedInsert_LeavesNoFile()
    {
        var id = await AddAsync(Op, Trunk(), Author);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddPhotoAsync(id, Build(new FailingSave())));
        Assert.Equal(0, FileCount());

        var photo = await _svc.GetPhotoAsync(await AddPhotoAsync(id), Author);
        Assert.Equal(1, FileCount());
        Assert.Equal("trunk.png", photo!.OriginalName);
    }

    private int FileCount()
    {
        var folder = Path.Combine(_root, "App_Data", "uploads", "beweisprotokolle");
        return Directory.Exists(folder) ? Directory.GetFiles(folder).Length : 0;
    }

    [Fact]
    public async Task ReadPictures_AreMarked_OnlyWhereTheAgentMayEdit()
    {
        var open = await AddPhotoAsync(await AddAsync(Op, Trunk(), Author));
        var closed = await _svc.AddPhotoAsync(await AddAsync("eap", Trunk(), Boss), new MemoryStream([1]), "a.png", "image/png", 1, Boss);
        Assert.False(Assert.Single((await OnlyAsync(Author)).Photos).WasRead);

        await _svc.MarkReadAsync([open, closed, "missing"], Author);

        Assert.True(Assert.Single((await OnlyAsync(Author)).Photos).WasRead);
        Assert.False(Assert.Single(Assert.Single(await ReadAsync(Boss, "eap")).Photos).WasRead);
    }

    // ---- plates ----

    [Fact]
    public async Task APlate_FindsVisibleHoldersByExactMatch()
    {
        await using (var db = _ctx.NewContext())
        {
            db.People.Add(Seed.Person("near", "Fast Richtig"));
            db.PersonVehicles.AddRange(
                new PersonVehicle { PersonId = "open", Designation = "Sultan", LicensePlate = "TRNS PRT" },
                new PersonVehicle { PersonId = "open", Designation = "Kuruma", LicensePlate = "trnsprt" },
                new PersonVehicle { PersonId = "closed", Designation = "Sultan", LicensePlate = "TRNS-PRT" },
                new PersonVehicle { PersonId = "near", Designation = "Sultan", LicensePlate = "TRNS PRT 2" },
                new PersonVehicle { PersonId = "near", Designation = "Kuruma" });
            await db.SaveChangesAsync();
        }

        Assert.Equal(new PlateHolder("open", "John Doe", "FIB-P-2025-0123"), Assert.Single(await _svc.FindHoldersAsync("trns-prt", Author)));
        Assert.Equal(2, (await _svc.FindHoldersAsync(" TRNSPRT ", Boss)).Count);
        Assert.Empty(await _svc.FindHoldersAsync("TRNS", Author));
        Assert.Empty(await _svc.FindHoldersAsync("%", Author));
        Assert.Empty(await _svc.FindHoldersAsync(" - ", Author));
        Assert.Empty(await _svc.FindHoldersAsync("TRNS PRT", Partner));
    }

    [Fact]
    public async Task APlate_FindsAtMostFiveHolders()
    {
        await using (var db = _ctx.NewContext())
        {
            for (var i = 0; i < 6; i++)
            {
                db.People.Add(Seed.Person("h" + i, "Halter " + i));
                db.PersonVehicles.Add(new PersonVehicle { PersonId = "h" + i, Designation = "Sultan", LicensePlate = "A_1%" });
            }
            await db.SaveChangesAsync();
        }

        Assert.Equal(["h0", "h1", "h2", "h3", "h4"], (await _svc.FindHoldersAsync("a_1%", Author)).Select(h => h.PersonId));
    }

    // ---- change log ----

    [Fact]
    public async Task TheOperationsHistory_ListsProtocolRows_NeverForPartners()
    {
        var id = await AddAsync(Op, Trunk(), Author);
        await AddPhotoAsync(id);
        await _svc.DeleteAsync(id, Author);
        await using (var db = _ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Operation), EntityId = Op, Agency = PartnerAgency.LSPD, IncludesChildren = true });
            await db.SaveChangesAsync();
            Assert.True(await Visibility.IsRecordVisibleAsync(db, nameof(Operation), Op, ViewerScope.From(Partner)));
        }
        var operations = new OperationService(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IProfileSuggestionService>(),
            Substitute.For<INotificationService>(), Substitute.For<IRecencyService>(), new MemoryCache(new MemoryCacheOptions()),
            new SapGrantService(_ctx.Factory));

        var types = (await operations.GetHistoryAsync(Op, ViewerScope.From(Author))).Select(a => (a.EntityType, a.Action)).ToList();

        Assert.Equal(4, types.Count);
        Assert.Contains((nameof(OperationEvidenceProtocol), AuditAction.Created), types);
        Assert.Contains((nameof(OperationEvidenceProtocol), AuditAction.Deleted), types);
        Assert.Contains((nameof(OperationEvidenceLine), AuditAction.Created), types);
        Assert.Contains((nameof(OperationEvidencePhoto), AuditAction.Created), types);
        Assert.Empty(await operations.GetHistoryAsync(Op, ViewerScope.From(Partner)));
    }
}
