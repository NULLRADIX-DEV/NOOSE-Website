using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Informants;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.Meetings;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Taskforces;

namespace NOOSE_Website.Services;

/// <summary>Entries without a rule of their own: each reaches as far as every record it names.</summary>
internal static class ChildRecords
{
    /// <summary>One or two records an entry belongs to; a membership or a link names two.</summary>
    internal sealed class Owners
    {
        public string? Type { get; init; }
        public string? Id { get; init; }
        public string? OtherType { get; init; }
        public string? OtherId { get; init; }
    }

    /// <summary>Per entry type the records behind one id; the trash is left out.</summary>
    internal static readonly IReadOnlyDictionary<string, Func<AppDbContext, string, IQueryable<Owners>>> ByType =
        new Dictionary<string, Func<AppDbContext, string, IQueryable<Owners>>>(StringComparer.Ordinal)
        {
            [nameof(PersonPhoto)] = (db, id) => db.PersonPhotos.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Person), Id = x.PersonId }),
            [nameof(PersonAlias)] = (db, id) => db.PersonAliases.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Person), Id = x.PersonId }),
            [nameof(PersonPhone)] = (db, id) => db.PersonPhones.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Person), Id = x.PersonId }),
            [nameof(PersonVehicle)] = (db, id) => db.PersonVehicles.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Person), Id = x.PersonId }),
            [nameof(PersonLocation)] = (db, id) => db.PersonLocations.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Person), Id = x.PersonId }),
            [nameof(PersonWeapon)] = (db, id) => db.PersonWeapons.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Person), Id = x.PersonId }),
            [nameof(PersonRelation)] = (db, id) => db.PersonRelations.Where(x => x.Id == id)
                .Select(x => new Owners { Type = nameof(Person), Id = x.PersonAId, OtherType = nameof(Person), OtherId = x.PersonBId }),

            [nameof(FactionMember)] = (db, id) => db.FactionMembers.Where(x => x.Id == id)
                .Select(x => new Owners { Type = nameof(Faction), Id = x.FactionId, OtherType = nameof(Person), OtherId = x.PersonId }),
            [nameof(FactionAgent)] = (db, id) => db.FactionAgents.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Faction), Id = x.FactionId }),
            [nameof(FactionPhoto)] = (db, id) => db.FactionPhotos.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Faction), Id = x.FactionId }),
            [nameof(FactionRank)] = (db, id) => db.FactionRanks.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Faction), Id = x.FactionId }),
            [nameof(FactionInventory)] = (db, id) => db.FactionInventories.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Faction), Id = x.FactionId }),
            [nameof(FactionWeaponStock)] = (db, id) => db.FactionWeaponStocks.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Faction), Id = x.FactionId }),
            [nameof(FactionDrugRoute)] = (db, id) => db.FactionDrugRoutes.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Faction), Id = x.FactionId }),
            [nameof(OeffentlichesFraktionsprofil)] = (db, id) => db.OeffentlicheFraktionsprofile.Where(x => x.Id == id)
                .Select(x => new Owners { Type = nameof(Faction), Id = x.FactionId }),

            [nameof(PersonGroupMember)] = (db, id) => db.PersonGroupMembers.Where(x => x.Id == id)
                .Select(x => new Owners { Type = nameof(PersonGroup), Id = x.PersonGroupId, OtherType = nameof(Person), OtherId = x.PersonId }),
            [nameof(PersonGroupAgent)] = (db, id) => db.PersonGroupAgents.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(PersonGroup), Id = x.PersonGroupId }),
            [nameof(PersonGroupPhoto)] = (db, id) => db.PersonGroupPhotos.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(PersonGroup), Id = x.PersonGroupId }),

            [nameof(PartyMember)] = (db, id) => db.PartyMembers.Where(x => x.Id == id)
                .Select(x => new Owners { Type = nameof(Party), Id = x.PartyId, OtherType = nameof(Person), OtherId = x.PersonId }),
            [nameof(PartyAgent)] = (db, id) => db.PartyAgents.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Party), Id = x.PartyId }),
            [nameof(PartyPhoto)] = (db, id) => db.PartyPhotos.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Party), Id = x.PartyId }),

            [nameof(DrugRoutePerson)] = (db, id) => db.DrugRoutePeople.Where(x => x.Id == id)
                .Select(x => new Owners { Type = nameof(DrugRoute), Id = x.DrugRouteId, OtherType = nameof(Person), OtherId = x.PersonId }),
            [nameof(DrugRouteStation)] = (db, id) => db.DrugRouteStations.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(DrugRoute), Id = x.DrugRouteId }),
            [nameof(DrugRouteSighting)] = (db, id) => db.DrugRouteSightings.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(DrugRoute), Id = x.DrugRouteId }),
            [nameof(DrugRoutePhoto)] = (db, id) => db.DrugRoutePhotos.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(DrugRoute), Id = x.DrugRouteId }),

            [nameof(OperationAgent)] = (db, id) => db.OperationAgents.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Operation), Id = x.OperationId }),
            [nameof(OperationLogEntry)] = (db, id) => db.OperationLogEntries.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Operation), Id = x.OperationId }),
            [nameof(OperationEvidenceProtocol)] = (db, id) => db.OperationEvidenceProtocols.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Operation), Id = x.OperationId }),
            [nameof(OperationEvidenceLine)] = (db, id) => db.OperationEvidenceLines.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Operation), Id = x.Protocol!.OperationId }),
            [nameof(OperationEvidencePhoto)] = (db, id) => db.OperationEvidencePhotos.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Operation), Id = x.Protocol!.OperationId }),
            [nameof(CaseAgent)] = (db, id) => db.CaseAgents.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Case), Id = x.CaseId }),
            [nameof(TaskforceAgent)] = (db, id) => db.TaskforceAgents.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Taskforce), Id = x.TaskforceId }),
            [nameof(TaskforceMessage)] = (db, id) => db.TaskforceMessages.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Taskforce), Id = x.TaskforceId }),

            [nameof(InformantMeeting)] = (db, id) => db.InformantMeetings.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Informant), Id = x.InformantId }),
            [nameof(EvidenceEntryLine)] = (db, id) => db.EvidenceEntryLines.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(EvidenceEntry), Id = x.EntryId }),
            [nameof(JobAssignment)] = (db, id) => db.JobAssignments.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Job), Id = x.JobId }),
            [nameof(AppointmentAssignment)] = (db, id) => db.AppointmentAssignments.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(Appointment), Id = x.AppointmentId }),
            [nameof(MeetingMeasure)] = (db, id) => db.MeetingMeasures.Where(x => x.Id == id).Select(x => new Owners { Type = nameof(MeetingAgendaItem), Id = x.AgendaItemId }),
            [nameof(AbductionCompromise)] = (db, id) => db.AbductionCompromises.Where(x => x.Id == id)
                .Select(x => new Owners { Type = nameof(AgentAbduction), Id = x.AbductionId, OtherType = x.TargetType, OtherId = x.TargetId }),

            [nameof(Comment)] = (db, id) => db.Comments.Where(x => x.Id == id).Select(x => new Owners { Type = x.EntityType, Id = x.EntityId }),
            [nameof(Followup)] = (db, id) => db.Followups.Where(x => x.Id == id).Select(x => new Owners { Type = x.EntityType, Id = x.EntityId }),
            [nameof(CustomFieldValue)] = (db, id) => db.CustomFieldValues.Where(x => x.Id == id).Select(x => new Owners { Type = x.EntityType, Id = x.EntityId }),
            [nameof(TagMapping)] = (db, id) => db.TagMappings.Where(x => x.Id == id).Select(x => new Owners { Type = x.EntityType, Id = x.EntityId }),
            [nameof(TextImage)] = (db, id) => db.TextImages.Where(x => x.Id == id).Select(x => new Owners { Type = x.EntityType, Id = x.EntityId }),
            [nameof(Source)] = (db, id) => db.Sources.Where(x => x.Id == id)
                .Select(x => new Owners { Type = x.EntityType, Id = x.EntityId, OtherType = x.TargetType, OtherId = x.TargetId }),
            [nameof(Link)] = (db, id) => db.Links.Where(x => x.Id == id)
                .Select(x => new Owners { Type = x.SourceType, Id = x.SourceId, OtherType = x.TargetType, OtherId = x.TargetId }),
        };

    /// <summary>Types never addressed by id.</summary>
    /// <remarks>Named so that a new table forces a decision; each of them answers "not visible".</remarks>
    internal static readonly IReadOnlySet<string> NeverAddressed = new HashSet<string>(StringComparer.Ordinal)
    {
        // ---- access, logs, accounts ----
        "AccessLog", "AgentBadge", "AgentInvite", "AuditLog", "DocumentAccessExclusion", "DossierSummary", "FindingReport",
        "ErrorDay", "ErrorGroup", "LeadDismissal", "LlmQuotaAdjustment", "LlmQuotaPeriod", "LlmRequestLog", "LoadTimeDay",
        "NooseiConversation",
        "NooseiMessage", "Notification", "ProfileSuggestion", "PushDevice", "SavedSearch", "TextSnippet", "UsageDay",
        "WatchlistEntry", "GraphCanvasLayout",
        // ---- personnel ----
        "AgentModuleCompletion", "AgentProbation", "AgentPromotionRequest", "AgentRankHistory", "AgentTestAnswer",
        "AgentTestAssignment", "AgentTestDrawnQuestion", "BewerbungTestAnswer", "BewerbungTestAssignment",
        "BewerbungTestDrawRule", "BewerbungTestOption", "BewerbungTestQuestion", "DecorationAward", "FirearmUse",
        "PersonnelTemplate", "TrainingModuleDocument",
        "AgentActivityLink", "AnnouncementAcknowledgment", "ClassificationHistory", "EmergencyAlarm",
        "EmergencyAlarmRecipient", "FinancingBudgetPeriod", "FinancingRequestLine", "FoodRequestLine",
        "MeetingAttendance", "MeetingSignOff", "PresentationFile", "PresentationInvite", "RegulationAcknowledgment",
        "RegulationParagraphVersion", "TaskforceMessageVersion", "MessageVersion", "TaskforcePartnerAgency", "ThreatScoreHistory", "TicketNachricht", "TicketParticipant",
        "HinweisNachricht", "HinweisBelohnung",
        // ---- partner releases ----
        "PartnerAgencyProfile", "PartnerReleaseRule", "PartnerShare", "PartnerUnit", "PartnerUnitReleaseRule", "PartnerUnitShare",
        // ---- public area ----
        "BuergerProfil", "FahndungEinspruch", "FahndungKopfgeldAnteil", "FahndungWarnhinweis", "OeffentlicheFahndung",
        "OeffentlicheFaqEintrag", "OeffentlicheFaqRubrik", "OeffentlicheSeite", "OeffentlicheTelefonnummer",
        "OeffentlicheVorlage", "OeffentlicheWarnung", "OeffentlicherLagebericht", "OeffentlichesFuehrungsprofil",
        "OeffentlichesModul", "Pressemitteilung", "Warnhinweis",
        // ---- catalogues, settings, indexes ----
        "ActivityTemplate", "CaseNumberCounter", "ChangelogEntry", "ChangelogRelease", "CustomFieldDefinition", "Decoration",
        "DocTemplate", "DocumentTemplate", "DrugRouteCategory", "EnumLabelOverride", "FinancingItem", "FoodItem", "GlossaryTerm", "HandbookArticle",
        "HandbookChapter", "HandbookStep", "JobPosting", "KassenBuchungVorlage", "LawBook", "RadioChannel", "RecencyThreshold",
        "RegulationSection", "SearchPhoneticKey", "SearchStemToken", "SystemSetting", "Tag", "ThreatScoreConfig",
    };

    /// <summary>True when the entry exists and the viewer may open every record it names.</summary>
    /// <remarks>One hop: an entry of an entry is not addressed.</remarks>
    internal static async Task<bool> IsVisibleAsync(AppDbContext db, string childType, string childId, ViewerScope scope,
        CancellationToken cancellationToken)
    {
        if (!ByType.TryGetValue(childType, out var owners)
            || await owners(db, childId).FirstOrDefaultAsync(cancellationToken) is not { Type: { } type, Id: { } id } found)
        {
            return false;
        }
        return await MayOpenAsync(type, id)
            && (found.OtherType is null || found.OtherId is null || await MayOpenAsync(found.OtherType, found.OtherId));

        async Task<bool> MayOpenAsync(string recordType, string recordId)
            => !ByType.ContainsKey(recordType)
                && await Visibility.IsRecordVisibleAsync(db, recordType, recordId, scope, cancellationToken);
    }
}
