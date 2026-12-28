using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Radio;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Demo rows of the service area: internal tests, the radio plan, the demo agent's follow-ups and changed records.</summary>
public partial class DemoDataService
{
    private const string TestRadio = "Funk im Einsatz";
    private const string TestSources = "Umgang mit Quellen";

    // invented for the demo, no question of the real catalogue
    private static readonly QuestionSpec[] DutyRadioQuestions =
    [
        new("Was sagst du zuerst, wenn du den Kanal betrittst?", TestQuestionType.MultipleChoice, 2, "Funk", false, null,
            [("Deinen Codenamen", true), ("Deinen Standort", false), ("Den Namen der Leitung", false)]),
        new("Was lässt du auf einem offenen Kanal weg?", TestQuestionType.MultipleChoice, 2, "Funk", true, null,
            [("Klarnamen", true), ("Adressen von Quellen", true), ("Deinen Codenamen", false)]),
        new("Darf ein zweiter Trupp auf demselben Kanal arbeiten?", TestQuestionType.YesNo, 1, "Funk", false, true, []),
        new("Der Kanal ist gestört. Was tust du?", TestQuestionType.FreeText, 4, "Einsatz", false, null, []),
    ];

    private static readonly QuestionSpec[] DutySourceQuestions =
    [
        new("Wer kennt den Klarnamen einer Quelle?", TestQuestionType.MultipleChoice, 2, "Quellen", false, null,
            [("Nur wer sie führt", true), ("Das ganze Team", false), ("Die Pressestelle", false)]),
        new("Triffst du eine Quelle zweimal am selben Ort?", TestQuestionType.YesNo, 1, "Quellen", false, false, []),
        new("Eine Quelle verlangt mehr Geld als vereinbart. Wie gehst du vor?", TestQuestionType.FreeText, 4, "Quellen", false, null, []),
    ];

    private static async Task<int> SeedDutyAsync(AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions,
        DemoRecords records, List<Restamp> restamps, CancellationToken ct)
        => await SeedAgentTestsAsync(db, restamps, ct)
            + await SeedRadioPlanAsync(db, records, ct)
            + await SeedOwnFollowupsAsync(db, people, factions, records, ct)
            + await SeedChangedRecordsAsync(db, people, factions, ct);

    private static async Task<int> SeedAgentTestsAsync(AppDbContext db, List<Restamp> restamps, CancellationToken ct)
    {
        var (radio, radioAdded) = await EnsureTestAsync(db, TestRadio, "Was auf dem Kanal gilt, wenn es schnell gehen muss.", 70, 20, 3,
            DutyRadioQuestions, ct);
        var (sources, sourcesAdded) = await EnsureTestAsync(db, TestSources, "Vertrauen, Treffen, Bezahlung.", 60, 30, 4, DutySourceQuestions, ct);
        if (radioAdded > 0)
        {
            radio.Usage = TestUsage.Intern;
            // half of the right ticks is worth half of the points
            foreach (var several in await db.BewerbungTestQuestions.Where(q => q.TestId == radio.Id && q.AllowMultiple).ToListAsync(ct))
            {
                several.PartialCredit = true;
            }
        }
        if (sourcesAdded > 0)
        {
            sources.Usage = TestUsage.Intern;
        }
        var now = DateTime.UtcNow;
        // states as an agent leaves them: waiting for points, not begun, overdue, running and graded
        var added = radioAdded + sourcesAdded;
        added += await EnsureAgentAttemptAsync(db, restamps, radio, Specht, 4, now.AddDays(3), now.AddHours(-20), graded: false,
            "Ich wechsle auf den Ausweichkanal, melde mich dort mit Codenamen und sage der Leitung, wer noch fehlt.", ct, mixed: true);
        added += await EnsureAgentAttemptAsync(db, restamps, sources, Dachs, 6, now.AddDays(1), now.AddHours(-44), graded: false,
            "Ich verspreche nichts und kläre den Betrag erst mit meiner Teamleitung.", ct);
        added += await EnsureAgentAttemptAsync(db, restamps, radio, Eule, 12, now.AddDays(-4), now.AddDays(-6), graded: true,
            "Ausweichkanal, kurze Meldung, Rückfrage der Leitung abwarten.", ct);
        added += await EnsureAgentAttemptAsync(db, restamps, sources, Reiher, 5, now.AddDays(6), null, graded: false, null, ct);
        added += await EnsureAgentAttemptAsync(db, restamps, sources, Baer, 9, now.AddDays(-1), null, graded: false, null, ct);
        return added;
    }

