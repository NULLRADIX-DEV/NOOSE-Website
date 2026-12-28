using System.Security.Claims;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Meetings;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Infrastructure.Presentations;
using NOOSE_Website.Models.Appointments;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Meetings;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Presentations;
using NOOSE_Website.Models.Shift;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Words, cells, phases, rights and order of the calendar, the meetings and the presentations.</summary>
public sealed class DutyRecordModelTests
{
    // a Tuesday
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0);

    // ---------- words ----------

    [Theory]
    [InlineData(0, "Heute")]
    [InlineData(1, "Morgen")]
    [InlineData(2, "Übermorgen")]
    [InlineData(-1, "Gestern")]
    [InlineData(3, "Am Freitag")]
    [InlineData(6, "Am Montag")]
    [InlineData(9, "Am 24.\u00a0Dezember")]
    [InlineData(-5, "Am 10.\u00a0Dezember")]
    [InlineData(20, "Am 4.\u00a0Januar 2027")]
    public void A_day_is_told_from_today(int days, string expected)
        => Assert.Equal(expected, WhenWords.Day(Now.AddDays(days), Now));

    [Fact]
    public void Clock_and_span_leave_out_what_nobody_needs()
    {
        var start = new DateTime(2026, 12, 16, 19, 0, 0);

        Assert.Equal("Morgen um 19 Uhr", WhenWords.Start(start, false, Now));
        Assert.Equal("Morgen um 19:30 Uhr", WhenWords.Start(start.AddMinutes(30), false, Now));
        Assert.Equal("Morgen, den ganzen Tag", WhenWords.Start(start, true, Now));
        Assert.Equal("Ab 19:00", WhenWords.Span(start, null, false));
        Assert.Equal("19:00 bis 21:00", WhenWords.Span(start, start.AddHours(2), false));
        Assert.Equal("19:00 bis 17.12., 01:00", WhenWords.Span(start, start.AddHours(6), false));
        Assert.Equal("Ganztägig bis 18.12.", WhenWords.Span(start, start.AddDays(2), true));
    }

    [Theory]
    [InlineData("Lagezentrum, FIB HQ", "im Lagezentrum")]
    [InlineData("Besprechungsraum 2, FIB HQ", "in Besprechungsraum 2")]
    [InlineData("Schießstand Pillbox Hill", "am Schießstand Pillbox Hill")]
    [InlineData("Mission Row Police Station", "in der Mission Row Police Station")]
    [InlineData("Asservatenkammer", "in der Asservatenkammer")]
    [InlineData("Bezirksgericht Los Santos, Saal 2", "im Bezirksgericht Los Santos")]
    [InlineData("Im Hafen", "im Hafen")]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    public void A_place_takes_its_preposition(string? place, string? expected) => Assert.Equal(expected, WhenWords.At(place));

    [Fact]
    public void Many_names_end_in_a_number()
    {
        Assert.Equal("Falke, Fuchs", WhenWords.Names(["Falke", "Fuchs"]));
        Assert.Equal("A, B, C, D, E", WhenWords.Names(["A", "B", "C", "D", "E"]));
        Assert.Equal("A, B, C, D und zwei weitere", WhenWords.Names(["A", "B", "C", "D", "E", "F"]));
    }

    // ---------- calendar ----------

    private static CalendarEntry Entry(string id, CalendarSource source, DateTime start, DateTime? end = null, bool whole = false,
        bool obsolete = false, string? title = null)
        => new(id, title ?? "Eintrag " + id, start, end, whole, source, "/kalender/" + id, obsolete);

    [Fact]
    public void An_entry_over_days_stands_on_each_of_them()
    {
        var from = new DateOnly(2026, 12, 1);
        var to = new DateOnly(2026, 12, 31);
        var night = Entry("n", CalendarSource.Appointment, new DateTime(2026, 12, 10, 22, 0, 0), new DateTime(2026, 12, 11, 3, 0, 0));
        var midnight = Entry("m", CalendarSource.Appointment, new DateTime(2026, 12, 12, 20, 0, 0), new DateTime(2026, 12, 13));
        var away = Entry("a", CalendarSource.Absence, new DateTime(2026, 12, 30), new DateTime(2027, 1, 3), whole: true);

        var items = CalendarPlan.Items([night, midnight, away], from, to);

        Assert.Equal([10, 11], items.Where(i => i.Id == "n").Select(i => i.Day.Day));
        Assert.Equal(new TimeOnly(22, 0), items[0].Time);
        // the second day has no start of its own
        Assert.Null(items[1].Time);
        Assert.Equal([12], items.Where(i => i.Id == "m").Select(i => i.Day.Day));
        // nothing beyond the period
        Assert.Equal([30, 31], items.Where(i => i.Id == "a").Select(i => i.Day.Day));
        Assert.All(items.Where(i => i.Id == "a"), i => Assert.Equal(CalendarTone.Quiet, i.Tone));
    }

    [Fact]
    public void The_kind_is_told_by_word_and_weight()
    {
        // a due date has no clock
        var due = Assert.Single(CalendarPlan.Items([Entry("0", CalendarSource.Job, Now.Date.AddHours(1), title: "Bericht")], new(2026, 12, 1), new(2026, 12, 31)));
        Assert.Null(due.Time);
        Assert.Equal("Als Nächstes heute: Fällig: Bericht.",
            CalendarPlan.Sentence([Entry("0", CalendarSource.Job, Now.Date.AddHours(1), title: "Bericht")], Now, current: true));
        Assert.Equal("Fällig: Bericht", CalendarPlan.Line(Entry("1", CalendarSource.Job, Now, title: "Bericht")));
        Assert.Equal("Operation Nachtfalke", CalendarPlan.Line(Entry("2", CalendarSource.Operation, Now, title: "Nachtfalke")));
        Assert.Equal("Operation Nachtfalke", CalendarPlan.Line(Entry("3", CalendarSource.Operation, Now, title: "Operation Nachtfalke")));
        Assert.Equal("Besprechung: Lagerunde", CalendarPlan.Line(Entry("4", CalendarSource.Meeting, Now, title: "Lagerunde")));
        Assert.Equal("Wiedervorlage: Max Muster, anrufen", CalendarPlan.Line(Entry("6", CalendarSource.Followup, Now, title: "Wiedervorlage: Max Muster (FIB-P-2026-0041) · anrufen")));
        Assert.Equal("Wochenbesprechung", CalendarPlan.Line(Entry("5", CalendarSource.Meeting, Now, title: "Wochenbesprechung")));
        Assert.All(CalendarDisplay.All, s => Assert.NotEqual("Eintrag", CalendarPlan.Word(s)));
    }

    [Fact]
    public void Both_calendars_together_hold_every_kind()
        => Assert.Equal(CalendarDisplay.All.Order(),
            CalendarPlan.Sources(CalendarMode.My).Union(CalendarPlan.Sources(CalendarMode.Authority)).Order());

    [Fact]
    public void Hidden_kinds_and_days_survive_the_address()
    {
        foreach (var source in CalendarDisplay.All)
        {
            Assert.Equal(source, Assert.Single(CalendarPlan.ReadHidden(CalendarPlan.WriteHidden(new HashSet<CalendarSource> { source }))));
        }
        Assert.Empty(CalendarPlan.ReadHidden("quatsch"));
        Assert.Null(CalendarPlan.WriteHidden(new HashSet<CalendarSource>()));

        var today = new DateOnly(2026, 12, 15);
        Assert.Equal(new DateOnly(2027, 2, 3), CalendarPlan.ReadDay("2027-02-03", today));
        Assert.Equal(today, CalendarPlan.ReadDay("03.02.2027", today));
        Assert.Equal(today, CalendarPlan.ReadDay("0001-01-01", today));
        Assert.All(CalendarPlan.Views, v => Assert.Equal(v.View, CalendarPlan.ReadView(v.Key)));
        Assert.Equal(CalendarView.Month, CalendarPlan.ReadView(null));
    }

    [Fact]
    public void Paging_moves_by_what_is_shown()
    {
        var day = new DateOnly(2026, 12, 31);

        Assert.Equal((new DateOnly(2026, 12, 28), new DateOnly(2027, 1, 3)), CalendarPlan.Period(CalendarView.Week, day));
        Assert.Equal((new DateOnly(2026, 12, 1), day), CalendarPlan.Period(CalendarView.Month, day));
        Assert.Equal(new DateOnly(2027, 1, 7), CalendarPlan.Step(CalendarView.Week, day, 1));
        Assert.Equal(new DateOnly(2026, 11, 30), CalendarPlan.Step(CalendarView.Month, day, -1));
        Assert.Equal("Dezember 2026", CalendarPlan.Title(CalendarView.Month, day));
        Assert.Equal("28. Dezember bis 3. Januar", CalendarPlan.Title(CalendarView.Week, day));
        Assert.Equal("Januar", CalendarPlan.StepWord(CalendarView.List, day, 1));
    }

    [Fact]
    public void The_calendar_names_what_comes_next()
    {
        var next = Entry("t", CalendarSource.Appointment, Now.AddDays(1).Date.AddHours(18), title: "Einweisung");
        var off = Entry("o", CalendarSource.Appointment, Now.AddHours(1), obsolete: true);
        var team = Entry("q", CalendarSource.TeamAbsence, Now.Date.AddDays(1), whole: true);

        Assert.Equal("Als Nächstes morgen um 18 Uhr: Einweisung.", CalendarPlan.Sentence([off, team, next], Now, current: true));
        Assert.Equal("In diesem Zeitraum steht nichts mehr an.", CalendarPlan.Sentence([off], Now, current: true));
        Assert.Equal("Hier steht nichts im Kalender.", CalendarPlan.Sentence([], Now, current: false));
        Assert.Equal("Zwei Einträge.", CalendarPlan.Sentence([off, next], Now, current: false));
    }

    [Fact]
    public void The_shift_takes_only_what_happens_today()
    {
        var lines = ShiftNews.Today(
        [
            Entry("spaeter", CalendarSource.Meeting, Now.AddHours(6), Now.AddHours(7)),
            Entry("vorbei", CalendarSource.Appointment, Now.AddHours(-3), Now.AddHours(-2)),
            Entry("weg", CalendarSource.Absence, Now.Date.AddDays(-1), Now.Date.AddDays(1), whole: true),
            Entry("abgesagt", CalendarSource.Appointment, Now.AddHours(2), obsolete: true),
            Entry("aufgabe", CalendarSource.Job, Now.AddHours(2)),
            // the service counts the next midnight in
            Entry("morgen", CalendarSource.Absence, Now.Date.AddDays(1), Now.Date.AddDays(2), whole: true),
        ], Now);

        Assert.Equal(["h:vorbei", "h:spaeter", "h:weg"], lines.Select(l => l.Key));
        Assert.Equal(["Vorbei", "Besprechung", "Deine Abmeldung"], lines.Select(l => l.Entry.Sub));
        Assert.Equal("Ganztags", lines[2].Entry.Meta);
    }

    // ---------- appointments ----------

    private static DateTime Utc(DateTime local) => DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();

    private static Appointment Appointment(DateTime start, AppointmentStatus status = AppointmentStatus.Planned) => new()
    {
        Id = "t1", Title = "Lagerunde", CaseNumber = "FIB-TM-1", Start = Utc(start), End = Utc(start.AddHours(2)), Status = status,
        Location = "Lagezentrum, FIB HQ", CreatedById = "autor",
    };

    [Theory]
    [InlineData(0, false, "Morgen um 19 Uhr im Lagezentrum, noch ohne Teilnehmer.")]
    [InlineData(1, true, "Morgen um 19 Uhr im Lagezentrum, nur du nimmst teil.")]
    [InlineData(1, false, "Morgen um 19 Uhr im Lagezentrum, eine Person nimmt teil.")]
    [InlineData(8, true, "Morgen um 19 Uhr im Lagezentrum, acht nehmen teil.")]
    public void An_appointment_is_one_sentence(int people, bool mine, string expected)
        => Assert.Equal(expected, AppointmentRecord.Sentence(Appointment(Now.Date.AddDays(1).AddHours(19)), people, mine, Now));

    [Fact]
    public void A_called_off_appointment_says_so_first()
        => Assert.Equal("Abgesagt. Geplant war morgen um 19 Uhr im Lagezentrum.",
            AppointmentRecord.Sentence(Appointment(Now.Date.AddDays(1).AddHours(19), AppointmentStatus.Canceled), 3, false, Now));

    [Fact]
    public void The_next_step_follows_from_time_and_status()
    {
        var ahead = Appointment(Now.AddDays(1));
        var over = Appointment(Now.AddDays(-1));

        Assert.Equal(AppointmentStep.Edit, AppointmentRecord.NextStep(ahead, true, Now));
        Assert.Equal(AppointmentStep.Finish, AppointmentRecord.NextStep(over, true, Now));
        Assert.Equal(AppointmentStep.Reschedule, AppointmentRecord.NextStep(Appointment(Now, AppointmentStatus.Postponed), true, Now));
        Assert.Equal(AppointmentStep.None, AppointmentRecord.NextStep(over, false, Now));
        // a whole day ends with it
        over.AllDay = true;
        over.Start = Utc(Now.Date);
        over.End = null;
        Assert.False(AppointmentRecord.Past(over, Now));
    }

    [Fact]
    public void Only_the_creator_and_the_leadership_change_an_appointment()
    {
        var appointment = Appointment(Now);

        Assert.True(AppointmentRecord.MayEdit(appointment, ClaimsPrincipalBuilder.Agent("autor").WithRank(Rank.Trainee).Build()));
        Assert.True(AppointmentRecord.MayEdit(appointment, ClaimsPrincipalBuilder.Agent("chef").WithRank(Rank.Director).Build()));
        Assert.False(AppointmentRecord.MayEdit(appointment, ClaimsPrincipalBuilder.Agent("x").WithRank(Rank.SpecialAgent).Build()));
        // supervision reads only
        Assert.False(AppointmentRecord.MayEdit(appointment, ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Director).AsTeamLead().Build()));
    }

    // ---------- meetings ----------

    // 19:00 in Berlin
    private static readonly DateTime Start = new(2026, 12, 16, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime End = Start.AddHours(1);

    private static readonly MeetingRights Leader = new(true, true, true, true);
    private static readonly MeetingRights Agent = new(true, false, false, false);
    private static readonly MeetingRights Reader = new(false, true, false, false);

    [Theory]
    [InlineData(-120, MeetingPhase.Planned)]
    [InlineData(-30, MeetingPhase.Soon)]
    [InlineData(10, MeetingPhase.Running)]
    [InlineData(150, MeetingPhase.Running)]
    [InlineData(181, MeetingPhase.Unclosed)]
    public void The_phase_follows_the_clock(int minutes, MeetingPhase expected)
        => Assert.Equal(expected, MeetingRules.Phase(MeetingStatus.Planned, Start, End, closed: false, Start.AddMinutes(minutes)));

    [Fact]
    public void Status_and_attendance_beat_the_clock()
    {
        Assert.Equal(MeetingPhase.Held, MeetingRules.Phase(MeetingStatus.Planned, Start, End, closed: true, Start.AddMinutes(10)));
        Assert.Equal(MeetingPhase.Canceled, MeetingRules.Phase(MeetingStatus.Canceled, Start, End, false, Start.AddMinutes(10)));
        Assert.Equal(MeetingPhase.Postponed, MeetingRules.Phase(MeetingStatus.Postponed, Start, End, false, Start));
        Assert.Equal(MeetingPhase.Held, MeetingRules.Phase(MeetingStatus.Held, Start, End, false, Start.AddDays(-1)));
    }

    private static MeetingListItem Item(string id, int days, MeetingStatus status = MeetingStatus.Planned, bool signedOff = false, bool closed = false)
        => new(id, "FIB-B-" + id, "Besprechung " + id, Start.AddDays(days), Start.AddDays(days).AddHours(1), "Lagezentrum", status, 3,
            closed ? Start.AddDays(days) : null, signedOff);

    [Fact]
    public void The_running_meeting_leads_then_the_next_then_the_newest()
    {
        var now = Start.AddMinutes(5);
        MeetingListItem[] all =
            [Item("alt", -14, MeetingStatus.Held), Item("fern", 9), Item("jetzt", 0), Item("neu", -7, MeetingStatus.Held), Item("bald", 2, signedOff: true)];

        Assert.Equal(["jetzt", "bald", "fern", "neu", "alt"], MeetingRules.Ordered(all, "naechste", now).Select(i => i.Id));
        Assert.Equal(["bald", "fern", "jetzt"], all.Where(i => MeetingRules.Matches(i, new(MeetingShow.Ahead), null, now)).Select(i => i.Id).Order(StringComparer.Ordinal));
        Assert.Equal(["bald"], all.Where(i => MeetingRules.Matches(i, new(MeetingShow.SignedOff), null, now)).Select(i => i.Id));
        Assert.Equal(["alt"], all.Where(i => MeetingRules.Matches(i, new(), "fib-b-alt", now)).Select(i => i.Id));
        Assert.Equal("„Besprechung jetzt“ läuft seit 19 Uhr.", MeetingRules.Sentence(all, now));
        Assert.Equal("Am Freitag um 19 Uhr: Besprechung bald, du bist abgemeldet.", MeetingRules.Sentence([all[4]], Start.AddDays(-1)));
        Assert.All(MeetingRules.Presets, p => Assert.Equal(p.Filter, MeetingRules.Read(MeetingRules.KeyOf(p.Filter))));
    }

    private static Meeting Meeting(MeetingStatus status = MeetingStatus.Planned) => new()
    {
        Id = "b1", Title = "Lagerunde", CaseNumber = "FIB-B-1", Start = Start, End = End, Location = "Lagezentrum, FIB HQ", Status = status,
    };

    private static MeetingAttendanceRow Seat(string id, MeetingAttendanceStatus status = MeetingAttendanceStatus.Open,
        MeetingAbsenceOrigin origin = MeetingAbsenceOrigin.None)
        => new(id, "Agent " + id, Rank.SpecialAgent, status, origin, null, null, null, null);

    [Fact]
    public void Each_viewer_gets_the_step_that_is_theirs()
    {
        var own = Seat("ich");
        var away = Seat("ich", MeetingAttendanceStatus.SignedOff, MeetingAbsenceOrigin.MeetingSignOff);
        var (before, during, after) = (Start.AddDays(-1), Start.AddMinutes(10), Start.AddHours(4));

        Assert.Equal(MeetingStep.SignOff, MeetingRecord.NextStep(Meeting(), Agent, own, 0, false, before));
        Assert.Equal(MeetingStep.ComeBack, MeetingRecord.NextStep(Meeting(), Agent, away, 0, false, before));
        Assert.Equal(MeetingStep.WriteAgenda, MeetingRecord.NextStep(Meeting(), Leader, own, 0, false, before));
        Assert.Equal(MeetingStep.SignOff, MeetingRecord.NextStep(Meeting(), Leader, own, 4, false, before));
        Assert.Equal(MeetingStep.Join, MeetingRecord.NextStep(Meeting(), Reader, null, 4, false, during));
        // the agenda is not open to everyone yet
        Assert.Equal(MeetingStep.None, MeetingRecord.NextStep(Meeting(), Agent, own, 0, false, during));
        Assert.Equal(MeetingStep.CloseAttendance, MeetingRecord.NextStep(Meeting(), Leader, own, 4, false, after));

        var held = Meeting(MeetingStatus.Held);
        Assert.Equal(MeetingStep.WriteMinutes, MeetingRecord.NextStep(held, Leader, own, 4, false, after));
        held.MinutesHtml = "<p>Beschlossen.</p>";
        Assert.Equal(MeetingStep.PlanNext, MeetingRecord.NextStep(held, Leader, own, 4, false, after));
        Assert.Equal(MeetingStep.ReadMinutes, MeetingRecord.NextStep(held, Leader, own, 4, true, after));
        Assert.Equal(MeetingStep.ReadMinutes, MeetingRecord.NextStep(held, Reader, null, 4, false, after));
        Assert.Equal(MeetingStep.None, MeetingRecord.NextStep(held, Agent, own, 0, false, after));
    }

    [Fact]
    public void Nobody_signs_off_after_the_start_or_twice()
    {
        var own = Seat("ich");

        Assert.True(MeetingRecord.MaySignOff(Meeting(), Agent, own, Start.AddMinutes(-1)));
        Assert.False(MeetingRecord.MaySignOff(Meeting(), Agent, own, Start));
        Assert.False(MeetingRecord.MaySignOff(Meeting(), Reader, own, Start.AddDays(-1)));
        Assert.False(MeetingRecord.MaySignOff(Meeting(), Agent, null, Start.AddDays(-1)));
        Assert.False(MeetingRecord.MaySignOff(Meeting(), Agent, Seat("ich", MeetingAttendanceStatus.SignedOff, MeetingAbsenceOrigin.Absence), Start.AddDays(-1)));
    }

    [Fact]
    public void Agenda_and_minutes_have_no_section_without_the_right()
    {
        var closed = MeetingRecord.Sections("b1", mayAgenda: false, running: true);
        var open = MeetingRecord.Sections("b1", mayAgenda: true, running: true);

        Assert.DoesNotContain(closed, l => l.Slug is MeetingRecord.Agenda or MeetingRecord.Minutes);
        Assert.Equal(string.Empty, MeetingRecord.Find(closed, MeetingRecord.Agenda, running: true).Slug);
        Assert.Equal(string.Empty, MeetingRecord.Find(closed, null, running: true).Slug);
        // a running meeting opens on its agenda, the overview stays one click away
        Assert.Equal(MeetingRecord.Agenda, MeetingRecord.Find(open, null, running: true).Slug);
        Assert.Equal(string.Empty, MeetingRecord.Find(open, MeetingRecord.Overview, running: true).Slug);
        Assert.Equal(string.Empty, MeetingRecord.Find(open, null, running: false).Slug);
        // the overview holds no topic about it either
        var chapters = MeetingRecord.Chapters(Meeting(), [Seat("a")], null, MeetingRecordData.Loading, closed, Start);
        Assert.DoesNotContain(chapters, c => c.Key == "punkte");
        Assert.DoesNotContain(MeetingRecord.Facts(Meeting(), null, null, Start), f => f.Label == "Punkte" && f.Value is not null);
    }

    [Fact]
    public void The_sentence_of_a_meeting_counts_who_matters()
    {
        MeetingAttendanceRow[] rows =
            [Seat("a", MeetingAttendanceStatus.Present), Seat("b", MeetingAttendanceStatus.Present), Seat("c", MeetingAttendanceStatus.SignedOff), Seat("d")];

        Assert.Equal("Morgen um 19 Uhr im Lagezentrum, eine Person ist abgemeldet.", MeetingRecord.Sentence(Meeting(), rows, Start.AddDays(-1)));
        Assert.Equal("Läuft seit 19 Uhr im Lagezentrum, zwei sind da.", MeetingRecord.Sentence(Meeting(), rows, Start.AddMinutes(5)));
        Assert.Equal("Gestern um 19 Uhr im Lagezentrum, zwei waren da.", MeetingRecord.Sentence(Meeting(MeetingStatus.Held), rows, Start.AddDays(1)));
    }

    [Fact]
    public void The_agenda_goes_on_with_the_next_open_item()
    {
        MeetingAgendaItem[] items =
        [
            new() { Id = "1", Title = "Eins", Done = true }, new() { Id = "2", Title = "Zwei" }, new() { Id = "3", Title = "Drei", Done = true },
            new() { Id = "4", Title = "Vier" },
        ];

        Assert.Equal("2", MeetingRecord.Current(items, null)!.Id);
        Assert.Equal("3", MeetingRecord.Current(items, "3")!.Id);
        Assert.Equal("2", MeetingRecord.Current(items, "weg")!.Id);
        Assert.Equal("4", MeetingRecord.After(items, "2")!.Id);
        Assert.Null(MeetingRecord.After(items, "4"));
        Assert.Null(MeetingRecord.Current([], null));
    }

    [Theory]
    [InlineData("Falke", "Fa")]
    [InlineData("Agent Ü", "Ü")]
    [InlineData("", "?")]
    public void A_head_wears_two_letters(string codename, string expected) => Assert.Equal(expected, MeetingRecord.Initials(codename));

    // ---------- presentations ----------

    private static PresentationRow Deck(string id, bool mine = false, bool live = false, int day = 1)
        => new(new PresentationListItem(id, "Folien " + id, "Lage im Süden", PresentationAccess.Public, "Öffentlich (alle Agenten)",
            mine ? "ich" : "x", mine ? "Rookie" : "Habicht", 4, new DateTime(2026, 12, day, 12, 0, 0, DateTimeKind.Utc)), mine,
            live ? new LiveSessionSnapshot(id, "Folien " + id, "x", "Habicht", new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc), 0, PresentationFollowMode.Strict, ["Fuchs"], []) : null);

    [Fact]
    public void What_runs_stands_first_whatever_the_order()
    {
        PresentationRow[] rows = [Deck("b", day: 9), Deck("a", mine: true, day: 2), Deck("c", live: true)];

        Assert.Equal(["c", "b", "a"], PresentationRules.Ordered(rows, "neu").Select(r => r.Item.Id));
        Assert.Equal(["c", "a", "b"], PresentationRules.Ordered(rows, "titel").Select(r => r.Item.Id));
        Assert.Equal(["a"], rows.Where(r => PresentationRules.Matches(r, new(OnlyMine: true), null)).Select(r => r.Item.Id));
        Assert.Equal(["b", "c"], rows.Where(r => PresentationRules.Matches(r, new(), "habicht")).Select(r => r.Item.Id));
        Assert.Equal("3 Präsentationen, 1 davon ist von dir.", PresentationRules.Sentence(rows));
        Assert.True(PresentationRules.View(rows[2], "neu", null).StatusUrgent);
    }

    // the owner wants figures here and nowhere else
    [Fact]
    public void Every_number_of_the_presentations_is_a_figure()
    {
        PresentationRow[] rows = [Deck("a", mine: true), Deck("b", mine: true), Deck("c", live: true)];
        var said = string.Join(' ', Enumerable.Range(0, 14).SelectMany(n => new[] { PresentationRules.Slides(n), PresentationRules.Watching(n) })
            .Concat(Enumerable.Range(1, 3).Select(n => PresentationRules.Sentence(rows[..n])))
            .Concat(rows.Select(r => PresentationRules.View(r, "neu", null)).SelectMany(v => new[] { v.Place, v.Preview?.Hint, v.Scene?.ToAttribute() })));

        Assert.DoesNotMatch(@"(?i)\b(eine?|zwei|drei|vier|fünf|sechs|sieben|acht|neun|zehn|elf|zwölf)\b", said);
        Assert.Equal("1 Folie", PresentationRules.Slides(1));
        Assert.Equal("12 Folien", PresentationRules.Slides(12));
        Assert.Equal("2 sehen zu", PresentationRules.Watching(2));
        Assert.Equal("A, B, C, D und 2 weitere", WhenWords.Names(["A", "B", "C", "D", "E", "F"], figures: true));
        // other pages keep their words
        Assert.Equal("zwölf", WhenWords.Number(12));
    }

    [Fact]
    public void The_text_of_a_slide_keeps_its_lines()
    {
        Assert.Equal("Eins\nZwei & drei", PresentationRules.Lines("<ul><li>Eins</li><li>Zwei &amp; <b>drei</b></li></ul>"));
        Assert.Null(PresentationRules.Lines("<p> </p>"));
        Assert.Equal("Google-Folie 3", PresentationRules.Name(new PresentationSlide { Layout = SlideLayout.PdfPage, PageNumber = 3 }));
        Assert.Equal("Lage", PresentationRules.Name(new PresentationSlide { Title = "Lage" }));
    }
}
