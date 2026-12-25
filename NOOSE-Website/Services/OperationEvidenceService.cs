using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IOperationEvidenceService" />
public class OperationEvidenceService(IDbContextFactory<AppDbContext> dbFactory,
    IOperationEvidencePhotoStorageService photoStorage) : IOperationEvidenceService
{
    private const int MaxPlate = 32;
    private const int MaxVehicle = 200;
    private const int MaxPerson = 200;
    private const int MaxNotes = 2000;
    private const int MaxFileName = 255;

    /// <summary>Longest plate a person file holds.</summary>
    private const int MaxStoredPlate = 40;
    private const int MaxHolders = 5;

    private const int NumberAttempts = 4;

    internal const string Archived = "Die Operation ist archiviert und nur lesbar.";

    /// <summary>What decides over reading and writing an operation.</summary>
    internal sealed record Gate(DocumentClassification Level, bool IsArchived);

    /// <summary>A vehicle's plate with the person it belongs to.</summary>
    internal sealed record HolderRow(string PersonId, string Name, string CaseNumber, string? LicensePlate);

    // ---- reading ----

    public async Task<List<EvidenceProtocolView>> GetAsync(string operationId, ViewerScope viewer, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        if (viewer.IsPartner)
        {
            return [];
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await GateAsync(db, operationId, viewer, cancellationToken) is not { } gate)
        {
            return [];
        }
        var protocols = await db.OperationEvidenceProtocols.AsNoTracking()
            .Where(p => p.OperationId == operationId)
            .OrderBy(p => p.Number)
            .ToListAsync(cancellationToken);
        if (protocols.Count == 0)
        {
            return [];
        }

        var items = (await db.OperationEvidenceLines.AsNoTracking()
                .Where(l => l.Protocol!.OperationId == operationId)
                .OrderBy(l => l.Sort).ThenBy(l => l.CreatedAt)
                .Select(l => new { l.ProtocolId, l.Name, l.ItemId, l.Quantity })
                .ToListAsync(cancellationToken))
            .ToLookup(l => l.ProtocolId, l => new ScannedItem(l.Name, l.ItemId, l.Quantity));
        var photos = (await db.OperationEvidencePhotos.AsNoTracking()
                .Where(f => f.Protocol!.OperationId == operationId)
                .OrderBy(f => f.CreatedAt)
                .Select(f => new { f.ProtocolId, f.Id, f.OriginalName, f.ReadAt })
                .ToListAsync(cancellationToken))
            .ToLookup(f => f.ProtocolId, f => new EvidenceProtocolPhotoView(f.Id, f.OriginalName, f.ReadAt is not null));
        var ids = protocols.Select(p => p.Id).ToList();
        var entries = (await db.EvidenceEntries.AsNoTracking()
                .Where(e => e.ProtocolId != null && ids.Contains(e.ProtocolId))
                .Select(e => new { ProtocolId = e.ProtocolId!, e.Id, e.CaseNumber })
                .ToListAsync(cancellationToken))
            .ToLookup(e => e.ProtocolId);

        var refs = protocols.Where(p => p.PersonId is not null).Select(p => (nameof(Person), p.PersonId!)).Distinct().ToList();
        var people = await RecordsReference.ResolveAsync(db, refs, cancellationToken, viewer.MayAllTaskforces, viewer.MeId, viewer);
        var hidden = await RecordVisibility.HiddenRefsAsync(db, refs.Where(r => !people.ContainsKey(r)).ToList(), viewer, cancellationToken);

        var mayEdit = actor.MayWrite() && actor.IsInternalAgent() && !gate.IsArchived;
        return protocols.Select(p =>
        {
            var personHidden = p.PersonId is { } id && hidden.Contains((nameof(Person), id));
            var person = p.PersonId is { } known ? people.GetValueOrDefault((nameof(Person), known)) : default;
            var display = personHidden ? OperationEvidenceRules.HiddenPerson
                : p.PersonId is null ? p.PersonName
                : string.IsNullOrWhiteSpace(person.Display) ? "(unbekannt)" : person.Display;
            var entry = entries[p.Id].FirstOrDefault();
            var lines = items[p.Id].ToList();
            return new EvidenceProtocolView(p.Id, p.Number, p.Origin, p.LicensePlate, p.VehicleName,
                personHidden ? null : p.PersonId, display, personHidden ? null : person.Href, personHidden,
                p.SecuredAt, p.SecuredByName, p.Notes, p.Cash, p.BlackMoney, lines, photos[p.Id].ToList(),
                entry?.Id, entry?.CaseNumber, mayEdit, mayEdit && IsCreatorOrLeadership(p, actor), p.SecuredById,
                OperationEvidenceRules.Version(p, personHidden, lines));
        }).ToList();
    }

    /// <summary>Version of the stored protocol as <see cref="GetAsync"/> would give it to this viewer.</summary>
    private static async Task<string> VersionAsync(AppDbContext db, string id, ViewerScope viewer, CancellationToken cancellationToken)
    {
        var protocol = await db.OperationEvidenceProtocols.AsNoTracking().FirstAsync(p => p.Id == id, cancellationToken);
        var items = await db.OperationEvidenceLines.AsNoTracking()
            .Where(l => l.ProtocolId == id)
            .OrderBy(l => l.Sort).ThenBy(l => l.CreatedAt)
            .Select(l => new ScannedItem(l.Name, l.ItemId, l.Quantity, null))
            .ToListAsync(cancellationToken);
        var hidden = protocol.PersonId is { } personId
            && (await RecordVisibility.HiddenRefsAsync(db, [(nameof(Person), personId)], viewer, cancellationToken)).Count > 0;
        return OperationEvidenceRules.Version(protocol, hidden, items);
    }

    public async Task<OperationEvidencePhoto?> GetPhotoAsync(string photoId, ClaimsPrincipal viewer, CancellationToken cancellationToken = default)
    {
        if (viewer.IsPartner())
        {
            return null;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.OperationEvidencePhotos.AsNoTracking()
            .Include(f => f.Protocol)
            .FirstOrDefaultAsync(f => f.Id == photoId && !f.Protocol!.IsDeleted, cancellationToken);
        return photo?.Protocol is { } protocol
            && await GateAsync(db, protocol.OperationId, ViewerScope.From(viewer), cancellationToken) is not null
                ? photo
                : null;
    }

    public async Task<List<PlateHolder>> FindHoldersAsync(string plate, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var key = InventoryScanRules.PlateKey(plate);
        if (key.Length is 0 or > MaxStoredPlate || !actor.IsInternalAgent())
        {
            return [];
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await HoldersQuery(db, key, ClearanceScope.From(actor)).ToListAsync(cancellationToken);
        return rows
            .Where(r => InventoryScanRules.PlateKey(r.LicensePlate) == key)
            .DistinctBy(r => r.PersonId)
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.CaseNumber, StringComparer.Ordinal)
            .Take(MaxHolders)
            .Select(r => new PlateHolder(r.PersonId, r.Name, r.CaseNumber))
            .ToList();
    }

    /// <summary>Vehicles of visible people whose plate may match; the exact comparison follows in memory.</summary>
    internal static IQueryable<HolderRow> HoldersQuery(AppDbContext db, string plateKey, ClearanceScope scope)
    {
        var pattern = OperationEvidenceRules.PlatePattern(plateKey);
        return db.PersonVehicles.AsNoTracking()
            .Where(v => v.LicensePlate != null && EF.Functions.Like(v.LicensePlate, pattern, ListSearch.Escape))
            .Join(db.People.OnlyVisible(db, scope), v => v.PersonId, p => p.Id,
                (v, p) => new HolderRow(p.Id, p.Name, p.CaseNumber, v.LicensePlate));
    }

    // ---- depositing ----

    public async Task<EvidenceEntryInput> GetDepositDraftAsync(string protocolId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireWriter(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var protocol = await OperationEvidenceRules.RequireStorableAsync(db, protocolId, actor, cancellationToken);
        var lines = await db.OperationEvidenceLines.AsNoTracking()
            .Where(l => l.ProtocolId == protocol.Id)
            .OrderBy(l => l.Sort).ThenBy(l => l.CreatedAt)
            .Select(l => new EvidenceLineInput { ItemId = l.ItemId, ItemName = l.Name, Quantity = l.Quantity })
            .ToListAsync(cancellationToken);
        if (lines.Count == 0)
        {
            throw new InvalidOperationException("In diesem Protokoll stehen keine Items. Geld wird nicht eingelagert.");
        }
        var operation = await db.Operations.AsNoTracking().Where(o => o.Id == protocol.OperationId)
            .Select(o => new { o.CaseNumber, o.SecrecyLevel }).FirstAsync(cancellationToken);

        var draft = new EvidenceEntryInput
        {
            Type = EvidenceEntryType.Deposit,
            OwnerType = EvidenceService.NooseOwner,
            HandlerAgentId = actor.GetAgentId() ?? string.Empty,
            Timestamp = DateTime.UtcNow,
            Notes = DepositNote(operation.CaseNumber, operation.SecrecyLevel, protocol),
            ProtocolId = protocol.Id,
            Source = new DepositSource(protocol.OperationId, operation.CaseNumber, protocol.Number,
                DocumentClassificationRules.IsRestricted(operation.SecrecyLevel)),
            Lines = lines,
        };
        if (protocol.PersonId is { } personId)
        {
            var viewer = ViewerScope.From(actor);
            var people = await RecordsReference.ResolveAsync(db, [(nameof(Person), personId)], cancellationToken,
                viewer.MayAllTaskforces, viewer.MeId, viewer);
            var display = people.GetValueOrDefault((nameof(Person), personId)).Display;
            draft.OwnerType = nameof(Person);
            draft.OwnerId = personId;
            draft.OwnerDisplay = string.IsNullOrWhiteSpace(display) ? "(unbekannt)" : display;
        }
        return draft;
    }

    /// <summary>Note for the evidence room; empty for a restricted operation.</summary>
    private static string? DepositNote(string caseNumber, DocumentClassification level, OperationEvidenceProtocol protocol)
    {
        if (DocumentClassificationRules.IsRestricted(level))
        {
            return null;
        }
        var note = $"Operation {caseNumber}, Beweismittelprotokoll #{protocol.Number}";
        return protocol.PersonId is null && protocol.PersonName.TrimToNull() is { } name
            ? $"{note} · Halter laut Protokoll: {name}"
            : note;
    }

    // ---- writing ----

    public async Task<SavedProtocol> CreateAsync(string operationId, EvidenceProtocolInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireWriter(actor);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await InsertAsync(operationId, input, actor, cancellationToken);
            }
            catch (DbUpdateException ex) when (IsNumberTaken(ex))
            {
                if (attempt == NumberAttempts)
                {
                    throw new InvalidOperationException("Die Nummer des Protokolls wurde gerade vergeben. Bitte noch einmal speichern.");
                }
            }
        }
    }

    private async Task<SavedProtocol> InsertAsync(string operationId, EvidenceProtocolInput input, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await RequireWritableAsync(db, operationId, actor, cancellationToken);

        var protocol = new OperationEvidenceProtocol { OperationId = operationId };
        var items = await CheckContentAsync(db, input, [], cancellationToken);
        await ApplyAsync(db, protocol, input, actor, cancellationToken);
        protocol.Cash = input.Cash;
        protocol.BlackMoney = input.BlackMoney;
        // trash counts too
        protocol.Number = (await db.OperationEvidenceProtocols.IgnoreQueryFilters()
            .Where(p => p.OperationId == operationId)
            .MaxAsync(p => (int?)p.Number, cancellationToken) ?? 0) + 1;

        db.OperationEvidenceProtocols.Add(protocol);
        SyncLines(db, protocol, items);
        await db.SaveChangesAsync(cancellationToken);
        var version = await VersionAsync(db, protocol.Id, ViewerScope.From(actor), cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new SavedProtocol(protocol.Id, version);
    }

    public async Task<string> UpdateAsync(string id, EvidenceProtocolInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireWriter(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await OperationEvidenceRules.LockAsync(db, id, cancellationToken);

        var protocol = await db.OperationEvidenceProtocols.Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
        await RequireWritableAsync(db, protocol.OperationId, actor, cancellationToken);
        var viewer = ViewerScope.From(actor);
        if (input.Version is { } seen && seen != await VersionAsync(db, id, viewer, cancellationToken))
        {
            throw new InvalidOperationException(OperationEvidenceRules.Changed);
        }

        var items = await CheckContentAsync(db, input, protocol.Lines, cancellationToken);
        if (await db.EvidenceEntries.AnyAsync(e => e.ProtocolId == id, cancellationToken))
        {
            if (input.Cash != protocol.Cash || input.BlackMoney != protocol.BlackMoney
                || !OperationEvidenceRules.SameItems(protocol.Lines, items))
            {
                throw new InvalidOperationException(OperationEvidenceRules.Locked);
            }
        }
        else
        {
            protocol.Cash = input.Cash;
            protocol.BlackMoney = input.BlackMoney;
            SyncLines(db, protocol, items);
        }
        await ApplyAsync(db, protocol, input, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var version = await VersionAsync(db, id, viewer, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return version;
    }

    public async Task DeleteAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireWriter(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // children stay untouched
        var protocol = await db.OperationEvidenceProtocols.FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
        await RequireWritableAsync(db, protocol.OperationId, actor, cancellationToken);
        if (!IsCreatorOrLeadership(protocol, actor))
        {
            throw new UnauthorizedAccessException("Nur der Ersteller oder die Führung kann ein Beweismittelprotokoll löschen.");
        }
        db.OperationEvidenceProtocols.Remove(protocol);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<OperationEvidenceProtocol>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default)
    {
        if (scope.IsPartner)
        {
            return [];
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // filter is off
        var operations = db.Operations.Where(o => !o.IsDeleted).OnlyVisible(db, scope).Select(o => o.Id);
        return await db.OperationEvidenceProtocols.AsNoTracking().IgnoreQueryFilters()
            .Include(p => p.Operation)
            .Where(p => p.IsDeleted && operations.Contains(p.OperationId))
            .OrderByDescending(p => p.DeletedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireWriter(actor);
        Permission.RequireLeadership(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var protocol = await db.OperationEvidenceProtocols.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw NotFound();
        await RequireVisibleAsync(db, protocol.OperationId, actor, cancellationToken);

        protocol.IsDeleted = false;
        protocol.DeletedAt = null;
        protocol.DeletedById = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    // ---- pictures ----

    public async Task<string> AddPhotoAsync(string protocolId, Stream content, string originalName, string contentType, long size,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireWriter(actor);
        if (!photoStorage.IsAllowedType(contentType))
        {
            throw new InvalidOperationException("Nur Bilder (JPG, PNG, WebP, GIF) lassen sich anhängen.");
        }
        if (size > photoStorage.MaxBytes)
        {
            throw new InvalidOperationException($"Das Bild ist zu groß (höchstens {photoStorage.MaxBytes / (1024 * 1024)} MB).");
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var protocol = await db.OperationEvidenceProtocols.FirstOrDefaultAsync(p => p.Id == protocolId, cancellationToken) ?? throw NotFound();
        await RequireWritableAsync(db, protocol.OperationId, actor, cancellationToken);

        var fileName = await photoStorage.SaveAsync(content, contentType, cancellationToken);
        var photo = new OperationEvidencePhoto
        {
            ProtocolId = protocolId,
            Protocol = protocol,
            FileNameSaved = fileName,
            OriginalName = FileName(originalName),
            ContentType = contentType,
            SizeBytes = size,
        };
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            await OperationEvidenceRules.LockAsync(db, protocolId, cancellationToken);
            if (await db.OperationEvidencePhotos.CountAsync(f => f.ProtocolId == protocolId, cancellationToken) >= IOperationEvidenceService.MaxPhotos)
            {
                throw new InvalidOperationException($"Ein Beweismittelprotokoll trägt höchstens {IOperationEvidenceService.MaxPhotos} Bilder.");
            }
            db.OperationEvidencePhotos.Add(photo);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            // no orphan files
            photoStorage.Delete(fileName);
            throw;
        }
        return photo.Id;
    }

    public async Task RemovePhotoAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireWriter(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.OperationEvidencePhotos.Include(f => f.Protocol)
            .FirstOrDefaultAsync(f => f.Id == photoId && !f.Protocol!.IsDeleted, cancellationToken);
        if (photo?.Protocol is not { } protocol)
        {
            throw new InvalidOperationException(OperationEvidenceRules.PictureGone);
        }
        await RequireWritableAsync(db, protocol.OperationId, actor, cancellationToken);
        db.OperationEvidencePhotos.Remove(photo);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkReadAsync(IReadOnlyCollection<string> photoIds, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireWriter(actor);
        if (photoIds.Count == 0)
        {
            return;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.OperationEvidencePhotos.AsNoTracking()
            .Where(f => photoIds.Contains(f.Id) && f.ReadAt == null)
            .Select(f => new { f.Id, f.Protocol!.OperationId })
            .ToListAsync(cancellationToken);
        var ids = new List<string>();
        foreach (var operation in rows.GroupBy(r => r.OperationId))
        {
            if (await GateAsync(db, operation.Key, ViewerScope.From(actor), cancellationToken) is { IsArchived: false })
            {
                ids.AddRange(operation.Select(r => r.Id));
            }
        }
        if (ids.Count == 0)
        {
            return;
        }
        // bookkeeping, no log
        var now = DateTime.UtcNow;
        await db.OperationEvidencePhotos.Where(f => ids.Contains(f.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.ReadAt, now), cancellationToken);
    }

    // ---- guards ----

    internal static void RequireWriter(ClaimsPrincipal actor)
    {
        Permission.RequireWriteAccess(actor);
        if (!actor.IsInternalAgent())
        {
            throw new UnauthorizedAccessException("Beweismittelprotokolle führen nur interne Agenten.");
        }
    }

    internal static async Task<Gate?> GateAsync(AppDbContext db, string operationId, ViewerScope viewer, CancellationToken cancellationToken)
        => await Visibility.IsRecordVisibleAsync(db, nameof(Operation), operationId, viewer, cancellationToken)
            ? await db.Operations.AsNoTracking().Where(o => o.Id == operationId)
                .Select(o => new Gate(o.SecrecyLevel, o.IsArchived)).FirstOrDefaultAsync(cancellationToken)
            : null;

    private static async Task<Gate> RequireVisibleAsync(AppDbContext db, string operationId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var gate = await GateAsync(db, operationId, ViewerScope.From(actor), cancellationToken)
            ?? throw new UnauthorizedAccessException("Diese Operation ist für dich nicht zugänglich.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Operation), operationId, gate.Level, cancellationToken);
        return gate;
    }

    private static async Task RequireWritableAsync(AppDbContext db, string operationId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if ((await RequireVisibleAsync(db, operationId, actor, cancellationToken)).IsArchived)
        {
            throw new InvalidOperationException(Archived);
        }
    }

    private static bool IsCreatorOrLeadership(OperationEvidenceProtocol protocol, ClaimsPrincipal actor)
        => actor.IsLeadership() || (actor.GetAgentId() is { } me && protocol.CreatedById == me);

    internal static InvalidOperationException NotFound() => new("Dieses Beweismittelprotokoll gibt es nicht mehr.");

    /// <summary>Someone else saved a protocol with the same number first.</summary>
    private static bool IsNumberTaken(DbUpdateException ex)
        => ex.InnerException?.Message is { } message
            && (message.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase)
                || message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase));

    // ---- content ----

    /// <summary>Checked items of the form; refuses bad money and a protocol without content.</summary>
    private static async Task<List<ScannedItem>> CheckContentAsync(AppDbContext db, EvidenceProtocolInput input,
        IReadOnlyCollection<OperationEvidenceLine> stored, CancellationToken cancellationToken)
    {
        if (input.Cash is < 0 or > OperationEvidenceRules.MaxMoney || input.BlackMoney is < 0 or > OperationEvidenceRules.MaxMoney)
        {
            throw new InvalidOperationException(
                $"Bargeld und Schwarzgeld müssen zwischen 0 $ und {Money.Format(OperationEvidenceRules.MaxMoney)} liegen.");
        }
        var itemIds = input.Lines.Select(l => l.ItemId.TrimToNull()).OfType<string>().Distinct().ToList();
        var catalog = itemIds.Count == 0
            ? new Dictionary<string, string>()
            : await db.EvidenceItems.AsNoTracking().Where(i => itemIds.Contains(i.Id))
                .Select(i => new { i.Id, i.Name }).ToDictionaryAsync(i => i.Id, i => i.Name, cancellationToken);
        var items = OperationEvidenceRules.AddUp(input.Lines, catalog, stored);
        if (items.Count == 0 && input.Cash == 0 && input.BlackMoney == 0)
        {
            throw new InvalidOperationException("Bitte mindestens ein Item oder einen Geldbetrag angeben.");
        }
        return items;
    }

    /// <summary>Everything but items and money.</summary>
    private static async Task ApplyAsync(AppDbContext db, OperationEvidenceProtocol protocol, EvidenceProtocolInput input,
        ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(input.Origin))
        {
            throw new InvalidOperationException("Unbekannte Herkunft.");
        }
        var isVehicle = input.Origin == EvidenceOrigin.Vehicle;
        var plate = isVehicle ? Checked(input.LicensePlate, MaxPlate, "Das Kennzeichen") : null;
        var vehicle = isVehicle ? Checked(input.VehicleName, MaxVehicle, "Die Bezeichnung des Fahrzeugs") : null;
        if (isVehicle && plate is null && vehicle is null)
        {
            throw new InvalidOperationException("Bitte ein Kennzeichen oder eine Bezeichnung des Fahrzeugs angeben.");
        }
        if (input.SecuredAt > DateTime.UtcNow.AddDays(1))
        {
            throw new InvalidOperationException("Der Zeitpunkt der Sicherung liegt in der Zukunft.");
        }

        protocol.Origin = input.Origin;
        protocol.LicensePlate = plate;
        protocol.VehicleName = vehicle;
        protocol.SecuredAt = input.SecuredAt;
        protocol.Notes = Checked(input.Notes, MaxNotes, "Die Notiz");
        await ApplyPersonAsync(db, protocol, input, actor, cancellationToken);
        await ApplySecuredByAsync(db, protocol, input.SecuredById.TrimToNull(), cancellationToken);
    }

    /// <summary>Links a visible person file or takes a free name; a person hidden from the actor always stays.</summary>
    private static async Task ApplyPersonAsync(AppDbContext db, OperationEvidenceProtocol protocol, EvidenceProtocolInput input,
        ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var personId = input.PersonId.TrimToNull();
        var name = Checked(input.PersonName, MaxPerson, "Der Name der Person");
        if (protocol.PersonId is { } stored && personId != stored
            && (await RecordVisibility.HiddenRefsAsync(db, [(nameof(Person), stored)], ViewerScope.From(actor), cancellationToken)).Count > 0)
        {
            if (personId is not null || name is not null)
            {
                throw new InvalidOperationException(
                    "Der Halter ist für dich nicht einsehbar und lässt sich nur von jemandem mit Zugriff ändern.");
            }
            personId = stored;
        }
        if (personId is not null && personId != protocol.PersonId
            && !await RecordVisibility.IsVisibleAsync(db, nameof(Person), personId, ClearanceScope.From(actor), cancellationToken))
        {
            throw new InvalidOperationException("Die Personenakte wurde nicht gefunden.");
        }
        if (input.Origin == EvidenceOrigin.Person && personId is null && name is null)
        {
            throw new InvalidOperationException("Bitte eine Personenakte oder einen Namen angeben.");
        }
        protocol.PersonId = personId;
        protocol.PersonName = personId is null ? name : null;
    }

    private static async Task ApplySecuredByAsync(AppDbContext db, OperationEvidenceProtocol protocol, string? agentId, CancellationToken cancellationToken)
    {
        // stored may stay
        if (agentId == protocol.SecuredById)
        {
            return;
        }
        protocol.SecuredByName = agentId is null
            ? null
            : await db.Users.OnlySelectable().Where(u => u.Id == agentId).Select(u => u.Codename).FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("Der gewählte Agent wurde nicht gefunden oder ist nicht auswählbar.");
        protocol.SecuredById = agentId;
    }

    /// <summary>Changes only what differs, so the change log stays short.</summary>
    private static void SyncLines(AppDbContext db, OperationEvidenceProtocol protocol, IReadOnlyList<ScannedItem> items)
    {
        var stored = protocol.Lines.OrderBy(l => l.Sort).ToList();
        var last = -1;
        foreach (var item in items)
        {
            var line = stored.Find(l => OperationEvidenceRules.SameName(l.Name, item.Name))
                ?? stored.Find(l => item.ItemId is not null && l.ItemId == item.ItemId);
            if (line is null)
            {
                line = new OperationEvidenceLine { ProtocolId = protocol.Id, Protocol = protocol };
                db.OperationEvidenceLines.Add(line);
            }
            else
            {
                stored.Remove(line);
            }
            line.Name = item.Name;
            line.ItemId = item.ItemId;
            line.Quantity = item.Quantity;
            line.Sort = Math.Max(line.Sort, last + 1);
            last = line.Sort;
        }
        db.OperationEvidenceLines.RemoveRange(stored);
    }

    private static string? Checked(string? value, int max, string what)
        => value.TrimToNull() is not { } text ? null
            : text.Length <= max ? text
            : throw new InvalidOperationException($"{what} darf höchstens {max} Zeichen lang sein.");

    private static string FileName(string originalName)
    {
        var name = Path.GetFileName(originalName).TrimToNull() ?? "Bild";
        return name.Length > MaxFileName ? name[..MaxFileName] : name;
    }
}
