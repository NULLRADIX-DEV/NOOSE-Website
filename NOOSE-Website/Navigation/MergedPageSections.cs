namespace NOOSE_Website.Navigation;

/// <summary>Section slugs of each fixed page with a section rail.</summary>
public static class MergedPageSections
{
    public static readonly string[] Settings =
    [
        "system", "discord", "discord-rollen", "discord-direktnachrichten", "handy-push", "einsatzalarm", "status", "fehler", "neuerungen",
        "custom-felder", "tags", "routen-kategorien", "aktualitaet", "bedrohungs-score",
        "vorlagen-dok", "vorlagen-dokument", "vorlagen-aktivitaet", "vorlagen-personal",
        "module", "einladungen", "ehrenzeichen", "inaktivitaet", "bester-agent",
        "finanzierung",
        "verpflegung",
        "noosei", "ki-anbieter", "ki-regeln", "ki-betrieb", "ki-kontingente", "ki-anfragen",
        "partner",
        "oeffentliche-module", "oeffentliche-seiten", "oeffentliche-faq", "presse", "lage", "warnungen", "berichte", "recht",
        "oeffentliche-kennzahlen",
        "oeffentliche-fuehrung",
        "warnhinweise",
        "oeffentliche-vorlagen", "buerger",
        "basisdaten",
    ];

    public static readonly string[] Monitoring =
    [
        "chronik",
        "aenderungen", "zugriffe",
        "lagebild", "agenten-profil", "auffaelligkeiten", "regeln",
    ];

    public static readonly string[] Trash =
    [
        "personen", "fraktionen", "personengruppen", "parteien", "drogenrouten",
        "vorgaenge", "operationen", "beweismittelprotokolle", "taskforces", "aufgaben",
        "brett", "kalender", "besprechungen", "aktivitaeten", "abmeldungen", "entfuehrungen",
        "schusswaffengebrauch",
        "disziplinarverfahren", "dienstzeugnisse", "parlamentarische-anfragen",
        "praesentationen", "informanten", "funk",
        "asservate-items", "asservate-eintraege", "kasse-buchungen", "finanzierungen", "verpflegung",
        "anordnungen", "ermittlungen",
        "feedback", "oeffentliche-seiten", "oeffentliche-fahndungen", "oeffentliche-fraktionsprofile",
        "hinweise", "tickets", "fahndungs-einsprueche", "pressemitteilungen", "oeffentliche-warnungen", "oeffentliche-lageberichte",
        "neuerungen", "handbuch-kapitel", "handbuch-artikel", "gesetzbuecher", "gesetze", "dienstverordnung",
    ];

    public static readonly string[] Wanted =
        ["fahndung", "oeffentlich", "organisationen", "einsprueche", "observationen", "doks"];

    public static readonly string[] Absences = ["team", "meine", "uebersicht", "anwesenheit", "papierkorb"];

    public static readonly string[] Recruiting = ["eingang", "sperren", "vorlagen", "tests", "anforderungen", "bewertung", "automatik"];

    public static readonly string[] Statistics =
    [
        "ueberblick", "bestand", "aktivitaet", "bedrohung", "entfuehrungen", "netzwerk", "routen", "kasse", "finanzierung", "verpflegung", "dienststelle", "nutzung", "ladezeiten", "lageberichte",
    ];

    public static readonly string[] Financing =
    [
        "meine", "alle", "katalog", "budgets", "statistik", "papierkorb",
    ];

    public static readonly string[] Food =
    [
        "meine", "alle", "katalog", "limits", "statistik", "papierkorb",
    ];

    public static readonly string[] Cash =
    [
        "schwarzgeld", "gruengeld", "kopfgeld", "vorlagen", "statistik", "papierkorb",
    ];

    public static readonly string[] Personnel = ["agenten", "partner", "inaktiv", "gekuendigt", "organigramm", "bestenliste"];

    public static readonly string[] Tests = ["meine", "korrektur", "katalog"];

    public static readonly string[] Tickets = ["antwort", "offen", "bearbeitung", "wartet", "geschlossen", "beteiligt"];

    public static readonly string[] Accounts = ["aktiv", "gesperrt", "teamleitung", "partner", "gekuendigt"];

    public static readonly string[] Feedback = ["melden", "meine", "eingang"];

    // chapters from data
    public static readonly string[] Handbook = ["glossar"];

    // sections from data
    public static readonly string[] Regulation = ["vorschriften", "aufgehoben", "papierkorb"];

    public static readonly string[] Library = ["dateien"];

    public static readonly string[] Abductions = ["uebersicht", "kompromittiert"];

    public static readonly string[] Tips = ["eingang", "bearbeitung", "erledigt"];

    public static readonly string[] KiAssistant = ["chat", "kontingent"];

    public static readonly string[] Profile =
    [
        "stammdaten", "leistung", "antraege", "benachrichtigungen", "textbausteine", "kalender", "handy-app", "mitarbeiterliste", "nutzung",
    ];

    /// <summary>Section slugs of a fixed rail page, keyed by its route.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> ByRoute =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["/einstellungen"] = Settings,
            ["/bewerbungen"] = Recruiting,
        };

    /// <summary>Pages whose <c>?tab=</c> values are sibling pages of the side list rather than a section rail.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> BySiblings =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["/handbuch"] = Handbook,
            ["/dienstverordnung"] = Regulation,
            ["/dokumente"] = Library,
            ["/fahndung"] = Wanted,
            ["/personal"] = Personnel,
            ["/tests"] = Tests,
            ["/entfuehrungen"] = Abductions,
            ["/hinweise"] = Tips,
            ["/statistik"] = Statistics,
            ["/nachweis"] = Monitoring,
            ["/ki-assistent"] = KiAssistant,
            ["/kasse"] = Cash,
            ["/finanzierungen"] = Financing,
            ["/verpflegung"] = Food,
            ["/abmeldungen"] = Absences,
            ["/admin/agenten"] = Accounts,
            ["/tickets"] = Tickets,
            ["/papierkorb"] = Trash,
            ["/feedback"] = Feedback,
            ["/profil"] = Profile,
        };

    /// <summary>Every page a <c>?tab=</c> value may point into.</summary>
    public static IReadOnlyDictionary<string, string[]> Known { get; } =
        ByRoute.Concat(BySiblings).ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
}
