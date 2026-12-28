using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Absences;
using NOOSE_Website.Data.Entities.Announcements;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Data.Entities.Food;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Handbook;
using NOOSE_Website.Data.Entities.Informants;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.Kasse;
using NOOSE_Website.Data.Entities.Meetings;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Radio;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Data.Entities.Regulation;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Data.Entities.Watchlist;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services.Search;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of the search and of FIBI; such-bilder.js draws them.</summary>
public static class SearchScenes
{
    /// <summary>Names the script must know.</summary>
    public static readonly IReadOnlyList<string> Pictures = ["spur", "verweht", "denkt"];

    /// <summary>Longest text written in grains.</summary>
    public const int WordLimit = 42;

    /// <summary>Records drawn beside the writing.</summary>
    public const int ReadLimit = 7;

    // entries that are a text of their own
    private static readonly HashSet<string> Papers = new(StringComparer.Ordinal)
    {
        nameof(Law), nameof(RegulationParagraph), nameof(Document), nameof(LibraryFile), nameof(HandbookArticle), nameof(GlossaryTerm),
        nameof(SituationReport), nameof(Pressemitteilung), nameof(OeffentlicheSeite), nameof(OeffentlicherLagebericht), nameof(Presentation),
        nameof(DocumentTemplate),
    };

    private static readonly Dictionary<string, string> Figures = new(StringComparer.Ordinal)
    {
        [nameof(AgentAbduction)] = "schellen", [nameof(Case)] = "klammer", [nameof(Job)] = "haken", [nameof(Taskforce)] = "schild",
        [nameof(Agent)] = "schild", [nameof(EvidenceItem)] = "kiste", [nameof(EvidenceEntry)] = "kiste", [nameof(KassenBuchung)] = "kiste",
        [nameof(FinancingRequest)] = "unterschrift", [nameof(FoodRequest)] = "korb", [nameof(FoodItem)] = "korb", [nameof(Request)] = "unterschrift",
        [nameof(Warrant)] = "unterschrift", [nameof(FahndungEinspruch)] = "unterschrift", [nameof(Source)] = "klammer",
        [nameof(TaskforceMessage)] = "umschlag", [nameof(Ticket)] = "umschlag", [nameof(Hinweis)] = "umschlag", [nameof(BewerbungMessage)] = "umschlag",
        [nameof(Data.Entities.Feedback.Feedback)] = "umschlag", [nameof(Informant)] = "maske", [nameof(InformantMeeting)] = "maske",
        [nameof(Observation)] = "auge", [nameof(WatchlistEntry)] = "auge", [nameof(AccessLog)] = "auge", [nameof(Appointment)] = "glocke",
        [nameof(Announcement)] = "glocke", [nameof(Notification)] = "glocke", [nameof(OeffentlicheWarnung)] = "glocke",
        [nameof(Followup)] = "wieder", [nameof(Absence)] = "tuer", [nameof(Meeting)] = "gruppe", [nameof(Link)] = "knoten",
        [nameof(GraphCanvasLayout)] = "knoten", [nameof(SavedSearch)] = "lupe", [nameof(OeffentlicheFahndung)] = "lupe",
        [nameof(Bewerbung)] = "stift", [nameof(AuditLog)] = "stift", [nameof(TextSnippet)] = "stift", [nameof(Bewerbungssperre)] = "schloss",
        [nameof(BewerbungTest)] = "haken", [nameof(RadioChannel)] = "telefon", [nameof(DrugRoute)] = "wagen",
    };

    /// <summary>The searched words take shape under a lens that passes over them.</summary>
    public static Scene Seeking(string? words) => Word("spur", words);

    /// <summary>The searched words blow away.</summary>
    public static Scene Scattered(string? words) => Word("verweht", words);

    /// <summary>A page is being written while records feed it.</summary>
    /// <param name="beat">Any change keeps the picture moving.</param>
    /// <param name="read">Steps taken so far.</param>
    public static Scene Thinking(int beat, int read)
        => new("statistik", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["bild"] = "denkt",
            ["takt"] = beat,
            ["gelesen"] = Math.Clamp(read, 0, ReadLimit),
        });

    /// <summary>What an entry of a search category looks like.</summary>
    /// <param name="look">Head of the person it belongs to, where known.</param>
    public static Scene Of(string? category, string title, string? meta = null, string? text = null, string? href = null, PersonLook? look = null)
    {
        if (look is { Drawable: true })
        {
            return Scenes.Portrait(look);
        }
        return category switch
        {
            nameof(Person) => Scenes.Portrait(look),
            nameof(Faction) or nameof(PersonGroup) or nameof(Party) => Scenes.Group(null),
            // its name often tells the type
            nameof(Operation) => OperationScenes.For(title),
            not null when Papers.Contains(category) => Scenes.Paper(SearchCatalog.German(category), title, meta, text, false, href),
            not null when Figures.TryGetValue(category, out var figure) => Scenes.Figure(figure),
            _ => Scenes.Figure(SearchCatalog.Find(category) switch
            {
                null => "frage",
                { Group: SearchGroup.Administration } => "zahnrad",
                _ => "schrift",
            }),
        };
    }

    private static Scene Word(string picture, string? words)
    {
        var text = string.Join(' ', (words ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length == 0)
        {
            return Scenes.Figure("lupe");
        }
        if (text.Length > WordLimit)
        {
            // whole signs only
            text = text[..(char.IsHighSurrogate(text[WordLimit - 1]) ? WordLimit - 1 : WordLimit)].TrimEnd() + "…";
        }
        return new Scene("statistik", new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = picture, ["wort"] = text });
    }
}
