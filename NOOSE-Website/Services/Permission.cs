using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Server-side permission guards.</summary>
public static class Permission
{
    /// <summary>Require an internal agent; which single ticket they may open is decided per ticket.</summary>
    /// <remarks>
    /// The set guard of the ticket desk stays <see cref="RequireTicketRead"/>. This one only opens the door far
    /// enough that an agent attached to one ticket can reach it; <c>TicketVisibility</c> decides the rest.
    /// </remarks>
    public static void RequireTicketParticipation(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent())
        {
            throw new UnauthorizedAccessException("Diese Aktion ist Agenten vorbehalten.");
        }
    }

    /// <summary>Require leadership or admin.</summary>
    public static void RequireLeadership(ClaimsPrincipal actor)
    {
        if (!actor.IsLeadership())
        {
            throw new UnauthorizedAccessException(
                "Diese Aktion ist der Führung (ab Deputy Section Chief) oder Admins vorbehalten.");
        }
    }

    /// <summary>Require leadership or admin, but NOT read-only supervisors (OnlyReader).</summary>
    public static void RequireLeadershipNoReader(ClaimsPrincipal actor)
    {
        if (!actor.MayCounterIntel())
        {
            throw new UnauthorizedAccessException(
                "Diese Auswertung ist der Führung vorbehalten und für die Nur-Lese-Aufsicht gesperrt.");
        }
    }

    /// <summary>Require write access; denies read-only supervisors and partners.</summary>
    /// <remarks>
    /// The same three exclusions as <see cref="AgentPrincipalExtensions.MayWrite"/>, demo included. Without it the
    /// guard and the predicate disagreed: the interface hid a button from the demo visitor while the service behind
    /// it waved them through, so a whole write path ran - case numbers drawn, files written, entities mutated in
    /// memory - until the write barrier refused at SaveChanges and left a bare exception behind.
    /// </remarks>
    public static void RequireWriteAccess(ClaimsPrincipal actor)
    {
        if (!actor.MayWrite())
        {
            throw new UnauthorizedAccessException(
                "Nur-Lese-Modus: Änderungen sind in dieser Rolle nicht möglich.");
        }
    }

    /// <summary>Require the actor may use NOOSEI (never partners, demo sessions or read-only supervision).</summary>
    public static void RequireLlmUse(ClaimsPrincipal actor)
    {
        if (actor.IsPartner() || actor.IsDemo() || actor.IsOnlyReader())
        {
            throw new UnauthorizedAccessException("FIBI steht in dieser Rolle nicht zur Verfügung.");
        }
    }

    /// <summary>Require the actor may use this NOOSEI feature: partners only the law chat, everyone else never it.</summary>
    /// <remarks>Whether the partner's agency has NOOSEI switched on is the caller's check; this stays DB-free so the transport can use it.</remarks>
    public static void RequireLlmUse(ClaimsPrincipal actor, LlmFeature feature)
    {
        if (!MayUseLlm(actor, feature))
        {
            throw new UnauthorizedAccessException("FIBI steht in dieser Rolle nicht zur Verfügung.");
        }
    }

    /// <summary>The same rule as an answer, for a page that says so instead of offering a field.</summary>
    public static bool MayUseLlm(ClaimsPrincipal actor, LlmFeature feature)
        => !actor.IsDemo() && !actor.IsOnlyReader() && actor.IsPartner() == (feature == LlmFeature.LegalChat);

    /// <summary>Require the actor owns this NOOSEI conversation. Chats are working notes, not an agency record —
    /// the only other reader is the AI owner, for a concrete misuse suspicion.</summary>
    public static void RequireOwnConversation(ClaimsPrincipal actor, string ownerId)
    {
        if (!string.Equals(actor.GetAgentId(), ownerId, StringComparison.Ordinal) && !actor.IsAiOwner())
        {
            throw new UnauthorizedAccessException("Diese Unterhaltung gehört einem anderen Agenten.");
        }
    }

    /// <summary>Require the actor owns this conversation, the AI owner included: reading a chat is not acting in it.</summary>
    public static void RequireConversationOwner(ClaimsPrincipal actor, string ownerId)
    {
        if (!string.Equals(actor.GetAgentId(), ownerId, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("Diese Unterhaltung gehört einem anderen Agenten.");
        }
    }

    /// <summary>Require the actor may read NOOSEI quotas: their own always, anyone else's (or the whole roster,
    /// with no id) only with the classified-read scope. Read-only supervision keeps the bare numbers here; the
    /// behaviour analysis on top of them stays behind <see cref="RequireLeadershipNoReader"/>.</summary>
    public static void RequireQuotaRead(ClaimsPrincipal actor, string? agentId = null)
    {
        if (agentId is not null && string.Equals(actor.GetAgentId(), agentId, StringComparison.Ordinal))
        {
            return;
        }
        if (!actor.MayClassifiedRead())
        {
            throw new UnauthorizedAccessException("Kein Zugriff auf dieses FIBI-Kontingent.");
        }
    }

    /// <summary>Require the configured AI owner; everyone else may read the quotas but never change them.</summary>
    public static void RequireAiOwner(ClaimsPrincipal actor)
    {
        if (!actor.IsAiOwner())
        {
            throw new UnauthorizedAccessException(
                "Die KI-Kontingente kann nur der KI-Eigner ändern.");
        }
    }

    /// <summary>Require admin.</summary>
    public static void RequireAdmin(ClaimsPrincipal actor)
    {
        if (!actor.IsAdmin())
        {
            throw new UnauthorizedAccessException(
                "Diese Aktion ist Admins vorbehalten.");
        }
    }

    /// <summary>Require admin or the read-only supervision; guards reading only.</summary>
    public static void RequireAdminPageRead(ClaimsPrincipal actor)
    {
        if (!actor.IsAdmin() && !actor.IsOnlyReader())
        {
            throw new UnauthorizedAccessException(
                "Dieser Bereich ist Admins und der Aufsicht vorbehalten.");
        }
    }

    /// <summary>Require a configured bootstrap admin (demo mode / demo data).</summary>
    public static void RequireBootstrapAdmin(ClaimsPrincipal actor)
    {
        if (!actor.IsBootstrapAdmin())
        {
            throw new UnauthorizedAccessException(
                "Diese Aktion ist Bootstrap-Admins vorbehalten.");
        }
    }

    /// <summary>Require classification permission.</summary>
    public static void RequireMayAssignClassification(ClaimsPrincipal actor, DocumentClassification classification)
    {
        if (classification == DocumentClassification.None)
        {
            return;
        }
        if (!ClearanceScope.From(actor).MayAssign(classification))
        {
            throw new UnauthorizedAccessException(
                $"Du darfst die Stufe „{DocumentClassificationDisplay.Label(classification)}“ nicht vergeben.");
        }
    }

    /// <summary>Require classification permission for a chosen level; the default level needs none.</summary>
    public static void RequireMayAssignClassification(ClaimsPrincipal actor, DocumentClassification? chosen)
    {
        if (chosen is { } level)
        {
            RequireMayAssignClassification(actor, level);
        }
    }

    /// <summary>Require the right to move a record to another level; an unchanged level needs none.</summary>
    /// <remarks>A listed agent below leadership edits a SAP record without being able to assign SAP.</remarks>
    public static void RequireMayAssignClassification(ClaimsPrincipal actor, DocumentClassification old,
        DocumentClassification @new)
    {
        if (@new != old)
        {
            RequireMayAssignClassification(actor, @new);
        }
    }

    /// <summary>Require the actor's clearance covers the record, SAP list included; a child passes its parent.</summary>
    /// <remarks>A document also needs its taskforce and exclusion layers; a partner's one goes by the release gate.</remarks>
    public static async Task RequireMaySeeClassifiedAsync(AppDbContext db, ClaimsPrincipal actor, string entityType,
        string entityId, DocumentClassification level, CancellationToken cancellationToken = default)
    {
        var visible = entityType == nameof(Document)
            ? await Visibility.IsRecordVisibleAsync(db, entityType, entityId, ViewerScope.From(actor), cancellationToken)
            : await RecordVisibility.CanSeeLoadedAsync(db, entityType, entityId, level, ClearanceScope.From(actor),
                cancellationToken);
        if (!visible)
        {
            throw new UnauthorizedAccessException(NotCleared);
        }
    }

    private const string NotCleared = "Diese Akte ist für deine Sicherheitsfreigabe nicht freigegeben.";

    /// <summary>The same guard by id alone; a missing row or a type without levels passes, an unknown type never.</summary>
    public static async Task RequireMaySeeClassifiedAsync(AppDbContext db, ClaimsPrincipal actor, string entityType,
        string entityId, CancellationToken cancellationToken = default)
    {
        if (!RecordVisibility.CarriesLevel(entityType) && !RecordVisibility.IsLevelFree(entityType))
        {
            throw new UnauthorizedAccessException(NotCleared);
        }
        if (await RecordVisibility.StoredLevelAsync(db, entityType, entityId, cancellationToken) is { } level)
        {
            await RequireMaySeeClassifiedAsync(db, actor, entityType, entityId, level, cancellationToken);
        }
    }

    /// <summary>Require the right to change an existing SAP list: write access, then a listed agent, Board or admin.</summary>
    public static void RequireSapListEdit(ClaimsPrincipal actor, bool onSapList)
    {
        RequireWriteAccess(actor);
        if (!actor.MaySapListEdit(onSapList))
        {
            throw new UnauthorizedAccessException(
                "Die SAP-Liste ändern nur Agenten, die auf ihr stehen, das Board und Admins.");
        }
    }

    /// <summary>Require the coarse promotion gate, write guard first.</summary>
    /// <remarks>
    /// MayWrite() as well, because the rank alone lets the read-only supervision and the demo visitor - who carry
    /// Director - through to the save, where the write barrier refuses. By then the rank is already set in memory
    /// and the audit entry attached; the caller sees a bare exception instead of a refused button.
    /// </remarks>
    public static void RequirePromotionDecide(ClaimsPrincipal actor)
    {
        RequireWriteAccess(actor);
        if (!actor.MayPromotionDecide())
        {
            throw new UnauthorizedAccessException(
                "Über Beförderungen entscheidet nur, wer ab Deputy Section Chief dient (Section Chief und Deputy Section Chief in der eigenen Abteilung, ab Assistant Director für alle), oder ein Admin.");
        }
    }

    /// <summary>Require the right to move agents between divisions: write access first, then Board or admin.</summary>
    public static void RequireDivisionSet(ClaimsPrincipal actor)
    {
        RequireWriteAccess(actor);
        if (!actor.MayDivisionSet())
        {
            throw new UnauthorizedAccessException(
                "Die Abteilung vergeben nur das Board oder ein Admin.");
        }
    }

    /// <summary>Require the right to request a warrant: an internal agent who may write.</summary>
    public static void RequireWarrantRequest(ClaimsPrincipal actor)
    {
        RequireWriteAccess(actor);
        if (!actor.MayWarrantRequest())
        {
            throw new UnauthorizedAccessException(
                "Anordnungen beantragen nur aktive interne Agenten.");
        }
    }

    /// <summary>Require the right to sign, refuse or cancel a warrant; write guard ahead of the rank guard.</summary>
    public static void RequireWarrantSign(ClaimsPrincipal actor)
    {
        RequireWriteAccess(actor);
        if (!actor.MayWarrantSign())
        {
            throw new UnauthorizedAccessException(
                "Anordnungen unterzeichnet nur die Führung (ab Deputy Section Chief) oder ein Admin.");
        }
    }

    /// <summary>Require the coarse right to change the service regulation; write guard ahead of the rank guard.</summary>
    /// <remarks>The fine gate per paragraph and for sections is <see cref="RegulationRules.MayEditParagraph"/> in the service.</remarks>
    public static void RequireRegulationWrite(ClaimsPrincipal actor)
    {
        RequireWriteAccess(actor);
        if (!RegulationRules.MayManage(actor))
        {
            throw new UnauthorizedAccessException(
                "Die Dienstverordnung ändert nur die Führung (ab Deputy Section Chief) oder ein Admin.");
        }
    }

    /// <summary>Require highest classification right.</summary>
    public static void RequireHighestClassification(ClaimsPrincipal actor)
    {
        if (!actor.MayHighestClassification())
        {
            throw new UnauthorizedAccessException(
                "Über Hochstufungen auf „Gesichert staatsgefährdend“ entscheidet nur Senior Special Agent aufwärts oder ein Admin.");
        }
    }

    /// <summary>Require an internal agent; twin of <c>Policies.InternalAgent</c>, denies partner agencies.</summary>
    public static void RequireInternalAgent(ClaimsPrincipal actor)
    {
        if (actor.IsPartner())
        {
            throw new UnauthorizedAccessException(
                "Dieser Bereich ist internen Agenten vorbehalten.");
        }
    }

    /// <summary>Require an internal agent, or a partner whose agency has <paramref name="needed"/> switched on.</summary>
    public static void RequireInternalOrPartnerFeature(ClaimsPrincipal actor, PartnerFeature granted, PartnerFeature needed)
    {
        if (!actor.IsPartner())
        {
            RequireInternalAgent(actor);
            return;
        }
        if (!granted.HasFlag(needed))
        {
            throw new UnauthorizedAccessException(
                "Dieser Bereich ist für deine Behörde nicht freigeschaltet.");
        }
    }

    /// <summary>Require read access to leadership-level content; read-only supervision is admitted.</summary>
    public static void RequireClassifiedRead(ClaimsPrincipal actor)
    {
        if (!actor.MayClassifiedRead())
        {
            throw new UnauthorizedAccessException(
                "Diese Auswertung ist der Führung und der Aufsicht vorbehalten.");
        }
    }

    /// <summary>Require the right to export a record list.</summary>
    /// <remarks>Every internal agent: the file holds the rows the list already shows them. A partner, a citizen and
    /// an applicant stay outside.</remarks>
    public static void RequireListExport(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent())
        {
            throw new UnauthorizedAccessException("Listen exportiert nur ein interner Agent.");
        }
    }

    /// <summary>Require the right to export a record's complete dossier.</summary>
    /// <remarks>Leadership and the read-only supervision. A whole record as a file is the easiest way to carry data
    /// out of the rights system, so it goes no wider than the classified read.</remarks>
    public static void RequireDossierExport(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayClassifiedRead())
        {
            throw new UnauthorizedAccessException("Dossiers exportiert nur die Führung.");
        }
    }

    /// <summary>Require the right to share a record into a Discord channel: internal writers only.</summary>
    public static void RequireChannelShare(ClaimsPrincipal actor)
    {
        if (!actor.MayShareToChannel())
        {
            throw new UnauthorizedAccessException("Akten teilt nur ein interner Agent mit Schreibrecht.");
        }
    }

    /// <summary>Require leadership with write access to set up the share channels; written past the write barrier.</summary>
    public static void RequireShareChannelAdministration(ClaimsPrincipal actor)
    {
        RequireWriteAccess(actor);
        if (!actor.MayManageShareChannels())
        {
            throw new UnauthorizedAccessException("Die Kanäle zum Teilen richtet nur die Führung ein.");
        }
    }

    /// <summary>Require the right to author meetings and agenda items.</summary>
    public static void RequireMeetingWrite(ClaimsPrincipal actor)
    {
        if (!actor.MayHighestClassification() || !actor.MayWrite())
        {
            throw new UnauthorizedAccessException(
                "Besprechungen und Tagesordnungspunkte darf nur Senior Special Agent aufwärts oder ein Admin bearbeiten.");
        }
    }

    /// <summary>Require an active internal agent, as the page of the evidence room does.</summary>
    public static void RequireEvidenceRoomRead(ClaimsPrincipal actor)
    {
        if (actor.IsPartner() || actor.GetStatus() != AgentStatus.Active || string.IsNullOrEmpty(actor.GetAgentId()))
        {
            throw new UnauthorizedAccessException("Die Asservatenkammer sieht nur ein interner Agent.");
        }
    }

    /// <summary>Require the right to file an evidence-room entry: depositing is open to every writing agent, taking something out needs Senior Special Agent.</summary>
    public static void RequireEvidenceEntryWrite(ClaimsPrincipal actor, EvidenceEntryType type)
    {
        if (!actor.MayWrite())
        {
            throw new UnauthorizedAccessException(
                "Nur-Lese-Modus: Änderungen sind in dieser Rolle nicht möglich.");
        }
        // fail closed: anything that is not a deposit needs the withdrawal rank
        if (type != EvidenceEntryType.Deposit && !actor.MayEvidenceWithdraw())
        {
            throw new UnauthorizedAccessException(
                "Herausnahmen aus der Asservatenkammer bucht erst ein Senior Special Agent; einlagern darf jeder Agent.");
        }
    }

    /// <summary>Require the right to picture an evidence item: a first picture is additive, replacing an existing one stays with leadership.</summary>
    public static void RequireEvidenceImageWrite(ClaimsPrincipal actor, bool itemHasImage)
    {
        if (!actor.MayWrite())
        {
            throw new UnauthorizedAccessException(
                "Nur-Lese-Modus: Änderungen sind in dieser Rolle nicht möglich.");
        }
        if (itemHasImage && !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException(
                "Ein vorhandenes Bild ersetzt nur die Führung.");
        }
    }

    /// <summary>Require the right to file a treasury booking: paying in is open to every writing agent, paying out needs Senior Special Agent, setting the balance stays with leadership.</summary>
    public static void RequireKassenBookingWrite(ClaimsPrincipal actor, KassenBuchungArt kind)
    {
        if (!actor.MayWrite())
        {
            throw new UnauthorizedAccessException(
                "Nur-Lese-Modus: Änderungen sind in dieser Rolle nicht möglich.");
        }
        if (!actor.MayKassenBook(kind))
        {
            throw new UnauthorizedAccessException(kind == KassenBuchungArt.Auszahlung
                ? "Auszahlungen bucht erst ein Senior Special Agent; einzahlen darf jeder Agent."
                : "Den Kontostand setzt nur die Führung; einzahlen darf jeder Agent.");
        }
    }

    /// <summary>Require the right to edit and publish editorial pages of the public area.</summary>
    /// <remarks>
    /// Reading them stays with <see cref="RequireClassifiedRead"/>: the read-only supervision must be able to see what
    /// the agency says publicly, it just may not be the one saying it.
    /// </remarks>
    public static void RequirePublicPageWrite(ClaimsPrincipal actor)
    {
        if (!actor.IsLeadership() || !actor.MayWrite())
        {
            throw new UnauthorizedAccessException(
                "Öffentliche Seiten bearbeitet und veröffentlicht nur die Führung.");
        }
    }

    /// <summary>Require the right to write and publish a press release.</summary>
    /// <remarks>
    /// Internal agent first: a signed-in citizen carries no rank claim at all, so a rank check alone would answer the
    /// wrong question. Write access before the rank check, so the read-only supervision and the demo principal are out
    /// before a case number is minted. Reading stays with <see cref="RequireClassifiedRead"/>: the supervision must be
    /// able to see what the agency says publicly, it just may not be the one saying it.
    /// </remarks>
    public static void RequirePressWrite(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !(actor.IsLeadership() || actor.IsAdministrationMember()))
        {
            throw new UnauthorizedAccessException(
                "Pressemitteilungen schreiben und veröffentlichen nur die Führung und die Administration Division.");
        }
    }

    /// <summary>Require read access to press drafts: classified readers or the Administration workspace.</summary>
    public static void RequirePressRead(ClaimsPrincipal actor)
    {
        if (!actor.MayClassifiedRead() && !actor.MayAdministrationRead())
        {
            throw new UnauthorizedAccessException(
                "Pressemitteilungen sieht nur die Führung, die Aufsicht und die Administration Division.");
        }
    }

    /// <summary>Require the right to write and publish a public warning.</summary>
    /// <remarks>
    /// Same shape and same order as <see cref="RequirePressWrite"/>, and its own guard rather than a shared one: the
    /// message names the area, and two areas that happen to admit the same people today may not tomorrow.
    /// </remarks>
    public static void RequireWarningWrite(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException(
                "Öffentliche Warnungen schreibt und veröffentlicht nur die Führung.");
        }
    }

    /// <summary>Require the right to set the published situation level.</summary>
    /// <remarks>
    /// Same shape and order as <see cref="RequireWarningWrite"/>, and its own guard for the same reason: the message
    /// names the area. Internal first, because a citizen account carries no rank claim at all; write before rank,
    /// because the rank check alone would let the read-only supervision and the demo principal reach the write.
    /// </remarks>
    public static void RequirePublicSituationWrite(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException(
                "Die öffentliche Gefahrenlage setzt nur die Führung.");
        }
    }

    /// <summary>Require leadership with write access for threat-score administration: full recalculation, calibration preview, configuration.</summary>
    /// <remarks>
    /// Same shape as <see cref="RequirePublicSituationWrite"/>. Leadership alone was not enough: the read-only
    /// supervision and the demo principal (rank Director) passed it, and a full recalculation writes every person and
    /// faction through a bulk path that never meets the write barrier.
    /// </remarks>
    public static void RequireThreatScoreAdministration(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException(
                "Bedrohungs-Scores verwaltet nur die Führung mit Schreibrecht.");
        }
    }

    /// <summary>Require the right to write and publish a released monthly situation report.</summary>
    /// <remarks>
    /// Same shape and same order as <see cref="RequirePressWrite"/>, and its own guard for the same reason: the
    /// message names the area. The internal report is generated by a worker, the released text is a statement.
    /// </remarks>
    public static void RequirePublicReportWrite(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException(
                "Öffentliche Lageberichte schreibt und veröffentlicht nur die Führung.");
        }
    }

    /// <summary>Require the right to release a paragraph to the public law page.</summary>
    /// <remarks>
    /// Releasing is a publication, not an edit of the statute: <see cref="ILawService"/> curates the text with
    /// <see cref="RequireLeadership"/>, this decides whether it leaves the house.
    /// </remarks>
    public static void RequireLawReleaseWrite(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException(
                "Gesetzesauszüge gibt nur die Führung nach außen frei.");
        }
    }

    /// <summary>Require HRB or leadership AND the right to write: the handbook and evaluations.</summary>
    /// <remarks>
    /// The write check stands first: the flag alone lets the read-only supervision and the demo principal through —
    /// the demo principal carries HRB and Director — and they would then get as far as validating a slug before the
    /// ReadOnlyBarrierInterceptor refuses the save.
    /// </remarks>
    public static void RequireHrbOrLeadershipWrite(ClaimsPrincipal actor)
    {
        if (!actor.MayWrite() || !actor.IsHrbOrLeadership())
        {
            throw new UnauthorizedAccessException(
                "Diese Aktion ist der Administration Division und der Führung vorbehalten.");
        }
    }

    /// <summary>Require access to recruiting, tests and onboarding, see <c>MayStaffing</c>.</summary>
    public static void RequireStaffing(ClaimsPrincipal actor)
    {
        if (!actor.MayStaffing())
        {
            throw new UnauthorizedAccessException(StaffingDenied);
        }
    }

    /// <summary>Require the write half of <see cref="RequireStaffing"/>, also for assigning departments.</summary>
    public static void RequireStaffingWrite(ClaimsPrincipal actor)
    {
        if (!actor.MayStaffingWrite())
        {
            throw new UnauthorizedAccessException(StaffingDenied);
        }
    }

    /// <summary>Require the right to tick training modules; only staffing ticks its own.</summary>
    public static void RequireModuleMark(ClaimsPrincipal actor, string agentId)
    {
        if (!actor.MayModuleMark())
        {
            throw new UnauthorizedAccessException(ModuleDenied);
        }
        if (!actor.MayStaffingWrite() && agentId == actor.GetAgentId())
        {
            throw new UnauthorizedAccessException("Deine eigenen Module trägt die Administration Division ein.");
        }
    }

    /// <summary>Message of the module guard.</summary>
    public const string ModuleDenied = "Module tragen die Administration Division und Agents ab Assistant Special Agent in Charge "
        + "oder Assistant Leading Operator ein.";

    /// <summary>Message of the staffing guards.</summary>
    public const string StaffingDenied = "Diese Aktion ist der Administration Division und dem Board vorbehalten.";

    /// <summary>Require read access to the Administration workspace.</summary>
    public static void RequirePersonnelRead(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayPersonnelRead())
        {
            throw new UnauthorizedAccessException(
                "Das sehen nur die Führung, die Administration Division und die Aufsicht.");
        }
    }

    public static void RequireAdministrationRead(ClaimsPrincipal actor)
    {
        if (!actor.MayAdministrationRead())
        {
            throw new UnauthorizedAccessException(
                "Der Arbeitsbereich ist der Administration Division und dem Board vorbehalten.");
        }
    }

    /// <summary>Require write access in the Administration workspace; write check first.</summary>
    public static void RequireAdministrationWrite(ClaimsPrincipal actor)
    {
        RequireWriteAccess(actor);
        if (!actor.IsAdministrationMember())
        {
            throw new UnauthorizedAccessException(
                "Diese Aktion ist der Administration Division und dem Board vorbehalten.");
        }
    }

    /// <summary>Require the right to write personnel matters: leadership or Administration; write check first.</summary>
    public static void RequirePersonnelWrite(ClaimsPrincipal actor)
    {
        RequireWriteAccess(actor);
        if (!actor.MayPersonnelWrite())
        {
            throw new UnauthorizedAccessException(
                "Diese Aktion ist der Führung und der Administration Division vorbehalten.");
        }
    }

    /// <summary>Require the right to write the changelog every agent reads on /neuerungen.</summary>
    /// <remarks>
    /// The write check stands before the rank one: RequireLeadership alone admits the read-only supervision and the
    /// demo principal, which would let them mint a release row before the ReadOnlyBarrierInterceptor refuses the save.
    /// </remarks>
    public static void RequireChangelogWrite(ClaimsPrincipal actor)
    {
        if (!actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException(
                "Die Neuerungen pflegt die Führung.");
        }
    }

    /// <summary>Require the right to author a public wanted notice.</summary>
    /// <remarks>
    /// Not <see cref="RequireWriteAccess"/>: that one only blocks the read-only supervision and partners, so a
    /// signed-in citizen — who carries no rank claim — would fall into the "rank 1-2 files a request" branch and could
    /// file a publication request against an internal file. Publishing itself still needs rank ≥ 3; below that the
    /// service turns the attempt into a request.
    /// </remarks>
    public static void RequirePublicWantedWrite(ClaimsPrincipal actor)
    {
        if (!actor.MayWrite() || actor.IsCitizen() || string.IsNullOrEmpty(actor.GetAgentId()))
        {
            throw new UnauthorizedAccessException(
                "Öffentliche Ausschreibungen bearbeitet nur ein schreibberechtigter Agent.");
        }
    }

    /// <summary>Require the right to see the list of all public wanted notices across records.</summary>
    /// <remarks>Wider than classified read: Senior Special Agents publish directly.</remarks>
    public static void RequirePublicWantedRead(ClaimsPrincipal actor)
    {
        if (!actor.MayHighestClassification() && !actor.IsOnlyReader())
        {
            throw new UnauthorizedAccessException(
                "Öffentliche Ausschreibungen sieht Senior Special Agent aufwärts und die Aufsicht.");
        }
    }

    /// <summary>Require an internal agent for the notice of one record.</summary>
    /// <remarks>
    /// Wider than <see cref="RequirePublicWantedRead"/> on purpose: a rank 1-2 agent may prepare a notice and file a
    /// publication request, so he must be able to open the one he is working on. It is not a permission to read the
    /// underlying file — the service answers "not found" for a notice whose record the caller may not see, exactly as
    /// <see cref="Visibility.IsRecordVisibleAsync"/> decides everywhere else.
    /// </remarks>
    public static void RequirePublicWantedRecordRead(ClaimsPrincipal actor)
    {
        if (actor.IsPartner() || actor.IsCitizen() || string.IsNullOrEmpty(actor.GetAgentId()))
        {
            throw new UnauthorizedAccessException(
                "Öffentliche Ausschreibungen sieht nur ein interner Agent.");
        }
    }

    /// <summary>Require the right to author a public organisation profile.</summary>
    /// <remarks>
    /// Not <see cref="RequireWriteAccess"/>: that one only blocks the read-only supervision and partners, so a
    /// signed-in citizen — who carries no rank claim — would pass. Publishing itself additionally needs rank ≥ 3,
    /// checked after this one so the supervision and the demo principal cannot mint a publication date first.
    /// </remarks>
    public static void RequirePublicFactionProfileWrite(ClaimsPrincipal actor)
    {
        if (!actor.MayWrite() || actor.IsCitizen() || actor.IsPartner() || string.IsNullOrEmpty(actor.GetAgentId()))
        {
            throw new UnauthorizedAccessException(
                "Öffentliche Organisationsprofile bearbeitet nur ein schreibberechtigter Agent.");
        }
    }

    /// <summary>Require the right to read organisation profiles at all.</summary>
    /// <remarks>
    /// Same threshold as publishing, plus the read-only supervision as everywhere else. There is no second, wider
    /// read guard as with the wanted notice: a rank 1-2 agent cannot own a draft here, so it would admit nobody.
    /// Which rows the actor then sees is still decided per faction file.
    /// </remarks>
    public static void RequirePublicFactionProfileRead(ClaimsPrincipal actor)
    {
        if (!actor.MayHighestClassification() && !actor.IsOnlyReader())
        {
            throw new UnauthorizedAccessException(
                "Öffentliche Organisationsprofile sieht Senior Special Agent aufwärts und die Aufsicht.");
        }
    }

    /// <summary>Require the right to put money on a head, whether the agency's or the actor's own.</summary>
    /// <remarks>
    /// RequireWriteAccess alone is not this guard: it blocks only the read-only supervision and partners, so a signed-in
    /// citizen would pass. A bounty is filed by an internal agent or by nobody.
    /// </remarks>
    public static void RequireBountyWrite(ClaimsPrincipal actor)
    {
        if (!actor.MayWrite() || actor.IsCitizen() || actor.IsPartner() || string.IsNullOrEmpty(actor.GetAgentId()))
        {
            throw new UnauthorizedAccessException(
                "Kopfgeld setzt nur ein schreibberechtigter Agent.");
        }
    }

    /// <summary>Require the right to read the citizen tip inbox.</summary>
    /// <remarks>
    /// Every internal agent, the read-only supervision included — it reads everything by design, and locking it out
    /// of the inbox would be the one place it cannot look. A partner, a citizen and an applicant stay outside.
    /// </remarks>
    public static void RequireTipRead(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent())
        {
            throw new UnauthorizedAccessException("Bürgerhinweise sieht nur ein interner Agent.");
        }
    }

    /// <summary>Require the right to work a citizen tip.</summary>
    /// <remarks>
    /// Triage is everyday work, so this is every internal agent who may write — not a rank gate. RequireWriteAccess
    /// alone would not do it: it blocks the read-only supervision and partners, but a signed-in citizen carries no
    /// rank claim and would walk into the inbox that holds other citizens' submissions.
    /// </remarks>
    public static void RequireTipHandling(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite())
        {
            throw new UnauthorizedAccessException(
                "Bürgerhinweise bearbeitet nur ein schreibberechtigter Agent.");
        }
    }

    /// <summary>Require the right to report a firearm use: an in-house account that may write.</summary>
    /// <remarks>Internal first, as in <see cref="RequirePressWrite"/>: a signed-in citizen carries no rank claim at all.</remarks>
    public static void RequireFirearmUseReport(ClaimsPrincipal actor)
    {
        if (!actor.MayReportFirearmUse())
        {
            throw new UnauthorizedAccessException(
                "Einen Schusswaffengebrauch melden nur aktive interne Agenten mit Schreibrecht.");
        }
    }

    /// <summary>Require the right to read every firearm-use report: the leadership and the read-only supervision.</summary>
    public static void RequireFirearmUseOverview(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayPersonnelRead())
        {
            throw new UnauthorizedAccessException(
                "Den Schusswaffengebrauch aller Agenten sehen nur die Führung, die Administration Division und die Aufsicht.");
        }
    }

    /// <summary>Require the right to delete or restore a firearm-use report: write access first, then leadership.</summary>
    /// <remarks>Whose report it is, is the service's check - nobody deletes their own.</remarks>
    public static void RequireFirearmUseDelete(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException(
                "Einträge zum Schusswaffengebrauch löscht und stellt nur die Führung wieder her.");
        }
    }

    /// <summary>Require the right to pay a reward out to a tipster.</summary>
    /// <remarks>
    /// Its own axis, and not RequireKassenBookingWrite: that one only fires on the booking branch, so a reward paid
    /// entirely from a donor's own pocket would move money with no leadership check at all. The write guard comes
    /// first: RequireLeadership alone admits the read-only supervision and the demo principal, which would mint
    /// receipt numbers before the ReadOnlyBarrierInterceptor refuses the save.
    /// </remarks>
    public static void RequireRewardPayout(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException("Belohnungen zahlt nur die Führung aus.");
        }
    }

    /// <summary>Require the right to read the citizen ticket desk.</summary>
    /// <remarks>
    /// Leadership, the read-only supervision and the Administration Division: the service side of
    /// Policies.TicketDesk. Only leadership answers (<see cref="RequireTicketHandling"/>). IsInternalAgent comes first
    /// because a signed-in citizen carries no rank claim at all.
    /// </remarks>
    public static void RequireTicketRead(ClaimsPrincipal actor)
    {
        if (!actor.MayTicketRead())
        {
            throw new UnauthorizedAccessException("Bürger-Tickets sehen nur die Führung und die Administration Division.");
        }
    }

    /// <summary>Require the right to answer or decide a citizen ticket.</summary>
    /// <remarks>
    /// The write check stands before the rank one: RequireLeadership alone admits the read-only supervision and the
    /// demo principal, which would then mint a case number before the ReadOnlyBarrierInterceptor refuses the save.
    /// </remarks>
    public static void RequireTicketHandling(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException("Bürger-Tickets bearbeitet nur die Führung.");
        }
    }

    /// <summary>Require the right to read the objections against public wanted notices.</summary>
    /// <remarks>
    /// The same set that works the notice list, not the ticket desk's: an objection is fahndungs-work, and the agent
    /// who published the notice has to be able to see it disputed. Deciding is narrower — see
    /// <see cref="RequireObjectionHandling"/>.
    /// </remarks>
    public static void RequireObjectionRead(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || (!actor.MayHighestClassification() && !actor.IsOnlyReader()))
        {
            throw new UnauthorizedAccessException(
                "Einsprüche sieht Senior Special Agent aufwärts und die Aufsicht.");
        }
    }

    /// <summary>Require the right to decide an objection.</summary>
    /// <remarks>
    /// The write check stands before the rank one, as with the ticket and payout guards: RequireLeadership alone lets
    /// the read-only supervision and the demo principal through, and they would then mint a case number before the
    /// ReadOnlyBarrierInterceptor refuses the save. IsInternalAgent comes first because a signed-in citizen carries
    /// no rank claim at all.
    /// </remarks>
    public static void RequireObjectionHandling(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException("Einsprüche entscheidet nur die Führung.");
        }
    }

    /// <summary>Require the right to write a template for citizen-facing messages.</summary>
    /// <remarks>
    /// The write check stands before the rank one, same as the ticket and payout guards: RequireLeadership alone lets
    /// the read-only supervision and the demo principal through, and they would then edit the text every citizen gets
    /// until the ReadOnlyBarrierInterceptor refuses the save. Reading a template needs no guard at all — it is agency
    /// boilerplate, and the automatic confirmation is read while a citizen, not an agent, is acting.
    /// </remarks>
    public static void RequirePublicTemplateWrite(ClaimsPrincipal actor)
    {
        if (!actor.IsInternalAgent() || !actor.MayWrite() || !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException("Öffentliche Vorlagen pflegt nur die Führung.");
        }
    }

    /// <summary>Require HRB or leadership, used by the career requirements.</summary>
    public static void RequireHrbOrLeadership(ClaimsPrincipal actor)
    {
        if (!actor.IsHrbOrLeadership())
        {
            throw new UnauthorizedAccessException(
                "Diese Aktion ist der Administration Division und der Führung vorbehalten.");
        }
    }

    /// <summary>Require the right to change a running test attempt (extend, reset).</summary>
    /// <remarks>
    /// The write check matters: RequireStaffing alone lets the read-only supervision
    /// and the demo principal through — the demo principal carries HRB and Director — and these paths write via
    /// ExecuteUpdateAsync, which the ReadOnlyBarrierInterceptor never sees. One call, because every member of
    /// IBewerbungTestService may carry exactly one guard.
    /// </remarks>
    public static void RequireTestAttemptWrite(ClaimsPrincipal actor)
    {
        if (!actor.MayStaffingWrite())
        {
            throw new UnauthorizedAccessException(StaffingDenied);
        }
    }

    /// <summary>Require the right to decide an application (accept, reject, close, security verdict).</summary>
    /// <remarks>
    /// The write check matters: RequireStaffing alone lets the read-only supervision
    /// and the demo principal through — the demo principal carries HRB and Director — and such a decision then
    /// imposes the recruitment ban as a follow-up write, which fails on its own and leaves a rejection unbanned.
    /// </remarks>
    public static void RequireRecruitingDecision(ClaimsPrincipal actor)
    {
        if (!actor.MayStaffingWrite())
        {
            throw new UnauthorizedAccessException(StaffingDenied);
        }
    }

    /// <summary>Require an account that may act in the applicant portal (applicant, or a partner who applies).</summary>
    public static void RequireApplicant(ClaimsPrincipal actor)
    {
        if (!actor.MayApply())
        {
            throw new UnauthorizedAccessException(
                "Diese Aktion ist nur für Bewerber verfügbar.");
        }
    }

    /// <summary>Require an internal agent who may write, for building and presenting presentations.</summary>
    /// <remarks>Ownership and group membership are the service's checks; this shuts out partners, the read-only
    /// supervision and the demo principal before anything is read.</remarks>
    public static void RequirePresentationWrite(ClaimsPrincipal actor)
    {
        if (!actor.MayWrite() || !actor.IsInternalAgent())
        {
            throw new UnauthorizedAccessException(
                "Präsentationen erstellen und vorführen können nur aktive interne Agenten.");
        }
    }

    /// <summary>Require an internal agent who may write, for taking an assigned internal test.</summary>
    /// <remarks>Ownership of the assignment is the service's check; this only shuts out partners, the read-only
    /// supervision and the demo principal, whose answers could not be saved anyway.</remarks>
    public static void RequireTestTaker(ClaimsPrincipal actor)
    {
        if (!actor.MayWrite() || !actor.IsInternalAgent())
        {
            throw new UnauthorizedAccessException(
                "Interne Tests können nur aktive interne Agenten ablegen.");
        }
    }

    /// <summary>Require an account that may use the citizen area; every signed-in account qualifies, not only Civilian.</summary>
    public static void RequireCitizenPortal(ClaimsPrincipal actor)
    {
        if (!actor.MayUseCitizenPortal())
        {
            throw new UnauthorizedAccessException(
                "Der Bürgerbereich steht nur angemeldeten Konten zur Verfügung.");
        }
    }

    /// <summary>Require the right to act as a private person in the citizen area: every signed-in account except the demo visitor.</summary>
    /// <remarks>
    /// Deliberately looser than <see cref="RequireWriteAccess"/>: what an account files out of its own civilian
    /// identity — the identity itself, its tickets and its tips — is not a write into the record stock, so the
    /// partner and the read-only supervision are both in. The objection keeps the write guard, because it is a
    /// remedy against a notice naming the citizen.
    /// </remarks>
    public static void RequireCitizenSubmission(ClaimsPrincipal actor)
    {
        if (!actor.MayCitizenSubmit())
        {
            throw new UnauthorizedAccessException(
                "Nur-Lese-Modus: Einreichungen sind in dieser Rolle nicht möglich.");
        }
    }
}
