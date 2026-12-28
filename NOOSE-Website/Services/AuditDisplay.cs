using System.Globalization;
using System.Text.Json;
using NOOSE_Website.Data.Entities.Absences;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Regulation;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Radio;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Services;

/// <summary>Formats audit entry JSON into readable field changes.</summary>
public static class AuditDisplay
{
    /// <summary>Single field change record.</summary>
    public record FieldChange(string Field, string Alt, string New);

    // Skip meta fields. The interceptor stamps CLR property names; the German spellings are kept
    // because audit rows written before the codebase was anglicised still carry them.
    private static readonly HashSet<string> Hidden = new(StringComparer.Ordinal)
    {
        // legacy German names in older rows
        "ErstelltAm", "ErstelltVonId", "GeaendertAm", "GeaendertVonId",
        "GeloeschtAm", "GeloeschtVonId", "IstGeloescht",
        "PersonId", "FraktionId", "PersonengruppeId", "AgentId", "BesprechungId",
        "AnwesenheitAbgeschlossenAm", "ErinnerungGesendetAm",
        // CLR names written today
        "CreatedAt", "CreatedById", "ModifiedAt", "ModifiedById",
        "DeletedAt", "DeletedById", "IsDeleted",
        "MeetingId", "AttendanceClosedAt", "ReminderSentAt", "NotifiedAt",
        // leadership's escalation stamp
        "EscalatedAt",
        // reading aid
        "EndHasTime", "ReleaseHasTime",
        "PreviousMeetingId", "CarriedFromItemId", "AcknowledgedById", "DoneById", "MarkedById",
        // the follow-up worker's own stamp, exactly like NotifiedAt above: it says a reminder went out, which
        // the bell already did, and every waiting ticket would otherwise write a row into the protocol hourly
        "NudgedAt",
        // moves along with the definition; the definition change is the news
        "ReportFrom",
        // decoration ids and rank snapshots; a decoration switch is logged by name by hand
        "DecorationId", "AnnouncementId", "AwardedById", "RecipientRank", "SignatoryRank",
        // a warrant's decider is logged by name; the cited paragraphs by their snapshot text
        "DeciderId", "DeciderRank", "LawIds",
        // investigation bookkeeping: the label of the row already names the entry
        "InvestigationId", "InvestigationPersonId", "LawId", "PartnerUnitId", "ItemType", "ItemId", "SortOrder", "AssigneeId",
        // a linked record's id; participants may not see that record
        "RecordId",
        // what a decision did to the case stands on the case
        "CaseClosedAt", "CaseStatusBefore",
        // evidence protocol bookkeeping
        "ProtocolId", "SecuredById", "Sort", "ReadAt",
    };

    // Document bodies, layouts and score snapshots are unreadable as a before/after pair and swamp
    // every timeline they appear in; the audit row still records that the field changed.
    private static bool IsPayload(string field, string? entityType)
        => field.EndsWith("Html", StringComparison.Ordinal) || field.EndsWith("Json", StringComparison.Ordinal)
           // a paragraph's text is HTML under a name that does not say so
           || (field == "Text" && entityType == "Law");

    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        // legacy German names in older rows
        ["Name"] = "Name", ["Beschreibung"] = "Beschreibung", ["Aktenzeichen"] = "Aktenzeichen",
        ["Lebensstatus"] = "Lebensstatus", ["TotBis"] = "Tot-Fenster", ["Einstufung"] = "Einstufung",
        ["IstVerschlusssache"] = "Verschlusssache",
        ["Grund"] = "Grund", ["Fraktion"] = "Fraktion (Freitext)", ["OrgTyp"] = "Verknüpfte Org (Typ)",
        ["OrgId"] = "Verknüpfte Org", ["ErhalteneInformationen"] = "Erhaltene Informationen",
        ["Wahrheitsserum"] = "Wahrheitsserum", ["Ausgang"] = "Maßnahme-Ausgang",
        ["GedaechtnisGeloescht"] = "Gedächtnisverlust", ["Zeitpunkt"] = "Zeitpunkt",
        ["Art"] = "Art", ["Funk"] = "Funk", ["Darkchat"] = "Darkchat",
        ["Ausstellungszeiten"] = "Aufstellungszeiten", ["Anwesen"] = "Anwesen",
        ["Erkennungsfarbe"] = "Erkennungsfarbe", ["Ziele"] = "Ziele",
        ["Rang"] = "Rang", ["Rolle"] = "Rolle", ["IstLeitung"] = "Leitung",
        ["GeschaetzteMitgliederzahl"] = "Geschätzte Mitgliederzahl", ["Label"] = "Bezeichnung",
        ["Codename"] = "Codename", ["Klarname"] = "Klarname", ["Dienstnummer"] = "Dienstnummer",
        ["VonDatum"] = "Von", ["BisDatum"] = "Bis (einschließlich)", ["Tage"] = "Tage",
        ["Abmeldegrund"] = "Abmeldegrund", ["KenntnisGenommenAm"] = "Kenntnis genommen am",
        ["KenntnisGenommenVonName"] = "Kenntnis genommen von",
        ["Titel"] = "Titel", ["Beginn"] = "Beginn", ["Ende"] = "Ende", ["Ort"] = "Ort",
        ["Sortierung"] = "Reihenfolge", ["Erledigt"] = "Erledigt", ["Herkunft"] = "Herkunft",
        ["AgentCodename"] = "Agent", ["ErfasstAm"] = "Erfasst am",