    /// <param name="written">The free text; the other questions are answered right.</param>
    /// <param name="mixed">One choice ticked wrong and one only half, for a sheet with every state.</param>
    private static async Task<int> EnsureAgentAttemptAsync(AppDbContext db, List<Restamp> restamps, BewerbungTest test, string agentId,
        int assignedDaysAgo, DateTime dueAt, DateTime? completedAt, bool graded, string? written, CancellationToken ct, bool mixed = false)
    {
        if (await db.AgentTestAssignments.IgnoreQueryFilters().AnyAsync(a => a.AgentId == agentId && a.TestId == test.Id, ct))
        {
            return 0;
        }
        var questions = await db.BewerbungTestQuestions.Where(q => q.TestId == test.Id).OrderBy(q => q.Sorting).ToListAsync(ct);
        var most = questions.Sum(q => q.Points);
        var now = DateTime.UtcNow;
        var assignment = new AgentTestAssignment
        {
            AgentId = agentId,
            TestId = test.Id,
            AssignedById = Kranich,
            AssignedByName = CodenameOf(Kranich),
            DueAt = dueAt,
            StartedAt = completedAt?.AddMinutes(-14),
            DeadlineAt = completedAt?.AddMinutes(test.TimeLimitMinutes!.Value - 14),
            TimeLimitMinutes = completedAt is null ? null : test.TimeLimitMinutes,
            CompletedAt = completedAt,
            GradedAt = graded ? completedAt?.AddHours(5) : null,
            GradedByName = graded ? CodenameOf(Kranich) : null,
            FinalPoints = graded ? most - 1 : null,
            FinalMaxPoints = graded ? most : null,
            FinalPassPercent = graded ? test.PassPercent : null,
            Passed = graded ? true : null,
            // worker already reminded
            DueReminderSentAt = dueAt < now.AddDays(1) ? dueAt.AddDays(-1) : null,
            OverdueReminderSentAt = dueAt < now ? dueAt.AddMinutes(5) : null,
        };
        db.AgentTestAssignments.Add(assignment);
        restamps.Add(new Restamp(typeof(AgentTestAssignment), assignment.Id, now.AddDays(-assignedDaysAgo), Kranich));
        var added = 1;
        if (completedAt is null)
        {
            return added;
        }

        var ids = questions.Select(q => q.Id).ToList();
        var options = (await db.BewerbungTestOptions.Where(o => ids.Contains(o.QuestionId)).OrderBy(o => o.Sorting).ToListAsync(ct)).ToLookup(o => o.QuestionId);
        foreach (var question in questions)
        {
            var ticked = options[question.Id].Where(o => o.IsCorrect).Select(o => o.Id).ToList();
            if (mixed && ticked.Count > 0)
            {
                ticked = question.AllowMultiple ? [ticked[0]] : [options[question.Id].First(o => !o.IsCorrect).Id];
            }
            var free = question.Type == TestQuestionType.FreeText;
            db.AgentTestAnswers.Add(new AgentTestAnswer
            {
                AssignmentId = assignment.Id,
                QuestionId = question.Id,
                SelectedOptionId = ticked.Count == 1 ? ticked[0] : null,
                SelectedOptionIds = ticked.Count == 0 ? null : TestGrading.JoinOptionIds(ticked),
                FreeTextAnswer = free ? written : question.Type == TestQuestionType.YesNo ? question.CorrectYesNo == true ? "Ja" : "Nein" : null,
                ManualPoints = free && graded ? question.Points - 1 : null,
            });
            added++;
        }
        return added;
    }

