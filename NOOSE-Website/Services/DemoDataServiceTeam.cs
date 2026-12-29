using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Absences;
using NOOSE_Website.Data.Entities.Decorations;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Services;

/// <summary>Demo colleagues and their personnel files.</summary>
public partial class DemoDataService
{
    private const string ApplicationPrefix = "B";

    private sealed record ColleagueSpec(
        string Id, string Codename, string RealName, string? Badge, Rank? Rank, Division? Division, bool IsHrb,
        AgentStatus Status, int RegisteredDaysAgo, int? LastSeenDaysAgo, string? PublicPhone, string? DiscordName = null,
        Department? Department = null);

    private static readonly ColleagueSpec[] Colleagues =
    [
        new("demo-agent-falke", "Falke", "Eleanor Whitfield", "2", Rank.DeputyDirector, Division.Id, false, AgentStatus.Active, 410, 0, "555-0101", Department: Department.Ciu),
        new("demo-agent-greif", "Greif", "Raymond Ashford", "3", Rank.AssistantDirector, Division.Id, false, AgentStatus.Active, 380, 1, "555-0102", Department: Department.Giu),
        new("demo-agent-kranich", "Kranich", "Nadia Brennan", "4", Rank.SectionChief, Division.Id, true, AgentStatus.Active, 300, 0, "555-0103", Department: Department.Ciu),
        new("demo-agent-wolf", "Wolf", "Elias Moreno", "5", Rank.SectionChief, Division.Hrt, false, AgentStatus.Active, 290, 2, "555-0104", Department: Department.Ciu),
        new("demo-agent-luchs", "Luchs", "Sasha Kim", "6", Rank.SectionChief, Division.Id, false, AgentStatus.Active, 260, 1, "555-0105", Department: Department.Doa),
        new("demo-agent-habicht", "Habicht", "Owen Gallagher", "7", Rank.SpecialAgentInCharge, Division.Id, false, AgentStatus.Active, 220, 0, null, Department: Department.Giu),
        new("demo-agent-fuchs", "Fuchs", "Clara Lindqvist", "8", Rank.SeniorSpecialAgent, Division.Id, true, AgentStatus.Active, 200, 0, null, Department: Department.Ciu),
        new("demo-agent-baer", "Bär", "Jonah Petrakis", "9", Rank.SeniorSpecialAgent, Division.Hrt, false, AgentStatus.Active, 180, 3, null, Department: Department.Giu),
        new("demo-agent-eule", "Eule", "Mira Okafor", "10", Rank.SpecialAgent, Division.Id, false, AgentStatus.Active, 140, 1, null, Department: Department.Doa),
        new("demo-agent-dachs", "Dachs", "Theo Vance", "11", Rank.SpecialAgent, Division.Hrt, false, AgentStatus.Active, 120, 0, null, Department: Department.Ciu),
        new("demo-agent-marder", "Marder", "Ines Novak", "12", Rank.SpecialAgent, Division.Id, false, AgentStatus.Active, 95, 19, null, Department: Department.Giu),
        new("demo-agent-specht", "Specht", "Leon Hartley", "13", Rank.Trainee, Division.Id, false, AgentStatus.Active, 24, 0, null),
        new("demo-agent-reiher", "Reiher", "Ava Castellano", "14", Rank.Trainee, Division.Id, false, AgentStatus.Active, 12, 1, null),
        new("demo-agent-moewe", "Möwe", "Grant Fielding", null, Rank.SpecialAgent, Division.Id, false, AgentStatus.Terminated, 230, 40, null, Department: Department.Doa),
        new("demo-agent-otter", string.Empty, string.Empty, null, null, null, false, AgentStatus.Pending, 2, null, null, "otter.ls"),
    ];

    private const string Falke = "demo-agent-falke";
    private const string Greif = "demo-agent-greif";
    private const string Kranich = "demo-agent-kranich";
    private const string Wolf = "demo-agent-wolf";
    private const string Luchs = "demo-agent-luchs";
    private const string Habicht = "demo-agent-habicht";
    private const string Fuchs = "demo-agent-fuchs";
    private const string Baer = "demo-agent-baer";
    private const string Eule = "demo-agent-eule";
    private const string Dachs = "demo-agent-dachs";
    private const string Marder = "demo-agent-marder";
    private const string Specht = "demo-agent-specht";
    private const string Reiher = "demo-agent-reiher";
    private const string Moewe = "demo-agent-moewe";

    /// <summary>Codename of a seeded agent.</summary>
    private static string CodenameOf(string agentId)
        => agentId == DemoIdentity.AgentId
            ? DemoIdentity.Codename
            : Colleagues.FirstOrDefault(c => c.Id == agentId)?.Codename ?? DemoIdentity.Codename;

    /// <summary>Active colleagues with a rank.</summary>
    private static IEnumerable<ColleagueSpec> ActiveColleagues
        => Colleagues.Where(c => c.Status == AgentStatus.Active && c.Rank is not null);

