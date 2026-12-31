using NOOSE_Website.Components.Common.Nr;
using System.Security.Claims;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Parties;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Organisations.Nr;

/// <summary>A party behind the shared record page.</summary>
public sealed class PartyRecordSource(IPartyService service, IPartyPhotoStorageService storage)
    : PlainOrgSource<Party, PartyField>
{
    public override string EntityType => nameof(Party);
    public override string Noun => "Partei";
    public override string ShortNoun => "Partei";
    public override string ListAddress => PartySections.ListAddress;
    public override IReadOnlyList<SectionDefinition<OrgSectionContext>> Sections => PartySections.All;
    public override bool HeaderForPartners => false;
    public override bool Compromisable => false;
    public override string PhotoType => nameof(PartyPhoto);
    public override long MaxPhotoBytes => storage.MaxBytes;
    public override bool IsAllowedPhoto(string contentType) => storage.IsAllowedType(contentType);
    public override string DraftPrefix => "partei";
    public override PartyField SecrecyField => PartyField.SecrecyLevel;
    public override SuggestionType? Roles => SuggestionType.PartyRole;
    public override string RoleExample => "z. B. Vorsitz, Sprecher";

    public override Task<Party?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken)
        => service.GetHeadAsync(id, scope, cancellationToken);

    public override OrgHead Head(Party record)
        => new(record.Id, record.Name, record.CaseNumber, record.Classification, record.SecrecyLevel, record.IsArchived,
            record.ArchivedAt, record.ArchiveReason, record.AgingDisabled, record.ModifiedAt ?? record.CreatedAt);

    public override DateTime CreatedAt(Party record) => record.CreatedAt;

    public override DateTime? ModifiedAt(Party record) => record.ModifiedAt;

    public override async Task<OrgTexts> GetTextsAsync(string id, ViewerScope scope, CancellationToken cancellationToken)
    {
        var body = await service.GetBodyAsync(id, scope, cancellationToken);
        return new OrgTexts(body?.Targets, body?.Description, body?.Remarks);
    }

    public override OrgPicture Picture(Party record, OrgTexts? texts, IReadOnlyList<SectionLink> links, bool partner, int? listed)
        => PartyPicture.For(record, texts, links, partner, listed);

    public override IReadOnlyList<DetailRow<PartyField>> Rows(Party record, OrgPicture picture, bool mayInline)
        => [new(PartyField.Name, "Name", record.Name, Optional: false, WritersOnly: true)];

    public override IReadOnlyList<DetailText<PartyField>> Texts(OrgPicture picture)
        =>
        [
            new(PartyField.Targets, picture.Targets), new(PartyField.Description, picture.Description),
            new(PartyField.Remarks, (picture as PartyPicture)?.Remarks),
        ];

    public override string FieldLabel(PartyField field) => PartyFieldDisplay.Label(field);

    public override string? Of(Party record, OrgTexts? texts, PartyField field)
    {
        var input = PartyInput.From(record);
        input.Targets = texts?.Targets;
        input.Description = texts?.Description;
        input.Remarks = texts?.Remarks;
        return PartyFieldFormat.Of(field, input);
    }

    public override Task<FieldPatchResult<PartyField>> PatchAsync(string id, FieldPatch<PartyField> patch,
        string? secrecyReason, ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds)
        => service.PatchFieldAsync(id, patch, secrecyReason, actor, sapAgentIds);

    public override async Task<List<OrgMember>> GetMembersAsync(string id, ViewerScope scope, CancellationToken cancellationToken)
        => PartyEntries.Members(await service.GetMembersAsync(id, scope, cancellationToken));

    public override Task MemberAddAsync(string id, OrgMemberInput input, ClaimsPrincipal actor)
        => service.MemberAddAsync(id, new PartyMemberInput
        {
            PersonId = input.PersonId,
            NewPersonName = input.NewPersonName,
            PersonName = input.PersonName,
            Role = input.Role,
            IsLead = input.IsLead,
        }, actor);

    public override Task MemberChangeAsync(string memberId, string? role, bool lead, ClaimsPrincipal actor)
        => service.MemberChangeAsync(memberId, role, lead, actor);

    public override Task MemberRemoveAsync(string memberId, ClaimsPrincipal actor) => service.MemberRemoveAsync(memberId, actor);

    public override async Task<List<OrgAgent>> GetAgentsAsync(string id, CancellationToken cancellationToken)
        => PartyEntries.Agents(await service.GetAgentsAsync(id, cancellationToken));

    public override async Task<List<NamedAgent>> GetLeadsAsync(string id, ViewerScope scope, CancellationToken cancellationToken)
        => (await service.GetInvestigationLeadAsync(id, scope, cancellationToken)).Select(a => NamedAgent.From(a.AgentId, a.Agent)).ToList();

    public override Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope,
        CancellationToken cancellationToken)
        => service.GetClassificationHistoryAsync(id, scope, cancellationToken);

    public override Task ClassificationSetAsync(string id, Classification value, string? justification, ClaimsPrincipal actor)
        => service.ClassificationSetAsync(id, value, justification, actor);

    public override Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor) => service.ArchiveAsync(id, reason, actor);

    public override Task UnarchiveAsync(string id, ClaimsPrincipal actor) => service.UnarchiveAsync(id, actor);

    public override Task DeleteAsync(string id, string reason, ClaimsPrincipal actor) => service.DeleteAsync(id, reason, actor);

    public override Task AgentAllocateAsync(string id, string agentId, bool asLead, ClaimsPrincipal actor)
        => service.AgentAllocateAsync(id, agentId, asLead, actor);

    public override Task LeadSetAsync(string allocationId, bool lead, ClaimsPrincipal actor)
        => service.InvestigationLeadSetAsync(allocationId, lead, actor);

    public override Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor) => service.AgentRemoveAsync(allocationId, actor);

    public override Task PhotoAddAsync(string id, Stream content, string name, string contentType, long size, ClaimsPrincipal actor)
        => service.PhotoAddAsync(id, content, name, contentType, size, actor);

    public override Task TitleSetAsync(string photoId, ClaimsPrincipal actor) => service.AsTitleImageSetAsync(photoId, actor);

    public override Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor) => service.PhotoRemoveAsync(photoId, actor);

    public override async Task RefreshPhotosAsync(Party record) => record.Photos = await service.GetPhotosAsync(record.Id);
}
