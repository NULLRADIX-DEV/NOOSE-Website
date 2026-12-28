using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Warrants;
using NOOSE_Website.Services.Changelog;
using NOOSE_Website.Services.Handbook;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="ITrashService" />
public sealed class TrashService(
    IPersonService people,
    IFactionService factions,
    IPersonGroupService groups,
    IPartyService parties,
    IDrugRouteService drugRoutes,
    ICaseService cases,
    IOperationService operations,
    IOperationEvidenceService operationEvidence,
    ITaskforceService taskforces,
    IJobService jobs,
    IAnnouncementService announcements,
    IAppointmentService appointments,
    IMeetingService meetings,
    IAgentActivityService activities,
    IAbsenceService absences,
    IAbductionService abductions,
    IInformantService informants,
    IRadioService radio,
    IEvidenceService evidence,
    IKassenService kasse,
    IFinancingService financing,
    IFoodService food,
    IWarrantService warrants,
    IInvestigationService investigations,
    IFeedbackService feedback,
    IPublicPageService publicPages,
    IPublicWantedService publicWanted,
    IPublicFactionProfileService factionProfiles,
    ITipService tips,
    ITicketService tickets,
    IObjectionService objections,
    IPressReleaseService press,
    IPublicWarningService warnings,
    IPublicReportService publicReports,
    IChangelogService changelog,
    IHandbookService handbook,
    ILawService laws,
    IPresentationService presentations,
    IFirearmUseService firearmUses,
    Administration.IDisciplinaryService disciplinary,
    Administration.IServiceReferenceService serviceReferences,
    Administration.IParliamentService parliament,
    IRegulationService regulation,
    IDbContextFactory<AppDbContext> dbFactory) : ITrashService
{
    /// <summary>Loading and restoring for one record type; Restore stays a domain-service call.</summary>
    private sealed record TrashSource(
        TrashKind Kind,
        Func<ViewerScope, CancellationToken, Task<List<TrashItem>>> Load,
        Func<string, ClaimsPrincipal, CancellationToken, Task> Restore);

    private static TrashSource Source<T>(
        TrashKind kind,
        Func<CancellationToken, Task<List<T>>> load,
        Func<T, TrashItem> project,
        Func<string, ClaimsPrincipal, CancellationToken, Task> restore)
        => new(kind, async (_, ct) => (await load(ct)).Select(x => Signed(x, project(x))).ToList(), restore);

    private static TrashSource Source<T>(
        TrashKind kind,
        Func<ViewerScope, CancellationToken, Task<List<T>>> load,
        Func<T, TrashItem> project,
        Func<string, ClaimsPrincipal, CancellationToken, Task> restore)
        => new(kind, async (scope, ct) => (await load(scope, ct)).Select(x => Signed(x, project(x))).ToList(), restore);

    // a row that hides who deleted it stays unsigned
    private static TrashItem Signed<T>(T row, TrashItem item) => row switch
    {
        ISoftDelete record => item with { DeletedById = record.DeletedById },
        WarrantView view => item with { DeletedById = view.Warrant.DeletedById },
        _ => item,
    };

    private readonly IReadOnlyList<TrashSource> _sources =
    [
        Source(new TrashKind("personen", "Personen-Akten", Icons.Material.Filled.Badge, "/personen"),
            people.GetTrashAsync, TrashProjection.Person, people.RestoreAsync),
        Source(new TrashKind("fraktionen", "Fraktionen", Icons.Material.Filled.Groups, "/fraktionen"),
            factions.GetTrashAsync, TrashProjection.Faction, factions.RestoreAsync),
        Source(new TrashKind("personengruppen", "Personengruppen", Icons.Material.Filled.Diversity3, "/personengruppen"),
            groups.GetTrashAsync, TrashProjection.Group, groups.RestoreAsync),
        Source(new TrashKind("parteien", "Parteien", Icons.Material.Filled.AccountBalance, "/parteien"),
            parties.GetTrashAsync, TrashProjection.Party, parties.RestoreAsync),
        Source(new TrashKind("drogenrouten", "Routen", Icons.Material.Filled.Route, "/drogenrouten"),
            drugRoutes.GetTrashAsync, TrashProjection.DrugRoute, drugRoutes.RestoreAsync),
        Source(new TrashKind("vorgaenge", "Vorgänge", Icons.Material.Filled.FolderSpecial, "/vorgaenge"),
            cases.GetTrashAsync, TrashProjection.Case, cases.RestoreAsync),
        Source(new TrashKind("operationen", "Operationen", Icons.Material.Filled.Radar, "/operationen"),
            operations.GetTrashAsync, TrashProjection.Operation, operations.RestoreAsync),
        Source(new TrashKind("beweismittelprotokolle", "Beweismittelprotokolle", Icons.Material.Filled.Inventory, "/operationen"),
            operationEvidence.GetTrashAsync, TrashProjection.OperationEvidence, operationEvidence.RestoreAsync),
        Source(new TrashKind("taskforces", "Taskforces", Icons.Material.Filled.Groups2, "/taskforces"),
            taskforces.GetTrashAsync, TrashProjection.Taskforce, taskforces.RestoreAsync),
        Source(new TrashKind("aufgaben", "Aufgaben", Icons.Material.Filled.AssignmentTurnedIn, "/aufgaben"),
            jobs.GetTrashAsync, TrashProjection.Job, jobs.RestoreAsync),
        Source(new TrashKind("brett", "Ankündigungen", Icons.Material.Filled.Campaign, "/brett"),
            announcements.GetTrashAsync, TrashProjection.Announcement, announcements.RestoreAsync),
        Source(new TrashKind("kalender", "Termine", Icons.Material.Filled.CalendarMonth, "/kalender"),
            appointments.GetTrashAsync, TrashProjection.Appointment, appointments.RestoreAsync),
        Source(new TrashKind("besprechungen", "Besprechungen", Icons.Material.Filled.Groups, "/besprechungen"),
            meetings.GetTrashAsync, TrashProjection.Meeting, meetings.RestoreAsync),
        Source(new TrashKind("aktivitaeten", "Dienst-Aktivitäten", Icons.Material.Filled.Bolt, "/aktivitaeten"),
            activities.GetTrashAsync, TrashProjection.Activity, activities.RestoreAsync),
        Source(new TrashKind("abmeldungen", "Abmeldungen", Icons.Material.Filled.EventBusy, "/abmeldungen"),
            absences.GetTrashAsync, TrashProjection.Absence, absences.RestoreAsync),
        Source(new TrashKind("entfuehrungen", "Entführungen", Icons.Material.Filled.PersonOff, "/entfuehrungen"),
            abductions.GetTrashAsync, TrashProjection.Abduction, abductions.RestoreAsync),
        Source(new TrashKind("schusswaffengebrauch", "Schusswaffengebrauch", Icons.Material.Filled.GpsFixed,
                "/schusswaffengebrauch"),
            firearmUses.GetTrashAsync, TrashProjection.FirearmUse, firearmUses.RestoreAsync),
        Source(new TrashKind("disziplinarverfahren", "Disziplinarverfahren", Icons.Material.Filled.Gavel,
                "/administration/ermittlungsverfahren"),
            disciplinary.GetTrashAsync, TrashProjection.DisciplinaryProceeding, disciplinary.RestoreAsync),
        Source(new TrashKind("dienstzeugnisse", "Dienstzeugnisse", Icons.Material.Filled.WorkspacePremium,
                "/administration/dienstzeugnisse"),
            serviceReferences.GetTrashAsync, TrashProjection.ServiceReference, serviceReferences.RestoreAsync),
        Source(new TrashKind("parlamentarische-anfragen", "Parlamentarische Anfragen", Icons.Material.Filled.AccountBalance,
                "/administration/parlament"),
            parliament.GetTrashAsync, TrashProjection.ParliamentaryInquiry, parliament.RestoreAsync),
        Source(new TrashKind("praesentationen", "Präsentationen", Icons.Material.Filled.CoPresent, "/praesentationen"),
            presentations.GetTrashAsync, TrashProjection.Presentation, presentations.RestoreAsync),
        Source(new TrashKind("informanten", "Informanten", Icons.Material.Filled.VisibilityOff, "/informanten"),
            informants.GetTrashAsync, TrashProjection.Informant, informants.RestoreAsync),
        Source(new TrashKind("funk", "Funkkanäle", Icons.Material.Filled.SettingsInputAntenna, "/funk"),
            radio.GetTrashAsync, TrashProjection.RadioChannel, radio.RestoreAsync),
        Source(new TrashKind("asservate-items", "Asservate (Items)", Icons.Material.Filled.Inventory2, "/asservatenkammer"),
            evidence.GetItemTrashAsync, TrashProjection.EvidenceItem, evidence.RestoreItemAsync),
        Source(new TrashKind("asservate-eintraege", "Asservate (Einträge)", Icons.Material.Filled.ReceiptLong, "/asservatenkammer"),
            evidence.GetEntryTrashAsync, TrashProjection.EvidenceEntry, evidence.RestoreEntryAsync),
        Source(new TrashKind("kasse-buchungen", "Kassenbuchungen", Icons.Material.Filled.AccountBalanceWallet, "/kasse"),
            kasse.GetTrashAsync, TrashProjection.KassenBuchung, kasse.RestoreAsync),
        Source(new TrashKind("finanzierungen", "Finanzierungsanträge", Icons.Material.Filled.RequestQuote, "/finanzierungen"),
            financing.GetTrashAsync, TrashProjection.FinancingRequest, financing.RestoreAsync),
        Source(new TrashKind("verpflegung", "Verpflegungsanforderungen", Icons.Material.Filled.Restaurant, "/verpflegung"),
            food.GetTrashAsync, TrashProjection.FoodRequest, food.RestoreAsync),
        Source(new TrashKind("anordnungen", "Anordnungen", Icons.Material.Filled.Approval, "/anordnungen"),
            warrants.GetTrashAsync, TrashProjection.Warrant, warrants.RestoreAsync),
        Source(new TrashKind("ermittlungen", "Ermittlungen", Icons.Material.Filled.Gavel, "/ermittlungen"),
            investigations.GetTrashAsync, TrashProjection.Investigation, investigations.RestoreAsync),
        Source(new TrashKind("feedback", "Feedback", Icons.Material.Filled.Feedback, "/feedback"),
            feedback.GetTrashAsync, TrashProjection.Feedback, feedback.RestoreAsync),
        Source(new TrashKind("oeffentliche-seiten", "Öffentliche Seiten", Icons.Material.Filled.MenuBook,
                "/einstellungen?tab=oeffentliche-seiten"),
            publicPages.GetTrashAsync, TrashProjection.PublicPage, publicPages.RestoreAsync),
        Source(new TrashKind("oeffentliche-fahndungen", "Öffentliche Ausschreibungen", Icons.Material.Filled.PersonSearch,
                "/fahndung?tab=oeffentlich"),
            publicWanted.GetTrashAsync, TrashProjection.PublicWanted, publicWanted.RestoreAsync),
        Source(new TrashKind("oeffentliche-fraktionsprofile", "Öffentliche Organisationsprofile",
                Icons.Material.Filled.Groups, "/fahndung?tab=organisationen"),
            factionProfiles.GetTrashAsync, TrashProjection.PublicFactionProfile, factionProfiles.RestoreAsync),
        Source(new TrashKind("hinweise", "Bürgerhinweise", Icons.Material.Filled.TipsAndUpdates, "/hinweise"),
            tips.GetTrashAsync, TrashProjection.Tip, tips.RestoreAsync),
        Source(new TrashKind("tickets", "Bürger-Tickets", Icons.Material.Filled.Forum, "/tickets"),
            tickets.GetTrashAsync, TrashProjection.Ticket, tickets.RestoreAsync),
        Source(new TrashKind("fahndungs-einsprueche", "Einsprüche", Icons.Material.Filled.Balance,
                "/fahndung?tab=einsprueche"),
            objections.GetTrashAsync, TrashProjection.Objection, objections.RestoreAsync),
        Source(new TrashKind("pressemitteilungen", "Pressemitteilungen", Icons.Material.Filled.Feed,
                "/einstellungen?tab=presse"),
            press.GetTrashAsync, TrashProjection.PressRelease, press.RestoreAsync),
        Source(new TrashKind("oeffentliche-warnungen", "Öffentliche Warnungen", Icons.Material.Filled.Campaign,
                "/einstellungen?tab=warnungen"),
            warnings.GetTrashAsync, TrashProjection.PublicWarning, warnings.RestoreAsync),
        Source(new TrashKind("oeffentliche-lageberichte", "Öffentliche Lageberichte",
                Icons.Material.Filled.Assessment, "/einstellungen?tab=berichte"),
            publicReports.GetTrashAsync, TrashProjection.PublicReport, publicReports.RestoreAsync),
        Source(new TrashKind("neuerungen", "Neuerungen", Icons.Material.Filled.NewReleases,
                "/einstellungen?tab=neuerungen"),
            changelog.GetTrashAsync, TrashProjection.ChangelogLine, changelog.RestoreAsync),
        Source(new TrashKind("handbuch-kapitel", "Handbuch-Kapitel", Icons.Material.Filled.MenuBook,
                "/handbuch"),
            handbook.GetChapterTrashAsync, TrashProjection.HandbookChapter, handbook.RestoreChapterAsync),
        Source(new TrashKind("handbuch-artikel", "Handbuch-Artikel", Icons.Material.Filled.Article,
                "/handbuch"),
            handbook.GetArticleTrashAsync, TrashProjection.HandbookArticle, handbook.RestoreArticleAsync),
        Source(new TrashKind("gesetzbuecher", "Gesetzbücher", Icons.Material.Filled.LibraryBooks, "/gesetze"),
            laws.GetBookTrashAsync, TrashProjection.LawBook, laws.RestoreBookAsync),
        Source(new TrashKind("gesetze", "Gesetze", Icons.Material.Filled.Gavel, "/gesetze"),
            laws.GetTrashAsync, TrashProjection.Law, laws.RestoreAsync),
        Source(new TrashKind("dienstverordnung", "Dienstverordnung", Icons.Material.Filled.Gavel, "/dienstverordnung"),
            regulation.GetTrashAsync, TrashProjection.Regulation, regulation.RestoreAsync),
    ];

    public IReadOnlyList<TrashKind> Kinds => _sources.Select(s => s.Kind).ToList();

    public async Task<List<TrashItem>> GetAsync(string kind, ClaimsPrincipal viewer, CancellationToken cancellationToken = default)
    {
        var rows = await Resolve(kind).Load(ViewerScope.From(viewer), cancellationToken);
        return rows.OrderByDescending(r => r.DeletedAt).ToList();
    }

    public async Task<TrashStock> GetAllAsync(ClaimsPrincipal viewer, CancellationToken cancellationToken = default)
    {
        var scope = ViewerScope.From(viewer);
        var items = new List<TrashItem>();
        var failed = new List<string>();
        foreach (var source in _sources)
        {
            try
            {
                items.AddRange(await source.Load(scope, cancellationToken));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // one kind must not hide the others
                failed.Add(source.Kind.Key);
            }
        }
        var names = await DeletersAsync(items, cancellationToken);
        return new TrashStock(items
            .Select(i => i.DeletedById is { } id && names.TryGetValue(id, out var name) ? i with { DeletedBy = name } : i)
            .OrderByDescending(i => i.DeletedAt)
            .ToList(), failed);
    }

    /// <summary>Codenames of the agents who deleted something; citizens, applicants, partners and the supervision stay unnamed.</summary>
    private async Task<Dictionary<string, string>> DeletersAsync(IReadOnlyList<TrashItem> items, CancellationToken cancellationToken)
    {
        var ids = items.Select(i => i.DeletedById).OfType<string>().Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Users.AsNoTracking().OnlyListable()
            .Where(a => ids.Contains(a.Id) && a.Status != AgentStatus.Applicant && a.Status != AgentStatus.Civilian)
            .ToDictionaryAsync(a => a.Id, a => a.Codename, cancellationToken);
    }

    public Task RestoreAsync(string kind, string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
        => Resolve(kind).Restore(id, actor, cancellationToken);

    private TrashSource Resolve(string kind)
        => _sources.FirstOrDefault(s => string.Equals(s.Kind.Key, kind, StringComparison.OrdinalIgnoreCase))
           ?? throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unbekannter Papierkorb-Typ.");
}
