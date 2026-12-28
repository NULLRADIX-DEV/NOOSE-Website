using NOOSE_Website.Components.Common.Nr;
using System.Security.Claims;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Groups;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Organisations.Nr;

/// <summary>A person group behind the shared record page.</summary>
public sealed class GroupRecordSource(IPersonGroupService service, IPersonGroupPhotoStorageService storage)
    : PlainOrgSource<PersonGroup, PersonGroupField>
{
    public override string EntityType => nameof(PersonGroup);
    public override string Noun => "Personengruppe";
    public override string ShortNoun => "Gruppe";
    public override string ListAddress => GroupSections.ListAddress;
    public override IReadOnlyList<SectionDefinition<OrgSectionContext>> Sections => GroupSections.All;
    public override bool HeaderForPartners => true;
    public override bool Compromisable => true;
    public override string PhotoType => nameof(PersonGroupPhoto);
    public override long MaxPhotoBytes => storage.MaxBytes;
    public override bool IsAllowedPhoto(string contentType) => storage.IsAllowedType(contentType);
    public override string DraftPrefix => "personengruppe";
    public override PersonGroupField SecrecyField => PersonGroupField.SecrecyLevel;
    public override string RoleExample => "z. B. Anführer, Kurier";

    public override Task<PersonGroup?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken)
        => service.GetHeadAsync(id, scope, cancellationToken);

    public override OrgHead Head(PersonGroup record)
        => new(record.Id, record.Name, record.CaseNumber, record.Classification, record.SecrecyLevel, record.IsArchived,
            record.ArchivedAt, record.ArchiveReason, record.AgingDisabled, record.ModifiedAt ?? record.CreatedAt);

    public override DateTime CreatedAt(PersonGroup record) => record.CreatedAt;

    public override DateTime? ModifiedAt(PersonGroup record) => record.ModifiedAt;

    public override async Task<OrgTexts> GetTextsAsync(string id, ViewerScope scope, CancellationToken cancellationToken)
    {
        var body = await service.GetBodyAsync(id, scope, cancellationToken);
        return new OrgTexts(body?.Targets, body?.Description);
    }

    public override OrgPicture Picture(PersonGroup record, OrgTexts? texts, IReadOnlyList<SectionLink> links, bool partner, int? listed)
        => GroupPicture.For(record, texts, links, partner, listed);

    public override IReadOnlyList<DetailRow<PersonGroupField>> Rows(PersonGroup record, OrgPicture picture, bool mayInline)
        =>
        [
            new(PersonGroupField.Name, "Name", record.Name, Optional: false, WritersOnly: true),
            new(PersonGroupField.Kind, "Kategorie", picture.Kind,
                GroupsKindDisplay.All.Select(k => (k.ToString(), GroupsKindDisplay.Name(k))).ToList(), Optional: false),
            new(PersonGroupField.EstimatedMemberCount, "Geschätzte Mitgliederzahl",
                mayInline ? record.EstimatedMemberCount?.ToString() : null),
        ];

    public override IReadOnlyList<DetailText<PersonGroupField>> Texts(OrgPicture picture)
        => [new(PersonGroupField.Targets, picture.Targets), new(PersonGroupField.Description, picture.Description)];

    public override string FieldLabel(PersonGroupField field) => PersonGroupFieldDisplay.Label(field);

    public override string? Of(PersonGroup record, OrgTexts? texts, PersonGroupField field)
    {
        var input = PersonGroupInput.From(record);
        input.Targets = texts?.Targets;
        input.Description = texts?.Description;
        return PersonGroupFieldFormat.Of(field, input);
    }

    public override Task<FieldPatchResult<PersonGroupField>> PatchAsync(string id, FieldPatch<PersonGroupField> patch,
        string? secrecyReason, ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds)
        => service.PatchFieldAsync(id, patch, secrecyReason, actor, sapAgentIds);

    public override async Task<List<OrgMember>> GetMembersAsync(string id, ViewerScope scope, CancellationToken cancellationToken)
        => GroupEntries.Members(await service.GetMembersAsync(id, scope, cancellationToken));

    public override Task MemberAddAsync(string id, OrgMemberInput input, ClaimsPrincipal actor)
        => service.MemberAddAsync(id, new GroupMemberInput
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
        => GroupEntries.Agents(await service.GetAgentsAsync(id, cancellationToken));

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

    public override async Task RefreshPhotosAsync(PersonGroup record) => record.Photos = await service.GetPhotosAsync(record.Id);
}
