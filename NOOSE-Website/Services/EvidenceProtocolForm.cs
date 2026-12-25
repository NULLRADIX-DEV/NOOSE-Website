using System.Security.Claims;
using System.Text.Json;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Services;

/// <summary>State of the protocol dialog: fields, pictures and what of it is saved.</summary>
public sealed class EvidenceProtocolForm
{
    private readonly string _operationId;
    private readonly List<Picture> _removed = [];
    private bool _originChosen;
    private bool _saving;
    private string _saved = string.Empty;

    private EvidenceProtocolForm(string operationId) => _operationId = operationId;

    /// <summary>A picture held in memory until it is uploaded, then known by its id.</summary>
    public sealed class Picture
    {
        internal Picture(string name, string contentType, byte[] bytes, string? preview)
        {
            Name = name;
            ContentType = contentType;
            Bytes = bytes;
            Preview = preview;
        }

        internal Picture(EvidenceProtocolPhotoView stored)
        {
            Name = stored.OriginalName;
            PhotoId = stored.Id;
            WasRead = stored.WasRead;
        }

        /// <summary>Stays the same through the upload.</summary>
        public string Key { get; } = Guid.NewGuid().ToString("N");
        public string Name { get; }
        public string ContentType { get; } = string.Empty;

        /// <summary>Content while it waits; dropped after the upload.</summary>
        public byte[]? Bytes { get; internal set; }
        public string? PhotoId { get; internal set; }

        /// <summary>Read by someone earlier, or taken over in this dialog.</summary>
        public bool WasRead { get; internal set; }

        /// <summary>Taken over here, but not marked on the server yet.</summary>
        internal bool ToMark { get; set; }

        private string? Preview { get; }

        public string? FullUrl => PhotoId is { } id ? EvidenceProtocolPhotoView.UrlOf(id) : null;
        public string? PreviewUrl => Preview ?? (FullUrl is { } url ? ImageVariants.Url(url, ImageVariants.Medium) : null);
    }

    /// <summary>A picture the save could not upload or remove, with an unexpected error for the log.</summary>
    public sealed record Failure(string Text, Exception? Unexpected);

    /// <summary>Id of the stored protocol; null until the first save.</summary>
    public string? Id { get; private set; }
    public int? Number { get; private init; }
    public string? EntryId { get; private init; }
    public string? EntryCaseNumber { get; private init; }

    /// <summary>Items and money are fixed while the protocol is in the evidence room.</summary>
    public bool Locked => EntryId is not null;

    /// <summary>A person is linked that this agent may not see; it stays untouched.</summary>
    public bool PersonHidden { get; private init; }

    public EvidenceOrigin Origin { get; private set; } = EvidenceOrigin.Vehicle;
    public string? LicensePlate { get; set; }
    public string? VehicleName { get; set; }

    /// <summary>A typed name is used instead of a person file.</summary>
    public bool FreeName { get; set; }
    public PlateHolder? Person { get; set; }
    public string? PersonName { get; set; }

    /// <summary>Local day and time of the seizure.</summary>
    public DateTime? Date { get; set; }
    public TimeSpan? Time { get; set; }
    public string? SecuredById { get; set; }

    /// <summary>Name for a stored agent who can no longer be picked.</summary>
    public string? SecuredByName { get; private init; }
    public string? Notes { get; set; }
    public long Cash { get; set; }
    public long BlackMoney { get; set; }
    public List<EvidenceLineInput> Lines { get; private set; } = [];
    public List<Picture> Pictures { get; } = [];

    /// <summary>An empty protocol, secured now by the given agent.</summary>
    public static EvidenceProtocolForm New(string operationId, string? agentId, DateTime localNow)
        => new EvidenceProtocolForm(operationId)
        {
            Date = localNow.Date,
            Time = new TimeSpan(localNow.Hour, localNow.Minute, 0),
            SecuredById = agentId,
        }.Settled();

    /// <summary>A stored protocol, ready to edit.</summary>
    public static EvidenceProtocolForm From(string operationId, EvidenceProtocolView stored)
    {
        var local = stored.SecuredAt.ToLocalTime();
        var form = new EvidenceProtocolForm(operationId)
        {
            Id = stored.Id,
            Number = stored.Number,
            EntryId = stored.EntryId,
            EntryCaseNumber = stored.EntryCaseNumber,
            PersonHidden = stored.PersonHidden,
            Origin = stored.Origin,
            LicensePlate = stored.LicensePlate,
            VehicleName = stored.VehicleName,
            Person = stored.PersonId is { } id ? new PlateHolder(id, stored.PersonDisplay ?? string.Empty, string.Empty) : null,
            FreeName = stored is { PersonHidden: false, PersonId: null, PersonDisplay: not null },
            PersonName = stored is { PersonHidden: false, PersonId: null } ? stored.PersonDisplay : null,
            Date = local.Date,
            Time = local.TimeOfDay,
            SecuredById = stored.SecuredById,
            SecuredByName = stored.SecuredBy,
            Notes = stored.Notes,
            Cash = stored.Cash,
            BlackMoney = stored.BlackMoney,
            Lines = stored.Items.Select(i => new EvidenceLineInput { ItemId = i.ItemId, ItemName = i.Name, Quantity = i.Quantity }).ToList(),
        };
        form._originChosen = true;
        form.Pictures.AddRange(stored.Photos.Select(p => new Picture(p)));
        return form.Settled();
    }