    private static async Task<int> SeedRadioPlanAsync(AppDbContext db, DemoRecords records, CancellationToken ct)
    {
        (string Frequency, string Label, RadioScope Scope, PartnerAgency? Agency, string? Taskforce, string? Note, bool Classified)[] specs =
        [
            ("411.7", "Leitstelle", RadioScope.Noose, null, null, "Immer besetzt, hier meldest du dich zuerst.", false),
            ("415.5", "HRT Einsatz", RadioScope.Noose, null, null, "Nur während eines Zugriffs.", false),
            ("418.9", "Observation Hafen", RadioScope.Noose, null, records.Taskforces.GetValueOrDefault(TaskforceHarbour)?.Id, null, false),
            ("421.3", "Führung", RadioScope.Noose, null, null, null, true),
            ("430.1", "Leitstelle LSPD", RadioScope.Partner, PartnerAgency.LSPD, null, "Bei gemeinsamen Lagen.", false),
            ("446.5", "Ausweichkanal", RadioScope.Other, null, null, "Wenn die Leitstelle gestört ist.", false),
        ];
        var known = (await db.Funkkanaele.IgnoreQueryFilters().Select(c => c.Label).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var added = 0;
        foreach (var spec in specs)
        {
            if (!known.Add(spec.Label))
            {
                continue;
            }
            db.Funkkanaele.Add(new RadioChannel
            {
                Frequency = spec.Frequency,
                Label = spec.Label,
                Scope = spec.Scope,
                Agency = spec.Agency,
                TaskforceId = spec.Taskforce,
                Note = spec.Note,
                IsClassified = spec.Classified,
            });
            added++;
        }
        return added;
    }

    // the demo agent's own list: one overdue, one today, one this week, one later
    private static async Task<int> SeedOwnFollowupsAsync(AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions,
        DemoRecords records, CancellationToken ct)
    {
        (string Type, string? Id, int DueInDays, ReminderLead? Lead, string Note)[] specs =
        [
            (nameof(Person), people.GetValueOrDefault("Pablo Cruz")?.Id, -2, null, "Nachfragen, ob das Handy ausgewertet ist."),
            (nameof(Case), records.Cases.GetValueOrDefault(CaseLaundering)?.Id, 0, ReminderLead.OneHour, "Bei der Bank nach den Kontoauszügen fragen."),
            (nameof(Faction), factions.GetValueOrDefault("The Lost MC")?.Id, 4, ReminderLead.TenMinutes, "Neue Gesichter am Clubhaus abgleichen."),
            (nameof(Operation), records.Operations.GetValueOrDefault(OperationWatch)?.Id, 16, null, "Ergebnis der Observation nachtragen."),
        ];
        var known = (await db.Followups.IgnoreQueryFilters().Where(f => f.Note != null).Select(f => f.Note!).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var now = DateTime.UtcNow;
        var added = 0;
        foreach (var (type, id, dueInDays, lead, note) in specs)
        {
            if (id is null || !known.Add(note))
            {
                continue;
            }
            // the last minute of the day stays due today at any hour
            var due = MeetingTime.ToUtc(MeetingTime.Day(now).AddDays(dueInDays)
                .ToDateTime(dueInDays == 0 ? new TimeOnly(23, 59) : lead is null ? TimeOnly.MinValue : new TimeOnly(18, 30)));
            db.Followups.Add(new Followup
            {
                EntityType = type,
                EntityId = id,
                DueAt = due,
                HasTime = lead is not null,
                Lead = lead ?? ReminderLead.None,
                Note = note,
                ResponsibleAgentId = DemoIdentity.AgentId,
                // worker already notified
                NotifiedAt = due < now ? due.AddMinutes(1) : null,
                EscalatedAt = due < now ? due.AddHours(1) : null,
            });
            added++;
        }
        return added;
    }

    // what the fan-out writes for a changed record that is followed
    private static async Task<int> SeedChangedRecordsAsync(AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions,
        CancellationToken ct)
    {
        (string Name, string? Href, int HoursAgo)[] specs =
        [
            ("Ricardo Mendez", people.GetValueOrDefault("Ricardo Mendez") is { } person ? $"/personen/{person.Id}" : null, 3),
            ("Los Santos Vagos", factions.GetValueOrDefault("Los Santos Vagos") is { } faction ? $"/fraktionen/{faction.Id}" : null, 27),
        ];
        var known = (await db.Notifications.IgnoreQueryFilters()
                .Where(n => n.RecipientId == DemoIdentity.AgentId && n.Type == NotificationType.RecordModified).Select(n => n.Href).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var added = 0;
        foreach (var (name, href, hoursAgo) in specs)
        {
            if (href is null || !known.Add(href))
            {
                continue;
            }
            db.Notifications.Add(new Notification
            {
                RecipientId = DemoIdentity.AgentId,
                Type = NotificationType.RecordModified,
                Title = $"„{name}“ wurde aktualisiert.",
                Href = href,
                CreatedAt = DateTime.UtcNow.AddHours(-hoursAgo),
            });
            added++;
        }
        return added;
    }
}
