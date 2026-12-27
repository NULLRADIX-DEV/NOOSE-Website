using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Operations;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IEmergencyAlarmService" />
public class EmergencyAlarmService(IDbContextFactory<AppDbContext> dbFactory, EmergencyAlarmBroadcaster broadcaster,
    INotificationService notifications, IOperationService operations) : IEmergencyAlarmService
{
    private const int ListLimit = 100;

    /// <summary>Audit entity type of a change to the default runtime.</summary>
    public const string SettingAuditType = "EmergencyAlarmSettings";

    private const string AlreadyLinked = "Dieser Einsatzalarm gehört schon zu einer Operation.";

    /// <summary>Column length of an operation title; a longer situation is cut to it.</summary>
    public const int MaxOperationTitle = 200;

    public async Task<string> TriggerAsync(EmergencyAlarmInput input, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        if (!EmergencyAlarmRules.MayTrigger(actor))
        {
            throw new UnauthorizedAccessException("Einen Einsatzalarm lösen nur interne Agenten mit Schreibrecht aus.");
        }
        var situation = input.Situation?.Trim();
        if (string.IsNullOrEmpty(situation))
        {
            throw new InvalidOperationException("Bitte die Lage angeben.");
        }
        if (situation.Length > EmergencyAlarmRules.MaxSituation)
        {
            throw new InvalidOperationException($"Die Lage darf höchstens {EmergencyAlarmRules.MaxSituation} Zeichen lang sein.");
        }
        var location = input.Location.TrimToNull();
        if (location is { Length: > EmergencyAlarmRules.MaxLocation })
        {
            throw new InvalidOperationException($"Der Ort darf höchstens {EmergencyAlarmRules.MaxLocation} Zeichen lang sein.");
        }
        if (input.Target is { } target && !Enum.IsDefined(target))
        {
            throw new InvalidOperationException("Unbekannte Abteilung.");
        }
        if (input.DurationMinutes is { } chosen)
        {
            EmergencyAlarmRules.RequireValidMinutes(chosen);
        }
        RequireMayClassify(input.IsClassified, actor);
        var isEmergency = EmergencyAlarmRules.NeedsReason(actor);
        var reason = isEmergency ? CriticalChange.RequireReason(input.Reason, "Ein Einsatzalarm bei Gefahr im Verzug") : null;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var minutes = input.DurationMinutes ?? await LoadDefaultMinutesAsync(db, cancellationToken);
        var alarm = new EmergencyAlarm
        {
            Situation = situation,
            Location = location,
            Target = input.IsClassified ? Division.Hrt : input.Target,
            IsClassified = input.IsClassified,
            IsEmergency = isEmergency,
            Reason = reason,
            Expiry = now.AddMinutes(minutes),
        };
        return await SendAsync(db, alarm, actor, now, EmergencyAlarmText.Title(situation, location), cancellationToken);
    }

    public async Task<string> PingAsync(PingInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        if (!EmergencyAlarmRules.MayPing(actor))
        {
            throw new UnauthorizedAccessException("Pings sendet nur die Führung mit Schreibrecht.");
        }
        var subject = input.Subject?.Trim();
        if (string.IsNullOrEmpty(subject))
        {
            throw new InvalidOperationException("Bitte angeben, worum es geht.");
        }
        if (subject.Length > EmergencyAlarmRules.MaxSituation)
        {
            throw new InvalidOperationException($"Der Text darf höchstens {EmergencyAlarmRules.MaxSituation} Zeichen lang sein.");
        }
        var location = input.Location.TrimToNull();
        if (location is { Length: > EmergencyAlarmRules.MaxLocation })
        {
            throw new InvalidOperationException($"Der Ort darf höchstens {EmergencyAlarmRules.MaxLocation} Zeichen lang sein.");
        }
        if (input.Target is { } target && !Enum.IsDefined(target))
        {
            throw new InvalidOperationException("Unbekannte Abteilung.");
        }
        RequireMayClassify(input.IsClassified, actor);
        var now = DateTime.UtcNow;
        var scheduled = DateTime.SpecifyKind(input.ScheduledAtUtc, DateTimeKind.Utc);
        EmergencyAlarmRules.RequireValidSchedule(scheduled, now);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ping = new EmergencyAlarm
        {
            Kind = EmergencyAlarmKind.Ping,
            Situation = subject,
            Location = location,
            Target = input.IsClassified ? Division.Hrt : input.Target,
            IsClassified = input.IsClassified,
            ScheduledAt = scheduled,
            // answers until start
            Expiry = scheduled,
        };
        return await SendAsync(db, ping, actor, now, EmergencyAlarmText.PingTitle(subject, scheduled, location), cancellationToken);
    }

    /// <summary>Stamps the triggerer, freezes the recipients, stores and pings.</summary>
    private async Task<string> SendAsync(AppDbContext db, EmergencyAlarm alarm, ClaimsPrincipal actor, DateTime now,
        string title, CancellationToken cancellationToken)
    {
        var meId = actor.GetAgentId()!;
        var recipientIds = await RecipientIdsAsync(db, alarm.Target, alarm.IsClassified, now, cancellationToken);
        var meName = await db.Users.Where(u => u.Id == meId).Select(u => u.Codename).FirstOrDefaultAsync(cancellationToken);
        alarm.TriggeredById = meId;
        alarm.TriggeredByName = string.IsNullOrWhiteSpace(meName) ? actor.GetCodename() ?? string.Empty : meName;
        alarm.TriggeredAt = now;
        var situation = alarm.Situation;
        var isEmergency = alarm.IsEmergency;
        // triggerer stands in the list as coming, inside the target or not
        alarm.Recipients.Add(new EmergencyAlarmRecipient
        {
            AgentId = meId, Answer = EmergencyAlarmAnswer.Coming, AnsweredAt = now,
        });
        foreach (var agentId in recipientIds.Where(id => id != meId))
        {
            alarm.Recipients.Add(new EmergencyAlarmRecipient { AgentId = agentId });
        }
        db.EmergencyAlarms.Add(alarm);
        await db.SaveChangesAsync(cancellationToken);

        var href = Href(alarm.Id);
        try
        {
            await notifications.NotifyManyAsync(recipientIds.Where(id => id != meId).ToList(), NotificationType.EmergencyAlarm,
                title, href, meId, cancellationToken);
        }
        catch { /* best effort */ }
        // own try: a failed call-out must not swallow it
        if (isEmergency)
        {
            try
            {
                var leadership = await db.Users.AsNoTracking().OnlySelectable()
                    .Where(u => u.IsAdmin || u.Rank >= RankRules.LeadershipFloor)
                    .Where(u => u.Id != meId)
                    .Select(u => u.Id)
                    .ToListAsync(cancellationToken);
                await notifications.NotifyManyAsync(leadership, NotificationType.EmergencyAlarmByAgent,
                    EmergencyAlarmText.ByAgentTitle(alarm.TriggeredByName, situation), href, meId, cancellationToken);
            }
            catch { /* best effort */ }
        }

        Announce(alarm.Id, EmergencyAlarmChangeKind.Triggered, recipientIds, meId);
        return alarm.Id;
    }

    // keeps Modified listeners
    private void Announce(string alarmId, EmergencyAlarmChangeKind kind, IReadOnlyCollection<string>? recipientIds,
        string? actorId)
    {
        broadcaster.Report(alarmId);
        broadcaster.Report(new EmergencyAlarmChange(alarmId, kind, recipientIds, actorId));
    }

    public async Task<int> GetDefaultMinutesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await LoadDefaultMinutesAsync(db, cancellationToken);
    }

    public async Task SaveDefaultMinutesAsync(int minutes, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireAdmin(actor);
        EmergencyAlarmRules.RequireValidMinutes(minutes);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var before = await LoadDefaultMinutesAsync(db, cancellationToken);
        var value = minutes.ToString(CultureInfo.InvariantCulture);
        var row = await db.SystemSettings.FirstOrDefaultAsync(
            s => s.Key == SystemSettingKeys.EmergencyAlarmDurationMinutes, cancellationToken);
        if (row is null)
        {
            db.SystemSettings.Add(new SystemSetting { Key = SystemSettingKeys.EmergencyAlarmDurationMinutes, Value = value });
        }
        else
        {
            row.Value = value;
        }
        db.AuditLogs.Add(ManualAudit.Row(SettingAuditType, "global", AuditAction.Modified, actor,
            ManualAudit.Change("Dauer eines Einsatzalarms", $"{before} Minuten", $"{minutes} Minuten")));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task<int> LoadDefaultMinutesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var raw = await db.SystemSettings.AsNoTracking()
            .Where(s => s.Key == SystemSettingKeys.EmergencyAlarmDurationMinutes)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);
        return EmergencyAlarmRules.ParseDefaultMinutes(raw);
    }

    public async Task RespondAsync(string alarmId, EmergencyAlarmAnswer answer, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        RequireReader(actor);
        if (!Enum.IsDefined(answer))
        {
            throw new InvalidOperationException("Unbekannte Antwort.");
        }
        var meId = actor.GetAgentId();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var alarm = await FindAsync(db, alarmId, cancellationToken);
        if (!EmergencyAlarmRules.IsOpen(alarm, DateTime.UtcNow))
        {
            throw new InvalidOperationException("Der Einsatzalarm ist beendet, Antworten sind nicht mehr möglich.");
        }
        var row = await db.EmergencyAlarmRecipients
            .FirstOrDefaultAsync(r => r.AlarmId == alarmId && r.AgentId == meId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Dieser Einsatzalarm ruft dich nicht.");

        row.Answer = answer;
        row.AnsweredAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        Announce(alarmId, EmergencyAlarmChangeKind.Answered, null, meId);
    }

    public async Task RepingAsync(string alarmId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        RequireReader(actor);
        var meId = actor.GetAgentId();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var alarm = await FindAsync(db, alarmId, cancellationToken);
        if (alarm.TriggeredById != meId)
        {
            throw new UnauthorizedAccessException("Nachpingen kann nur, wer den Einsatzalarm ausgelöst hat.");
        }
        if (!EmergencyAlarmRules.IsOpen(alarm, DateTime.UtcNow))
        {
            throw new InvalidOperationException("Der Einsatzalarm ist beendet.");
        }
        if (alarm.RepingedAt is not null)
        {
            throw new InvalidOperationException("Dieser Einsatzalarm wurde schon einmal nachgepingt.");
        }

        // claim once: two tabs may race here
        var now = DateTime.UtcNow;
        var claimed = await db.EmergencyAlarms
            .Where(a => a.Id == alarmId && a.RepingedAt == null && a.EndedAt == null && a.Expiry > now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.RepingedAt, now)
                .SetProperty(a => a.ModifiedAt, now)
                .SetProperty(a => a.ModifiedById, meId), cancellationToken);
        if (claimed == 0)
        {
            throw new InvalidOperationException("Der Einsatzalarm ist beendet oder wurde schon einmal nachgepingt.");
        }
        // ExecuteUpdate bypasses the interceptors
        db.AuditLogs.Add(ManualAudit.Row(nameof(EmergencyAlarm), alarmId, AuditAction.Modified, actor,
            ManualAudit.Change("Nachgepingt", null, now)));
        await db.SaveChangesAsync(cancellationToken);

        IReadOnlyCollection<string>? repinged = null;
        try
        {
            var open = await db.EmergencyAlarmRecipients.AsNoTracking()
                .Where(r => r.AlarmId == alarmId && r.Answer == null && r.AgentId != meId)
                .Select(r => r.AgentId)
                .ToListAsync(cancellationToken);
            repinged = open;
            var title = alarm is { Kind: EmergencyAlarmKind.Ping, ScheduledAt: { } scheduled }
                ? EmergencyAlarmText.PingRepingTitle(alarm.Situation, scheduled, alarm.Location)
                : EmergencyAlarmText.RepingTitle(alarm.Situation, alarm.Location);
            await notifications.NotifyManyAsync(open, NotificationType.EmergencyAlarm, title, Href(alarmId), meId, cancellationToken);
        }
        catch { /* best effort */ }

        Announce(alarmId, EmergencyAlarmChangeKind.Reping, repinged, meId);
    }

    public async Task EndAsync(string alarmId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        RequireReader(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var alarm = await FindAsync(db, alarmId, cancellationToken);
        if (!EmergencyAlarmRules.MayEnd(actor, alarm))
        {
            throw new UnauthorizedAccessException("Beenden kann nur, wer den Einsatzalarm ausgelöst hat, oder die Führung.");
        }
        // expired ones are closed already, the sweep stamps them
        var now = DateTime.UtcNow;
        if (!EmergencyAlarmRules.IsOpen(alarm, now))
        {
            return;
        }

        alarm.EndedAt = now;
        alarm.EndedById = actor.GetAgentId();
        await db.SaveChangesAsync(cancellationToken);

        Announce(alarmId, EmergencyAlarmChangeKind.Ended, null, alarm.EndedById);
    }

    public async Task<string> ConvertToOperationAsync(string alarmId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        RequireReader(actor);
        var meId = actor.GetAgentId();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var alarm = await FindConvertibleAsync(db, alarmId, actor, cancellationToken);
        if (!EmergencyAlarmRules.MayCreateOperation(actor, alarm))
        {
            throw new UnauthorizedAccessException(
                "Aus einem eingestuften Einsatzalarm legen nur das HRT, Inhaber einer RAP-Freigabe und das Board eine Operation an.");
        }
        var coming = await ComingAsync(db, alarmId, cancellationToken);

        // title is one line
        var title = alarm.Situation.ReplaceLineEndings(" ");
        // creator becomes investigation lead
        var operation = await operations.CreateAsync(new OperationInput
        {
            Title = title.Length <= MaxOperationTitle ? title : title[..MaxOperationTitle],
            Status = OperationStatus.Running,
            Location = alarm.Location,
            // inherit secrecy
            SecrecyLevel = alarm.IsClassified ? DocumentClassification.Tru : null,
            // already UTC, must not shift
            Start = DateTime.SpecifyKind(alarm.TriggeredAt, DateTimeKind.Utc),
        }, actor, cancellationToken);
        if (!await ClaimAsync(db, alarmId, operation.Id, actor, cancellationToken))
        {
            // lost the race: drop the duplicate
            try
            {
                var duplicate = await db.Operations.FirstOrDefaultAsync(o => o.Id == operation.Id, cancellationToken);
                if (duplicate is not null)
                {
                    db.Operations.Remove(duplicate);
                    CriticalChange.NoteDeletion(db, nameof(Operation), duplicate.Id,
                        "Doppelt aus einem Einsatzalarm angelegt.", actor);
                    await db.SaveChangesAsync(cancellationToken);
                }
            }
            catch { /* best effort */ }
            throw new InvalidOperationException(AlreadyLinked);
        }
        await AllocateAsync(operation.Id, coming.Where(id => id != meId), actor, cancellationToken);

        Announce(alarmId, EmergencyAlarmChangeKind.Converted, null, meId);
        return operation.Id;
    }

    public async Task AttachToOperationAsync(string alarmId, string operationId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        RequireReader(actor);
        var meId = actor.GetAgentId();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await FindConvertibleAsync(db, alarmId, actor, cancellationToken);
        var operation = await db.Operations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == operationId, cancellationToken)
            ?? throw new InvalidOperationException("Diese Operation gibt es nicht.");
        // checked up front: with nobody new to allocate the allocation would never ask
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Operation), operation.Id, operation.SecrecyLevel, cancellationToken);
        if (!actor.IsLeadership() && !await db.OperationAgents.AnyAsync(
                a => a.OperationId == operationId && a.AgentId == meId && a.IsInvestigationLead, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An eine Operation hängen dürfen nur die Führung oder ein Ermittlungsleiter dieser Akte.");
        }
        var allocated = (await db.OperationAgents.AsNoTracking()
                .Where(a => a.OperationId == operationId)
                .Select(a => a.AgentId)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var coming = await ComingAsync(db, alarmId, cancellationToken);

        if (!await ClaimAsync(db, alarmId, operationId, actor, cancellationToken))
        {
            throw new InvalidOperationException(AlreadyLinked);
        }
        await AllocateAsync(operationId, coming.Where(id => !allocated.Contains(id)), actor, cancellationToken);

        Announce(alarmId, EmergencyAlarmChangeKind.Converted, null, meId);
    }

    public async Task<List<EmergencyAlarmSummary>> GetListAsync(ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        if (!EmergencyAlarmRules.MayRead(actor))
        {
            return new();
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await SummariesAsync(OnlyReadable(db.EmergencyAlarms.AsNoTracking(), actor)
            .OrderByDescending(a => a.TriggeredAt)
            .Take(ListLimit), cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, EmergencyAlarmRowExtras>> GetRowExtrasAsync(IReadOnlyList<string> alarmIds,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        if (!EmergencyAlarmRules.MayRead(actor) || alarmIds.Count == 0)
        {
            return new Dictionary<string, EmergencyAlarmRowExtras>();
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var alarms = await OnlyReadable(db.EmergencyAlarms.AsNoTracking(), actor)
            .Where(a => alarmIds.Contains(a.Id))
            .Select(a => new { a.Id, a.Location, a.Reason, a.Expiry })
            .ToListAsync(cancellationToken);
        // recipients of the readable ones only
        var readable = alarms.Select(a => a.Id).ToList();
        var rows = (await db.EmergencyAlarmRecipients.AsNoTracking()
                .Where(r => readable.Contains(r.AlarmId))
                .Select(r => new { r.AlarmId, r.AgentId, r.Agent!.Codename, r.Answer, r.AnsweredAt })
                .ToListAsync(cancellationToken))
            .ToLookup(r => r.AlarmId);
        return alarms.ToDictionary(a => a.Id, a => new EmergencyAlarmRowExtras(a.Location, a.Reason, a.Expiry,
            rows[a.Id]
                .OrderBy(r => AnswerOrder(r.Answer))
                .ThenBy(r => r.Codename, StringComparer.OrdinalIgnoreCase)
                .Select(r => new EmergencyAlarmRow(r.AgentId, r.Codename, r.Answer, r.AnsweredAt))
                .ToList()));
    }

    public async Task<int> CountAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        if (!EmergencyAlarmRules.MayRead(actor))
        {
            return 0;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await OnlyReadable(db.EmergencyAlarms.AsNoTracking(), actor)
            .OrderByDescending(a => a.TriggeredAt)
            .Take(ListLimit)
            .CountAsync(cancellationToken);
    }

    public async Task<List<EmergencyAlarmSummary>> GetOpenForMeAsync(ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        var meId = actor.GetAgentId();
        if (!EmergencyAlarmRules.MayRead(actor) || string.IsNullOrEmpty(meId))
        {
            return new();
        }
        var now = DateTime.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await SummariesAsync(db.EmergencyAlarms.AsNoTracking()
            .Where(a => a.EndedAt == null && a.Expiry > now)
            .Where(a => a.Recipients.Any(r => r.AgentId == meId && r.Answer == null))
            .OrderByDescending(a => a.TriggeredAt), cancellationToken);
    }

    public async Task<EmergencyAlarmDetail?> GetDetailAsync(string alarmId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        if (!EmergencyAlarmRules.MayRead(actor))
        {
            return null;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var alarm = await OnlyReadable(db.EmergencyAlarms.AsNoTracking(), actor)
            .FirstOrDefaultAsync(a => a.Id == alarmId, cancellationToken);
        if (alarm is null)
        {
            return null;
        }
        var rows = (await db.EmergencyAlarmRecipients.AsNoTracking()
                .Where(r => r.AlarmId == alarmId)
                .Select(r => new EmergencyAlarmRow(r.AgentId, r.Agent!.Codename, r.Answer, r.AnsweredAt))
                .ToListAsync(cancellationToken))
            .OrderBy(r => AnswerOrder(r.Answer))
            .ThenBy(r => r.Codename, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var now = DateTime.UtcNow;
        var isOpen = EmergencyAlarmRules.IsOpen(alarm, now);
        var meId = actor.GetAgentId();
        var mine = rows.FirstOrDefault(r => r.AgentId == meId);
        var mayEnd = EmergencyAlarmRules.MayEnd(actor, alarm);
        var summary = Summary(alarm, isOpen,
            rows.Count(r => r.Answer == EmergencyAlarmAnswer.Coming),
            rows.Count(r => r.Answer == EmergencyAlarmAnswer.NotComing),
            rows.Count(r => r.Answer is null));

        var mayConvert = !isOpen && alarm.OperationId is null && alarm.Kind == EmergencyAlarmKind.Alarm && mayEnd;
        return new EmergencyAlarmDetail(summary, alarm.Location, alarm.Reason, alarm.Expiry,
            MayAnswer: isOpen && mine is not null && actor.MayWrite(),
            MyAnswer: mine?.Answer,
            MayReping: isOpen && alarm.RepingedAt is null && actor.MayWrite() && alarm.TriggeredById == meId,
            MayEnd: isOpen && mayEnd,
            MayConvert: mayConvert,
            MayCreateOperation: mayConvert && EmergencyAlarmRules.MayCreateOperation(actor, alarm),
            Rows: rows);
    }

    // selectable ∩ target − absent today
    private static async Task<List<string>> RecipientIdsAsync(AppDbContext db, Division? target, bool isClassified,
        DateTime nowUtc, CancellationToken cancellationToken)
    {
        var agents = await db.Users.AsNoTracking().OnlySelectable().ToListAsync(cancellationToken);
        var absent = (await db.Absences.AsNoTracking().Covering(MeetingTime.Day(nowUtc))
                .Select(a => a.AgentId)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        return agents
            .Where(a => target is not { } division || DivisionRules.IsMember(a, division)
                // plus leadership
                || isClassified && (a.IsAdmin || a.Rank >= RankRules.LeadershipFloor))
            .Where(a => !absent.Contains(a.Id))
            .Select(a => a.Id)
            .ToList();
    }

    private static async Task<List<EmergencyAlarmSummary>> SummariesAsync(IQueryable<EmergencyAlarm> alarms,
        CancellationToken cancellationToken)
    {
        var rows = await alarms
            .Select(a => new
            {
                Alarm = a,
                Coming = a.Recipients.Count(r => r.Answer == EmergencyAlarmAnswer.Coming),
                NotComing = a.Recipients.Count(r => r.Answer == EmergencyAlarmAnswer.NotComing),
                Open = a.Recipients.Count(r => r.Answer == null),
            })
            .ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        return rows
            .Select(r => Summary(r.Alarm, EmergencyAlarmRules.IsOpen(r.Alarm, now), r.Coming, r.NotComing, r.Open))
            .ToList();
    }

    private static EmergencyAlarmSummary Summary(EmergencyAlarm alarm, bool isOpen, int coming, int notComing, int open)
        => new(alarm.Id, alarm.Situation, alarm.Target, alarm.TriggeredByName, alarm.TriggeredAt, isOpen,
            coming, notComing, open, alarm.OperationId, alarm.IsEmergency, alarm.Kind, alarm.ScheduledAt, alarm.IsClassified);

    /// <summary>Drops classified call-outs the viewer neither receives nor may read.</summary>
    private static IQueryable<EmergencyAlarm> OnlyReadable(IQueryable<EmergencyAlarm> alarms, ClaimsPrincipal actor)
    {
        if (EmergencyAlarmRules.MayReadClassified(actor))
        {
            return alarms;
        }
        var meId = actor.GetAgentId() ?? string.Empty;
        return alarms.Where(a => !a.IsClassified || a.Recipients.Any(r => r.AgentId == meId));
    }

    private static void RequireMayClassify(bool isClassified, ClaimsPrincipal actor)
    {
        if (isClassified && !EmergencyAlarmRules.MayClassify(actor))
        {
            throw new UnauthorizedAccessException("Als Verschlusssache alarmieren nur HRT und Führung.");
        }
    }

    private static void RequireReader(ClaimsPrincipal actor)
    {
        if (!EmergencyAlarmRules.MayRead(actor))
        {
            throw new UnauthorizedAccessException("Einsatzalarme sind internen Agenten vorbehalten.");
        }
    }

    private static async Task<EmergencyAlarm> FindAsync(AppDbContext db, string alarmId, CancellationToken cancellationToken)
        => await db.EmergencyAlarms.FirstOrDefaultAsync(a => a.Id == alarmId, cancellationToken)
           ?? throw new InvalidOperationException("Diesen Einsatzalarm gibt es nicht.");

    // ended, not yet linked, triggerer or leadership
    private static async Task<EmergencyAlarm> FindConvertibleAsync(AppDbContext db, string alarmId, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        var alarm = await FindAsync(db, alarmId, cancellationToken);
        if (!EmergencyAlarmRules.MayEnd(actor, alarm))
        {
            throw new UnauthorizedAccessException("Überführen kann nur, wer den Einsatzalarm ausgelöst hat, oder die Führung.");
        }
        if (EmergencyAlarmRules.IsOpen(alarm, DateTime.UtcNow))
        {
            throw new InvalidOperationException("Der Einsatzalarm läuft noch, erst beenden.");
        }
        if (alarm.OperationId is not null)
        {
            throw new InvalidOperationException(AlreadyLinked);
        }
        if (alarm.Kind != EmergencyAlarmKind.Alarm)
        {
            throw new InvalidOperationException("Ein Ping wird keine Operation.");
        }
        return alarm;
    }

    // two tabs may race here
    private static async Task<bool> ClaimAsync(AppDbContext db, string alarmId, string operationId, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var meId = actor.GetAgentId();
        var claimed = await db.EmergencyAlarms
            .Where(a => a.Id == alarmId && a.OperationId == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.OperationId, operationId)
                .SetProperty(a => a.ModifiedAt, now)
                .SetProperty(a => a.ModifiedById, meId), cancellationToken);
        if (claimed == 0)
        {
            return false;
        }
        // ExecuteUpdate bypasses the interceptors
        db.AuditLogs.Add(ManualAudit.Row(nameof(EmergencyAlarm), alarmId, AuditAction.Modified, actor,
            ManualAudit.Change("Operation", null, operationId)));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    // one stale agent must not strand the rest
    private async Task AllocateAsync(string operationId, IEnumerable<string> agentIds, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        foreach (var agentId in agentIds)
        {
            try
            {
                await operations.AgentAllocateAsync(operationId, agentId, false, actor, cancellationToken);
            }
            catch { /* best effort */ }
        }
    }

    // stale accounts would make the allocation throw
    private static Task<List<string>> ComingAsync(AppDbContext db, string alarmId, CancellationToken cancellationToken)
    {
        var selectable = db.Users.OnlySelectable().Select(u => u.Id);
        return db.EmergencyAlarmRecipients.AsNoTracking()
            .Where(r => r.AlarmId == alarmId && r.Answer == EmergencyAlarmAnswer.Coming)
            .Where(r => selectable.Contains(r.AgentId))
            .Select(r => r.AgentId)
            .ToListAsync(cancellationToken);
    }

    // coming, then not coming, then open
    private static int AnswerOrder(EmergencyAlarmAnswer? answer) => answer switch
    {
        EmergencyAlarmAnswer.Coming => 0,
        EmergencyAlarmAnswer.NotComing => 1,
        _ => 2,
    };

    private static string Href(string alarmId) => $"/einsatzalarme/{alarmId}";
}