        // CLR names written today; without these every field renders as its raw English identifier
        ["CaseNumber"] = "Aktenzeichen", ["Description"] = "Beschreibung", ["Title"] = "Titel",
        ["LifeStatus"] = "Lebensstatus", ["DeadUntil"] = "Tot-Fenster",
        ["Classification"] = "Einstufung", ["IsClassified"] = "Verschlusssache",
        ["IsTRUClassified"] = "VS-Stufe HRT", ["IsHRBClassified"] = "VS-Stufe Administration",
        ["SecrecyLevel"] = "Freigabestufe", ["RetractedReason"] = "Rückzugsgrund",
        ["IsWanted"] = "Zur Fahndung", ["WantedReason"] = "Fahndungsgrund",
        ["AgingDisabled"] = "Aktualitäts-Ausnahme",
        ["ThreatScore"] = "Bedrohungs-Score", ["ThreatConfidence"] = "Score-Konfidenz",
        ["ScoreCalculatedAt"] = "Score berechnet am",
        ["Category"] = "Kategorie", ["Pinned"] = "Angepinnt", ["Type"] = "Art", ["Kind"] = "Art",
        ["Status"] = "Status", ["Summary"] = "Zusammenfassung", ["ClosingNote"] = "Abschlussvermerk",
        ["ClosingReason"] = "Abschlussgrund", ["PriorityOverride"] = "Priorität (von Hand)",
        // the id itself stays: a ticket, a tip and an informant all name their handler this way, and
        // hiding it would leave a re-assignment as a change row with no field in it
        ["HandlerId"] = "Bearbeiter",
        ["CompletedAt"] = "Abgeschlossen am", ["Priority"] = "Priorität",
        ["DueDate"] = "Fällig am", ["DueAt"] = "Fällig am", ["HasTime"] = "Mit Uhrzeit", ["Lead"] = "Vorlauf", ["DoneAt"] = "Erledigt am",
        ["Done"] = "Erledigt", ["IsRestricted"] = "Eingeschränkt",
        ["Radio"] = "Funk", ["IssuingTimes"] = "Aufstellungszeiten", ["Estate"] = "Anwesen",
        ["RecognitionColor"] = "Erkennungsfarbe", ["Targets"] = "Ziele",
        ["IsStateFaction"] = "Staatsfraktion", ["IsBadFaction"] = "Badfrak", ["EstimatedMemberCount"] = "Geschätzte Mitgliederzahl",
        ["Location"] = "Ort", ["Start"] = "Beginn", ["End"] = "Ende", ["Expiry"] = "Ablauf",
        ["Result"] = "Ergebnis", ["Remarks"] = "Bemerkungen",
        ["Rank"] = "Rang", ["Role"] = "Rolle", ["IsLead"] = "Leitung",
        ["Text"] = "Text", ["Note"] = "Notiz", ["Reason"] = "Grund", ["Url"] = "Link",
        ["Frequency"] = "Frequenz", ["Scope"] = "Bereich", ["Agency"] = "Partnerbehörde",
        ["TaskforceId"] = "Taskforce",
        // investigations
        ["SidCaseNumber"] = "Az. SID", ["FiveNetCaseNumber"] = "Az. 5Net", ["OpenedAt"] = "Eröffnet", ["Indictment"] = "Anklage",
        ["Paragraph"] = "Paragraf", ["LawBook"] = "Gesetzbuch", ["Check"] = "Prüfung", ["Phone"] = "Telefon",
        ["Number"] = "Nr.", ["Owner"] = "Besitzer", ["Officer"] = "Sichernder Beamter", ["SecuredAt"] = "Datum",
        ["Summons"] = "Vorladung", ["HeldAt"] = "Zeitpunkt", ["MeetingDate"] = "Zeitpunkt", ["SeenAt"] = "Gesehen am",
        ["ReleasedAt"] = "Freigelassen am", ["ActivityDate"] = "Zeitpunkt", ["Officers"] = "Beamte", ["ProsecutorPresent"] = "Staatsanwalt anwesend",
        ["ProtocolReference"] = "Protokoll-Verweis", ["Usable"] = "Verwertbar",
        // evidence protocols
        ["Origin"] = "Herkunft", ["LicensePlate"] = "Kennzeichen", ["VehicleName"] = "Fahrzeug", ["PersonName"] = "Person",
        ["SecuredByName"] = "Gesichert von", ["Cash"] = "Bargeld", ["BlackMoney"] = "Schwarzgeld", ["Quantity"] = "Menge",
        ["Notes"] = "Notiz",
        ["Outcome"] = "Maßnahme-Ausgang", ["TruthSerum"] = "Wahrheitsserum",
        ["MemoryDeleted"] = "Gedächtnisverlust", ["ReceivedInformation"] = "Erhaltene Informationen",
        ["Timestamp"] = "Zeitpunkt", ["OrgType"] = "Verknüpfte Org (Typ)",
        ["FromDate"] = "Von", ["ToDate"] = "Bis (einschließlich)", ["Days"] = "Tage",
        ["AcknowledgedAt"] = "Kenntnis genommen am", ["AcknowledgedByName"] = "Kenntnis genommen von",
        ["Sighting"] = "Wahrnehmung", ["IsInternalOnly"] = "Nur intern",
        ["IsInvestigationLead"] = "Ermittlungsleitung", ["IsCaseLead"] = "Vorgangsleitung",
        ["PageRoute"] = "Seite", ["PageTab"] = "Seiten-Tab",
        ["Response"] = "Antwort", ["DeciderName"] = "Entschieden von", ["DecidedAt"] = "Entschieden am",
        ["LawBook"] = "Gesetzbuch", ["Paragraph"] = "Paragraf", ["Sentence"] = "Strafmaß",
        ["Section"] = "Abschnitt", ["SortOrder"] = "Reihenfolge", ["Abbreviation"] = "Kürzel",
        ["IsPublic"] = "Öffentlich",
        ["Notify"] = "Meldet sich in der Glocke",
        ["Citation"] = "Verleihungstext", ["DefaultCitation"] = "Standardtext", ["AwardedOn"] = "Verliehen am",
        ["AwardedByName"] = "Verliehen von", ["SignatoryName"] = "Unterzeichner",
        ["RevokedAt"] = "Aberkannt am", ["RevokedByName"] = "Aberkannt von", ["RevocationReason"] = "Grund der Aberkennung",
        ["Symbol"] = "Symbol", ["Tier"] = "Stufe", ["IsActive"] = "Aktiv", ["Order"] = "Reihenfolge",
        ["LegalBasis"] = "Rechtsgrundlage", ["ValidityDays"] = "Gültigkeit (Tage)",
        ["ValidFrom"] = "Gültig ab", ["ValidUntil"] = "Gültig bis", ["DecisionNote"] = "Entscheidungsnotiz",
        ["CancelledAt"] = "Aufgehoben am", ["CancelledByName"] = "Aufgehoben von",
        ["CancellationReason"] = "Grund der Aufhebung",
        ["Look"] = "Aussehen", ["PhotoMarks"] = "Markierungen",
        ["FocalPointX"] = "Ausschnitt von links (%)", ["FocalPointY"] = "Ausschnitt von oben (%)",
    };

    // whole-day values carry no instant, so they must never be shifted into a time zone
    private static readonly HashSet<string> DayOnlyFields = new(StringComparer.Ordinal)
    {
        "VonDatum", "BisDatum", "FromDate", "ToDate", "AwardedOn",
    };

    private static readonly HashSet<string> InstantFields = new(StringComparer.Ordinal)
    {
        "Zeitpunkt", "TotBis", "Beginn", "Ende",
        "Timestamp", "DeadUntil", "Start", "End", "Expiry",
        "DueDate", "DueAt", "DoneAt", "CompletedAt", "ScoreCalculatedAt", "AcknowledgedAt", "DecidedAt",
        "RevokedAt", "SeenAt", "ActivityDate", "TriggeredAt", "PaidAt", "IssuedAt", "ClosedAt", "ArchivedAt",
    };

    // midnight: time unknown
    private static readonly HashSet<string> MaybeDayFields = new(StringComparer.Ordinal) { "HeldAt", "SecuredAt", "MeetingDate", "ReleasedAt" };

    // qualified: a public warning's ValidUntil is a calendar day and must not be shifted
    private static readonly HashSet<string> WarrantInstantFields = new(StringComparer.Ordinal)
    {
        "ValidFrom", "ValidUntil", "CancelledAt",
    };

    // qualified: regulation tables
    private static readonly HashSet<string> RegulationInstantFields = new(StringComparer.Ordinal)
    {
        "RepealedAt", "PublishedAt",
    };

    // all four tables
    private static bool IsRegulationType(string? t)
        => t is nameof(RegulationSection) or nameof(RegulationParagraph) or nameof(RegulationParagraphVersion)
            or nameof(RegulationAcknowledgment);

    private static bool IsInstant(string field, string? entityType)
        => InstantFields.Contains(field)
           || (entityType == nameof(Warrant) && WarrantInstantFields.Contains(field))
           || (entityType == nameof(OperationEvidenceProtocol) && field == "SecuredAt")
           || (IsRegulationType(entityType) && RegulationInstantFields.Contains(field));

    // qualified: a version's day
    private static bool IsDay(string field, string? entityType)
        => DayOnlyFields.Contains(field) || (entityType == nameof(RegulationParagraphVersion) && field == "ValidFrom");

    // qualified: a ticket's Subject is its title, not what an order covers
    private static readonly Dictionary<string, string> WarrantLabels = new(StringComparer.Ordinal)
    {
        ["Subject"] = "Gegenstand", ["Justification"] = "Begründung", ["RequesterName"] = "Beantragt von",
    };

    // qualified: own wording
    private static readonly Dictionary<string, string> RegulationLabels = new(StringComparer.Ordinal)
    {
        ["Heading"] = "Überschrift", ["Audience"] = "Zielgruppe", ["IsPreamble"] = "Vorwort",
        ["CurrentVersion"] = "Aktuelle Fassung",
        ["AcknowledgeFromVersion"] = "Kenntnisnahme ab Fassung",
        ["RepealedAt"] = "Aufgehoben am", ["RepealedByName"] = "Aufgehoben von", ["RepealReason"] = "Aufhebungsgrund",
        ["Version"] = "Fassung", ["ChangeNote"] = "Änderungsnotiz", ["RequiresAcknowledgment"] = "Kenntnisnahme nötig",
        ["PublishedByName"] = "Veröffentlicht von", ["PublishedAt"] = "Veröffentlicht am",
        ["AcknowledgedAt"] = "Zur Kenntnis genommen am",
    };

    private static string LabelOf(string field, string? entityType)
    {
        if (IsRegulationType(entityType) && RegulationLabels.TryGetValue(field, out var regulationLabel))
        {
            return regulationLabel;
        }
        // elsewhere a day
        if (entityType == nameof(OperationEvidenceProtocol) && field == "SecuredAt")
        {
            return "Gesichert am";
        }
        return entityType == nameof(Warrant) && WarrantLabels.TryGetValue(field, out var label)
            ? label
            : Labels.GetValueOrDefault(field, field);
    }

    // a warrant's case is an id like its person; the page links both
    private static bool IsHiddenFor(string field, string? entityType)
        => (entityType == nameof(Warrant) && field == "CaseId")
           // reading aid
           || (field == "HasTime" && entityType is "InvestigationEvidence" or "InvestigationInterrogation" or "InformantMeeting")
           // the name stands in a row of its own
           || (entityType == "DrugRoute" && field == "CategoryId")
           // names stand beside ids
           || (IsRegulationType(entityType) && field is "RepealedById" or "SectionId" or "ParagraphId" or "PublishedById")
           // a link's label describes the linked record, which a history reader may not be allowed to see
           || (entityType == nameof(Data.Entities.Investigations.InvestigationLink) && field == "Label");

    /// <summary>Fields that tell which clearance level a record is or was on; no partner reads them.</summary>
    private static readonly HashSet<string> LevelFields = new(StringComparer.Ordinal)
    {
        "SecrecyLevel", "IsClassified", "IsTRUClassified", "IsHRBClassified",
    };

    /// <summary>Parses JSON into field changes; empty on null/invalid.
    /// <paramref name="maxValueLength"/> above zero clips long values — for feeds, not for the audit log itself.
    /// <paramref name="entityType"/> disambiguates property names that several entities share.</summary>
    public static IReadOnlyList<FieldChange> Parse(string? json, int maxValueLength = 0, string? entityType = null,
        bool withoutLevel = false)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<FieldChange>();
        }

        Dictionary<string, JsonElement[]>? raw;
        try
        {
            raw = JsonSerializer.Deserialize<Dictionary<string, JsonElement[]>>(json);
        }
        catch (JsonException)
        {
            return Array.Empty<FieldChange>();
        }
        if (raw is null)
        {
            return Array.Empty<FieldChange>();
        }

        var list = new List<FieldChange>();
        foreach (var (field, values) in raw)
        {
            if ((withoutLevel && LevelFields.Contains(field)) || Hidden.Contains(field) || IsPayload(field, entityType) || IsHiddenFor(field, entityType))
            {
                continue;
            }
            var alt = Clip(Neutral(values.Length > 0 ? Format(field, values[0], entityType) : "—"), maxValueLength);
            var @new = Clip(Neutral(values.Length > 1 ? Format(field, values[1], entityType) : "—"), maxValueLength);
            // kept part only
            if (field == "Look" && alt == @new)
            {
                continue;
            }
            list.Add(new FieldChange(LabelOf(field, entityType), alt, @new));
        }
        return list;
    }

    // a history reader may not see what the reference points at, so it never learns which item it was
    private static string Neutral(string value) => MentionParser.Neutralize(value, InvestigationReferences.IsType);

    private static string Clip(string value, int max)
        => max <= 0 || value.Length <= max ? value : string.Concat(value.AsSpan(0, max), "…");

    private static string Format(string field, JsonElement value, string? entityType)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Null:
                return "—";
            case JsonValueKind.True:
                return "Ja";
            case JsonValueKind.False:
                return "Nein";
            case JsonValueKind.Number when value.TryGetInt32(out var n):
                return FormatEnum(field, n, entityType);
            case JsonValueKind.String:
                var s = value.GetString();
                if (string.IsNullOrEmpty(s))
                {
                    return "—";
                }
                // words, never the stored keys
                if (field == "Look")
                {
                    return PersonLook.Parse(s)?.Describe() is { Length: > 0 } words ? words : "—";
                }
                if (field == "PhotoMarks")
                {
                    return PhotoMarkSet.Parse(s).Describe() is { Length: > 0 } marks ? marks : "—";
                }
                if (IsDay(field, entityType)
                    && DateOnly.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                {
                    return day.ToString("dd.MM.yyyy");
                }
                // a calendar day kept in a DateTime column serializes with midnight attached
                if (IsDay(field, entityType)
                    && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dayTime))
                {
                    return dayTime.ToString("dd.MM.yyyy");
                }
                if ((MaybeDayFields.Contains(field) || (field == "End" && entityType == "Observation"))
                    && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var maybe))
                {
                    return KnownTime.Text(maybe, entityType == nameof(OperationEvidenceProtocol)
                        // old meetings: UTC midnight
                        || (KnownTime.Of(maybe, null) && !(field == "MeetingDate" && maybe.TimeOfDay == TimeSpan.Zero)));
                }
                if (IsInstant(field, entityType)
                    && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
                {
                    return dt.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
                }
                return s;
            default:
                return value.ToString();
        }
    }

    // enum to string; both the legacy German field names and the CLR names written today
    private static string FormatEnum(string field, int n, string? entityType) => field switch
    {
        // before the generic arm: else a person's level
        "Audience" when IsRegulationType(entityType) => RegulationAudienceDisplay.Label((RegulationAudience)n),
        "Einstufung" or "Classification" => ClassificationDisplay.Name((Classification)n),
        // no levels
        "SecrecyLevel" when entityType == "Taskforce" => n == 0 ? "keine Verschlusssache" : "Verschlusssache (Führung)",
        "SecrecyLevel" => DocumentClassificationDisplay.Label((DocumentClassification)n),
        "Lebensstatus" or "LifeStatus" => LifeStatusDisplay.Name((LifeStatus)n),
        "Ausgang" or "Outcome" => MeasureOutcomeDisplay.Name((MeasureOutcome)n),
        "Abmeldegrund" => AbsenceCategoryDisplay.Name((AbsenceCategory)n),
        "Category" => CategoryName(n, entityType),
        "Origin" when entityType == nameof(OperationEvidenceProtocol) => EvidenceOriginDisplay.Name((EvidenceOrigin)n),
        "Herkunft" or "Origin" => MeetingAbsenceOriginDisplay.Name((MeetingAbsenceOrigin)n),
        // a ticket status and its closing reason would otherwise stand in the protocol as bare numbers
        // Scope is a RadioChannel block here and a Taskforce Geltungsbereich elsewhere, so it must be qualified
        "Bereich" or "Scope" when entityType == nameof(RadioChannel) => RadioScopeDisplay.Name((RadioScope)n),
        "Partnerbehoerde" or "Agency" => PartnerAgencyDisplay.Name((PartnerAgency)n),
        "Lead" when entityType is null or nameof(Data.Entities.Common.Followup) => ReminderLeadDisplay.Name((ReminderLead)n),
        "Tier" => DecorationTierDisplay.Name((DecorationTier)n),
        "Status" when entityType == nameof(Ticket) => TicketStatusDisplay.Name((TicketStatus)n),
        "ClosingReason" when entityType == nameof(Ticket)
            => TicketAbschlussgrundDisplay.Name((TicketAbschlussgrund)n),
        "Status" when entityType == "Case" => CaseStatusDisplay.Name((CaseStatus)n),
        "Status" when entityType == nameof(Warrant) => WarrantStatusDisplay.Name((WarrantStatus)n),
        "Type" when entityType == nameof(Warrant) => WarrantTypeDisplay.Name((WarrantType)n),
        // the investigation's own enums; their history passes the entity type
        "Status" when entityType == "Investigation" => InvestigationDisplay.Name((InvestigationStatus)n),
        "Status" when entityType == "InvestigationPerson" => InvestigationDisplay.Name((InvestigationPersonStatus)n),
        "Status" when entityType == "InvestigationEvidence" => InvestigationDisplay.Name((InvestigationEvidenceStatus)n),
        "Check" when entityType == "InvestigationCharge" => InvestigationDisplay.Name((InvestigationChargeCheck)n),
        "Role" when entityType == "InvestigationParticipant" => InvestigationDisplay.Name((InvestigationRole)n),
        "Status" when entityType == "FactionMember" => FactionMemberStatusDisplay.Name((FactionMemberStatus)n),
        _ => n.ToString(),
    };

    // three entities carry a Category, all three enums run 0..4, and the audit row holds only the property name:
    // unqualified, an appointment moved to Einsatz reads "Krank". Absence stays the answer without a type, because
    // the per-record timelines pass none and no ticket or appointment reaches them
    private static string CategoryName(int n, string? entityType) => entityType switch
    {
        nameof(Ticket) => TicketKategorieDisplay.Name((TicketKategorie)n),
        nameof(Appointment) => AppointmentCategoryDisplay.Name((AppointmentCategory)n),
        _ => AbsenceCategoryDisplay.Name((AbsenceCategory)n),
    };
}