    /// <summary>Create colleague accounts outside the transaction.</summary>
    private async Task<int> EnsureColleaguesAsync()
    {
        var added = 0;
        foreach (var spec in Colleagues)
        {
            if (await userManager.FindByIdAsync(spec.Id) is not null)
            {
                continue;
            }
            var registered = DateTime.UtcNow.AddDays(-spec.RegisteredDaysAgo);
            var agent = new Agent
            {
                Id = spec.Id,
                UserName = spec.Id,
                DiscordId = spec.Id,
                DiscordUsername = spec.DiscordName ?? spec.Codename.ToLowerInvariant(),
                Codename = spec.Codename,
                RealName = string.IsNullOrEmpty(spec.RealName) ? null : spec.RealName,
                BadgeNumber = spec.Badge,
                Status = spec.Status,
                Rank = spec.Rank,
                IsHRB = spec.IsHrb,
                RegisteredAt = registered,
                ReleasedAt = spec.Rank is null ? null : registered.AddDays(1),
                ReleasedById = spec.Rank is null ? null : DemoIdentity.AgentId,
            };
            if (spec.Division is { } division)
            {
                DivisionRules.Apply(agent, division);
            }
            agent.Department = DepartmentRules.Normalize(agent.Rank, spec.Department);
            if (spec.Status == AgentStatus.Terminated)
            {
                agent.TerminatedAt = DateTime.UtcNow.AddDays(-38);
                agent.TerminatedById = Falke;
                agent.TerminatedByName = "Falke";
                agent.TerminationReason = "Auf eigenen Wunsch ausgeschieden, Wechsel zum LSPD.";
            }
            var result = await userManager.CreateAsync(agent);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Demo-Agent {spec.Id} konnte nicht angelegt werden: "
                    + string.Join("; ", result.Errors.Select(e => e.Description)));
            }
            added++;
        }
        return added;
    }

    /// <summary>Seed last-seen stamps and the public roster.</summary>
    private static async Task<int> SeedColleagueStampsAsync(AppDbContext db, CancellationToken ct)
    {
        foreach (var spec in Colleagues.Where(c => c.LastSeenDaysAgo is not null))
        {
            var seen = DateTime.UtcNow.AddDays(-spec.LastSeenDaysAgo!.Value).AddHours(-2);
            await db.Users.Where(u => u.Id == spec.Id && u.LastSeenAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastSeenAt, seen), ct);
        }

        var visible = ActiveColleagues.Where(c => c.Rank >= Rank.SpecialAgent).Select(c => c.Id).ToList();
        await db.Users.Where(u => visible.Contains(u.Id) && u.HiddenFromPublicRoster)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.HiddenFromPublicRoster, false), ct);

        var withPhone = (await db.OeffentlicheTelefonnummern.Select(p => p.AgentId).ToListAsync(ct)).ToHashSet();
        var added = 0;
        foreach (var spec in Colleagues.Where(c => c.PublicPhone is not null && !withPhone.Contains(c.Id)))
        {
            db.OeffentlicheTelefonnummern.Add(new OeffentlicheTelefonnummer { AgentId = spec.Id, PhoneNumber = spec.PublicPhone! });
            added++;
        }
        return added;
    }

    /// <summary>Seed rank history up to the current rank.</summary>
    private static async Task<int> SeedRankHistoryAsync(AppDbContext db, CancellationToken ct)
    {
        var withHistory = (await db.AgentRankHistories.Select(h => h.AgentId).Distinct().ToListAsync(ct)).ToHashSet();
        var added = 0;

        var specs = Colleagues.Where(c => c.Rank is not null)
            .Select(c => (c.Id, Rank: c.Rank!.Value, c.RegisteredDaysAgo))
            .Append((DemoIdentity.AgentId, Rank.Director, 520));

        foreach (var (id, rank, registeredDaysAgo) in specs)
        {
            if (withHistory.Contains(id))
            {
                continue;
            }
            var steps = (int)rank;
            Rank? previous = null;
            for (var r = 1; r <= steps; r++)
            {
                // spread over tenure
                var daysAgo = registeredDaysAgo - 1 - (registeredDaysAgo - 5) * (r - 1) / Math.Max(1, steps);
                db.AgentRankHistories.Add(new AgentRankHistory
                {
                    AgentId = id,
                    Alt = previous,
                    New = (Rank)r,
                    Timestamp = DateTime.UtcNow.AddDays(-daysAgo),
                    ActorName = id == Falke || id == DemoIdentity.AgentId ? "Behördenleitung" : r <= 4 ? "Kranich" : "Demo",
                    Reason = r == 1 ? "Freigabe nach bestandener Sicherheitsüberprüfung" : "Beförderung nach Beurteilung",
                });
                previous = (Rank)r;
                added++;
            }
        }
        return added;
    }

    /// <summary>Seed notes, evaluations and promotion requests.</summary>
    private static async Task<int> SeedPersonnelFilesAsync(AppDbContext db, List<Restamp> restamps, CancellationToken ct)
    {
        var added = 0;

        (string Agent, AgentNoteKind Kind, int DaysAgo, string Text, string Author)[] notes =
        [
            (Habicht, AgentNoteKind.Commendation, 34, "Hervorragende Vorbereitung des Zugriffs auf der Elysian Island, Lagebild und Einsatzplan waren vollständig.", "Kranich"),
            (Fuchs, AgentNoteKind.Specialization, 80, "Zusatzqualifikation Vernehmungstechnik abgeschlossen.", "Kranich"),
            (Fuchs, AgentNoteKind.Department, 60, "Zusätzlich in der Administration Division eingesetzt.", "Falke"),
            (Wolf, AgentNoteKind.Commendation, 4, "Besonnene Einsatzführung bei der Geiselnahme in der Pacific Standard Bank, keine Verletzten.", "Falke"),
            (Dachs, AgentNoteKind.Training, 45, "Lehrgang Zugriff und Festnahme mit Auszeichnung bestanden.", "Wolf"),
            (Marder, AgentNoteKind.Information, 6, "Seit knapp drei Wochen ohne Rückmeldung, Nachfassen über Discord läuft.", "Kranich"),
            (Marder, AgentNoteKind.Disciplinary, 70, "Ermahnung wegen eines Funkspruchs mit Klarnamen im offenen Kanal.", "Kranich"),
            (Specht, AgentNoteKind.Training, 20, "Grundlehrgang Ermittlung begonnen, Ausbilderin ist Fuchs.", "Fuchs"),
            (Moewe, AgentNoteKind.Termination, 38, "Auf eigenen Wunsch ausgeschieden, Ausrüstung vollständig zurückgegeben.", "Falke"),
            (Eule, AgentNoteKind.Specialization, 50, "Schwerpunkt Finanzermittlungen, unterstützt die Taskforce Kartelle.", "Luchs"),
            (Greif, AgentNoteKind.Commendation, 90, "Hat die Zusammenarbeit mit dem LSPD neu aufgestellt, die Absperrungen laufen seitdem reibungslos.", "Falke"),
            (Luchs, AgentNoteKind.Training, 110, "Lehrgang verdeckte Ermittlung abgeschlossen.", "Greif"),
            (Baer, AgentNoteKind.Disciplinary, 12, "Rüge wegen verspäteter Meldung eines Warnschusses.", "Kranich"),
            (Habicht, AgentNoteKind.Information, 15, "Übernimmt die Ausbildung im Fach Vernehmung, solange Fuchs die Trainees betreut.", "Kranich"),
            (Reiher, AgentNoteKind.Training, 8, "Grundlehrgang Ermittlung begonnen.", "Fuchs"),
            (Kranich, AgentNoteKind.Department, 150, "Zusätzlich Leitung der Administration Division übernommen.", "Falke"),
            (Wolf, AgentNoteKind.Training, 200, "Ausbilder für Zugriff und Festnahme.", "Falke"),
        ];
        var knownNotes = (await db.AgentNotes.IgnoreQueryFilters().Select(n => n.Text).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        foreach (var (agent, kind, daysAgo, text, author) in notes)
        {
            if (!knownNotes.Add(text))
            {
                continue;
            }
            db.AgentNotes.Add(new AgentNote
            {
                AgentId = agent,
                Kind = kind,
                EntryDate = DateTime.UtcNow.AddDays(-daysAgo),
                Text = text,
                AuthorName = author,
            });
            added++;
        }

        (string Agent, string Title, EvaluationGrade Grade, int DaysAgo, string Text, string Author)[] evaluations =
        [
            (Specht, "Beurteilung nach drei Wochen", EvaluationGrade.Good, 3,
                "Arbeitet sorgfältig und fragt nach, wenn etwas unklar ist. Im Funk noch zu ausführlich.", "Fuchs"),
            (Reiher, "Erste Beurteilung", EvaluationGrade.Satisfactory, 2,
                "Motiviert, kennt die Abläufe aber noch nicht sicher. Begleitung bei Vernehmungen weiter nötig.", "Fuchs"),
            (Eule, "Halbjahresbeurteilung", EvaluationGrade.VeryGood, 22,
                "Ihre Auswertung der Kontobewegungen hat den Verdacht gegen das Vinewood Syndikat erst belastbar gemacht.", "Luchs"),
            (Marder, "Halbjahresbeurteilung", EvaluationGrade.Poor, 30,
                "Unzuverlässig bei Terminen, Berichte kommen verspätet. Gespräch geführt, Ziele vereinbart.", "Kranich"),
            (Dachs, "Halbjahresbeurteilung", EvaluationGrade.Good, 26,
                "Sicher im Zugriff, gute Absprachen im Team. Schriftliche Berichte dürfen knapper werden.", "Wolf"),
            (Fuchs, "Halbjahresbeurteilung", EvaluationGrade.VeryGood, 40,
                "Führt Vernehmungen ruhig und strukturiert, bildet die Trainees mit viel Geduld aus.", "Kranich"),
            (Habicht, "Halbjahresbeurteilung", EvaluationGrade.Good, 35,
                "Die Taskforce Hafen läuft unter seiner Führung zielstrebig. Delegiert gelegentlich zu wenig.", "Kranich"),
            (Baer, "Halbjahresbeurteilung", EvaluationGrade.Satisfactory, 33,
                "Zuverlässig im Einsatz, bei der Dokumentation nachlässig. Die Rüge wegen der verspäteten Meldung ist berücksichtigt.", "Wolf"),
            (Specht, "Erste Beurteilung", EvaluationGrade.Satisfactory, 17,
                "Hat sich schnell eingefunden, muss bei der Aktenführung noch sorgfältiger werden.", "Fuchs"),
        ];
        var knownEvaluations = (await db.AgentEvaluations.IgnoreQueryFilters().Select(e => e.AgentId + "|" + e.Title).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var (agent, title, grade, daysAgo, text, author) in evaluations)
        {
            if (!knownEvaluations.Add(agent + "|" + title))
            {
                continue;
            }
            db.AgentEvaluations.Add(new AgentEvaluation
            {
                AgentId = agent,
                Title = title,
                Grade = grade,
                EntryDate = DateTime.UtcNow.AddDays(-daysAgo),
                Text = text,
                AuthorName = author,
            });
            added++;
        }

        (string Agent, Rank Target, PromotionStatus Status, int DaysAgo, string Justification, string Requester, string? Note)[] promotions =
        [
            (Specht, Rank.SpecialAgent, PromotionStatus.Requested, 2,
                "Grundlehrgang fast abgeschlossen, Beurteilung gut. Freigabe zum Special Agent empfohlen.", "Fuchs", null),
            (Eule, Rank.SpecialAgent, PromotionStatus.Approved, 120,
                "Probezeit ohne Beanstandung abgeschlossen.", "Luchs", "Zugestimmt."),
            (Marder, Rank.SeniorSpecialAgent, PromotionStatus.Rejected, 28,
                "Langjährige Erfahrung im Streetgang-Milieu.", "Habicht", "Abgelehnt, die letzte Beurteilung ist negativ."),
        ];
        var withRequest = (await db.AgentPromotionRequests.Select(p => p.AgentId).ToListAsync(ct)).ToHashSet();
        foreach (var (agent, target, status, daysAgo, justification, requester, note) in promotions)
        {
            if (withRequest.Contains(agent))
            {
                continue;
            }
            var request = new AgentPromotionRequest
            {
                AgentId = agent,
                TargetRank = target,
                Justification = justification,
                Status = status,
                RequesterName = requester,
                DeciderName = status == PromotionStatus.Requested ? null : "Kranich",
                DecidedAt = status == PromotionStatus.Requested ? null : DateTime.UtcNow.AddDays(-daysAgo + 2),
                DecisionNote = note,
            };
            db.AgentPromotionRequests.Add(request);
            restamps.Add(new Restamp(typeof(AgentPromotionRequest), request.Id, DateTime.UtcNow.AddDays(-daysAgo), Colleague(requester)));
            added++;
        }
        return added;
    }

    private static string Colleague(string codename)
        => Colleagues.FirstOrDefault(c => c.Codename == codename)?.Id ?? DemoIdentity.AgentId;

    /// <summary>Seed training modules with completions.</summary>
    private static async Task<int> SeedTrainingAsync(AppDbContext db, CancellationToken ct)
    {
        (string Name, string Description, bool Mandatory, int Sort)[] modules =
        [
            ("Grundlehrgang Ermittlung", "Aktenführung, Beweissicherung, erste Vernehmung.", true, 10),
            ("Funk und Lagemeldung", "Rufnamen, Funkdisziplin und die kurze Lagemeldung.", true, 20),
            ("Umgang mit Verschlusssachen", "Einstufungen, Weitergabe und Vernichtung.", true, 30),
            ("Vernehmungstechnik", "Aufbau einer Vernehmung, Umgang mit Wahrheitsserum.", false, 40),
            ("Zugriff und Festnahme", "Taktisches Vorgehen im Team, Eigensicherung.", false, 50),
        ];
        var map = (await db.TrainingModules.IgnoreQueryFilters().ToListAsync(ct))
            .GroupBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var (name, description, mandatory, sort) in modules)
        {
            if (map.ContainsKey(name))
            {
                continue;
            }
            var module = new TrainingModule { Name = name, Description = description, IsMandatory = mandatory, Sorting = sort };
            db.TrainingModules.Add(module);
            map[name] = module;
            added++;
        }

        var done = (await db.AgentModuleCompletions.Select(c => c.AgentId + "|" + c.ModuleId).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var spec in ActiveColleagues)
        {
            var count = spec.Rank switch
            {
                Rank.Trainee => spec.Id == Specht ? 2 : 1,
                Rank.SpecialAgent => 3,
                _ => spec.Division == Division.Hrt ? 5 : 4,
            };
            var index = 0;
            foreach (var (name, _, _, _) in modules.Take(count))
            {
                if (spec.Division != Division.Hrt && name == "Zugriff und Festnahme")
                {
                    continue;
                }
                var module = map[name];
                if (!done.Add(spec.Id + "|" + module.Id))
                {
                    continue;
                }
                db.AgentModuleCompletions.Add(new AgentModuleCompletion
                {
                    AgentId = spec.Id,
                    ModuleId = module.Id,
                    CompletedAt = DateTime.UtcNow.AddDays(-Math.Max(1, spec.RegisteredDaysAgo - 3 - index * 4)),
                    CompleterName = spec.Rank == Rank.Trainee ? "Fuchs" : "Kranich",
                });
                index++;
                added++;
            }
        }
        return added;
    }

    /// <summary>Seed firearm reports and a closed alarm.</summary>
    private static async Task<int> SeedFieldReportsAsync(AppDbContext db, CancellationToken ct)
    {
        var added = 0;
        (string Agent, int DaysAgo, string Reason)[] firearms =
        [
            (Dachs, 6, "Schusswechsel beim Zugriff im Hafenviertel, der Täter hat zuerst geschossen."),
            (Baer, 18, "Warnschuss bei der Verfolgung auf der Route 68, Fahrzeug hat danach angehalten."),
            (Wolf, 4, "Gezielter Schuss bei der Geiselnahme in der Pacific Standard Bank, Täter hatte auf eine Geisel angelegt."),
            (Marder, 12, "Schuss auf einen Hund bei der Festnahme in Strawberry, das Tier griff an."),
        ];
        var knownFirearms = (await db.FirearmUses.IgnoreQueryFilters().Select(f => f.Reason).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        foreach (var (agent, daysAgo, reason) in firearms)
        {
            if (!knownFirearms.Add(reason))
            {
                continue;
            }
            db.FirearmUses.Add(new FirearmUse { AgentId = agent, Timestamp = DateTime.UtcNow.AddDays(-daysAgo), Reason = reason });
            added++;
        }

        const string situation = "Geiselnahme in der Pacific Standard Bank";
        if (!await db.EmergencyAlarms.AnyAsync(a => a.Situation == situation, ct))
        {
            var triggered = DateTime.UtcNow.AddDays(-4).AddHours(-3);
            var alarm = new EmergencyAlarm
            {
                Situation = situation,
                Location = "Pacific Standard Bank, Vinewood",
                Target = Division.Hrt,
                IsEmergency = true,
                Reason = "Drei bewaffnete Täter, zwei Geiseln, LSPD hat abgesperrt.",
                TriggeredById = Wolf,
                TriggeredByName = "Wolf",
                TriggeredAt = triggered,
                Expiry = triggered.AddMinutes(30),
                EndedAt = triggered.AddMinutes(48),
                EndedById = Wolf,
            };
            db.EmergencyAlarms.Add(alarm);
            added++;
            (string Agent, EmergencyAlarmAnswer? Answer, int Minutes)[] answers =
            [
                (Baer, EmergencyAlarmAnswer.Coming, 2), (Dachs, EmergencyAlarmAnswer.Coming, 1), (DemoIdentity.AgentId, null, 0),
            ];
            foreach (var (agent, answer, minutes) in answers)
            {
                db.EmergencyAlarmRecipients.Add(new EmergencyAlarmRecipient
                {
                    AlarmId = alarm.Id,
                    AgentId = agent,
                    Answer = answer,
                    AnsweredAt = answer is null ? null : triggered.AddMinutes(minutes),
                });
                added++;
            }
        }
        return added;
    }

    /// <summary>Seed colleague absences and one decoration.</summary>
    private static async Task<int> SeedColleagueAbsencesAsync(AppDbContext db, CancellationToken ct)
    {
        var withAbsence = (await db.Absences.IgnoreQueryFilters().Select(a => a.AgentId).Distinct().ToListAsync(ct)).ToHashSet();
        (string Agent, int FromOffset, int Days, AbsenceCategory Category, string Reason)[] specs =
        [
            (Luchs, -2, 7, AbsenceCategory.Vacation, "Urlaub, Vertretung übernimmt Greif."),
            (Habicht, 6, 3, AbsenceCategory.Vacation, "Kurzurlaub."),
            (Baer, -9, 2, AbsenceCategory.Sick, "Krankgemeldet."),
            (Eule, 12, 5, AbsenceCategory.RpBreak, "RP-Pause."),
        ];
        var added = 0;
        foreach (var (agent, fromOffset, days, category, reason) in specs)
        {
            if (withAbsence.Contains(agent))
            {
                continue;
            }
            var from = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(fromOffset));
            db.Absences.Add(new Absence
            {
                AgentId = agent,
                FromDate = from,
                ToDate = from.AddDays(days - 1),
                Days = days,
                Category = category,
                Reason = reason,
                AcknowledgedAt = fromOffset < 3 ? DateTime.UtcNow.AddDays(Math.Min(fromOffset, 0) - 1) : null,
                AcknowledgedById = fromOffset < 3 ? Kranich : null,
                AcknowledgedByName = fromOffset < 3 ? "Kranich" : null,
            });
            added++;
        }

        if (!await db.DecorationAwards.AnyAsync(a => a.AgentId == Wolf, ct)
            && await db.Decorations.Where(d => d.IsActive).OrderByDescending(d => d.Order).FirstOrDefaultAsync(ct) is { } decoration)
        {
            db.DecorationAwards.Add(new DecorationAward
            {
                AgentId = Wolf,
                DecorationId = decoration.Id,
                AwardedOn = DateTime.Now.Date.AddDays(-2),
                Citation = "Für die besonnene Führung des Zugriffs in der Pacific Standard Bank, bei dem alle Geiseln unverletzt blieben.",
                RecipientRank = Rank.SectionChief,
                AwardedById = Falke,
                AwardedByName = "Falke",
                SignatoryName = "Eleanor Whitfield",
                SignatoryRank = Rank.DeputyDirector,
            });
            added++;
        }
        return added;
    }

    private sealed record ApplicantSpec(
        string Id, string DiscordName, string Name, int Age, string Employer, string Experience,
        BewerbungStatus Status, int SubmittedDaysAgo, string? AssignedTo, (bool FromApplicant, BewerbungMessageAudience Audience, string Text)[] Messages)
    {
        /// <summary>Drawn in list and record; without one the question mark shows.</summary>
        public PersonLook? Look { get; init; }

        /// <summary>Why a decided application was decided that way.</summary>
        public string? DecisionNote { get; init; }

        public int DecidedDaysAgo { get; init; }
    }

    private const string Bell = "demo-bewerber-bell";
    private const string Grant = "demo-bewerber-grant";
    private const string Winter = "demo-bewerber-winter";

    private static readonly ApplicantSpec[] Applicants =
    [
        new("demo-bewerber-ward", "j.ward", "Julian Ward", 29, "Los Santos Police Department",
            "Vier Jahre Streifendienst, zuletzt in der Ermittlungsgruppe Drogen.",
            BewerbungStatus.Eingereicht, 1, null, [])
        {
            Look = new() { Hair = HairStyle.Short, Colour = HairColour.Brown, Chin = ChinShape.Strong },
        },
        new("demo-bewerber-sato", "emi.sato", "Emi Sato", 33, "San Andreas Medical Services",
            "Rettungsdienst, Notfallsanitäterin, Erfahrung mit Lagen mit vielen Verletzten.",
            BewerbungStatus.InSicherheitspruefung, 6, Fuchs,
            [
                (false, BewerbungMessageAudience.Bewerber, "Vielen Dank für Ihre Bewerbung. Wir führen jetzt die Sicherheitsüberprüfung durch und melden uns."),
                (true, BewerbungMessageAudience.Bewerber, "Danke! Brauchen Sie noch Unterlagen von mir?"),
                (false, BewerbungMessageAudience.Intern, "Referenz beim LSMD angefragt, Rückmeldung steht aus."),
            ])
        {
            Look = new() { Hair = HairStyle.Bun, Colour = HairColour.Black, Glasses = Eyewear.Glasses },
        },
        new("demo-bewerber-grant", "d.grant", "Desmond Grant", 41, "Department of Justice",
            "Zwölf Jahre Staatsanwaltschaft, Schwerpunkt organisierte Kriminalität.",
            BewerbungStatus.ImVorstellungsgespraech, 14, Kranich,
            [
                (false, BewerbungMessageAudience.Bewerber, "Ihre Sicherheitsüberprüfung ist abgeschlossen. Wir laden Sie zu einem Gespräch ein."),
                (true, BewerbungMessageAudience.Bewerber, "Gern, der vorgeschlagene Termin passt mir."),
                (false, BewerbungMessageAudience.Intern, "Sehr erfahren, passt gut zur Taskforce Kartelle. Gespräch mit Luchs zusammen führen."),
            ]),
        new(Bell, "n.bell", "Nora Bell", 27, "Los Santos Sheriff Department",
            "Drei Jahre Streifendienst, davor Leitstelle.",
            BewerbungStatus.ImTest, 9, Fuchs, []),
        new("demo-bewerber-brenner", "k.brenner", "Kai Brenner", 31, "Los Santos Customs",
            "Sechs Jahre Zollfahndung im Hafen.",
            BewerbungStatus.Angenommen, 40, Kranich, [])
        {
            DecisionNote = "Ruhiges Gespräch, sehr gutes Testergebnis. Beginnt als Trainee.",
            DecidedDaysAgo = 21,
        },
        new(Winter, "r.winter", "Rosa Winter", 35, "Weazel News",
            "Zehn Jahre Recherche für die Lokalredaktion.",
            BewerbungStatus.Abgelehnt, 30, Kranich, [])
        {
            DecisionNote = "Die Referenzen ließen sich nicht bestätigen.",
            DecidedDaysAgo = 12,
        },
    ];

    /// <summary>Create applicant accounts outside the transaction.</summary>
    private async Task<int> EnsureApplicantAccountsAsync()
    {
        var added = 0;
        foreach (var spec in Applicants)
        {
            if (await userManager.FindByIdAsync(spec.Id) is not null)
            {
                continue;
            }
            var result = await userManager.CreateAsync(new Agent
            {
                Id = spec.Id,
                UserName = spec.Id,
                DiscordId = spec.Id,
                DiscordUsername = spec.DiscordName,
                Codename = string.Empty,
                Status = AgentStatus.Applicant,
                RegisteredAt = DateTime.UtcNow.AddDays(-spec.SubmittedDaysAgo - 1),
            });
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Demo-Bewerber {spec.Id} konnte nicht angelegt werden: "
                    + string.Join("; ", result.Errors.Select(e => e.Description)));
            }
            added++;
        }
        return added;
    }

    private async Task<int> SeedApplicationsAsync(AppDbContext db, List<Restamp> restamps, CancellationToken ct)
    {
        var known = (await db.Bewerbungen.IgnoreQueryFilters().Select(b => b.ApplicantUserId).ToListAsync(ct)).ToHashSet();
        var added = 0;
        foreach (var spec in Applicants)
        {
            if (known.Contains(spec.Id))
            {
                continue;
            }
            var submitted = DateTime.UtcNow.AddDays(-spec.SubmittedDaysAgo);
            var application = new Bewerbung
            {
                CaseNumber = await caseNumbers.NextAsync(db, ApplicationPrefix, ct),
                ApplicantUserId = spec.Id,
                Name = spec.Name,
                BirthDate = DateTime.UtcNow.Date.AddYears(-spec.Age).AddDays(-40),
                Employer = spec.Employer,
                PriorExperience = spec.Experience,
                CoverLetter = "Ich möchte meine Erfahrung dort einbringen, wo schwere Kriminalität bekämpft wird. "
                    + "Das FIB arbeitet behördenübergreifend und gründlich, genau so will ich arbeiten.",
                StreamConsent = true,
                Look = PersonLook.Stored(spec.Look),
                Status = spec.Status,
                AssignedAgentId = spec.AssignedTo,
                AssignedAgentName = spec.AssignedTo is null ? null : CodenameOf(spec.AssignedTo),
                SecurityCheckPassed = spec.Status >= BewerbungStatus.ImTest ? true : null,
                SubmittedAt = submitted,
                DecisionNote = spec.DecisionNote,
                DecidedByName = spec.DecisionNote is null ? null : CodenameOf(spec.AssignedTo!),
                DecidedAt = spec.DecisionNote is null ? null : DateTime.UtcNow.AddDays(-spec.DecidedDaysAgo),
            };
            db.Bewerbungen.Add(application);
            restamps.Add(new Restamp(typeof(Bewerbung), application.Id, submitted, spec.Id));
            added++;

            var step = 1;
            foreach (var (fromApplicant, audience, text) in spec.Messages)
            {
                var message = new BewerbungMessage
                {
                    BewerbungId = application.Id,
                    Audience = audience,
                    Text = text,
                    AuthorIsApplicant = fromApplicant,
                    AuthorName = fromApplicant ? spec.Name : CodenameOf(spec.AssignedTo!),
                };
                db.BewerbungMessages.Add(message);
                restamps.Add(new Restamp(typeof(BewerbungMessage), message.Id,
                    submitted.AddHours(step * 9), fromApplicant ? spec.Id : spec.AssignedTo ?? DemoIdentity.AgentId));
                added++;
                if (fromApplicant && spec.Status == BewerbungStatus.InSicherheitspruefung)
                {
                    message.ModifiedAt = submitted.AddHours(step * 9).AddMinutes(3);
                    db.MessageVersions.Add(new MessageVersion
                    {
                        ApplicationMessageId = message.Id, Text = "Danke! Brauchen Sie noch was?", IsHtml = true,
                        WrittenAt = submitted.AddHours(step * 9), ReplacedAt = message.ModifiedAt.Value,
                    });
                    added++;
                }
                step++;
            }
        }
        return added;
    }

    private sealed record QuestionSpec(
        string Prompt, TestQuestionType Type, int Points, string? Category, bool AllowMultiple, bool? YesNo,
        (string Label, bool Correct)[] Options);

    private static readonly QuestionSpec[] ApplicantQuestions =
    [
        new("Wer ordnet eine Durchsuchung an, wenn keine Gefahr im Verzug ist?", TestQuestionType.MultipleChoice, 2, "Recht", false, null,
            [("Eine Richterin oder ein Richter", true), ("Die Teamleitung", false), ("Die Pressestelle", false)]),
        new("Was gehört in die erste Meldung über Funk?", TestQuestionType.MultipleChoice, 2, "Funk", true, null,
            [("Ort", true), ("Anzahl der Beteiligten", true), ("Die eigene Meinung dazu", false)]),
        new("Darf eine Quelle mit zugesagter Anonymität namentlich in den Bericht?", TestQuestionType.YesNo, 1, "Quellen", false, false, []),
        new("Beschreibe, wie du eine Geisellage meldest.", TestQuestionType.FreeText, 4, "Funk", false, null, []),
        new("Wie gehst du mit einem Zeugen um, der Angst hat?", TestQuestionType.FreeText, 4, "Quellen", false, null, []),
    ];

    private static readonly QuestionSpec[] RadioQuestions =
    [
        new("Bestätigst du jeden Funkspruch der Leitung?", TestQuestionType.YesNo, 1, "Funk", false, true, []),
        new("Nennst du auf offenem Kanal Klarnamen?", TestQuestionType.YesNo, 1, "Funk", false, false, []),
    ];

    /// <summary>Tests, two attempts, interview ratings and a ban; each only when missing.</summary>
    private static async Task<int> SeedRecruitingAsync(AppDbContext db, CancellationToken ct)
    {
        var added = 0;
        var (entry, entryAdded) = await EnsureTestAsync(db, "Eignungstest Agent", "Grundlagen für den Dienst.", 70, 60, 1,
            ApplicantQuestions, ct);
        var (_, radioAdded) = await EnsureTestAsync(db, "Funkdisziplin", "Kurz und knapp.", 80, 15, 2, RadioQuestions, ct);
        added += entryAdded + radioAdded;

        var applications = await db.Bewerbungen
            .Where(b => b.ApplicantUserId == Bell || b.ApplicantUserId == Grant || b.ApplicantUserId == Winter)
            .ToDictionaryAsync(b => b.ApplicantUserId, ct);

        if (applications.TryGetValue(Bell, out var open))
        {
            added += await EnsureAttemptAsync(db, open, entry, completedDaysAgo: 1, gradedDaysAgo: null,
                [
                    "Ich melde Ort, Zahl der Geiseln und der Täter und die Waffen, danach halte ich den Kanal frei, bis die Leitung antwortet.",
                    "Ich suche einen ruhigen Ort, verspreche nichts, was ich nicht halten kann, und erkläre, was mit der Aussage passiert.",
                ], ct);
        }
        if (applications.TryGetValue(Grant, out var graded))
        {
            added += await EnsureAttemptAsync(db, graded, entry, completedDaysAgo: 6, gradedDaysAgo: 5,
                [
                    "Ort, Lage, Zahl der Beteiligten und was ich brauche. Dann Funkdisziplin.",
                    "Erst zuhören, dann erklären, welche Schutzmöglichkeiten es wirklich gibt.",
                ], ct);
            added += await EnsureRatingAsync(db, graded.Id, Kranich, [8, 9, 7, 9, 6], ct);
            added += await EnsureRatingAsync(db, graded.Id, Luchs, [7, 8, 8, 9, 7], ct);
        }
        if (applications.TryGetValue(Winter, out var rejected)
            && !await db.Bewerbungssperren.IgnoreQueryFilters().AnyAsync(s => s.AgentId == Winter, ct))
        {
            db.Bewerbungssperren.Add(new Bewerbungssperre
            {
                AgentId = Winter,
                DiscordId = Winter,
                ApplicantName = rejected.Name,
                BewerbungId = rejected.Id,
                BannedUntil = DateTime.UtcNow.AddDays(12),
                Reason = rejected.DecisionNote,
                CreatedByName = CodenameOf(Kranich),
            });
            added++;
        }
        return added;
    }

    private static async Task<(BewerbungTest Test, int Added)> EnsureTestAsync(AppDbContext db, string title, string description,
        int passPercent, int minutes, int sorting, QuestionSpec[] questions, CancellationToken ct)
    {
        if (await db.BewerbungTests.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Title == title, ct) is { } known)
        {
            return (known, 0);
        }
        var test = new BewerbungTest
        {
            Title = title,
            Description = description,
            PassPercent = passPercent,
            TimeLimitMinutes = minutes,
            Sorting = sorting,
        };
        db.BewerbungTests.Add(test);
        var added = 1;
        for (var i = 0; i < questions.Length; i++)
        {
            var spec = questions[i];
            var question = new BewerbungTestQuestion
            {
                TestId = test.Id,
                Type = spec.Type,
                Prompt = spec.Prompt,
                Sorting = i + 1,
                Points = spec.Points,
                Category = spec.Category,
                AllowMultiple = spec.AllowMultiple,
                CorrectYesNo = spec.YesNo,
            };
            db.BewerbungTestQuestions.Add(question);
            added++;
            for (var o = 0; o < spec.Options.Length; o++)
            {
                db.BewerbungTestOptions.Add(new BewerbungTestOption
                {
                    QuestionId = question.Id,
                    Label = spec.Options[o].Label,
                    IsCorrect = spec.Options[o].Correct,
                    Sorting = o + 1,
                });
                added++;
            }
        }
        await db.SaveChangesAsync(ct);
        return (test, added);
    }

    private static async Task<int> EnsureAttemptAsync(AppDbContext db, Bewerbung application, BewerbungTest test, int completedDaysAgo,
        int? gradedDaysAgo, string[] written, CancellationToken ct)
    {
        if (await db.BewerbungTestAssignments.IgnoreQueryFilters()
                .AnyAsync(a => a.BewerbungId == application.Id && a.TestId == test.Id, ct))
        {
            return 0;
        }
        var completed = DateTime.UtcNow.AddDays(-completedDaysAgo);
        var graded = gradedDaysAgo is not null;
        var assignment = new BewerbungTestAssignment
        {
            BewerbungId = application.Id,
            TestId = test.Id,
            AssignedByName = CodenameOf(Fuchs),
            StartedAt = completed.AddMinutes(-38),
            DeadlineAt = completed.AddMinutes(22),
            TimeLimitMinutes = test.TimeLimitMinutes,
            CompletedAt = completed,
            GradedAt = gradedDaysAgo is { } days ? DateTime.UtcNow.AddDays(-days) : null,
            GradedByName = graded ? CodenameOf(Kranich) : null,
            FinalPoints = graded ? 12 : null,
            FinalMaxPoints = graded ? 13 : null,
            FinalPassPercent = graded ? test.PassPercent : null,
        };
        db.BewerbungTestAssignments.Add(assignment);
        var added = 1;

        var questions = await db.BewerbungTestQuestions.Where(q => q.TestId == test.Id).OrderBy(q => q.Sorting).ToListAsync(ct);
        var questionIds = questions.Select(q => q.Id).ToList();
        var options = await db.BewerbungTestOptions.Where(o => questionIds.Contains(o.QuestionId)).OrderBy(o => o.Sorting).ToListAsync(ct);
        var free = 0;
        int[] points = [4, 3];
        foreach (var question in questions)
        {
            var answer = new BewerbungTestAnswer { AssignmentId = assignment.Id, QuestionId = question.Id };
            switch (question.Type)
            {
                case TestQuestionType.MultipleChoice:
                    var own = options.Where(o => o.QuestionId == question.Id).ToList();
                    var ticked = !graded && !question.AllowMultiple
                        ? own.Where(o => !o.IsCorrect).Take(1).ToList()
                        : own.Where(o => o.IsCorrect).ToList();
                    answer.SelectedOptionId = ticked.Count == 1 ? ticked[0].Id : null;
                    answer.SelectedOptionIds = TestGrading.JoinOptionIds(ticked.Select(o => o.Id).ToList());
                    break;
                case TestQuestionType.YesNo:
                    answer.FreeTextAnswer = question.CorrectYesNo == true ? "Ja" : "Nein";
                    break;
                default:
                    answer.FreeTextAnswer = free < written.Length ? written[free] : null;
                    answer.ManualPoints = graded && free < points.Length ? points[free] : null;
                    free++;
                    break;
            }
            db.BewerbungTestAnswers.Add(answer);
            added++;
        }
        return added;
    }

    private static async Task<int> EnsureRatingAsync(AppDbContext db, string applicationId, string raterId, int[] values,
        CancellationToken ct)
    {
        if (await db.Bewertungsboegen.AnyAsync(s => s.BewerbungId == applicationId && s.RaterId == raterId, ct))
        {
            return 0;
        }
        var scores = RatingRules.Defaults.Select((c, i) => (c.Id, Value: values[i])).ToDictionary(x => x.Id, x => x.Value);
        db.Bewertungsboegen.Add(new Bewertungsbogen
        {
            BewerbungId = applicationId,
            RaterId = raterId,
            RaterName = CodenameOf(raterId),
            ScoresJson = JsonSerializer.Serialize(scores),
        });
        return 1;
    }
}
