using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Administration;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Services;

// Scoped AppDbContext injected directly to share UserManager's context (writes only).
public class AgentManagementService(
    UserManager<Agent> userManager,
    AppDbContext db,
    IDbContextFactory<AppDbContext> dbFactory,
    INotificationService notifications,
    IDiscordWebhookService discord,
    IConfiguration configuration,
    IAgentAvatarStorageService avatars,
    IPublicLeadershipPhotoStorageService leadershipPhotos,
    IDiscordRoleSyncQueue roleSync,
    PartnerReleaseGeneration? partnerRelease = null) : IAgentManagementService
{
    private static readonly SemaphoreSlim BadgeNumberGate = new(1, 1);

    public async Task<List<Agent>> GetPendingAsync(CancellationToken cancellationToken = default)
    {
        await using var readDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await readDb.Users.AsNoTracking().Where(a => a.Status == AgentStatus.Pending)
            .OrderBy(a => a.RegisteredAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Agent>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var readDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        // applicants and citizens are not agents; they live in recruiting and the public area, never in agent rosters
        return await readDb.Users.AsNoTracking()
            .Where(a => a.Status != AgentStatus.Applicant && a.Status != AgentStatus.Civilian)
            .OrderByDescending(a => a.Status == AgentStatus.Pending)
            .ThenBy(a => a.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Agent>> GetSelectableAsync(CancellationToken cancellationToken = default)
    {
        await using var readDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await readDb.Users.AsNoTracking().OnlySelectable()
            .OrderBy(a => a.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Agent>> GetSelectableOrLeftAsync(CancellationToken cancellationToken = default)
    {
        await using var readDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await readDb.Users.AsNoTracking().OnlySelectableOrLeft()
            .OrderBy(a => a.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<Agent?> FindAsync(string agentId, CancellationToken cancellationToken = default)
    {
        await using var readDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await readDb.Users.AsNoTracking().FirstOrDefaultAsync(a => a.Id == agentId, cancellationToken);
    }

    public async Task<List<string>> GetAvailableBadgeNumbersAsync(string agentId, CancellationToken cancellationToken = default)
    {
        await using var readDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        var assigned = await AssignedBadgeNumbers(readDb, agentId)
            .ToListAsync(cancellationToken);
        var target = await readDb.Users.AsNoTracking()
            .Where(a => a.Id == agentId)
            .Select(a => new { a.BadgeNumber, a.PendingBadgeNumber })
            .SingleOrDefaultAsync(cancellationToken);

        var taken = assigned
            .SelectMany(a => new[] { a.BadgeNumber, a.PendingBadgeNumber })
            .Select(BadgeNumbers.Normalize)
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var options = BadgeNumbers.All.Where(x => !taken.Contains(x)).ToList();

        if (target is not null)
        {
            foreach (var value in new[] { target.BadgeNumber, target.PendingBadgeNumber })
            {
                var normalized = BadgeNumbers.Normalize(value);
                if (normalized is not null && !options.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                {
                    options.Add(normalized);
                }
            }
        }

        return options;
    }

    public async Task ReleaseAsync(string agentId, Rank rank, Division division, bool isHRB, bool confirmOverLimit, ClaimsPrincipal actor,
        string? mentorId = null, Department? department = null)
    {
        // The page was the only gate. Releasing an account hands out a rank - up to Director - and the socket
        // takes whatever it is sent, so the check has to sit here, where every path through it passes.
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);
        RequireUnitsFitRank(rank, division, isHRB);

        var agent = await GetOrThrow(agentId);
        await RequireMayAssignAsync(actor, DivisionRules.Normalize(rank, division), agent.Rank, rank);
        var departmentAfter = DepartmentAfter(agent, rank, department, actor);
        var after = new OrgUnit(DivisionRules.Normalize(rank, division), DivisionRules.IsBoard(rank));
        await RequireSeatAsync(agent, after, counts: !agent.IsTeamLead && agent.PartnerAgency is null, confirmOverLimit);
        var mentor = await ProbationRules.RequireMentorAsync(db, agent.Id, mentorId);

        var altRank = agent.Rank;
        agent.Status = AgentStatus.Active;
        agent.Rank = rank;
        DivisionRules.Apply(agent, division);
        agent.Department = departmentAfter;
        agent.IsHRB = isHRB;
        agent.ReleasedAt = DateTime.UtcNow;
        agent.ReleasedById = actor.GetAgentId();
        agent.BlockedReason = null;

        // no old grants
        await ClearanceGrantService.EndAllInSaveAsync(db, agent, actor);
        HistoryEntryAdd(agent.Id, altRank, rank, actor, "Erstmalige Freigabe");
        await ProbationRules.OpenAsync(db, agent.Id, mentor, agent.ReleasedAt.Value);
        Audit(agent, AuditAction.Modified, actor,
            $"Freigegeben als {rank} ({DivisionRules.Label(after)}{DepartmentNote(departmentAfter)}){(isHRB ? " (Administration Division)" : "")}");
        await Save(agent, newStamp: true);

        // notify agent
        try { await notifications.NotifyAsync(agent.Id, NotificationType.Account, "Dein Account wurde freigegeben.", "/"); }
        catch { /* best effort */ }
        await NotifyMentorAsync(mentor, agent);
    }

    public async Task ReleaseAsPartnerAsync(string agentId, string partnerUnitId, bool isUnitLead, ClaimsPrincipal actor)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        var agent = await GetOrThrow(agentId);
        var unit = await AssignUnitAsync(agent, partnerUnitId, isUnitLead);
        agent.Status = AgentStatus.Active;
        // partners hold no internal rank/flags
        agent.Rank = null;
        DivisionRules.Clear(agent);
        agent.IsHRB = false;
        agent.IsTeamLead = false;
        agent.IsAdmin = false;
        agent.ReleasedAt = DateTime.UtcNow;
        agent.ReleasedById = actor.GetAgentId();
        agent.BlockedReason = null;

        // no old grants
        await ClearanceGrantService.EndAllInSaveAsync(db, agent, actor);
        Audit(agent, AuditAction.Modified, actor, $"Als Partner freigegeben ({UnitLabel(unit, isUnitLead)})");
        await Save(agent, newStamp: true);

        try { await notifications.NotifyAsync(agent.Id, NotificationType.Account, "Dein Partner-Zugang wurde freigegeben.", "/"); }
        catch { /* best effort */ }
    }

    public async Task RejectAsync(string agentId, string reason, ClaimsPrincipal actor)
    {
        // same reason as the release above: this one blocks an account, and it had no check at all
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        var agent = await GetOrThrow(agentId);
        agent.Status = AgentStatus.Blocked;
        agent.BlockedReason = string.IsNullOrWhiteSpace(reason) ? "Registrierung abgelehnt" : reason;

        Audit(agent, AuditAction.Modified, actor, $"Registrierung abgelehnt: {agent.BlockedReason}");
        await Save(agent, newStamp: true);
    }

    public async Task PromoteApplicantToAgentAsync(string applicantUserId, Rank rank, Division division, bool isHRB, bool confirmOverLimit, ClaimsPrincipal actor,
        string? mentorId = null, Department? department = null)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);
        RequireUnitsFitRank(rank, division, isHRB);

        var agent = await GetOrThrow(applicantUserId);
        await RequireMayAssignAsync(actor, DivisionRules.Normalize(rank, division), agent.Rank, rank);
        // a partner applies without ever leaving status Active, so it arrives here as an Active account with an
        // agency rather than as an Applicant; the partner role ends with the same save that hands out the rank.
        // The application has to exist: status Applicant is the applicant's own proof of having gone through
        // recruiting, and without this the panel would convert any partner at all.
        bool partnerJoining = agent.Status == AgentStatus.Active && agent.PartnerAgency is not null
            && await db.Bewerbungen.AnyAsync(b => b.ApplicantUserId == applicantUserId);
        if (agent.Status != AgentStatus.Applicant && !partnerJoining)
        {
            throw new InvalidOperationException("Nur Bewerber können hochgestuft werden.");
        }
        var departmentAfter = DepartmentAfter(agent, rank, department, actor);
        var mentor = await ProbationRules.RequireMentorAsync(db, agent.Id, mentorId);
        var after = new OrgUnit(DivisionRules.Normalize(rank, division), DivisionRules.IsBoard(rank));
        await RequireSeatAsync(agent, after, counts: !agent.IsTeamLead, confirmOverLimit);

        var altRank = agent.Rank;
        agent.Status = AgentStatus.Active;
        agent.PartnerAgency = null;
        agent.PartnerRank = null;
        agent.PartnerUnitId = null;
        agent.IsPartnerUnitLead = false;
        agent.Rank = rank;
        DivisionRules.Apply(agent, division);
        agent.Department = departmentAfter;
        agent.IsHRB = isHRB;
        agent.ReleasedAt = DateTime.UtcNow;
        agent.ReleasedById = actor.GetAgentId();
        agent.BlockedReason = null;

        // no old grants
        await ClearanceGrantService.EndAllInSaveAsync(db, agent, actor);
        HistoryEntryAdd(agent.Id, altRank, rank, actor, "Aus Bewerbung hochgestuft");
        await ProbationRules.OpenAsync(db, agent.Id, mentor, agent.ReleasedAt.Value);
        Audit(agent, AuditAction.Modified, actor,
            $"Bewerber hochgestuft als {rank} ({DivisionRules.Label(after)}{DepartmentNote(departmentAfter)}){(isHRB ? " (Administration Division)" : "")}");
        await Save(agent, newStamp: true);

        try { await notifications.NotifyAsync(agent.Id, NotificationType.Account, "Dein FIB-Zugang wurde freigeschaltet.", "/"); }
        catch { /* best effort */ }
        await NotifyMentorAsync(mentor, agent);
    }

    private async Task NotifyMentorAsync(string? mentorId, Agent agent)
    {
        if (mentorId is null)
        {
            return;
        }
        try { await notifications.NotifyAsync(mentorId, NotificationType.Account, $"Du bist Pate von {agent.Codename}.", ProbationRules.Route(agent.Id)); }
        catch { /* best effort */ }
    }

    public async Task<Agent> StartApplicationAsync(string userId, CancellationToken cancellationToken = default)
    {
        // no actor guard: the account holder acts on itself, and the caller is the verified Discord callback
        var agent = await GetOrThrow(userId, cancellationToken);
        if (agent.Status != AgentStatus.Civilian)
        {
            throw new InvalidOperationException("Nur Bürgerkonten können eine Bewerbung starten.");
        }

        agent.Status = AgentStatus.Applicant;

        // only the {field:[old,new]} shape renders in the audit viewer; a free-text hint would show as "—"
        Audit(agent, AuditAction.Modified, agent.Id, agent.DiscordUsername ?? agent.Id,
            JsonSerializer.Serialize(ManualAudit.Change("Status", "Bürger", "Bewerber")));
        // new stamp so a session open elsewhere stops claiming citizen status
        await Save(agent, newStamp: true);
        return agent;
    }

    public async Task MasterDataChangeAsync(string agentId, string? realName, string codename, string? badgeNumber, ClaimsPrincipal actor)
    {
        Permission.RequireWriteAccess(actor);
        codename = codename?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(codename))
        {
            throw new InvalidOperationException("Der Codename darf nicht leer sein.");
        }

        // This writes another agent's codename, real name and badge straight through, without the request the
        // rest of the workforce goes over. Both callers already gate on leadership; the socket did not.
        Permission.RequireLeadership(actor);

        await BadgeNumberGate.WaitAsync();
        try
        {
            var agent = await GetOrThrow(agentId);
            var normalizedBadgeNumber = BadgeNumbers.Normalize(badgeNumber);
            await ValidateBadgeNumberAsync(agent, normalizedBadgeNumber, allowLegacyValue: true);
            agent.RealName = string.IsNullOrWhiteSpace(realName) ? null : realName.Trim();
            agent.Codename = codename;
            agent.BadgeNumber = normalizedBadgeNumber;
            PendingNameChangeEmpty(agent);

            Audit(agent, AuditAction.Modified, actor, $"Stammdaten geändert (Codename: {agent.Codename})");
            await Save(agent, newStamp: true); // refresh claims
        }
        finally
        {
            BadgeNumberGate.Release();
        }
    }

    public async Task NameChangeRequestAsync(string agentId, string? realName, string codename, string? badgeNumber, ClaimsPrincipal actor)
    {
        Permission.RequireWriteAccess(actor);
        codename = codename?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(codename))
        {
            throw new InvalidOperationException("Der Codename darf nicht leer sein.");
        }

        await BadgeNumberGate.WaitAsync();
        try
        {
            var agent = await GetOrThrow(agentId);
            var normalizedBadgeNumber = BadgeNumbers.Normalize(badgeNumber);
            await ValidateBadgeNumberAsync(agent, normalizedBadgeNumber, allowLegacyValue: true);
            agent.PendingCodename = codename;
            agent.PendingRealName = string.IsNullOrWhiteSpace(realName) ? null : realName.Trim();
            agent.PendingBadgeNumber = normalizedBadgeNumber;
            agent.NameChangeRequestedAt = DateTime.UtcNow;

            Audit(agent, AuditAction.Modified, actor, $"Namensänderung beantragt (Codename: {codename})");
            await Save(agent, newStamp: false);
        }
        finally
        {
            BadgeNumberGate.Release();
        }
    }

    public async Task<List<Agent>> GetPendingNameChangesAsync(CancellationToken cancellationToken = default)
    {
        await using var readDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await readDb.Users.AsNoTracking().Where(a => a.NameChangeRequestedAt != null)
            .OrderBy(a => a.NameChangeRequestedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task NameChangeApproveAsync(string agentId, ClaimsPrincipal actor)
    {
        // write guard before the gate: a refused actor must not take the process-wide lock
        Permission.RequireWriteAccess(actor);
        Agent agent;
        await BadgeNumberGate.WaitAsync();
        try
        {
            agent = await GetOrThrow(agentId);
            if (agent.NameChangeRequestedAt is null)
            {
                throw new InvalidOperationException("Für diesen Agent liegt kein Namensänderungs-Antrag vor.");
            }

            var pendingBadgeNumber = BadgeNumbers.Normalize(agent.PendingBadgeNumber);
            await ValidateBadgeNumberAsync(agent, pendingBadgeNumber, allowLegacyValue: true, ownValueIsPending: false);

            agent.Codename = agent.PendingCodename ?? string.Empty;
            agent.RealName = agent.PendingRealName;
            agent.BadgeNumber = pendingBadgeNumber;
            PendingNameChangeEmpty(agent);

            Audit(agent, AuditAction.Modified, actor, $"Namensänderung genehmigt (Codename: {agent.Codename})");
            await Save(agent, newStamp: true);
        }
        finally
        {
            BadgeNumberGate.Release();
        }

        try { await notifications.NotifyAsync(agent.Id, NotificationType.Account, "Deine Namensänderung wurde genehmigt.", "/profil"); }
        catch { /* best effort */ }
    }

    public async Task NameChangeRejectAsync(string agentId, string reason, ClaimsPrincipal actor)
    {
        // write guard before the reads: the barrier would only refuse at the save
        Permission.RequireWriteAccess(actor);
        var agent = await GetOrThrow(agentId);
        if (agent.NameChangeRequestedAt is null)
        {
            throw new InvalidOperationException("Für diesen Agent liegt kein Namensänderungs-Antrag vor.");
        }

        var requestedCodename = agent.PendingCodename;
        PendingNameChangeEmpty(agent);

        var hint = string.IsNullOrWhiteSpace(reason) ? "ohne Angabe" : reason.Trim();
        Audit(agent, AuditAction.Modified, actor,
            $"Namensänderung abgelehnt (beantragter Codename: {requestedCodename}): {hint}");
        await Save(agent, newStamp: false);

        try { await notifications.NotifyAsync(agent.Id, NotificationType.Account, "Deine Namensänderung wurde abgelehnt.", "/profil"); }
        catch { /* best effort */ }
    }

    public async Task AvatarSetAsync(string agentId, Stream content, string contentType, long sizeBytes,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        // own picture only; leadership moderates through AvatarRemoveAsync, it never uploads for someone else
        if (agentId != actor.GetAgentId())
        {
            throw new UnauthorizedAccessException("Ein Profilbild kann nur für das eigene Konto gesetzt werden.");
        }
        if (!avatars.IsAllowedType(contentType ?? string.Empty))
        {
            throw new InvalidOperationException("Nur Bilddateien (JPG, PNG, WebP, GIF) sind als Profilbild erlaubt.");
        }
        if (sizeBytes > avatars.MaxBytes)
        {
            throw new InvalidOperationException($"Das Profilbild ist zu groß (max. {avatars.MaxBytes / (1024 * 1024)} MB).");
        }

        var agent = await GetOrThrow(agentId);
        var fileName = await avatars.SaveAsync(content, contentType!, cancellationToken);

        string? obsoleteActive = null;
        string? obsoleteStaged;
        if (actor.IsLeadership())
        {
            // leadership edits its own master data instantly; the picture follows that precedent
            obsoleteActive = agent.AvatarFileName;
            AvatarPendingEmpty(agent, out obsoleteStaged);
            agent.AvatarFileName = fileName;
            agent.AvatarContentType = contentType;
            Audit(agent, AuditAction.Modified, actor, "Profilbild gesetzt");
        }
        else
        {
            obsoleteStaged = agent.PendingAvatarFileName;
            agent.PendingAvatarFileName = fileName;
            agent.PendingAvatarContentType = contentType;
            agent.AvatarRequestedAt = DateTime.UtcNow;
            Audit(agent, AuditAction.Modified, actor, "Profilbild beantragt");
        }

        await Save(agent, newStamp: false); // no claim carries the picture, so no forced re-login

        // only after the row committed, or a failed save would leave a dangling reference
        AvatarFileDelete(obsoleteActive);
        AvatarFileDelete(obsoleteStaged);
    }

    public async Task AvatarRemoveAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        if (agentId != actor.GetAgentId() && !actor.IsLeadership())
        {
            throw new UnauthorizedAccessException("Fremde Profilbilder darf nur die Führung entfernen.");
        }

        var agent = await GetOrThrow(agentId);
        var active = agent.AvatarFileName;
        agent.AvatarFileName = null;
        agent.AvatarContentType = null;
        AvatarPendingEmpty(agent, out var staged);

        Audit(agent, AuditAction.Modified, actor, "Profilbild entfernt");
        await Save(agent, newStamp: false);

        AvatarFileDelete(active);
        AvatarFileDelete(staged);
    }

    public async Task LookSetAsync(string agentId, PersonLook? look, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        if (!StaffRights.MaySetLook(actor, agentId))
        {
            throw new UnauthorizedAccessException("Das Aussehen anderer Agenten ändern nur die Führung und die Administration Division.");
        }

        var agent = await GetOrThrow(agentId, cancellationToken);
        agent.Look = PersonLook.Stored(look);
        Audit(agent, AuditAction.Modified, actor, "Aussehen geändert");
        await Save(agent, newStamp: false);
    }

    public async Task<List<Agent>> GetPendingAvatarsAsync(CancellationToken cancellationToken = default)
    {
        await using var readDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await readDb.Users.AsNoTracking().Where(a => a.PendingAvatarFileName != null)
            .OrderBy(a => a.AvatarRequestedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task AvatarApproveAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        var agent = await GetOrThrow(agentId);
        if (agent.PendingAvatarFileName is null)
        {
            throw new InvalidOperationException("Für diesen Agent liegt kein Profilbild zur Freigabe vor.");
        }

        var obsolete = agent.AvatarFileName;
        agent.AvatarFileName = agent.PendingAvatarFileName;
        agent.AvatarContentType = agent.PendingAvatarContentType;
        AvatarPendingEmpty(agent, out _);

        Audit(agent, AuditAction.Modified, actor, "Profilbild genehmigt");
        await Save(agent, newStamp: false);

        AvatarFileDelete(obsolete);

        try { await notifications.NotifyAsync(agent.Id, NotificationType.Account, "Dein Profilbild wurde genehmigt.", "/profil"); }
        catch { /* best effort */ }
    }

    public async Task AvatarRejectAsync(string agentId, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        var agent = await GetOrThrow(agentId);
        if (agent.PendingAvatarFileName is null)
        {
            throw new InvalidOperationException("Für diesen Agent liegt kein Profilbild zur Freigabe vor.");
        }

        AvatarPendingEmpty(agent, out var staged);

        var hint = string.IsNullOrWhiteSpace(reason) ? "ohne Angabe" : reason.Trim();
        Audit(agent, AuditAction.Modified, actor, $"Profilbild abgelehnt: {hint}");
        await Save(agent, newStamp: false);

        AvatarFileDelete(staged);

        try { await notifications.NotifyAsync(agent.Id, NotificationType.Account, "Dein Profilbild wurde abgelehnt.", "/profil"); }
        catch { /* best effort */ }
    }

    public async Task<Agent?> FindByAvatarFileAsync(string fileName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }
        await using var readDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await readDb.Users.AsNoTracking()
            .FirstOrDefaultAsync(a => a.AvatarFileName == fileName || a.PendingAvatarFileName == fileName, cancellationToken);
    }

    public async Task RankChangeAsync(string agentId, Rank rank, bool confirmOverLimit, ClaimsPrincipal actor, Department? department = null,
        string? evaluationOverride = null)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        var agent = await GetOrThrow(agentId);
        var alt = agent.Rank;
        var before = DivisionRules.Of(agent);
        var home = before.Home;
        // fine gate, the socket takes any rank
        await RequireMayAssignAsync(actor, home, alt, rank);
        await PersonalRelationRules.RequireNotRelatedAsync(db, actor, agent.Id);
        await DisciplinaryRules.RequireNoOpenProceedingAsync(db, agent.Id, alt, rank);
        var lifted = await RequireEvaluatedAsync(actor, agent.Id, alt, rank, evaluationOverride);
        var departmentBefore = agent.Department;
        var departmentAfter = DepartmentAfter(agent, rank, department, actor);
        await RequireRankSeatAsync(agent, before, rank, confirmOverLimit);
        agent.Rank = rank;
        DivisionRules.Apply(agent, home);
        agent.Department = departmentAfter;
        var lost = UnitsFollowRank(agent, home, departmentBefore);
        TransferEntryAdd(agent.Id, home, agent.Division, actor, null);

        if (alt != rank)
        {
            HistoryEntryAdd(agent.Id, alt, rank, actor, "Rangänderung");
        }
        Audit(agent, AuditAction.Modified, actor,
            $"Dienstgrad {alt?.ToString() ?? "—"} → {rank}{DepartmentAssigned(departmentBefore, departmentAfter)}{lost}{lifted}");
        await Save(agent, newStamp: true);
    }

    private async Task<string?> RequireEvaluatedAsync(ClaimsPrincipal actor, string agentId, Rank? from, Rank to, string? overrideReason)
        => await EvaluationRules.RequirePromotableAsync(db, await PromotionStanding.ReadAsync(db.Users, actor), agentId, from, to, overrideReason);

    public async Task SetPartnerUnitAsync(string agentId, string partnerUnitId, bool isUnitLead, ClaimsPrincipal actor)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        var agent = await GetOrThrow(agentId);
        if (agent.PartnerAgency is not { } agency)
        {
            throw new InvalidOperationException("Dieser Account ist kein Partner-Konto.");
        }
        var unit = await db.PartnerUnits.FirstOrDefaultAsync(u => u.Id == partnerUnitId)
            ?? throw new InvalidOperationException("Diese Einheit gibt es nicht.");
        if (unit.Agency != agency)
        {
            throw new InvalidOperationException("Die Behörde wechselt man über „Zugehörigkeit ändern“.");
        }
        await AssignUnitAsync(agent, partnerUnitId, isUnitLead);

        Audit(agent, AuditAction.Modified, actor, $"Partner-Einheit → {UnitLabel(unit, isUnitLead)}");
        await Save(agent, newStamp: true);
    }

    /// <summary>Puts the account into a live unit; agency and the old tier follow the unit.</summary>
    private async Task<PartnerUnit> AssignUnitAsync(Agent agent, string partnerUnitId, bool isUnitLead)
    {
        var unit = await db.PartnerUnits.FirstOrDefaultAsync(u => u.Id == partnerUnitId)
            ?? throw new InvalidOperationException("Diese Einheit gibt es nicht.");
        agent.PartnerAgency = unit.Agency;
        agent.PartnerUnitId = unit.Id;
        agent.IsPartnerUnitLead = isUnitLead;
        // an older build reads the tier
        agent.PartnerRank = unit.LegacyRank;
        return unit;
    }

    private static string UnitLabel(PartnerUnit unit, bool isUnitLead)
        => PartnerUnitDisplay.Full(unit.Agency, unit.Name) + (isUnitLead ? ", Leitung" : string.Empty);

    public async Task ConvertToPartnerAsync(string agentId, string partnerUnitId, bool isUnitLead, ClaimsPrincipal actor)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        var agent = await GetOrThrow(agentId);
        // the switch strips the rank; a partner changing agency holds none
        if (agent.Rank is { } fromRank)
        {
            PromotionRules.RequireMayConvertToPartner(
                await PromotionStanding.ReadAsync(db.Users, actor), DivisionRules.Of(agent).Home, fromRank);
        }
        if (agent.Status != AgentStatus.Active)
        {
            throw new InvalidOperationException("Die Zugehörigkeit kann nur für aktive Konten geändert werden.");
        }

        // guard admin strip
        if (agent.IsAdmin)
        {
            if (actor.GetAgentId() == agentId)
            {
                throw new InvalidOperationException("Du kannst deine eigene Zugehörigkeit hier nicht ändern.");
            }
            if (await db.Users.CountAsync(u => u.IsAdmin) <= 1)
            {
                throw new InvalidOperationException("Der letzte verbliebene Admin kann nicht zu einem Partner umgewandelt werden.");
            }
        }

        var unit = await AssignUnitAsync(agent, partnerUnitId, isUnitLead);
        agent.Rank = null;
        DivisionRules.Clear(agent);
        agent.IsHRB = false;
        agent.IsTeamLead = false;
        agent.IsAdmin = false;
        await ClearanceGrantService.EndAllInSaveAsync(db, agent, actor);

        Audit(agent, AuditAction.Modified, actor, $"Zugehörigkeit → Partner ({UnitLabel(unit, isUnitLead)})");
        await Save(agent, newStamp: true);

        try { await notifications.NotifyAsync(agent.Id, NotificationType.Account, "Deine Zugehörigkeit wurde auf einen Partner-Zugang umgestellt.", "/"); }
        catch { /* best effort */ }
    }

    public async Task ConvertToInternalAsync(string agentId, Rank rank, bool confirmOverLimit, ClaimsPrincipal actor, Department? department = null)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        var agent = await GetOrThrow(agentId);
        var standing = await PromotionStanding.ReadAsync(db.Users, actor);
        // first release
        var division = PromotionRules.ReleaseDivision(standing);
        DivisionRules.RequireMayHold(division, rank);
        PromotionRules.RequireMayAssign(standing, DivisionRules.Normalize(rank, division), agent.Rank, rank);
        await PersonalRelationRules.RequireNotRelatedAsync(db, actor, agent.Id);
        await DisciplinaryRules.RequireNoOpenProceedingAsync(db, agent.Id, null, rank);
        if (agent.Status != AgentStatus.Active)
        {
            throw new InvalidOperationException("Die Zugehörigkeit kann nur für aktive Konten geändert werden.");
        }
        if (agent.PartnerAgency is null)
        {
            throw new InvalidOperationException("Dieser Account ist bereits ein interner FIB-Agent.");
        }
        var departmentAfter = DepartmentAfter(agent, rank, department, actor);
        var after = new OrgUnit(DivisionRules.Normalize(rank, division), DivisionRules.IsBoard(rank));
        await RequireSeatAsync(agent, after, counts: !agent.IsTeamLead, confirmOverLimit);

        agent.PartnerAgency = null;
        agent.PartnerRank = null;
        agent.PartnerUnitId = null;
        agent.IsPartnerUnitLead = false;
        agent.Rank = rank;
        // moving on from the start division is a division change
        DivisionRules.Apply(agent, division);
        agent.Department = departmentAfter;
        // the inactivity radar starts counting from here
        agent.ActiveSinceAt = DateTime.UtcNow;

        HistoryEntryAdd(agent.Id, null, rank, actor, "Von Partner zu intern");
        Audit(agent, AuditAction.Modified, actor,
            $"Zugehörigkeit → intern FIB ({rank}, {DivisionRules.Label(DivisionRules.Of(agent))}{DepartmentNote(departmentAfter)})");
        await Save(agent, newStamp: true);

        try { await notifications.NotifyAsync(agent.Id, NotificationType.Account, "Deine Zugehörigkeit wurde auf einen internen FIB-Zugang umgestellt.", "/"); }
        catch { /* best effort */ }
    }

    public async Task PromotionDecideAsync(string requestId, bool approved, string? note, bool confirmOverLimit, ClaimsPrincipal actor,
        Department? department = null, string? evaluationOverride = null)
    {
        Permission.RequirePromotionDecide(actor);
        var reason = note.TrimToNull();
        if (reason?.Length > PromotionRules.MaxDecisionNoteLength)
        {
            throw new InvalidOperationException($"Der Grund darf höchstens {PromotionRules.MaxDecisionNoteLength} Zeichen lang sein.");
        }

        var request = await db.AgentPromotionRequests.FirstOrDefaultAsync(a => a.Id == requestId)
            ?? throw new InvalidOperationException($"Beförderungsantrag '{requestId}' nicht gefunden.");
        if (request.Status != PromotionStatus.Requested)
        {
            throw new InvalidOperationException("Über diesen Antrag wurde bereits entschieden.");
        }

        var agent = await GetOrThrow(request.AgentId);
        var before = DivisionRules.Of(agent);
        // fine gate, before any mutation
        await RequireMayAssignAsync(actor, before.Home, agent.Rank, request.TargetRank);
        await PersonalRelationRules.RequireNotRelatedAsync(db, actor, agent.Id);
        var departmentBefore = agent.Department;
        Department? departmentAfter = null;
        string? lifted = null;
        if (approved)
        {
            await DisciplinaryRules.RequireNoOpenProceedingAsync(db, agent.Id, agent.Rank, request.TargetRank);
            lifted = await RequireEvaluatedAsync(actor, agent.Id, agent.Rank, request.TargetRank, evaluationOverride);
            departmentAfter = DepartmentAfter(agent, request.TargetRank, department, actor);
            await RequireRankSeatAsync(agent, before, request.TargetRank, confirmOverLimit);
        }

        request.Status = approved ? PromotionStatus.Approved : PromotionStatus.Rejected;
        request.DeciderName = actor.GetCodename();
        request.DecidedAt = DateTime.UtcNow;
        request.DecisionNote = reason;
        if (approved)
        {
            var alt = agent.Rank;
            var home = DivisionRules.Of(agent).Home;
            agent.Rank = request.TargetRank;
            DivisionRules.Apply(agent, home);
            agent.Department = departmentAfter;
            if (alt != request.TargetRank)
            {
                HistoryEntryAdd(agent.Id, alt, request.TargetRank, actor, PromotionRules.HistoryLabel(alt, request.TargetRank));
            }
            // units follow rank
            var lost = UnitsFollowRank(agent, home, departmentBefore);
            TransferEntryAdd(agent.Id, home, agent.Division, actor, null);
            Audit(agent, AuditAction.Modified, actor,
                $"{PromotionRules.HistoryLabel(alt, request.TargetRank)} genehmigt: {alt?.ToString() ?? "—"} → {request.TargetRank}{DepartmentAssigned(departmentBefore, departmentAfter)}{lost}{lifted}");
            await Save(agent, newStamp: true);

            // a request may also lower the rank, and that is no news for a channel
            if (alt is null || request.TargetRank > alt)
            {
                await AnnouncePromotionAsync(agent, alt, request, actor);
            }
        }
        else
        {
            Audit(agent, AuditAction.Modified, actor,
                $"Beförderungsantrag abgelehnt (Ziel: {request.TargetRank})");
            // request only, no claims refresh
            await db.SaveChangesAsync();
        }
    }

    /// <summary>Bell for the promoted agent and the card in the promotion channel; after the commit, never undoes it.</summary>
    private async Task AnnouncePromotionAsync(Agent agent, Rank? from, AgentPromotionRequest request, ClaimsPrincipal actor)
    {
        var href = $"/personal/{agent.Id}?tab=befoerderungen";
        try
        {
            // bell only: the generic push of a routable type would post a second, bare notice
            await notifications.NotifyManyInAppAsync(new[] { agent.Id }, NotificationType.AgentPromoted,
                $"Du wurdest zum {RankDisplay.Name(request.TargetRank)} befördert.", href, actor.GetAgentId());
        }
        catch { /* best effort */ }
        await discord.PushPromotionAsync(agent.Id, agent.Codename, from, request.TargetRank,
            request.DecidedAt ?? DateTime.UtcNow, request.DecisionNote, request.DeciderName, href);
    }

    /// <summary>Fine rank gate of every rank write; the actor is read from the row, not the claims.</summary>
    private async Task RequireMayAssignAsync(ClaimsPrincipal actor, Division? targetDivision, Rank? fromRank, Rank toRank)
        => PromotionRules.RequireMayAssign(await PromotionStanding.ReadAsync(db.Users, actor), targetDivision, fromRank, toRank);

    /// <summary>Seat check of a rank write.</summary>
    private Task RequireRankSeatAsync(Agent agent, OrgUnit before, Rank rank, bool confirmOverLimit)
        => RequireSeatAsync(agent, new OrgUnit(DivisionRules.Normalize(rank, before.Home), DivisionRules.IsBoard(rank)),
            AgentSelection.IsSelectable(agent), confirmOverLimit, before);

    /// <summary>Reject a release that would hand out a division or flag the rank may not carry.</summary>
    private static void RequireUnitsFitRank(Rank rank, Division division, bool isHRB)
    {
        DivisionRules.RequireMayHold(division, rank);
        if (isHRB)
        {
            AdministrationMembershipRules.RequireMayHold(rank, "Die Administration Division");
        }
    }

    /// <summary>Department a rank write stores; outside the Administration Division it stays open on entry.</summary>
    private static Department? DepartmentAfter(Agent agent, Rank rank, Department? requested, ClaimsPrincipal actor)
    {
        var mayAssign = actor.MayStaffingWrite();
        if (requested is not null && !mayAssign)
        {
            throw new UnauthorizedAccessException(DepartmentRules.AssignDenied);
        }
        if (mayAssign && DepartmentRules.IsEntry(agent.Rank, rank))
        {
            DepartmentRules.RequireForRank(rank, agent.Department, requested);
        }
        return DepartmentRules.Normalize(rank, requested ?? agent.Department);
    }

    /// <summary>Audit fragment for the stored department.</summary>
    private static string DepartmentNote(Department? department)
        => department is { } d ? $", {DepartmentDisplay.Short(d)}" : string.Empty;

    /// <summary>Audit fragment for a newly assigned department.</summary>
    private static string DepartmentAssigned(Department? before, Department? after)
        => after is { } d && after != before ? $"; Department → {DepartmentDisplay.Short(d)}" : string.Empty;

    /// <summary>Resets division, flag and department once a rank falls below their floor.</summary>
    private static string UnitsFollowRank(Agent agent, Division? homeBefore, Department? departmentBefore = null)
    {
        var lost = new List<string>(3);
        if (homeBefore == Division.Hrt && agent.Division != Division.Hrt)
        {
            lost.Add($"Abteilung HRT → ID (Dienstgrad unter {RankDisplay.DefaultName(DivisionRules.HrtMinimumRank)})");
        }
        if (departmentBefore is not null && agent.Department is null)
        {
            lost.Add("Department entfernt");
        }
        if (agent.IsHRB && !AdministrationMembershipRules.MayHold(agent.Rank))
        {
            agent.IsHRB = false;
            lost.Add("Administration Division entfernt");
        }
        return lost.Count == 0 ? string.Empty : $"; {string.Join("; ", lost)}";
    }

    /// <summary>Count the new seat against the limit of its unit; throws unless confirmed. Runs before the first mutation, so a refusal leaves the tracked row untouched.</summary>
    private async Task RequireSeatAsync(Agent agent, OrgUnit after, bool counts, bool confirmOverLimit, OrgUnit before = default)
    {
        // no seat for an inactive account or a team lead, and no new one when the unit stays the same
        if (!counts || after.IsNone || DivisionRules.SameSeat(before, after))
        {
            return;
        }
        var taken = await DivisionRules.CountAsync(db.Users, after, agent.Id);
        DivisionRules.RequireSeat(after, taken, confirmOverLimit);
    }

    public async Task DivisionSetAsync(string agentId, Division division, bool confirmOverLimit, ClaimsPrincipal actor,
        string? transferRequestId = null)
    {
        Permission.RequireDivisionSet(actor);

        var agent = await GetOrThrow(agentId);
        if (agent.PartnerAgency is not null)
        {
            throw new InvalidOperationException("Partner-Konten gehören keiner Abteilung an.");
        }
        DivisionRules.RequireMayHold(division, agent.Rank);

        var before = DivisionRules.Of(agent);
        // the Board seat does not change with the home division, so only a non-Board move takes a division seat
        var after = new OrgUnit(division, before.IsBoard);
        await RequireSeatAsync(agent, after, counts: AgentSelection.IsSelectable(agent), confirmOverLimit, before);

        DivisionRules.Apply(agent, division);
        TransferEntryAdd(agent.Id, before.Home, agent.Division, actor, transferRequestId);

        Audit(agent, AuditAction.Modified, actor,
            $"Abteilung {DivisionRules.Label(before)} → {DivisionRules.Label(after)}{(confirmOverLimit ? " (Limit bestätigt)" : "")}");
        await Save(agent, newStamp: true);
    }

    public async Task DepartmentSetAsync(string agentId, Department? department, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);

        var agent = await GetOrThrow(agentId, cancellationToken);
        if (agent.PartnerAgency is not null)
        {
            throw new InvalidOperationException("Partner-Konten gehören keinem Department an.");
        }
        if (agent.Status != AgentStatus.Active)
        {
            throw new InvalidOperationException("Ein Department kann nur für aktive Agenten gesetzt werden.");
        }
        if (!DepartmentRules.MayHold(agent.Rank))
        {
            throw new InvalidOperationException(
                $"Ein Department gibt es nur von {RankDisplay.DefaultName(DepartmentRules.MinimumRank)} bis unter {RankDisplay.DefaultName(DepartmentRules.CeilingRank)}.");
        }
        if (department is null && DepartmentRules.IsRequired(agent.Rank))
        {
            throw new InvalidOperationException(DepartmentRules.RequiredMessage);
        }

        var before = agent.Department;
        agent.Department = department;

        Audit(agent, AuditAction.Modified, actor,
            $"Department {DepartmentRules.Label(before)} → {DepartmentRules.Label(department)}");
        // department in claim
        await Save(agent, newStamp: true);
    }

    public async Task HrbSetAsync(string agentId, bool isHRB, ClaimsPrincipal actor)
    {
        Permission.RequireLeadership(actor);
        Permission.RequireWriteAccess(actor);

        var agent = await GetOrThrow(agentId);
        if (isHRB)
        {
            AdministrationMembershipRules.RequireMayHold(agent.Rank, "Die Administration Division");
        }
        agent.IsHRB = isHRB;

        Audit(agent, AuditAction.Modified, actor, isHRB ? "Administration-Division-Flag gesetzt" : "Administration-Division-Flag entfernt");
        await Save(agent, newStamp: true);
    }

    public async Task TeamLeadSetAsync(string agentId, bool isTeamLead, ClaimsPrincipal actor)
    {
        Permission.RequireLeadership(actor);
        Permission.RequireWriteAccess(actor);

        var agent = await GetOrThrow(agentId);
        if (agent.IsTeamLead && !isTeamLead)
        {
            // selectable again: the inactivity radar starts counting from here
            agent.ActiveSinceAt = DateTime.UtcNow;
        }
        agent.IsTeamLead = isTeamLead;

        Audit(agent, AuditAction.Modified, actor,
            isTeamLead ? "Als Teamleitung markiert" : "Teamleitung-Markierung entfernt");
        await Save(agent, newStamp: true); // refresh claims
    }

    public async Task AdminSetAsync(string agentId, bool isAdmin, ClaimsPrincipal actor)
    {
        Permission.RequireAdmin(actor);

        var agent = await GetOrThrow(agentId);

        // bootstrap admins re-grant themselves on next login
        if (!isAdmin && IsBootstrapAdmin(agent.DiscordId))
        {
            throw new InvalidOperationException(
                "Bootstrap-Admins behalten ihre Admin-Rechte dauerhaft und können nicht entzogen werden.");
        }

        // guard self-lockout and last admin
        if (!isAdmin && agent.IsAdmin)
        {
            if (actor.GetAgentId() == agentId)
            {
                throw new InvalidOperationException("Du kannst dir nicht selbst die Admin-Rechte entziehen.");
            }
            if (await db.Users.CountAsync(u => u.IsAdmin) <= 1)
            {
                throw new InvalidOperationException("Der letzte verbliebene Admin kann nicht entfernt werden.");
            }
        }

        agent.IsAdmin = isAdmin;

        Audit(agent, AuditAction.Modified, actor, isAdmin ? "Admin-Rechte vergeben" : "Admin-Rechte entzogen");
        await Save(agent, newStamp: true);
    }

    public async Task BlockAsync(string agentId, string reason, ClaimsPrincipal actor)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        if (actor.GetAgentId() == agentId)
        {
            throw new InvalidOperationException("Du kannst dich nicht selbst sperren.");
        }

        var agent = await GetOrThrow(agentId);
        agent.Status = AgentStatus.Blocked;
        agent.BlockedReason = string.IsNullOrWhiteSpace(reason) ? "Notfall-Sperre" : reason;

        Audit(agent, AuditAction.Modified, actor, $"Gesperrt (Kill-Switch): {agent.BlockedReason}");
        await Save(agent, newStamp: true);
    }

    public async Task UnblockAsync(string agentId, ClaimsPrincipal actor)
    {
        Permission.RequireLeadership(actor);

        var agent = await GetOrThrow(agentId);
        if (agent.Status == AgentStatus.Terminated)
        {
            throw new InvalidOperationException(
                "Gekündigte Agenten werden über die Personalakte reaktiviert, nicht über die Entsperrung.");
        }
        agent.Status = AgentStatus.Active;
        agent.BlockedReason = null;
        // a blocked agent could not log in; the inactivity radar starts counting from here
        agent.ActiveSinceAt = DateTime.UtcNow;

        Audit(agent, AuditAction.Modified, actor, "Entsperrt");
        await Save(agent, newStamp: true);
    }

    public async Task TerminateAsync(string agentId, string reason, bool createNote, bool postDiscord,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequirePersonnelWrite(actor);

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOperationException("Eine Begründung ist für die Kündigung erforderlich.");
        }
        if (actor.GetAgentId() == agentId)
        {
            throw new InvalidOperationException("Du kannst dich nicht selbst kündigen.");
        }

        var agent = await GetOrThrow(agentId);
        await RequireMayTerminateAsync(agent, actor, cancellationToken);

        if (agent.Status == AgentStatus.Terminated)
        {
            throw new InvalidOperationException("Dieser Agent ist bereits gekündigt.");
        }
        if (agent.Status == AgentStatus.Applicant)
        {
            throw new InvalidOperationException("Bewerber werden über die Bewerbungsverwaltung abgelehnt, nicht gekündigt.");
        }
        // a bootstrap admin re-activates itself on the next login, so the termination would not stick
        if (IsBootstrapAdmin(agent.DiscordId))
        {
            throw new InvalidOperationException(
                "Bootstrap-Admins können nicht gekündigt werden (sie würden sich beim nächsten Login reaktivieren).");
        }
        if (agent.IsAdmin && await db.Users.CountAsync(u => u.IsAdmin, cancellationToken) <= 1)
        {
            throw new InvalidOperationException("Der letzte verbliebene Admin kann nicht gekündigt werden.");
        }

        var trimmed = reason.Trim();
        var actorName = actor.GetCodename();
        var subjectDisplay = string.IsNullOrWhiteSpace(agent.RealName)
            ? agent.Codename
            : $"{agent.RealName} - {agent.Codename}";

        agent.Status = AgentStatus.Terminated;
        agent.TerminatedAt = DateTime.UtcNow;
        agent.TerminatedById = actor.GetAgentId();
        agent.TerminatedByName = actorName;
        agent.TerminationReason = trimmed;
        // a dead account must not keep propping up the last-admin guard
        agent.IsAdmin = false;
        // grants end too
        await ClearanceGrantService.EndAllInSaveAsync(db, agent, actor, cancellationToken);

        if (createNote)
        {
            db.AgentNotes.Add(new AgentNote
            {
                AgentId = agent.Id,
                Kind = AgentNoteKind.Termination,
                EntryDate = agent.TerminatedAt.Value,
                Text = HtmlCleanup.Clean($"<p>{System.Net.WebUtility.HtmlEncode(trimmed)}</p>"),
                AuthorName = actorName,
            });
        }

        Audit(agent, AuditAction.Modified, actor, $"Gekündigt: {trimmed}");
        // no recruitment ban: a terminated agent may apply again
        // flushes the agent, the note and the audit row in one SaveChanges
        await Save(agent, newStamp: true);

        if (postDiscord)
        {
            try
            {
                // the termination channel, not the personnel one: its own embed, and no double post
                await discord.PushTerminationAsync(agent.Id, subjectDisplay, agent.TerminatedById,
                    actorName, agent.TerminatedAt.Value, trimmed, $"/personal/{agent.Id}", cancellationToken);
            }
            catch { /* best effort */ }
        }
    }

    public async Task TerminationRevokeAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequirePersonnelWrite(actor);

        // the gate keeps a parallel badge pick from taking the number between check and save
        await BadgeNumberGate.WaitAsync(cancellationToken);
        try
        {
            await TerminationRevokeLockedAsync(agentId, actor, cancellationToken);
        }
        finally
        {
            BadgeNumberGate.Release();
        }
    }

    private async Task TerminationRevokeLockedAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var agent = await GetOrThrow(agentId);
        await RequireMayTerminateAsync(agent, actor, cancellationToken);
        if (agent.Status != AgentStatus.Terminated)
        {
            throw new InvalidOperationException("Dieser Agent ist nicht gekündigt.");
        }

        // the number was free while terminated; whoever took it since keeps it
        var lostBadgeNumber = BadgeNumbers.Normalize(agent.BadgeNumber) is { } badge
            && await IsBadgeNumberTakenAsync(agent.Id, badge, cancellationToken)
                ? agent.BadgeNumber
                : null;
        if (lostBadgeNumber is not null)
        {
            agent.BadgeNumber = null;
        }
        if (BadgeNumbers.Normalize(agent.PendingBadgeNumber) is { } pending
            && await IsBadgeNumberTakenAsync(agent.Id, pending, cancellationToken))
        {
            agent.PendingBadgeNumber = null;
        }

        agent.Status = AgentStatus.Active;
        agent.TerminatedAt = null;
        agent.TerminatedById = null;
        agent.TerminatedByName = null;
        agent.TerminationReason = null;
        // the inactivity radar starts counting from here
        agent.ActiveSinceAt = DateTime.UtcNow;
        // a termination sets no ban, so a blacklist found here was set by hand and stays

        Audit(agent, AuditAction.Modified, actor, lostBadgeNumber is null
            ? "Kündigung zurückgenommen"
            : $"Kündigung zurückgenommen (Dienstnummer {lostBadgeNumber} inzwischen vergeben, entfernt)");
        await Save(agent, newStamp: true);
    }

    public async Task EndPartnerAccessAsync(string agentId, string reason, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        // the same gate as a termination: whoever may terminate a partner today may end the access instead
        Permission.RequirePersonnelWrite(actor);

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOperationException("Eine Begründung ist erforderlich.");
        }
        if (actor.GetAgentId() == agentId)
        {
            throw new InvalidOperationException("Du kannst deinen eigenen Partnerzugang nicht beenden.");
        }

        var agent = await GetOrThrow(agentId);
        await RequireMayTerminateAsync(agent, actor, cancellationToken);
        if (agent.Status != AgentStatus.Active || agent.PartnerAgency is null)
        {
            throw new InvalidOperationException("Nur aktive Partner-Zugänge können beendet werden.");
        }

        var trimmed = reason.Trim();
        var former = agent.PartnerUnitId is { } unitId
            && await db.PartnerUnits.FirstOrDefaultAsync(u => u.Id == unitId, cancellationToken) is { } unit
                ? PartnerUnitDisplay.Full(unit.Agency, unit.Name)
                : agent.PartnerAgency.Value.ToString();

        // back to a plain citizen: the citizen area and a new application stay open, unlike a termination.
        // The partner claims come from these fields whatever the status says, so all of them go.
        agent.Status = AgentStatus.Civilian;
        agent.PartnerAgency = null;
        agent.PartnerRank = null;
        agent.PartnerUnitId = null;
        agent.IsPartnerUnitLead = false;
        agent.Rank = null;
        DivisionRules.Clear(agent);
        agent.IsHRB = false;
        agent.IsTeamLead = false;
        agent.IsAdmin = false;

        Audit(agent, AuditAction.Modified, actor, $"Partnerzugang beendet ({former}), jetzt Bürger: {trimmed}");
        await Save(agent, newStamp: true);
    }

    public async Task<HashSet<string>> GetBlacklistedAgentIdsAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);
        var ids = await db.Bewerbungssperren.AsNoTracking()
            .Where(s => s.IsBlacklist)
            .Select(s => s.AgentId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }

    /// <summary>Termination guard: no related pair; the Administration Division without leadership rank spares leadership, admins and its own members.</summary>
    private async Task RequireMayTerminateAsync(Agent agent, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        await PersonalRelationRules.RequireNotRelatedAsync(db, actor, agent.Id, cancellationToken);
        if (actor.IsLeadership())
        {
            return;
        }
        if (agent.IsAdmin || agent.Rank is >= RankRules.LeadershipFloor || agent.IsHRB)
        {
            throw new UnauthorizedAccessException(
                "Führung, Admins und Mitglieder der Administration Division kündigt nur die Führung.");
        }
    }

    public async Task DeleteAccountAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // Bulk SQL bypasses the interceptors, so guard explicitly and first.
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        if (actor.GetAgentId() == agentId)
        {
            throw new InvalidOperationException("Du kannst deinen eigenen Account nicht löschen.");
        }

        var agent = await GetOrThrow(agentId);

        // bootstrap admins would just re-create themselves on the next login
        if (IsBootstrapAdmin(agent.DiscordId))
        {
            throw new InvalidOperationException(
                "Bootstrap-Admins können nicht gelöscht werden (sie würden sich beim nächsten Login neu anlegen).");
        }

        if (agent.IsAdmin && await db.Users.CountAsync(u => u.IsAdmin, cancellationToken) <= 1)
        {
            throw new InvalidOperationException("Der letzte verbliebene Admin kann nicht gelöscht werden.");
        }

        // the purge below would take a hand-set blacklist with it, and a re-login would then apply freely
        if (await db.Bewerbungssperren.AnyAsync(s => s.AgentId == agentId && s.IsBlacklist, cancellationToken))
        {
            throw new InvalidOperationException(
                "Nicht möglich: Das Löschen würde den Blacklist-Eintrag mit entfernen. Hebe ihn zuerst im Bewerbungswesen auf.");
        }

        var codename = agent.Codename;
        var discordId = agent.DiscordId;
        // row is gone after
        var wasFormerAgent = DiscordRoleRules.CountsAsFormerAgent(agent);
        var wasTeamLead = agent.IsTeamLead;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        // Purge the Restrict-FK rows that block the user delete. IgnoreQueryFilters so soft-deleted rows
        // (still physically present, FK still live) are removed too. SetNull/Cascade FKs
        // (Observation, Followup, SavedSearch) are handled by MySQL when the user row drops.
        await db.Watchlists.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.FactionAgents.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.PersonGroupAgents.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.PartyAgents.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.OperationAgents.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.CaseAgents.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.TaskforceAgents.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.InvestigationParticipants.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.InvestigationItemRestrictions.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        // the task stays, only the assignment goes
        await db.InvestigationTasks.IgnoreQueryFilters().Where(x => x.AssigneeId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AssigneeId, (string?)null), cancellationToken);
        await db.JobAssignments.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AppointmentAssignments.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AnnouncementAcknowledgments.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.EmergencyAlarmRecipients.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.RegulationAcknowledgments.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AgentRankHistories.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AgentNotes.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AgentEvaluations.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AgentPromotionRequests.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AgentModuleCompletions.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AgentProbations.Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        // a mentee keeps the plan, just without this mentor
        await db.AgentProbations.Where(x => x.MentorAgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.MentorAgentId, (string?)null), cancellationToken);
        // internal tests go with the account like the module ticks; answers first, they point at the assignment
        await db.AgentTestAnswers.IgnoreQueryFilters()
            .Where(x => db.AgentTestAssignments.IgnoreQueryFilters().Any(a => a.Id == x.AssignmentId && a.AgentId == agentId))
            .ExecuteDeleteAsync(cancellationToken);
        await db.AgentTestAssignments.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.PresentationInvites.Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);

        // The account's own working state: nothing here means anything without the account it belonged to, so
        // the rows go rather than the pointer. Badges, quota and KI logs are derived or per-account bookkeeping;
        // an absence, a meeting attendance and a document access revocation only ever describe this one agent.
        await db.Absences.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        // a firearm-use report is filed about this one agent and means nothing without the account
        await db.FirearmUses.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        // Administration files about this agent mean nothing without the account; an inquiry only loses its handler
        await db.AdministrationChatReads.Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.DisciplinaryProceedings.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.TransferRequests.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.DivisionTransfers.Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.ServiceReferences.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AgentRelationships.IgnoreQueryFilters().Where(x => x.AgentAId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AgentRelationships.IgnoreQueryFilters().Where(x => x.AgentBId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.DecorationProposals.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.ParliamentaryInquiries.IgnoreQueryFilters().Where(x => x.AssignedToId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AssignedToId, (string?)null), cancellationToken);
        await db.Feedbacks.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.AgentBadges.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.DecorationAwards.Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.DocumentAccessExclusions.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteDeleteAsync(cancellationToken);
        await db.AgentClearanceGrants.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteDeleteAsync(cancellationToken);
        // kept as history
        await db.AgentClearanceGrants.IgnoreQueryFilters().Where(x => x.GrantedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.GrantedById, (string?)null), cancellationToken);
        var sapSeats = await SapGrantService.SeatsAsync(db, agentId, cancellationToken);
        await db.SapGrants.Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        var sapLog = await SapGrantService.SeatsClearedAsync(db, sapSeats, codename, actor, cancellationToken);
        // kept as history
        await db.SapGrants.Where(x => x.GrantedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.GrantedById, (string?)null), cancellationToken);
        await db.MeetingAttendances.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteDeleteAsync(cancellationToken);
        await db.MeetingSignOffs.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteDeleteAsync(cancellationToken);
        await db.LlmQuotaAdjustments.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteDeleteAsync(cancellationToken);
        await db.LlmQuotaPeriods.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteDeleteAsync(cancellationToken);
        await db.LlmRequests.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteDeleteAsync(cancellationToken);
        // messages first: the cascade off the thread is a MySQL one, and SQLite runs with foreign keys off
        var conversationIds = await db.NooseiConversations.IgnoreQueryFilters()
            .Where(x => x.AgentId == agentId).Select(x => x.Id).ToListAsync(cancellationToken);
        if (conversationIds.Count > 0)
        {
            await db.NooseiMessages.IgnoreQueryFilters().Where(x => conversationIds.Contains(x.ConversationId))
                .ExecuteDeleteAsync(cancellationToken);
            await db.NooseiConversations.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
                .ExecuteDeleteAsync(cancellationToken);
        }

        // Records that outlive the account and only carry it as a pointer. The citizen profile is the sharpest
        // case: a tip and an objection hold a Restrict FK to the profile and a tip carries an anonymity promise,
        // so the profile stays and loses its account instead. Same shape for a seized item's handler, an
        // informant's handler, an abduction victim and the money history - the row is the record, not the agent.
        await db.BuergerProfile.IgnoreQueryFilters().Where(x => x.UserId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UserId, (string?)null), cancellationToken);
        await db.EvidenceEntries.IgnoreQueryFilters().Where(x => x.HandlerAgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.HandlerAgentId, (string?)null), cancellationToken);
        await db.Informants.IgnoreQueryFilters().Where(x => x.HandlerId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.HandlerId, (string?)null), cancellationToken);
        await db.AgentAbductions.IgnoreQueryFilters().Where(x => x.VictimAgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.VictimAgentId, (string?)null), cancellationToken);
        await db.FinancingRequests.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AgentId, (string?)null), cancellationToken);
        await db.FinancingBudgetPeriods.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AgentId, (string?)null), cancellationToken);
        await db.FoodRequests.IgnoreQueryFilters().Where(x => x.AgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AgentId, (string?)null), cancellationToken);

        // Public area: every one of these is a "who did this" pointer on a row that is history - a publication, a
        // payment, a decision, a message to a citizen - so the row survives the account and only the pointer is
        // dropped. All are nullable and all hold a Restrict FK, which would otherwise refuse the user delete
        // outright: an agent who ever published a notice could not be deleted at all.
        await db.BuergerProfile.IgnoreQueryFilters().Where(x => x.BlockedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.BlockedById, (string?)null), cancellationToken);
        await db.FahndungKopfgeldAnteile.IgnoreQueryFilters().Where(x => x.DonorAgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.DonorAgentId, (string?)null), cancellationToken);
        await db.FahndungEinsprueche.IgnoreQueryFilters().Where(x => x.DecidedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.DecidedById, (string?)null), cancellationToken);
        await db.Hinweise.IgnoreQueryFilters().Where(x => x.HandlerId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.HandlerId, (string?)null), cancellationToken);
        await db.HinweisNachrichten.IgnoreQueryFilters().Where(x => x.AuthorAgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AuthorAgentId, (string?)null), cancellationToken);
        await db.Tickets.IgnoreQueryFilters().Where(x => x.HandlerId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.HandlerId, (string?)null), cancellationToken);
        await db.TicketNachrichten.IgnoreQueryFilters().Where(x => x.AuthorAgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AuthorAgentId, (string?)null), cancellationToken);
        await db.Tickets.IgnoreQueryFilters().Where(x => x.OpenedByAgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.OpenedByAgentId, (string?)null), cancellationToken);
        // deleted, not nulled: the row IS the permission to read that ticket, and a nameless one would grant nothing
        await db.TicketBeteiligte.Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        // retired chart rows only hold the restricted FK now
        await db.OeffentlicheFuehrungsprofile.Where(x => x.AgentId == agentId)
            .ExecuteDeleteAsync(cancellationToken);
        var cardPhoto = await db.OeffentlicheTelefonnummern.Where(x => x.AgentId == agentId)
            .Select(x => x.PhotoFileName).FirstOrDefaultAsync(cancellationToken);
        await db.OeffentlicheTelefonnummern.Where(x => x.AgentId == agentId)
            .ExecuteDeleteAsync(cancellationToken);
        await db.OeffentlicheFuehrungsprofile.IgnoreQueryFilters().Where(x => x.PublishedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PublishedById, (string?)null), cancellationToken);
        await db.KassenBuchungen.IgnoreQueryFilters().Where(x => x.BookedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.BookedById, (string?)null), cancellationToken);
        await db.OeffentlicheFahndungen.IgnoreQueryFilters().Where(x => x.PublishedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PublishedById, (string?)null), cancellationToken);
        await db.OeffentlicheSeiten.IgnoreQueryFilters().Where(x => x.PublishedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PublishedById, (string?)null), cancellationToken);
        await db.OeffentlicheWarnungen.IgnoreQueryFilters().Where(x => x.PublishedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PublishedById, (string?)null), cancellationToken);
        await db.OeffentlicheLageberichte.IgnoreQueryFilters().Where(x => x.PublishedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PublishedById, (string?)null), cancellationToken);
        await db.OeffentlicheFraktionsprofile.IgnoreQueryFilters().Where(x => x.PublishedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PublishedById, (string?)null), cancellationToken);
        await db.Pressemitteilungen.IgnoreQueryFilters().Where(x => x.PublishedById == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PublishedById, (string?)null), cancellationToken);

        // recruiting: this person's own invites/applications go; applications they merely processed are detached
        await db.AgentInvites.IgnoreQueryFilters().Where(x => x.UsedByUserId == agentId).ExecuteDeleteAsync(cancellationToken);
        // bans hold Restrict FKs to both the agent and the application -> purge before either drops
        await db.Bewerbungssperren.IgnoreQueryFilters().Where(x => x.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.Bewerbungen.IgnoreQueryFilters().Where(x => x.ApplicantUserId == agentId).ExecuteDeleteAsync(cancellationToken);
        await db.Bewerbungen.IgnoreQueryFilters().Where(x => x.AssignedAgentId == agentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AssignedAgentId, (string?)null), cancellationToken);

        // the bulk SQL above left rows tracked from earlier writes in this circuit (a release's rank history and
        // probation); deleting the agent would null their keys, update rows already gone and fail the delete
        db.ChangeTracker.Clear();

        // drop the user; Identity cascades AspNetUserLogins/Claims/Tokens/Roles -> Discord link severed
        var result = await userManager.DeleteAsync(agent);
        if (!result.Succeeded)
        {
            // a refused delete must not leave the agent marked deleted for the next save of this circuit
            db.ChangeTracker.Clear();
            throw new InvalidOperationException(
                "Löschen fehlgeschlagen: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        // forensic trail (AuditLog has no FK to Agent, so it survives the delete)
        db.AuditLogs.Add(new AuditLog
        {
            Timestamp = DateTime.UtcNow,
            AgentId = actor.GetAgentId(),
            AgentName = actor.GetCodename(),
            EntityType = nameof(Agent),
            EntityId = agentId,
            Action = AuditAction.Deleted,
            ChangesJson = JsonSerializer.Serialize(new { deletedCodename = codename, discordId }),
        });
        db.AuditLogs.AddRange(sapLog);
        await db.SaveChangesAsync(cancellationToken);

        await tx.CommitAsync(cancellationToken);
        // bulk deletes above
        partnerRelease?.Bump();

        // after commit only
        if (wasFormerAgent && !string.IsNullOrWhiteSpace(discordId))
        {
            try { roleSync.EnqueueDeleted(discordId, wasTeamLead); }
            catch { /* best effort */ }
        }

        // the public card photo is a copy nobody could find again once its row is gone
        if (cardPhoto is not null)
        {
            try { leadershipPhotos.Delete(cardPhoto); }
            catch { /* best effort */ }
        }
    }

    /// <summary>True if the Discord ID is a configured bootstrap admin (single or list key).</summary>
    private bool IsBootstrapAdmin(string? discordId)
        => BootstrapAdmins.Contains(configuration, discordId);

    private async Task<Agent> GetOrThrow(string agentId, CancellationToken cancellationToken = default)
    {
        var agent = await db.Users.FirstOrDefaultAsync(a => a.Id == agentId, cancellationToken)
            ?? throw new InvalidOperationException($"Agent '{agentId}' nicht gefunden.");
        await db.Entry(agent).ReloadAsync(cancellationToken);
        return agent;
    }

    /// <summary>Clear the staged picture and hand back the file that is now unreferenced.</summary>
    private static void AvatarPendingEmpty(Agent agent, out string? obsoleteFileName)
    {
        obsoleteFileName = agent.PendingAvatarFileName;
        agent.PendingAvatarFileName = null;
        agent.PendingAvatarContentType = null;
        agent.AvatarRequestedAt = null;
    }

    // a missing file must never fail the write that already succeeded
    private void AvatarFileDelete(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return;
        }
        try { avatars.Delete(fileName); }
        catch (IOException) { /* ignore */ }
        catch (InvalidOperationException) { /* ignore */ }
    }

    private static void PendingNameChangeEmpty(Agent agent)
    {
        agent.PendingCodename = null;
        agent.PendingRealName = null;
        agent.PendingBadgeNumber = null;
        agent.NameChangeRequestedAt = null;
    }

    /// <param name="ownValueIsPending">
    /// False on the approval path. There the value under test IS <c>PendingBadgeNumber</c>, so counting that as
    /// "the agent's own" made every approval look like a no-op rename and skipped the conflict query entirely -
    /// a safety net that read as if it worked. Only the currently held number counts as one's own there.
    /// </param>
    private async Task ValidateBadgeNumberAsync(
        Agent agent, string? badgeNumber, bool allowLegacyValue, bool ownValueIsPending = true)
    {
        if (string.IsNullOrWhiteSpace(badgeNumber))
        {
            return;
        }

        var isLegacyValue = string.Equals(BadgeNumbers.Normalize(agent.BadgeNumber), badgeNumber, StringComparison.OrdinalIgnoreCase)
            || (ownValueIsPending
                && string.Equals(BadgeNumbers.Normalize(agent.PendingBadgeNumber), badgeNumber, StringComparison.OrdinalIgnoreCase));
        if (!BadgeNumbers.IsAllowed(badgeNumber) && !(allowLegacyValue && isLegacyValue))
        {
            throw new InvalidOperationException("Die Dienstnummer muss eine Zahl zwischen 01 und 99 sein.");
        }

        // the agent's own value is no conflict with itself: without this, a legacy duplicate
        // between two rows would make the row unsavable without renaming its badge number
        if (isLegacyValue)
        {
            return;
        }

        if (await IsBadgeNumberTakenAsync(agent.Id, badgeNumber))
        {
            throw new InvalidOperationException("Diese Dienstnummer ist bereits vergeben.");
        }
    }

    private async Task<bool> IsBadgeNumberTakenAsync(string agentId, string badgeNumber, CancellationToken cancellationToken = default)
    {
        var assigned = await AssignedBadgeNumbers(db, agentId).ToListAsync(cancellationToken);
        return assigned.Any(a => string.Equals(BadgeNumbers.Normalize(a.BadgeNumber), badgeNumber, StringComparison.OrdinalIgnoreCase)
            || string.Equals(BadgeNumbers.Normalize(a.PendingBadgeNumber), badgeNumber, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Badge numbers held by everyone but the agent; a terminated agent's number is free again.</summary>
    private static IQueryable<AssignedBadgeNumber> AssignedBadgeNumbers(AppDbContext source, string agentId)
        => source.Users.AsNoTracking()
            .Where(a => a.Id != agentId && a.Status != AgentStatus.Terminated
                && (a.BadgeNumber != null || a.PendingBadgeNumber != null))
            .Select(a => new AssignedBadgeNumber(a.BadgeNumber, a.PendingBadgeNumber));

    private sealed record AssignedBadgeNumber(string? BadgeNumber, string? PendingBadgeNumber);

    private void HistoryEntryAdd(string agentId, Rank? alt, Rank @new, ClaimsPrincipal actor, string reason)
        => db.AgentRankHistories.Add(new AgentRankHistory
        {
            AgentId = agentId,
            Alt = alt,
            New = @new,
            Timestamp = DateTime.UtcNow,
            ActorName = actor.GetCodename(),
            Reason = reason,
        });

    /// <summary>History row for a home-division change; nothing when the division stays.</summary>
    private void TransferEntryAdd(string agentId, Division? from, Division? to, ClaimsPrincipal actor, string? requestId)
    {
        if (from == to)
        {
            return;
        }
        db.DivisionTransfers.Add(new DivisionTransfer
        {
            AgentId = agentId,
            FromDivision = from,
            ToDivision = to,
            At = DateTime.UtcNow,
            ByName = actor.GetCodename(),
            RequestId = requestId,
        });
    }

    private void Audit(Agent target, AuditAction action, ClaimsPrincipal actor, string hint)
        => Audit(target, action, actor.GetAgentId(), actor.GetCodename(),
            JsonSerializer.Serialize(new { target = target.Codename, hint }));

    /// <summary>Audit row for a write with no acting principal (self-service through the login callback).</summary>
    private void Audit(Agent target, AuditAction action, string? actorId, string? actorName, string changesJson)
        => db.AuditLogs.Add(new AuditLog
        {
            Timestamp = DateTime.UtcNow,
            AgentId = actorId,
            AgentName = actorName,
            EntityType = nameof(Agent),
            EntityId = target.Id,
            Action = action,
            ChangesJson = changesJson,
        });

    /// <summary>Persist agent; newStamp forces re-login and queues the Discord role sync, so rank, division, flags, status and partner writes need it.</summary>
    private async Task Save(Agent agent, bool newStamp)
    {
        var result = await userManager.UpdateAsync(agent);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Speichern fehlgeschlagen: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }
        if (newStamp)
        {
            var stamp = await userManager.UpdateSecurityStampAsync(agent);
            if (!stamp.Succeeded)
            {
                throw new InvalidOperationException(
                    "Sicherheits-Stamp konnte nicht erneuert werden: " + string.Join("; ", stamp.Errors.Select(e => e.Description)));
            }

            // claims changed
            try { roleSync.Enqueue(agent.Id); }
            catch { /* best effort */ }
        }
    }
}
