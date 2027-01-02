using System.Globalization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Decorations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Personnel;

/// <summary>Loaded overview of a personnel file; null means loading or not for this viewer.</summary>
public sealed record StaffRecordData
{
    public static StaffRecordData Loading { get; } = new();

    public bool Loaded { get; init; }
    public IReadOnlyList<AgentRankHistory> Ranks { get; init; } = [];
    public IReadOnlyList<AgentPromotionRequest> Requests { get; init; } = [];
    public IReadOnlyList<DecorationAwardView> Awards { get; init; } = [];
    public IReadOnlyList<AgentModuleStatus> Modules { get; init; } = [];
    public IReadOnlyList<AgentNote> Notes { get; init; } = [];

    /// <summary>The notes as this viewer reads them, in the order of <see cref="Notes"/>.</summary>
    public IReadOnlyList<string?> NoteWords { get; init; } = [];

    public ProbationView? Probation { get; init; }

    /// <summary>Null for who may not read evaluations; nothing is said about them then.</summary>
    public IReadOnlyList<AgentEvaluation>? Evaluations { get; init; }

    /// <summary>Why a promotion is blocked; only for who reads evaluations.</summary>
    public string? Block { get; init; }

    /// <summary>First steps done and offered; none for who does not look after new agents.</summary>
    public (int Done, int Total) FirstSteps { get; init; }
}

/// <summary>What is due next in a personnel file.</summary>
public enum StaffStep
{
    None,
    HandOver,
    Decide,
    CloseProbation,
    Evaluate,
    Promote,
    ServiceId,
    Propose,
}

/// <summary>Sections, overview and next step of a personnel file, built from what the viewer may see.</summary>
public static class StaffRecord
{
    public const string Supervision = "dienstaufsicht";
    public const string Ranks = "verlauf";
    public const string Promotions = "befoerderungen";
    public const string Clearances = "sicherheitsfreigaben";
    public const string Administration = "administration";
    public const string Modules = "module";
    public const string Tests = "tests";
    public const string Look = "aussehen";
    public const string Notes = "vermerke";
    public const string Evaluations = "beurteilungen";
    public const string Awards = "auszeichnungen";
    public const string Badges = "abzeichen";
    public const string FirearmUse = "schusswaffengebrauch";
    public const string Abductions = "entfuehrungen";
    public const string Financing = "finanzierung";
    public const string Food = "verpflegung";
    public const string Quota = "ki-kontingent";
    public const string Comments = "kommentare";

    private const string Career = "Laufbahn";
    private const string Record = "Personal";
    private const string Duty = "Einsatz";
    private const string Supply = "Versorgung";
    private const string Lead = "Führung";

    /// <summary>The sections this viewer gets; what they may not read is not among them.</summary>
    public static IReadOnlyList<SectionLink> Sections(Agent agent, StaffAccess access)
    {
        if (!access.Internal)
        {
            return [];
        }
        var name = StaffWords.Name(agent);
        var record = StaffPages.File(agent.Id);
        var supply = access.Supply && !agent.IsTeamLead;
        (bool Open, string Slug, string Name, string Group, string Question, string? Page)[] all =
        [
            (true, Ranks, "Dienstgrade", Career, "Wie ging es bisher?", null),
            (true, Promotions, "Beförderungen", Career, "Wie geht es weiter?", null),
            (true, Modules, "Module", Career, $"Was kann {name} schon?", null),
            (access.Staffing, Tests, "Interne Tests", Career, "Wie liefen die Tests?", null),
            (access.Evaluations, Evaluations, "Beurteilungen", Career, $"Wie macht sich {name}?", null),

            (true, Look, "Aussehen", Record, $"Wie sieht {name} aus?", null),
            (true, Notes, "Vermerke", Record, "Was steht in der Akte?", null),
            (true, Awards, "Ehrenzeichen", Record, "Wofür gab es eine Ehrung?", "Auszeichnungen"),
            (true, Badges, "Abzeichen", Record, "Was ist geschafft?", "Auszeichnungen"),
            (access.Clearances, Clearances, "Freigaben", Record, $"Was darf {name} lesen?", null),
            (access.Transfers, Administration, access.Administration ? "Administration" : "Versetzungen", Record,
                access.Administration ? "Was hat die Administration dazu?" : "Wohin soll es gehen?", null),

            (access.FirearmUse, FirearmUse, "Schusswaffengebrauch", Duty, "Wann fiel ein Schuss?", "Vorkommnisse"),
            (true, Abductions, "Entführungen", Duty, $"Wer hat {name} mitgenommen?", "Vorkommnisse"),

            (supply, Financing, "Finanzierung", Supply, "Was ist noch im Budget?", Supply),
            (supply, Food, "Verpflegung", Supply, "Was steht diese Woche noch zu?", Supply),
            (supply, Quota, "KI-Kontingent", Supply, "Wie viel FIBI ist noch übrig?", Supply),

            (access.Personnel, Supervision, "Dienstaufsicht", Lead, "Wie steht es um den Dienst?", null),
            (access.Personnel, Comments, "Notizen", Lead, "Was sollten Kollegen wissen?", null),
        ];
        return
        [
            agent.PartnerAgency is null ? new(OrgSections.List, "Alle Agenten", string.Empty, string.Empty, StaffPages.Address)
                : new(OrgSections.List, "Alle Partner", string.Empty, string.Empty, StaffPages.Of(StaffPages.Partners)),
            new(OrgSections.Overview, "Überblick", string.Empty, name, record),
            .. all.Where(s => s.Open).Select(s => new SectionLink(s.Slug, s.Name, s.Group, s.Question, $"{record}?tab={s.Slug}") { Page = s.Page }),
        ];
    }

