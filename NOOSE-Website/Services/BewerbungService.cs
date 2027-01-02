using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IBewerbungService" />
public class BewerbungService(
    IDbContextFactory<AppDbContext> dbFactory,
    ICaseNumberService caseNumbers,
    ISourcesStorageService storage,
    BewerbungBroadcaster broadcaster,
    IBewerbungssperreService sperren,
    INotificationService notifications,
    IApplicantDmNotifier applicantMessages,
    IDiscordMembershipCheck discordMembership,
    IDiscordDmService discordSettings,
    IApplicationCaseService applicationCases,
    IRecruitingAutomationService automation,
    ILogger<BewerbungService> logger) : IBewerbungService
{
    public async Task<Bewerbung?> GetOwnAsync(ClaimsPrincipal applicant, CancellationToken cancellationToken = default)
    {
        var userId = applicant.GetAgentId();
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var own = await db.Bewerbungen.AsNoTracking()
            .Where(b => b.ApplicantUserId == userId)
            .OrderByDescending(b => b.SubmittedAt)
            .FirstOrDefaultAsync(cancellationToken);
        return WithoutInternal(own);
    }

    public async Task<ApplicationObstacle> GetObstacleAsync(ClaimsPrincipal applicant, CancellationToken cancellationToken = default)
    {
        if (!applicant.MayApply() || applicant.GetAgentId() is not { Length: > 0 } userId)
        {
            return ApplicationObstacle.None;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await HasOtherActiveAsync(db, userId, applicant.AppliesInternally(), null, cancellationToken))
        {
            return ApplicationObstacle.Running;
        }
        return await sperren.GetActiveAsync(userId, cancellationToken) is null ? ApplicationObstacle.None : ApplicationObstacle.Banned;
    }

    public async Task<Bewerbung> SubmitAsync(BewerbungSubmitModel model, Stream? attachment, string? originalName,
        string? contentType, ClaimsPrincipal applicant, long attachmentSize = 0,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireApplicant(applicant);
        var userId = applicant.GetAgentId()
            ?? throw new InvalidOperationException("Kein Benutzerkontext.");

        var oral = model.Kind == BewerbungKind.Muendlich;
        if (oral && !(await automation.GetAsync(cancellationToken)).OralEnabled)
        {
            throw new InvalidOperationException("Mündliche Bewerbungen sind derzeit nicht möglich.");
        }
        if (oral)
        {
            // letter-free form
            model.CoverLetter = null;
            attachment = null;
            originalName = null;
            contentType = null;
        }
        if (string.IsNullOrWhiteSpace(model.Name))
        {
            throw new InvalidOperationException("Bitte geben Sie Ihren Namen an.");
        }
        if (ApplicationFields.Validate(model) is { } lengthProblem)
        {
            throw new InvalidOperationException(lengthProblem);
        }
        // the house knows its own agents
        var intern = applicant.AppliesInternally();
        if (!intern && model.StreamConsent is null)
        {
            throw new InvalidOperationException("Bitte geben Sie an, ob Ihre Bewerbung gestreamt werden darf.");
        }
        if (!intern && ReliabilityQuestions.Validate(model.Reliability) is { } reliabilityProblem)
        {
            throw new InvalidOperationException(reliabilityProblem);
        }
        if (!intern && ApplicationReferences.Validate(model.References) is { } referenceProblem)
        {
            throw new InvalidOperationException(referenceProblem);
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var posting = await RequirePostingAsync(db, model.PostingSlug, intern, cancellationToken);

        if (await HasOtherActiveAsync(db, userId, intern, null, cancellationToken))
        {
            throw new InvalidOperationException("Es liegt bereits eine Bewerbung für dieses Konto vor.");
        }

        var ban = await sperren.GetActiveAsync(userId, cancellationToken);
        if (ban is { IsBlacklist: true })
        {
            throw new InvalidOperationException("Sie können sich derzeit nicht beim FIB bewerben.");
        }
        if (ban is { BannedUntil: { } until })
        {
            throw new InvalidOperationException($"Sie sind noch bis zum {until.ToLocalTime():dd.MM.yyyy} für Bewerbungen gesperrt.");
        }

        // before any copy or row: only Discord's clear "not on the server" stops an application, an outage never does
        if (await discordMembership.CheckAsync(userId, cancellationToken) == DiscordMembership.NotMember)
        {
            var invite = (await discordSettings.GetSettingsAsync(cancellationToken)).InviteLink;
            throw new InvalidOperationException("Bewerbungen nehmen wir nur von Mitgliedern unseres Discord-Servers an. "
                + $"Treten Sie ihm bei und senden Sie die Bewerbung dann erneut ab: {invite}");
        }

        string? fileNameSaved = null;
        if (attachment is not null && !string.IsNullOrWhiteSpace(originalName))
        {
            // unconditional: a browser that reports no content type used to skip the allowlist entirely
            if (!storage.IsAllowedType(contentType ?? string.Empty))
            {
                throw new InvalidOperationException("Dieser Dateityp ist nicht erlaubt.");
            }
            // the size too, server-side: the page's OpenReadStream limit is the client's own bound, and this path
            // is reachable over SignalR without it
            // fail closed: a size of 0 means the caller stated none, and a bound that a caller can skip by
            // omitting it is no bound at all
            if (attachmentSize <= 0)
            {
                throw new InvalidOperationException("Zur Größe des Anhangs liegt keine Angabe vor.");
            }
            // MaxBytes of 0 means the storage declares no limit, not a limit of zero
            if (storage.MaxBytes > 0 && attachmentSize > storage.MaxBytes)
            {
                throw new InvalidOperationException(
                    $"Der Anhang ist zu groß (maximal {storage.MaxBytes / (1024 * 1024)} MB).");
            }
            fileNameSaved = await storage.SaveAsync(attachment, originalName!, cancellationToken);
        }

        var bewerbung = new Bewerbung
        {
            ApplicantUserId = userId,
            AcademicDegree = Trim(model.AcademicDegree),
            Name = model.Name.Trim(),
            BirthDate = model.BirthDate,
            Employer = Trim(model.Employer),
            PriorExperience = Trim(model.PriorExperience),
            CoverLetter = Trim(model.CoverLetter),
            StreamConsent = model.StreamConsent,
            ReferencesJson = intern ? null : ApplicationReferences.Serialize(model.References),
            ReliabilityJson = intern ? null : ReliabilityQuestions.Serialize(model.Reliability),
            PostingId = posting?.Id,
            PostingTitle = posting?.Title,
            IsInternal = intern,
            AttachmentFileNameSaved = fileNameSaved,
            AttachmentOriginalName = Trim(originalName),
            AttachmentContentType = Trim(contentType),
            Status = BewerbungStatus.Eingereicht,
            Kind = model.Kind,
            SubmittedAt = DateTime.UtcNow,
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            bewerbung.CaseNumber = await caseNumbers.NextAsync(db, "B", cancellationToken);
            db.Bewerbungen.Add(bewerbung);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            // the copy is the only side effect a rollback does not undo, same as in TipService.SubmitAsync
            if (fileNameSaved is not null)
            {
                try { storage.Delete(fileNameSaved); } catch { /* best effort */ }
            }
            throw;
        }

        try
        {
            var recipients = await HrbRecipientIdsAsync(db, cancellationToken);
            await notifications.NotifyManyAsync(recipients, NotificationType.Recruiting,
                $"Neue {(intern ? "interne " : "")}Bewerbung: {bewerbung.Name} ({bewerbung.CaseNumber})", $"/bewerbungen/{bewerbung.Id}", userId, cancellationToken);
        }
        catch { /* best effort */ }

        try { await applicantMessages.NotifyAsync(userId, ApplicantDmEvent.Received, cancellationToken); }
        catch { /* best effort */ }

        return bewerbung;
    }

    /// <summary>One application per account; an agent's accepted ones do not count.</summary>
    private static Task<bool> HasOtherActiveAsync(AppDbContext db, string userId, bool intern, string? exceptId, CancellationToken cancellationToken)
        => db.Bewerbungen.AnyAsync(b => b.ApplicantUserId == userId && (exceptId == null || b.Id != exceptId)
            && b.Status != BewerbungStatus.Abgelehnt && b.Status != BewerbungStatus.Geschlossen
            && (!intern || b.Status != BewerbungStatus.Angenommen), cancellationToken);

    // the form always names one; without it only the open application from outside is left
    private static async Task<JobPosting?> RequirePostingAsync(AppDbContext db, string? slug, bool intern, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return intern ? throw new InvalidOperationException("Bitte wählen Sie zuerst eine Stelle.") : null;
        }
        var posting = await db.JobPostings.AsNoTracking().FirstOrDefaultAsync(p => p.Slug == slug, cancellationToken);
        if (posting is null || !JobPostingRules.IsOpen(posting, DateTime.Now))
        {
            throw new InvalidOperationException("Diese Stelle ist nicht mehr ausgeschrieben.");
        }
        return JobPostingRules.Admits(posting.Audience, intern) ? posting
            : throw new InvalidOperationException(intern ? "Diese Stelle ist für Bewerber von außen." : "Diese Stelle ist nur für Agenten im Dienst.");
    }

    public async Task<List<Bewerbung>> ListAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var me = actor.GetAgentId();
        return await db.Bewerbungen.AsNoTracking()
            .Where(b => b.ApplicantUserId != me)
            .OrderByDescending(b => b.SubmittedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetNewCountAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var me = actor.GetAgentId();
        return await db.Bewerbungen.CountAsync(b => b.Status == BewerbungStatus.Eingereicht && b.ApplicantUserId != me, cancellationToken);
    }

    public async Task<Bewerbung?> GetForHrbAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await db.Bewerbungen.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        return bewerbung is null || OwnApplication.Is(bewerbung.ApplicantUserId, actor) ? null : bewerbung;
    }

    public async Task<Bewerbung?> GetForFileAccessAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await db.Bewerbungen.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (bewerbung is null)
        {
            return null;
        }
        var isOwner = bewerbung.ApplicantUserId == actor.GetAgentId();
        return isOwner || actor.MayStaffing() ? WithoutInternal(bewerbung) : null;
    }

    // hidden from applicant
    private static Bewerbung? WithoutInternal(Bewerbung? bewerbung)
    {
        if (bewerbung is not null)
        {
            bewerbung.Look = null;
        }
        return bewerbung;
    }

    public async Task SetLookAsync(string id, PersonLook? look, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await GetForStaffAsync(db, id, actor, cancellationToken);
        bewerbung.Look = PersonLook.Stored(look);
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(id);
    }

    public async Task AssignSelfAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await GetForStaffAsync(db, id, actor, cancellationToken);
        bewerbung.AssignedAgentId = actor.GetAgentId();
        bewerbung.AssignedAgentName = actor.GetCodename();
        await db.SaveChangesAsync(cancellationToken);

        await EnsureSecurityCheckAsync(id, actor, cancellationToken);
        broadcaster.Report(id);
    }

    // auto-create the Sicherheitsüberprüfung document; the triggering change stands regardless
    private async Task EnsureSecurityCheckAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        try { await applicationCases.EnsureSecurityCheckCaseAsync(id, actor, cancellationToken); }
        catch (Exception ex) { logger.LogError(ex, "Auto security check provisioning for application {Id} failed.", id); }
    }

    public async Task SetStatusAsync(string id, BewerbungStatus target, string? note, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // write access before the rank check: the ban below is a second write that would fail on its own
        Permission.RequireRecruitingDecision(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await GetForStaffAsync(db, id, actor, cancellationToken);

        if (!BewerbungFlow.IsTransitionAllowed(bewerbung.Kind, bewerbung.Status, target, bewerbung.SecurityCheckPassed))
        {
            throw new InvalidOperationException(
                BewerbungStatusDisplay.IsTerminal(bewerbung.Status)
                    ? "Diese Bewerbung ist bereits abgeschlossen."
                    : $"Wechsel von „{BewerbungStatusDisplay.Name(bewerbung.Status)}“ zu „{BewerbungStatusDisplay.Name(target)}“ ist nicht möglich.");
        }

        var previous = bewerbung.Status;
        if (previous == BewerbungStatus.Abgelehnt && target == BewerbungStatus.Angenommen
            && await HasOtherActiveAsync(db, bewerbung.ApplicantUserId, bewerbung.IsInternal, id, cancellationToken))
        {
            throw new InvalidOperationException("Für dieses Konto läuft bereits eine andere Bewerbung.");
        }
        bewerbung.Status = target;
        if (bewerbung.Kind == BewerbungKind.Muendlich && target == BewerbungStatus.InSicherheitspruefung)
        {
            bewerbung.SecurityCheckPassed = null; // fresh check
        }
        if (BewerbungStatusDisplay.IsTerminal(target))
        {
            bewerbung.DecidedByName = actor.GetCodename();
            bewerbung.DecidedAt = DateTime.UtcNow;
            bewerbung.DecisionNote = Trim(note);
            // first decision only
            if (!BewerbungStatusDisplay.IsTerminal(previous))
            {
                await ApplicationCaseClosing.CloseAsync(db, bewerbung, actor, cancellationToken);
            }
        }
        await db.SaveChangesAsync(cancellationToken);

        // the ban runs before the broadcast: a listener refreshed by Report must not read the state in between
        if (target is BewerbungStatus.Abgelehnt or BewerbungStatus.Geschlossen && !bewerbung.IsInternal)
        {
            try { await sperren.BanAsync(bewerbung.ApplicantUserId, bewerbung.Id, bewerbung.Name, Trim(note), actor, cancellationToken); }
            catch (Exception ex) { logger.LogError(ex, "Ban after closing application {Id} failed; the decision stands.", id); }
        }

        if (target is BewerbungStatus.Angenommen)
        {
            try
            {
                var ban = await sperren.GetActiveAsync(bewerbung.ApplicantUserId, cancellationToken);
                if (ban is { IsBlacklist: false })
                {
                    await sperren.LiftAsync(ban.Id, actor, cancellationToken); // lift only the temp ban
                }
            }
            catch (Exception ex) { logger.LogError(ex, "Lifting the ban after accepting application {Id} failed.", id); }
        }

        // starting the check without taking the application first still needs its SÜ
        if (target is BewerbungStatus.InSicherheitspruefung)
        {
            await EnsureSecurityCheckAsync(id, actor, cancellationToken);
        }
        broadcaster.Report(id);

        try
        {
            // only what the applicant sees
            if (BewerbungStatusDisplay.ChangesApplicantView(previous, target))
            {
                await notifications.NotifyAsync(bewerbung.ApplicantUserId, NotificationType.Recruiting,
                    $"Statusänderung: {BewerbungStatusDisplay.ApplicantName(target)}", "/portal/status", cancellationToken);
                await applicantMessages.NotifyAsync(bewerbung.ApplicantUserId, ApplicantDmEvent.StatusChanged, cancellationToken);
            }
        }
        catch { /* best effort */ }

        await MentionNotify.DeltaAsync(notifications, null, bewerbung.DecisionNote,
            "einer Bewerbungs-Entscheidung", nameof(Bewerbung), id, actor, cancellationToken);
    }

    public async Task ReopenAsync(string id, BewerbungStatus target, string? note, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // write access before the rank check: lifting the ban below is a second write
        Permission.RequireRecruitingDecision(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await GetForStaffAsync(db, id, actor, cancellationToken);
        if (!BewerbungFlow.ReopenTargets(bewerbung.Kind).Contains(target))
        {
            throw new InvalidOperationException("Eine Bewerbung lässt sich nur in einen offenen Schritt zurückstellen.");
        }
        var previous = bewerbung.Status;
        if (previous is not (BewerbungStatus.Angenommen or BewerbungStatus.Abgelehnt))
        {
            throw new InvalidOperationException("Nur angenommene oder abgelehnte Bewerbungen lassen sich wieder öffnen.");
        }

        if (await HasOtherActiveAsync(db, bewerbung.ApplicantUserId, bewerbung.IsInternal, id, cancellationToken))
        {
            throw new InvalidOperationException("Für dieses Konto läuft bereits eine andere Bewerbung.");
        }

        bewerbung.Status = target;
        if (BewerbungFlow.ResetsSecurity(target))
        {
            bewerbung.SecurityCheckPassed = null; // the check runs again
        }
        var decidedBy = bewerbung.DecidedByName;
        var decidedAt = bewerbung.DecidedAt;
        var decisionNote = bewerbung.DecisionNote;
        bewerbung.DecidedByName = null;
        bewerbung.DecidedAt = null;
        bewerbung.DecisionNote = null;
        await ApplicationCaseClosing.ReopenAsync(db, bewerbung, actor, cancellationToken);

        // the decision fields are cleared, so the internal thread keeps the trace
        var trimmedNote = Trim(note);
        var trace = $"Bewerbung wieder geöffnet ({BewerbungStatusDisplay.Name(previous)} → {BewerbungStatusDisplay.Name(target)}).";
        if (!string.IsNullOrWhiteSpace(decidedBy) || decidedAt is not null)
        {
            trace += $" Vorherige Entscheidung{(string.IsNullOrWhiteSpace(decidedBy) ? "" : $" von {decidedBy}")}"
                     + $"{(decidedAt is { } at ? $" am {at.ToLocalTime():dd.MM.yyyy HH:mm}" : "")}.";
        }
        if (decisionNote is not null)
        {
            trace += $" Damalige Notiz: {decisionNote}";
        }
        if (trimmedNote is not null)
        {
            trace += $" Begründung: {trimmedNote}";
        }
        db.BewerbungMessages.Add(new BewerbungMessage
        {
            BewerbungId = id,
            Audience = BewerbungMessageAudience.Intern,
            Text = trace,
            AuthorName = actor.GetCodename(),
            IsAutomatic = true,
        });
        await db.SaveChangesAsync(cancellationToken);

        if (target == BewerbungStatus.InSicherheitspruefung)
        {
            await EnsureSecurityCheckAsync(id, actor, cancellationToken);
        }

        // the rejection left a temp ban; lift it before the broadcast so the ban panel reads the new state
        if (previous is BewerbungStatus.Abgelehnt)
        {
            try
            {
                var ban = await sperren.GetActiveAsync(bewerbung.ApplicantUserId, cancellationToken);
                if (ban is { IsBlacklist: false })
                {
                    await sperren.LiftAsync(ban.Id, actor, cancellationToken);
                }
            }
            catch (Exception ex) { logger.LogError(ex, "Lifting the ban after reopening application {Id} failed.", id); }
        }
        broadcaster.Report(id);

        try
        {
            if (BewerbungStatusDisplay.ChangesApplicantView(previous, target))
            {
                await notifications.NotifyAsync(bewerbung.ApplicantUserId, NotificationType.Recruiting,
                    $"Statusänderung: {BewerbungStatusDisplay.ApplicantName(target)}", "/portal/status", cancellationToken);
                await applicantMessages.NotifyAsync(bewerbung.ApplicantUserId, ApplicantDmEvent.StatusChanged, cancellationToken);
            }
        }
        catch { /* best effort */ }

        await MentionNotify.DeltaAsync(notifications, null, trimmedNote,
            "einer Bewerbungs-Entscheidung", nameof(Bewerbung), id, actor, cancellationToken);
    }

    public async Task MoveToPostingAsync(string id, string postingId, string? note, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await GetForStaffAsync(db, id, actor, cancellationToken);
        if (BewerbungStatusDisplay.IsTerminal(bewerbung.Status))
        {
            throw new InvalidOperationException("Nur laufende Bewerbungen lassen sich verschieben.");
        }
        if (await sperren.GetActiveAsync(bewerbung.ApplicantUserId, cancellationToken) is not null)
        {
            throw new InvalidOperationException("Dieses Konto ist gesperrt. Die Sperre gilt für alle Stellen.");
        }
        var posting = await db.JobPostings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == postingId, cancellationToken)
            ?? throw new InvalidOperationException("Diese Stelle gibt es nicht mehr.");
        if (JobPostingRules.MoveProblem(posting, bewerbung.PostingId, bewerbung.IsInternal) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        var before = bewerbung.PostingTitle is { } old ? $"„{old}“" : "ohne Stelle";
        bewerbung.PostingId = posting.Id;
        bewerbung.PostingTitle = posting.Title;
        var trimmedNote = Trim(note);
        db.BewerbungMessages.Add(new BewerbungMessage
        {
            BewerbungId = id,
            Audience = BewerbungMessageAudience.Intern,
            Text = $"Auf eine andere Stelle verschoben ({before} → „{posting.Title}“)."
                + (trimmedNote is null ? string.Empty : $" Begründung: {trimmedNote}"),
            AuthorName = actor.GetCodename(),
            IsAutomatic = true,
        });
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(id);

        try
        {
            await notifications.NotifyAsync(bewerbung.ApplicantUserId, NotificationType.Recruiting,
                $"Ihre Bewerbung läuft jetzt auf die Stelle „{posting.Title}“.", "/portal/status", cancellationToken);
            await applicantMessages.NotifyAsync(bewerbung.ApplicantUserId, ApplicantDmEvent.StatusChanged, cancellationToken);
        }
        catch { /* best effort */ }

        await MentionNotify.DeltaAsync(notifications, null, trimmedNote, "einer Bewerbung", nameof(Bewerbung), id, actor, cancellationToken);
    }

    public async Task SetSecurityResultAsync(string id, bool passed, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // write access before the rank check: a failed check rejects, and the ban below is a second write
        Permission.RequireRecruitingDecision(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await GetForStaffAsync(db, id, actor, cancellationToken);
        if (BewerbungStatusDisplay.IsTerminal(bewerbung.Status))
        {
            throw new InvalidOperationException("Diese Bewerbung ist bereits abgeschlossen.");
        }

        if (bewerbung.Kind == BewerbungKind.Muendlich && bewerbung.Status != BewerbungStatus.InSicherheitspruefung)
        {
            throw new InvalidOperationException("Das Ergebnis lässt sich erst in der Sicherheitsüberprüfung eintragen.");
        }

        var previous = bewerbung.Status;
        bewerbung.SecurityCheckPassed = passed;
        if (passed)
        {
            // next stage
            bewerbung.Status = bewerbung.Kind == BewerbungKind.Muendlich ? BewerbungStatus.ImVorstellungsgespraech : BewerbungStatus.ImTest;
        }
        else if (!passed)
        {
            bewerbung.Status = BewerbungStatus.Abgelehnt;
            bewerbung.DecidedByName = actor.GetCodename();
            bewerbung.DecidedAt = DateTime.UtcNow;
            bewerbung.DecisionNote = "Sicherheitsüberprüfung nicht bestanden.";
            await ApplicationCaseClosing.CloseAsync(db, bewerbung, actor, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);

        // ban first, then broadcast: the detail page refreshes its ban panel off Report
        if (!passed && !bewerbung.IsInternal)
        {
            try { await sperren.BanAsync(bewerbung.ApplicantUserId, bewerbung.Id, bewerbung.Name, bewerbung.DecisionNote, actor, cancellationToken); }
            catch (Exception ex) { logger.LogError(ex, "Ban after a failed security check on application {Id} failed; the rejection stands.", id); }
        }
        broadcaster.Report(id);

        try
        {
            if (BewerbungStatusDisplay.ChangesApplicantView(previous, bewerbung.Status))
            {
                await notifications.NotifyAsync(bewerbung.ApplicantUserId, NotificationType.Recruiting,
                    passed ? $"Statusänderung: {BewerbungStatusDisplay.ApplicantName(BewerbungStatus.ImTest)}" : "Ihre Bewerbung wurde abgeschlossen.",
                    "/portal/status", cancellationToken);
                await applicantMessages.NotifyAsync(bewerbung.ApplicantUserId, ApplicantDmEvent.StatusChanged, cancellationToken);
            }
        }
        catch { /* best effort */ }
    }

    public async Task LinkPersonAsync(string id, string? personId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await GetForStaffAsync(db, id, actor, cancellationToken);

        if (string.IsNullOrWhiteSpace(personId))
        {
            bewerbung.LinkedPersonId = null;
        }
        else
        {
            // hidden equals missing
            if (!await RecordVisibility.IsVisibleAsync(db, nameof(Person), personId, ClearanceScope.From(actor), cancellationToken))
            {
                throw new InvalidOperationException("Die ausgewählte Person wurde nicht gefunden.");
            }
            bewerbung.LinkedPersonId = personId;
        }
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(id);
    }

    public async Task<LinkedPersonInfo?> GetLinkedPersonAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var me = actor.GetAgentId();
        var personId = await db.Bewerbungen.AsNoTracking()
            .Where(b => b.Id == id && b.ApplicantUserId != me).Select(b => b.LinkedPersonId).FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrEmpty(personId))
        {
            return null;
        }
        var person = await db.People.AsNoTracking().FirstOrDefaultAsync(p => p.Id == personId, cancellationToken);
        if (person is null)
        {
            return null;
        }
        // hidden stays unnamed
        if (!await RecordVisibility.CanSeeLoadedAsync(db, nameof(Person), person.Id, person.SecrecyLevel,
                ClearanceScope.From(actor), cancellationToken))
        {
            return null;
        }
        return new LinkedPersonInfo(person.Id, person.Name, person.CaseNumber,
            person.ThreatScore, person.ThreatConfidence, person.ScoreCalculatedAt, person.SecrecyLevel);
    }

    public async Task<List<BewerbungMessage>> GetMessagesAsync(string id, BewerbungMessageAudience audience, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await EnsureCanReadAsync(db, id, audience, actor, cancellationToken);
        var messages = await db.BewerbungMessages.AsNoTracking()
            .Where(m => m.BewerbungId == id && m.Audience == audience)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);

        // the applicant never learns which agent answered
        if (audience == BewerbungMessageAudience.Bewerber
            && (!actor.MayStaffing() || await OwnApplication.IsAsync(db, id, actor, cancellationToken)))
        {
            foreach (var m in messages)
            {
                m.AuthorName = null;
            }
        }
        return messages;
    }

    public async Task<BewerbungMessage> PostInternalAsync(string id, string text, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        var content = (text ?? string.Empty).Trim();
        if (content.Length == 0)
        {
            throw new InvalidOperationException("Die Nachricht darf nicht leer sein.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        _ = await GetForStaffAsync(db, id, actor, cancellationToken);

        var message = new BewerbungMessage
        {
            BewerbungId = id,
            Audience = BewerbungMessageAudience.Intern,
            Text = content,
            AuthorName = actor.GetCodename(),
        };
        db.BewerbungMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(id);

        try
        {
            var who = string.IsNullOrWhiteSpace(actor.GetCodename()) ? "Ein Agent" : actor.GetCodename();
            await notifications.NotifyMentionedAsync(content, $"{who} hat dich in einer Bewerbung erwähnt.",
                SearchNavigation.For(nameof(Bewerbung), id), nameof(Bewerbung), id, actor, cancellationToken);
        }
        catch { /* best effort */ }

        return message;
    }

    /// <inheritdoc />
    /// <remarks>Nothing rings; only an agent named for the first time hears of it.</remarks>
    public async Task<BewerbungMessage> EditMessageAsync(string messageId, string text, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        var content = (text ?? string.Empty).Trim();
        if (content.Length == 0)
        {
            throw new InvalidOperationException("Die Nachricht darf nicht leer sein.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var message = await db.BewerbungMessages.FirstOrDefaultAsync(m => m.Id == messageId, cancellationToken)
            ?? throw new InvalidOperationException("Die Nachricht wurde nicht gefunden.");
        var bewerbung = await GetForStaffAsync(db, message.BewerbungId, actor, cancellationToken);
        if (message.AuthorIsApplicant || message.CreatedById is null || message.CreatedById != actor.GetAgentId())
        {
            throw new UnauthorizedAccessException("Nur eigene Nachrichten können bearbeitet werden.");
        }
        if (message.IsAutomatic)
        {
            throw new InvalidOperationException("Diesen Eintrag hat die Seite geschrieben, er bleibt so stehen.");
        }
        if (message.Audience == BewerbungMessageAudience.Bewerber)
        {
            content = ToApplicant(content, bewerbung);
        }

        var before = message.Text;
        if (await RewriteAsync(db, message, content, cancellationToken) && message.Audience == BewerbungMessageAudience.Intern)
        {
            await MentionNotify.DeltaAsync(notifications, before, content, "einer Bewerbung",
                nameof(Bewerbung), message.BewerbungId, actor, cancellationToken);
        }
        return message;
    }

    /// <inheritdoc />
    public async Task<BewerbungMessage> EditAsApplicantAsync(string messageId, string text, ClaimsPrincipal applicant, CancellationToken cancellationToken = default)
    {
        Permission.RequireApplicant(applicant);
        var content = FromApplicant(text);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var message = await db.BewerbungMessages.FirstOrDefaultAsync(m => m.Id == messageId, cancellationToken);
        if (message is not { AuthorIsApplicant: true, Audience: BewerbungMessageAudience.Bewerber }
            || message.CreatedById is null || message.CreatedById != applicant.GetAgentId()
            || !await OwnApplication.IsAsync(db, message.BewerbungId, applicant, cancellationToken))
        {
            throw new UnauthorizedAccessException("Sie können nur Ihre eigenen Nachrichten bearbeiten.");
        }

        await RewriteAsync(db, message, content, cancellationToken);
        return message;
    }

    /// <inheritdoc />
    /// <remarks>An applicant learns that the office corrected a line, never what stood there before.</remarks>
    public async Task<IReadOnlyList<MessageWording>> GetMessageVersionsAsync(string messageId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var message = await db.BewerbungMessages.AsNoTracking().FirstOrDefaultAsync(m => m.Id == messageId, cancellationToken);
        var own = message is { AuthorIsApplicant: true, Audience: BewerbungMessageAudience.Bewerber }
            && await OwnApplication.IsAsync(db, message.BewerbungId, actor, cancellationToken);
        if (!own)
        {
            Permission.RequireStaffingWrite(actor);
            if (message is null)
            {
                return [];
            }
            _ = await GetForStaffAsync(db, message.BewerbungId, actor, cancellationToken);
        }
        return await MessageVersions.ReadAsync(db, message!, cancellationToken);
    }

    /// <summary>Saves a corrected text with the wording before it; false when nothing changed.</summary>
    private async Task<bool> RewriteAsync(AppDbContext db, BewerbungMessage message, string content, CancellationToken cancellationToken)
    {
        if (message.Text == content)
        {
            return false;
        }
        MessageVersions.Keep(db, message);
        message.Text = content;
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(message.BewerbungId);
        return true;
    }

    /// <summary>Sanitizes the rich text and redacts the sender's name.</summary>
    private static string ToApplicant(string text, Bewerbung bewerbung)
    {
        var content = BewerbungTemplateRenderer.Redact(HtmlCleanup.Clean(text), bewerbung.Name);
        return string.IsNullOrWhiteSpace(content) ? throw new InvalidOperationException("Die Nachricht darf nicht leer sein.") : content;
    }

    /// <summary>Sanitizes the applicant's rich text before anyone reads it.</summary>
    private static string FromApplicant(string? text)
    {
        var content = HtmlCleanup.Clean((text ?? string.Empty).Trim());
        return string.IsNullOrWhiteSpace(content) ? throw new InvalidOperationException("Die Nachricht darf nicht leer sein.") : content;
    }

    public async Task<BewerbungMessage> PostToApplicantAsync(string id, string text, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        var content = (text ?? string.Empty).Trim();
        if (content.Length == 0)
        {
            throw new InvalidOperationException("Die Nachricht darf nicht leer sein.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await GetForStaffAsync(db, id, actor, cancellationToken);

        content = ToApplicant(content, bewerbung);

        var message = new BewerbungMessage
        {
            BewerbungId = id,
            Audience = BewerbungMessageAudience.Bewerber,
            Text = content,
            AuthorName = actor.GetCodename(),
            AuthorIsApplicant = false,
        };
        db.BewerbungMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(id);

        try
        {
            await notifications.NotifyAsync(bewerbung.ApplicantUserId, NotificationType.Recruiting,
                "Neue Nachricht zu Ihrer Bewerbung", "/portal/status", cancellationToken);
            await applicantMessages.NotifyAsync(bewerbung.ApplicantUserId, ApplicantDmEvent.NewMessage, cancellationToken);
        }
        catch { /* best effort */ }

        return message;
    }

    public async Task<BewerbungMessage> PostAsApplicantAsync(string id, string text, ClaimsPrincipal applicant, CancellationToken cancellationToken = default)
    {
        Permission.RequireApplicant(applicant);
        var content = FromApplicant(text);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bewerbung = await GetOrThrow(db, id, cancellationToken);
        if (bewerbung.ApplicantUserId != applicant.GetAgentId())
        {
            throw new UnauthorizedAccessException("Das ist nicht Ihre Bewerbung.");
        }

        var message = new BewerbungMessage
        {
            BewerbungId = id,
            Audience = BewerbungMessageAudience.Bewerber,
            Text = content,
            AuthorIsApplicant = true,
        };
        db.BewerbungMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(id);

        try
        {
            var recipient = bewerbung.AssignedAgentId;
            if (!string.IsNullOrEmpty(recipient))
            {
                await notifications.NotifyAsync(recipient, NotificationType.Recruiting,
                    $"Bewerber-Antwort ({bewerbung.CaseNumber})", $"/bewerbungen/{id}", cancellationToken);
            }
            else
            {
                var recipients = await HrbRecipientIdsAsync(db, cancellationToken);
                await notifications.NotifyManyAsync(recipients, NotificationType.Recruiting,
                    $"Bewerber-Antwort ({bewerbung.CaseNumber})", $"/bewerbungen/{id}", applicant.GetAgentId(), cancellationToken);
            }
        }
        catch { /* best effort */ }

        return message;
    }

    private async Task EnsureCanReadAsync(AppDbContext db, string id, BewerbungMessageAudience audience, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (audience == BewerbungMessageAudience.Intern)
        {
            Permission.RequireStaffing(actor);
            await OwnApplication.RefuseAsync(db, id, actor, cancellationToken);
            return;
        }
        // Bewerber audience: owner or HRB/leadership
        if (actor.MayStaffing())
        {
            return;
        }
        var ownerId = await db.Bewerbungen.AsNoTracking()
            .Where(b => b.Id == id).Select(b => b.ApplicantUserId).FirstOrDefaultAsync(cancellationToken);
        if (ownerId is null || ownerId != actor.GetAgentId())
        {
            throw new UnauthorizedAccessException("Diese Konversation ist für dich nicht zugänglich.");
        }
    }

    private static async Task<Bewerbung> GetOrThrow(AppDbContext db, string id, CancellationToken cancellationToken)
        => await db.Bewerbungen.FirstOrDefaultAsync(b => b.Id == id, cancellationToken)
           ?? throw new InvalidOperationException("Bewerbung nicht gefunden.");

    private static async Task<Bewerbung> GetForStaffAsync(AppDbContext db, string id, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var bewerbung = await GetOrThrow(db, id, cancellationToken);
        OwnApplication.Refuse(bewerbung.ApplicantUserId, actor);
        return bewerbung;
    }

    private static Task<List<string>> HrbRecipientIdsAsync(AppDbContext db, CancellationToken cancellationToken)
        => db.Users.OnlySelectable()
            .Where(u => u.IsHRB || u.IsAdmin || u.Rank >= DivisionRules.BoardFloor)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
