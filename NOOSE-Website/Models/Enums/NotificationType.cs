using MudBlazor;

namespace NOOSE_Website.Models.Enums;

/// <summary>In-app notification type.</summary>
public enum NotificationType
{
    /// <summary>Request approved or rejected.</summary>
    RequestDecided = 0,

    /// <summary>User mentioned via @.</summary>
    Mention = 1,

    /// <summary>Account event occurred.</summary>
    Account = 2,

    /// <summary>Watched record changed.</summary>
    RecordModified = 3,

    /// <summary>Task assigned to user.</summary>
    JobAssigned = 4,

    /// <summary>Announcement published.</summary>
    Announcement = 5,

    /// <summary>Follow-up date due.</summary>
    Followup = 6,

    /// <summary>Appointment assigned.</summary>
    AppointmentAssigned = 7,

    /// <summary>New situation report.</summary>
    SituationReport = 8,

    /// <summary>Recruiting/application event.</summary>
    Recruiting = 9,

    /// <summary>Assigned task approaching its due date.</summary>
    JobDueSoon = 10,

    /// <summary>New meeting scheduled.</summary>
    MeetingScheduled = 11,

    /// <summary>Meeting starting soon.</summary>
    MeetingReminder = 12,

    /// <summary>Agent filed an absence.</summary>
    AbsenceFiled = 13,

    /// <summary>New personnel-file entry.</summary>
    PersonnelEntry = 14,

    /// <summary>Threat score rose sharply.</summary>
    ThreatSpike = 15,

    /// <summary>An agent abduction was filed.</summary>
    AbductionFiled = 16,

    /// <summary>Funding request filed or decided.</summary>
    Financing = 17,

    /// <summary>New website feedback filed.</summary>
    Feedback = 18,

    /// <summary>A wanted notice went public. Routable — this one is meant for the outside channel.</summary>
    PublicWantedPublished = 19,

    /// <summary>A published notice reached its expiry date. Deliberately not routable: it is an internal fact.</summary>
    PublicWantedExpired = 20,

    /// <summary>The advertised bounty on a live notice went up. Routable — a raise is meant for the outside channel.</summary>
    PublicWantedBountyRaised = 21,

    /// <summary>A citizen filed a tip. Deliberately not routable: it belongs in the inbox, not in a public channel.</summary>
    PublicTipReceived = 22,

    /// <summary>The agency wrote to a citizen about their tip. Not routable for the same reason.</summary>
    PublicTipAnswered = 23,

    /// <summary>A citizen's tip was rewarded. Not routable: a reward announcement in the public channel outs the tipster.</summary>
    PublicRewardPaid = 24,

    /// <summary>A citizen opened a ticket. Not routable: the concern of a named citizen has no place in a public channel.</summary>
    PublicTicketOpened = 25,

    /// <summary>Leadership answered a ticket. Not routable for the same reason.</summary>
    PublicTicketAnswered = 26,

    /// <summary>A citizen objected to a public notice. Not routable — it names a citizen disputing an accusation.</summary>
    PublicObjectionReceived = 27,

    /// <summary>The agency decided an objection. Not routable for the same reason; it is addressed to one citizen.</summary>
    PublicObjectionDecided = 28,

    /// <summary>A press release went public. Routable — an official statement naming no citizen belongs in the channel.</summary>
    PublicPressPublished = 29,

    /// <summary>An internal note on a ticket, or being attached to one. Not routable: it is house correspondence,
    /// and the citizen thread it sits next to names a citizen.</summary>
    PublicTicketInternal = 30,

    /// <summary>A new appointment was scheduled. Routable — the leadership channel, not the participants.</summary>
    AppointmentScheduled = 31,

    /// <summary>A ticket was opened. Routable — the leadership channel; the only citizen-desk category that is.
    /// Rings no bell of its own: <see cref="PublicTicketOpened"/> is the desk notice, this one exists so the
    /// opening pings and a reply on a running ticket does not.</summary>
    PublicTicketCreated = 32,

    /// <summary>An agent was terminated. Routable — its own channel, with a rich embed; rings no bell of its own,
    /// the personnel note is the in-app record.</summary>
    AgentTerminated = 33,

    /// <summary>A citizen reported catching a wanted person. Routable, and the one citizen submission that is:
    /// somebody is holding a wanted person right now. The post stays generic and names nobody.</summary>
    PublicCaptureReported = 34,