    /// <summary>The section of a <c>?tab=</c> value; one that is not offered gives the overview.</summary>
    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List) ?? links.First(l => l.Slug == OrgSections.Overview);

    // ---------- words ----------

    /// <summary>Who this is in one sentence, "Special Agent in der Investigation Division, seit 14 Monaten dabei."</summary>
    public static string Sentence(Agent agent, DateTime nowUtc)
    {
        if (agent.Status == AgentStatus.Terminated)
        {
            return agent.TerminatedAt is { } left ? $"{Role(agent)}, {ListWording.Since(left, nowUtc)} nicht mehr dabei." : $"{Role(agent)}, nicht mehr dabei.";
        }
        var state = agent.Status switch
        {
            AgentStatus.Active => StaffWords.Since(agent.ReleasedAt, nowUtc),
            AgentStatus.Pending => "wartet auf die Freigabe",
            AgentStatus.Blocked => "das Konto ist gesperrt",
            AgentStatus.Applicant => "bewirbt sich gerade",
            _ => null,
        };
        return state is null ? $"{Role(agent)}." : $"{Role(agent)}, {state}.";
    }

    private static string Role(Agent agent)
    {
        if (agent.PartnerAgency is { } agency)
        {
            var unit = PartnerUnitDisplay.Name(agent.PartnerUnitId);
            return $"{(agent.IsPartnerUnitLead ? "Leitung" : "Partner")} beim {PartnerAgencyDisplay.LongName(agency)}{(string.IsNullOrWhiteSpace(unit) ? string.Empty : $", {unit}")}";
        }
        var rank = StaffWords.Rank(agent) ?? "Noch ohne Dienstgrad";
        var house = DivisionRules.Of(agent);
        return house.IsBoard ? $"{rank} im {DivisionDisplay.BoardName}"
            : house.Home switch
            {
                Division.Id => $"{rank} in der Investigation Division",
                Division.Hrt => $"{rank} im Hostage Rescue Team",
                _ => rank,
            };
    }

    /// <summary>The facts, the first three on top; a real name only through <see cref="RealNameScope"/>.</summary>
    public static IReadOnlyList<FactView> Facts(Agent agent, StaffAccess access, RealNameScope realNames, StaffRecordData data)
    {
        var pending = DepartmentRules.IsPending(agent);
        var link = $"{StaffPages.File(agent.Id)}?tab={Modules}";
        return new List<FactView>
        {
            new("Dienstnummer", agent.BadgeNumber),
            new("Klarname", realNames.Of(agent)),
            new("Department", pending ? "Noch offen" : agent.Department is { } department ? DepartmentDisplay.Name(department) : null, Urgent: pending),
            new("Behörde", agent.PartnerAgency is null ? null : StaffWords.Partner(agent)),
            new("Status", agent.Status == AgentStatus.Active ? null : AgentStatusDisplay.Name(agent.Status), Urgent: agent.Status == AgentStatus.Blocked),
            new("Dabei seit", agent.ReleasedAt is { } released ? StaffRows.Date(MonthWords.Local(released)) : null),
            new("Abteilung", agent.PartnerAgency is null ? StaffWords.Unit(agent) : null),
            new("Administration Division", agent.IsHRB ? "Gehört dazu" : null),
            new("Rechte", agent.IsAdmin ? "Admin" : null),
            // reveals real name
            new("Discord", realNames.MaySee(agent) ? agent.DiscordUsername : null),
            new("Erste Schritte", access.Staffing && data.FirstSteps.Total > 0 ? $"{data.FirstSteps.Done} von {data.FirstSteps.Total}" : null, Href: link),
        }.Where(f => !string.IsNullOrWhiteSpace(f.Value)).ToList();
    }

    public static FileView View(Agent agent, StaffAccess access, RealNameScope realNames, StaffRecordData data, DateTime nowUtc)
        => new(StaffWords.Picture(agent), agent.PartnerAgency is null ? "Personalakte" : "Partnerakte", Sentence(agent, nowUtc),
            Facts(agent, access, realNames, data));

    public static bool Overdue(IReadOnlyList<AgentEvaluation> evaluations, DateTime now)
        => evaluations.Count == 0 || now - evaluations.Max(e => e.EntryDate) > EvaluationRules.UsualInterval;

    /// <summary>The one main action. An evaluation is only mentioned to who may read it, a decision only offered to who may take it.</summary>
    /// <param name="mayDecide">Whether the viewer decides a request for this rank.</param>
    public static StaffStep Next(Agent agent, StaffAccess access, StaffRights rights, StaffRecordData data, Func<Rank, bool> mayDecide, DateTime nowUtc)
    {
        if (agent.Status == AgentStatus.Terminated)
        {
            return rights.HandOver ? StaffStep.HandOver : StaffStep.None;
        }
        if (!data.Loaded || !AgentSelection.IsSelectable(agent))
        {
            return rights.ServiceId && access.Own ? StaffStep.ServiceId : StaffStep.None;
        }
        if (data.Requests.Any(r => r.Status == PromotionStatus.Requested && mayDecide(r.TargetRank)))
        {
            return StaffStep.Decide;
        }
        if (data.Probation is { IsOpen: true } probation && rights.CloseProbation && Ends(probation, nowUtc))
        {
            return StaffStep.CloseProbation;
        }
        if (!access.Own && access.Evaluations && rights.Evaluate && data.Evaluations is { } evaluations && Overdue(evaluations, MonthWords.Local(nowUtc)))
        {
            return StaffStep.Evaluate;
        }
        if (!access.Own && rights.Promote && access.Evaluations && data.Block is null && data.Probation is not { IsOpen: true }
            && agent.Rank < Rank.Director && data.Requests.All(r => r.Status != PromotionStatus.Requested))
        {
            return StaffStep.Promote;
        }
        return access.Own && rights.ServiceId ? StaffStep.ServiceId : rights.Propose ? StaffStep.Propose : StaffStep.None;
    }

    private static bool Ends(ProbationView probation, DateTime nowUtc) => probation.EndsAt.AddDays(-ProbationRules.ReminderLeadDays) <= nowUtc;

    /// <summary>What waits in this file; an evaluation only for who may read it.</summary>
    public static IReadOnlyList<UrgentView> Urgent(Agent agent, StaffAccess access, StaffRecordData data, DateTime nowUtc)
    {
        if (!data.Loaded || !AgentSelection.IsSelectable(agent))
        {
            return [];
        }
        var record = StaffPages.File(agent.Id);
        var lines = new List<UrgentView>();
        foreach (var request in data.Requests.Where(r => r.Status == PromotionStatus.Requested))
        {
            lines.Add(new($"{PromotionRules.HistoryLabel(agent.Rank, request.TargetRank)} zum {RankDisplay.Name(request.TargetRank)} beantragt",
                ListWording.Since(request.CreatedAt, nowUtc), $"{record}?tab={Promotions}", false));
        }
        if (data.Probation is { IsOpen: true } probation)
        {
            var over = probation.EndsAt <= nowUtc;
            lines.Add(new(over ? "Die Probezeit ist abgelaufen" : $"Die Probezeit endet {ListWording.Until(probation.EndsAt, nowUtc)}",
                $"{probation.MandatoryDone} von {probation.MandatoryTotal} Pflichtmodulen", $"{record}?tab={Modules}", over));
        }
        if (access.Evaluations && data.Evaluations is { } evaluations && Overdue(evaluations, MonthWords.Local(nowUtc)))
        {
            lines.Add(new(evaluations.Count == 0 ? "Noch keine Beurteilung" : "Eine Beurteilung ist fällig",
                evaluations.Count == 0 ? "alle vier Wochen üblich" : $"zuletzt {StaffRows.Date(evaluations.Max(e => e.EntryDate))}", $"{record}?tab={Evaluations}", false));
        }
        return lines;
    }

    // ---------- topics ----------

    public static IReadOnlyList<FileChapter> Chapters(Agent agent, StaffAccess access, StaffRecordData data, IReadOnlyList<SectionLink> links)
    {
        IReadOnlyList<SectionLink> Way(string slug) => links.Where(l => l.Slug == slug).ToList();

        var loaded = data.Loaded;
        var open = data.Modules.Where(m => !m.IsCompleted && m.Module.IsActive).ToList();
        var done = data.Modules.Where(m => m.IsCompleted).OrderByDescending(m => m.CompletedAt).ToList();
        var training = open.Select(m => new EntryView(m.Module.Name, "Offen", Scene: Scenes.Scenes.Figure("schrift")))
            .Concat(done.Select(m => new EntryView(m.Module.Name, "Geschafft", $"am {StaffRows.Date(MonthWords.Local(m.CompletedAt!.Value))}", Scene: Scenes.Scenes.Figure("haken"))))
            .Take(OverviewTopics.RowLimit).ToList();
        var awards = data.Awards.Where(a => !a.IsRevoked).ToList();
        return
        [
            new("verlauf", "Verlauf", "Was ist zuletzt passiert?", StaffWords.Picture(agent), loaded ? Course(access, data) : null,
                "Noch nichts passiert.", Way(Ranks)),
            new("ausbildung", "Ausbildung", "Was fehlt noch?", Scenes.Scenes.Figure("schrift"), loaded ? training : null, "Es sind keine Module hinterlegt.",
                Way(Modules), !loaded || data.Modules.Count == 0 ? null
                    : open.Count == 0 ? "Alle Module sind geschafft." : $"{NumberWords.Start(NumberWords.Count(open.Count, "ein Modul", "Module"))} {NumberWords.Verb(open.Count, "ist", "sind")} noch offen."),
            new("ehrungen", "Ehrungen", "Wofür gab es eine Ehrung?", Scenes.Scenes.Figure("schild"), loaded
                    ? awards.Take(OverviewTopics.RowLimit).Select(a => new EntryView(a.DecorationName, StaffRows.Date(a.AwardedOn), a.AwardedByName, a.Citation, Scene: Scenes.Scenes.Figure("schild")) { Agents = NamedAgent.Of(a.AwardedById, a.AwardedByName) }).ToList()
                    : null, "Noch keine Ehrung.", Way(Awards)),
            new("stand", "Eckdaten", "Wer ist das?", StaffWords.Picture(agent), loaded ? [] : null, string.Empty, []),
        ];
    }

    /// <summary>What happened lately out of the parts this viewer reads, newest first.</summary>
    public static IReadOnlyList<EntryView> Course(StaffAccess access, StaffRecordData data)
    {
        var honours = data.Awards.Select(a => a.AwardedOn).ToHashSet();
        var events = new List<(DateTime At, EntryView Entry)>();
        events.AddRange(data.Ranks.Select(r => (r.Timestamp, new EntryView(RankWords(r), null, r.ActorName, RecordEntries.Plain(r.Reason)))));
        events.AddRange(data.Awards.Where(a => !a.IsRevoked).Select(a => (a.AwardedOn, new EntryView($"Geehrt: {a.DecorationName}", null, a.AwardedByName, a.Citation) { Agents = NamedAgent.Of(a.AwardedById, a.AwardedByName) })));
        events.AddRange(data.Modules.Where(m => m.CompletedAt is not null)
            .Select(m => (m.CompletedAt!.Value, new EntryView($"Modul geschafft: {m.Module.Name}", null, m.CompleterName) { Agents = NamedAgent.Of(m.CompleterId, m.CompleterName) })));
        events.AddRange(data.Notes.Select((n, i) => (n.EntryDate.ToUniversalTime(), new EntryView($"Vermerk: {n.ArtLabel}", null, n.AuthorName,
            i < data.NoteWords.Count ? data.NoteWords[i] : null) { Agents = NamedAgent.Of(n.CreatedById, n.AuthorName) })));
        if (access.Evaluations && data.Evaluations is { } evaluations)
        {
            events.AddRange(evaluations.Select(e => (e.EntryDate.ToUniversalTime(), new EntryView($"Beurteilt mit {EvaluationGradeDisplay.Word(e.Grade)}", null, e.AuthorName) { Agents = NamedAgent.Of(e.CreatedById, e.AuthorName) })));
        }
        var shown = events.OrderByDescending(e => e.At).Take(OverviewTopics.RowLimit).ToList();
        // honours: day only
        var dates = shown.Select(e => RecordEntries.Moment(e.At, !honours.Contains(e.At) && KnownTime.Of(e.At, null))).ToList();
        return shown.Select((e, i) => e.Entry with { Meta = dates[i], Scene = Scenes.Scenes.Timeline(dates, i, still: false) }).ToList();
    }

    /// <summary>A change of rank in words.</summary>
    public static string RankWords(AgentRankHistory row)
        => row.Alt is null ? $"Eingestellt als {RankDisplay.Name(row.New)}"
            : $"{(PromotionRules.IsDemotion(row.Alt, row.New) ? "Zurückgestuft" : "Befördert")} zum {RankDisplay.Name(row.New)}";
}