    private EvidenceProtocolForm Settled()
    {
        _saved = Snapshot(ToInput());
        return this;
    }

    /// <summary>Something would be lost by closing now.</summary>
    public bool HasChanges => _removed.Count > 0 || Pictures.Any(p => p.PhotoId is null) || Snapshot(ToInput()) != _saved;

    public bool HasItems => Lines.Any(l => !InventoryScanRules.IsBlank(l));

    public bool HasRoom => Pictures.Count < IOperationEvidenceService.MaxPhotos;

    /// <summary>Plate to look up a holder for; null while one is set or none is needed.</summary>
    public string? OpenPlate
        => Origin == EvidenceOrigin.Vehicle && !PersonHidden && (FreeName ? PersonName.TrimToNull() is null : Person is null)
            && InventoryScanRules.PlateKey(LicensePlate).Length > 0
                ? LicensePlate
                : null;

    public void ChooseOrigin(EvidenceOrigin origin)
    {
        Origin = origin;
        _originChosen = true;
    }

    public void TakeHolder(PlateHolder holder)
    {
        Person = holder;
        FreeName = false;
    }

    /// <summary>A changed name lets go of the item it was linked to.</summary>
    public static void Rename(EvidenceLineInput line, string? name)
    {
        if (!string.Equals(line.ItemName.Trim(), name?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            line.ItemId = null;
        }
        line.ItemName = name ?? string.Empty;
    }

    // ---- scan ----

    /// <summary>Takes a read over, all or nothing; returns a hint on what was left out.</summary>
    public string? Apply(IReadOnlyList<ScannedInventory> inventories, bool replace, IReadOnlyCollection<string> pictureKeys)
    {
        if (Locked)
        {
            throw new InvalidOperationException(OperationEvidenceRules.Locked);
        }
        var hints = new List<string>();
        var items = inventories.SelectMany(i => i.Items).ToList();
        if (items.Count > 0)
        {
            Lines = InventoryScanRules.Merge(Lines, items, replace);
        }
        else
        {
            hints.Add("Es waren keine Gegenstände dabei, die Liste bleibt unverändert.");
        }

        var cash = inventories.Sum(i => i.Cash);
        var blackMoney = inventories.Sum(i => i.BlackMoney);
        if (IsKept(cash, Cash, replace) || IsKept(blackMoney, BlackMoney, replace))
        {
            hints.Add("Im Protokoll steht schon ein Geldbetrag. Der aus dem Bild wurde nicht übernommen.");
        }
        Cash = Taken(cash, Cash, replace);
        BlackMoney = Taken(blackMoney, BlackMoney, replace);

        ApplyOrigin(inventories);
        foreach (var picture in Pictures.Where(p => pictureKeys.Contains(p.Key)))
        {
            picture.ToMark |= !picture.WasRead;
            picture.WasRead = true;
        }
        return hints.Count == 0 ? null : string.Join(" ", hints);
    }

    private static long Taken(long read, long current, bool replace) => read > 0 && (current == 0 || replace) ? read : current;

    /// <summary>The field already holds another amount and the agent did not ask to replace it.</summary>
    private static bool IsKept(long read, long current, bool replace) => read > 0 && read != current && Taken(read, current, replace) == current;

    /// <summary>Origin only while nobody chose it, plate only while it is empty.</summary>
    private void ApplyOrigin(IReadOnlyList<ScannedInventory> inventories)
    {
        var plate = inventories.Select(i => i.LicensePlate.TrimToNull()).FirstOrDefault(p => p is not null);
        var found = plate is not null
            ? EvidenceOrigin.Vehicle
            : inventories.Select(i => InventoryScanRules.OriginFrom(i.Title)).FirstOrDefault(o => o is not null);
        var typedVehicle = LicensePlate.TrimToNull() is not null || VehicleName.TrimToNull() is not null;
        if (found is { } origin && !_originChosen && !typedVehicle)
        {
            Origin = origin;
        }
        if (Origin == EvidenceOrigin.Vehicle && LicensePlate.TrimToNull() is null)
        {
            LicensePlate = plate ?? LicensePlate;
        }
    }

    // ---- pictures ----

    /// <summary>Holds a new picture until the save; false when the protocol is full.</summary>
    public bool AddPicture(string name, string contentType, byte[] bytes, string? preview)
    {
        if (!HasRoom)
        {
            return false;
        }
        Pictures.Add(new Picture(name, contentType, bytes, preview));
        return true;
    }

    /// <summary>Takes a picture off; a stored one goes with the next save.</summary>
    public void RemovePicture(Picture picture)
    {
        if (Pictures.Remove(picture) && picture.PhotoId is not null)
        {
            _removed.Add(picture);
        }
    }

    // ---- saving ----

    /// <summary>Saves the protocol, then its pictures; null while another save is still running.</summary>
    /// <returns>Pictures that did not make it; the protocol itself is stored then.</returns>
    public async Task<IReadOnlyList<Failure>?> SaveAsync(IOperationEvidenceService service, ClaimsPrincipal actor)
    {
        // no second protocol
        if (_saving)
        {
            return null;
        }
        _saving = true;
        try
        {
            var input = ToInput();
            var snapshot = Snapshot(input);
            if (Id is null)
            {
                Id = await service.CreateAsync(_operationId, input, actor);
            }
            else
            {
                await service.UpdateAsync(Id, input, actor);
            }
            _saved = snapshot;

            var failures = new List<Failure>();
            await RemoveAsync(service, actor, failures);
            await UploadAsync(service, Id, actor, failures);
            await MarkReadAsync(service, actor);
            return failures;
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task RemoveAsync(IOperationEvidenceService service, ClaimsPrincipal actor, List<Failure> failures)
    {
        foreach (var picture in _removed.ToList())
        {
            try
            {
                await service.RemovePhotoAsync(picture.PhotoId!, actor);
                _removed.Remove(picture);
            }
            catch (InvalidOperationException ex) when (InventoryScanRules.IsRefusal(ex))
            {
                // already gone
                _removed.Remove(picture);
            }
            catch (Exception ex)
            {
                failures.Add(new Failure($"{picture.Name}: ließ sich nicht entfernen.", ex));
            }
        }
    }

    private async Task UploadAsync(IOperationEvidenceService service, string protocolId, ClaimsPrincipal actor, List<Failure> failures)
    {
        foreach (var picture in Pictures.Where(p => p.PhotoId is null).ToList())
        {
            try
            {
                using var content = new MemoryStream(picture.Bytes!, writable: false);
                picture.PhotoId = await service.AddPhotoAsync(protocolId, content, picture.Name, picture.ContentType, content.Length, actor);
                picture.Bytes = null;
            }
            catch (InvalidOperationException ex) when (InventoryScanRules.IsRefusal(ex))
            {
                failures.Add(new Failure($"{picture.Name}: {ex.Message}", null));
            }
            catch (Exception ex)
            {
                failures.Add(new Failure($"{picture.Name}: ließ sich nicht hochladen.", ex));
            }
        }
    }

    private async Task MarkReadAsync(IOperationEvidenceService service, ClaimsPrincipal actor)
    {
        var read = Pictures.Where(p => p is { ToMark: true, PhotoId: not null }).ToList();
        if (read.Count == 0)
        {
            return;
        }
        try
        {
            await service.MarkReadAsync(read.Select(p => p.PhotoId!).ToList(), actor);
            read.ForEach(p => p.ToMark = false);
        }
        catch { /* best effort */ }
    }

    /// <summary>What the service gets; a hidden person is left out, which keeps it.</summary>
    public EvidenceProtocolInput ToInput() => new()
    {
        Origin = Origin,
        LicensePlate = LicensePlate.TrimToNull(),
        VehicleName = VehicleName.TrimToNull(),
        PersonId = PersonHidden || FreeName ? null : Person?.PersonId,
        PersonName = PersonHidden || !FreeName ? null : PersonName.TrimToNull(),
        SecuredAt = DateTime.SpecifyKind((Date ?? DateTime.Now).Date + (Time ?? TimeSpan.Zero), DateTimeKind.Local).ToUniversalTime(),
        SecuredById = SecuredById.TrimToNull(),
        Notes = Notes.TrimToNull(),
        Cash = Cash,
        BlackMoney = BlackMoney,
        Lines = Lines.Where(l => !InventoryScanRules.IsBlank(l)).ToList(),
    };

    private static string Snapshot(EvidenceProtocolInput input) => JsonSerializer.Serialize(input);
}