    /// <summary>A tip arrived at the desk. Routable — the role ping for a fresh submission; rings no bell of its
    /// own, <see cref="PublicTipReceived"/> is the desk notice. This one exists so the submission pings and a
    /// citizen's reply on a running tip does not. The post stays generic and names neither citizen nor subject.</summary>
    PublicTipCreated = 35,

    /// <summary>A partner agency asked for more records. Not routable: it names what an agency wants to see.</summary>
    PartnerInquiry = 36,

    /// <summary>The daily bundle of personal pings an agent chose to collect. Routable — its own channel; rings no
    /// bell of its own, the notices it counts are already in the inbox. The post carries counts, never a title.</summary>
    PingDigest = 37,

    /// <summary>An announcement's acknowledgment deadline passed and the recipient still owes it. Routable — pings
    /// the recipients themselves, once per announcement.</summary>
    AcknowledgmentReminder = 38,

    /// <summary>A watched saved search found hits its previous run did not have. Routable — pings the owner, and
    /// the post names neither the search nor a hit.</summary>
    SavedSearchHit = 39,

    /// <summary>A counter-intelligence rule found something new. Not routable: who stands out is for the bell of
    /// leadership alone, and the notice names rules, never an agent.</summary>
    CounterIntelFinding = 40,

    /// <summary>NOOSEI usage stood out in a new way this week. Not routable, for the same reason.</summary>
    NooseiAnomaly = 41,

    /// <summary>Leadership awarded the recipient a decoration. Bell for the recipient; the Discord post is its own
    /// embed that pings the recipient, an announcement about them like a personnel entry.</summary>
    DecorationAwarded = 42,

    /// <summary>Leadership asks the recipient to check in after a long silence. Routable — pings the recipient, and
    /// like a personnel entry it is not theirs to silence.</summary>
    InactivityNudge = 43,

    /// <summary>Channel of the standing Discord board of factions above the threat threshold; never a notice.</summary>
    FactionThreatBoard = 44,

    /// <summary>HRB or leadership assigned the recipient an internal test. Routable — pings the recipient, like a
    /// task; the post names no test.</summary>
    TestAssigned = 45,

    /// <summary>An agent handed in an internal test. Bell for whoever assigned it; not routable.</summary>
    TestSubmitted = 46,

    /// <summary>The recipient's internal test was graded. Bell only: the result is theirs, not a channel's.</summary>
    TestGraded = 47,

    /// <summary>An internal test is due soon or overdue. Routable — pings the recipient, like a due task.</summary>
    TestDueReminder = 48,

    /// <summary>Someone started presenting a presentation the recipient may see. Bell only: who is in a closed group
    /// or on an invite list is not for a shared channel.</summary>
    PresentationLive = 49,

    /// <summary>The recipient took over work of a leaving agent. Bell only: one summary per successor, and who
    /// leaves with what is personnel business, not a channel's.</summary>
    HandoverReceived = 50,

    /// <summary>An agent reported a firearm use. Bell only, for the leadership of the agent's division and the Board;
    /// the title names agent and time, never the reason.</summary>
    FirearmUseReported = 51,
    /// <summary>Follow-ups went long overdue; leadership bell only, naming neither record nor agent.</summary>
    FollowupEscalated = 52,

    /// <summary>An emergency alarm summons the recipient. Routable — the post pings exactly the recipients and
    /// carries the situation; the bell is locked, an alarm is not the recipient's to silence.</summary>
    EmergencyAlarm = 53,

    /// <summary>Leadership learns an agent raised an alarm on their own word. Bell only: the title names agent and
    /// situation, never the reason.</summary>
    EmergencyAlarmByAgent = 54,

    /// <summary>A paragraph of the service regulation is new or changed and asks for acknowledgment. Bell only: the regulation never leaves the house.</summary>
    RegulationChanged = 55,

    /// <summary>The recipient now keeps a person record or stands in for its keeper. Bell only: who keeps which record
    /// is internal work, not a channel's.</summary>
    RecordKeeperAssigned = 56,

    /// <summary>New messages in a taskforce chat the recipient belongs to, once until read. Routable — pings the
    /// member; the post names no taskforce.</summary>
    TaskforceChat = 57,

    /// <summary>The recipient was added to an investigation. Bell only: who works on which file stays in the house.</summary>
    InvestigationParticipation = 58,

    /// <summary>A to-do of an investigation was assigned to the recipient. Bell only.</summary>
    InvestigationTask = 59,

    /// <summary>A warrant of the recipient's investigation waits for the prosecutor's signature. Bell only.</summary>
    WarrantToSign = 60,

    /// <summary>New messages in the Administration chat, once until read. Bell only: who sits in the division stays in the house.</summary>
    AdministrationChat = 61,

    /// <summary>A disciplinary proceeding against the recipient was closed. Bell only, never a channel.</summary>
    DisciplinaryConcluded = 62,

    /// <summary>A transfer request waits for the Administration's hearing or the Board's decision. Bell only.</summary>
    TransferRequested = 63,

    /// <summary>The recipient's transfer request was decided. Bell only.</summary>
    TransferDecided = 64,

    /// <summary>A parliamentary inquiry came in. Bell only.</summary>
    ParliamentInquiryReceived = 65,

    /// <summary>A parliamentary inquiry was answered; goes to the parliament accounts. Bell only.</summary>
    ParliamentInquiryAnswered = 66,

    /// <summary>Someone proposed an agent for a decoration. Bell only.</summary>
    DecorationProposed = 67,

    /// <summary>An approved promotion request raised the recipient's rank. Bell for the recipient; the Discord post is
    /// its own card in a channel of its own that pings the recipient and carries the decider's reason.</summary>
    AgentPromoted = 68,

    /// <summary>A food request was filed, decided or issued. Bell only.</summary>
    Food = 69,

    /// <summary>A promotion waits for a fresh evaluation of an agent. Bell only.</summary>
    EvaluationRequested = 70,
}

/// <summary>Display labels and icons.</summary>
public static class NotificationTypeDisplay
{
    public static string Name(NotificationType type) => type switch
    {
        NotificationType.RequestDecided => "Antrag entschieden",
        NotificationType.Mention => "Erwähnung",
        NotificationType.Account => "Konto",
        NotificationType.RecordModified => "Beobachtete Akte geändert",
        NotificationType.JobAssigned => "Aufgabe",
        NotificationType.Announcement => "Ankündigung",
        NotificationType.Followup => "Wiedervorlage fällig",
        NotificationType.AppointmentAssigned => "Termin",
        NotificationType.AppointmentScheduled => "Neuer Termin",
        NotificationType.PublicCaptureReported => "Ergreifungsmeldung",
        NotificationType.SituationReport => "Lagebericht",
        NotificationType.Recruiting => "Bewerbung",
        NotificationType.JobDueSoon => "Aufgabe fällig",
        NotificationType.MeetingScheduled => "Besprechung",
        NotificationType.MeetingReminder => "Besprechung beginnt bald",
        NotificationType.AbsenceFiled => "Abmeldung",
        NotificationType.PersonnelEntry => "Personalakte-Eintrag",
        NotificationType.AgentTerminated => "Kündigung",
        NotificationType.ThreatSpike => "Bedrohungs-Score gestiegen",
        NotificationType.AbductionFiled => "Agenten-Entführung",
        NotificationType.Financing => "Finanzierung",
        NotificationType.Feedback => "Feedback",
        NotificationType.PublicWantedPublished => "Öffentliche Ausschreibung",
        NotificationType.PublicWantedExpired => "Ausschreibung abgelaufen",
        NotificationType.PublicWantedBountyRaised => "Kopfgeld erhöht",
        NotificationType.PublicTipReceived => "Bürgerhinweis",
        NotificationType.PublicTipCreated => "Neuer Bürgerhinweis",
        NotificationType.PublicTipAnswered => "Antwort zu deinem Hinweis",
        NotificationType.PublicRewardPaid => "Belohnung ausgezahlt",
        NotificationType.PublicTicketOpened => "Neues Bürger-Ticket",
        NotificationType.PublicTicketCreated => "Neues Ticket",
        NotificationType.PublicTicketAnswered => "Antwort zu deinem Ticket",
        NotificationType.PublicTicketInternal => "Internes zum Ticket",
        NotificationType.PublicObjectionReceived => "Einspruch gegen eine Ausschreibung",
        NotificationType.PublicObjectionDecided => "Entscheidung zu deinem Einspruch",
        NotificationType.PublicPressPublished => "Pressemitteilung",
        NotificationType.PartnerInquiry => "Anfrage einer Partnerbehörde",
        NotificationType.PingDigest => "Tagesüberblick",
        NotificationType.AcknowledgmentReminder => "Quittierung überfällig",
        NotificationType.SavedSearchHit => "Neue Treffer einer gespeicherten Suche",
        NotificationType.CounterIntelFinding => "Gegenaufklärung",
        NotificationType.NooseiAnomaly => "FIBI-Auffälligkeit",
        NotificationType.DecorationAwarded => "Ehrung",
        NotificationType.AgentPromoted => "Beförderung",
        NotificationType.Food => "Verpflegung",
        NotificationType.InactivityNudge => "Rückmeldung erbeten",
        NotificationType.FactionThreatBoard => "Gefahrenlage (Fraktionen)",
        NotificationType.TestAssigned => "Test zugewiesen",
        NotificationType.TestSubmitted => "Test abgegeben",
        NotificationType.TestGraded => "Test korrigiert",
        NotificationType.TestDueReminder => "Test fällig",
        NotificationType.PresentationLive => "Präsentation live",
        NotificationType.HandoverReceived => "Übernahme",
        NotificationType.FirearmUseReported => "Schusswaffengebrauch",
        NotificationType.FollowupEscalated => "Wiedervorlagen-Rückstand",
        NotificationType.EmergencyAlarm => "Einsatzalarm",
        NotificationType.EmergencyAlarmByAgent => "Einsatzalarm (Gefahr im Verzug)",
        NotificationType.RegulationChanged => "Dienstverordnung geändert",
        NotificationType.RecordKeeperAssigned => "Aktenführung",
        NotificationType.TaskforceChat => "Taskforce-Chat",
        NotificationType.InvestigationParticipation => "Ermittlung",
        NotificationType.InvestigationTask => "Aufgabe in einer Ermittlung",
        NotificationType.WarrantToSign => "Anordnung zu zeichnen",
        NotificationType.AdministrationChat => "Administration-Chat",
        NotificationType.DisciplinaryConcluded => "Disziplinarverfahren abgeschlossen",
        NotificationType.TransferRequested => "Versetzungsantrag",
        NotificationType.TransferDecided => "Versetzung entschieden",
        NotificationType.ParliamentInquiryReceived => "Parlamentarische Anfrage",
        NotificationType.ParliamentInquiryAnswered => "Anfrage beantwortet",
        NotificationType.DecorationProposed => "Ehrungsvorschlag",
        NotificationType.EvaluationRequested => "Beurteilung angefordert",
        _ => "Benachrichtigung",
    };

    /// <summary>Icon per notification type.</summary>
    public static string Icon(NotificationType type) => type switch
    {
        NotificationType.RequestDecided => Icons.Material.Filled.Gavel,
        NotificationType.Mention => Icons.Material.Filled.AlternateEmail,
        NotificationType.Account => Icons.Material.Filled.ManageAccounts,
        NotificationType.RecordModified => Icons.Material.Filled.Visibility,
        NotificationType.JobAssigned => Icons.Material.Filled.AssignmentInd,
        NotificationType.Announcement => Icons.Material.Filled.Campaign,
        NotificationType.Followup => Icons.Material.Filled.EventRepeat,
        NotificationType.AppointmentAssigned => Icons.Material.Filled.Event,
        NotificationType.AppointmentScheduled => Icons.Material.Filled.EventAvailable,
        NotificationType.PublicCaptureReported => Icons.Material.Filled.LocalPolice,
        NotificationType.SituationReport => Icons.Material.Filled.Assessment,
        NotificationType.Recruiting => Icons.Material.Filled.HowToReg,
        NotificationType.JobDueSoon => Icons.Material.Filled.AssignmentLate,
        NotificationType.MeetingScheduled => Icons.Material.Filled.Groups,
        NotificationType.MeetingReminder => Icons.Material.Filled.NotificationsActive,
        NotificationType.AbsenceFiled => Icons.Material.Filled.EventBusy,
        NotificationType.PersonnelEntry => Icons.Material.Filled.Description,
        NotificationType.AgentTerminated => Icons.Material.Filled.PersonRemove,
        NotificationType.ThreatSpike => Icons.Material.Filled.TrendingUp,
        NotificationType.AbductionFiled => Icons.Material.Filled.PersonOff,
        NotificationType.Financing => Icons.Material.Filled.RequestQuote,
        NotificationType.Feedback => Icons.Material.Filled.Feedback,
        NotificationType.PublicWantedPublished => Icons.Material.Filled.PersonSearch,
        NotificationType.PublicWantedExpired => Icons.Material.Filled.TimerOff,
        NotificationType.PublicWantedBountyRaised => Icons.Material.Filled.Paid,
        NotificationType.PublicTipReceived => Icons.Material.Filled.TipsAndUpdates,
        NotificationType.PublicTipCreated => Icons.Material.Filled.TipsAndUpdates,
        NotificationType.PublicTipAnswered => Icons.Material.Filled.MarkEmailUnread,
        NotificationType.PublicRewardPaid => Icons.Material.Filled.Redeem,
        NotificationType.PublicTicketOpened => Icons.Material.Filled.Forum,
        NotificationType.PublicTicketCreated => Icons.Material.Filled.QuestionAnswer,
        NotificationType.PublicTicketAnswered => Icons.Material.Filled.MarkChatUnread,
        NotificationType.PublicTicketInternal => Icons.Material.Filled.Lock,
        NotificationType.PublicObjectionReceived => Icons.Material.Filled.Balance,
        NotificationType.PublicObjectionDecided => Icons.Material.Filled.Gavel,
        NotificationType.PublicPressPublished => Icons.Material.Filled.Feed,
        NotificationType.PartnerInquiry => Icons.Material.Filled.RequestPage,
        NotificationType.PingDigest => Icons.Material.Filled.Summarize,
        NotificationType.AcknowledgmentReminder => Icons.Material.Filled.PendingActions,
        NotificationType.SavedSearchHit => Icons.Material.Filled.SavedSearch,
        NotificationType.CounterIntelFinding => Icons.Material.Filled.GppMaybe,
        NotificationType.NooseiAnomaly => Icons.Material.Filled.DataUsage,
        NotificationType.DecorationAwarded => Icons.Material.Filled.MilitaryTech,
        NotificationType.AgentPromoted => Icons.Material.Filled.TrendingUp,
        NotificationType.Food => Icons.Material.Filled.Restaurant,
        NotificationType.InactivityNudge => Icons.Material.Filled.ContactSupport,
        NotificationType.FactionThreatBoard => Icons.Material.Filled.Dangerous,
        NotificationType.TestAssigned => Icons.Material.Filled.Quiz,
        NotificationType.TestSubmitted => Icons.Material.Filled.AssignmentTurnedIn,
        NotificationType.TestGraded => Icons.Material.Filled.FactCheck,
        NotificationType.TestDueReminder => Icons.Material.Filled.AlarmOn,
        NotificationType.PresentationLive => Icons.Material.Filled.CoPresent,
        NotificationType.HandoverReceived => Icons.Material.Filled.MoveDown,
        NotificationType.FirearmUseReported => Icons.Material.Filled.GpsFixed,
        NotificationType.FollowupEscalated => Icons.Material.Filled.PendingActions,
        NotificationType.EmergencyAlarm => Icons.Material.Filled.Emergency,
        NotificationType.EmergencyAlarmByAgent => Icons.Material.Filled.NotificationImportant,
        NotificationType.RegulationChanged => Icons.Material.Filled.Rule,
        NotificationType.RecordKeeperAssigned => Icons.Material.Filled.FolderShared,
        NotificationType.TaskforceChat => Icons.Material.Filled.MarkUnreadChatAlt,
        NotificationType.InvestigationParticipation => Icons.Material.Filled.Gavel,
        NotificationType.InvestigationTask => Icons.Material.Filled.Checklist,
        NotificationType.WarrantToSign => Icons.Material.Filled.Draw,
        NotificationType.AdministrationChat => Icons.Material.Filled.MarkUnreadChatAlt,
        NotificationType.DisciplinaryConcluded => Icons.Material.Filled.Gavel,
        NotificationType.TransferRequested => Icons.Material.Filled.SwapHoriz,
        NotificationType.TransferDecided => Icons.Material.Filled.SwapHoriz,
        NotificationType.ParliamentInquiryReceived => Icons.Material.Filled.AccountBalance,
        NotificationType.ParliamentInquiryAnswered => Icons.Material.Filled.AccountBalance,
        NotificationType.DecorationProposed => Icons.Material.Filled.MilitaryTech,
        NotificationType.EvaluationRequested => Icons.Material.Filled.RateReview,
        _ => Icons.Material.Filled.Notifications,
    };
}
