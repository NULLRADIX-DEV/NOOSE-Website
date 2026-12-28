namespace NOOSE_Website.Navigation;

/// <summary>One selectable tab of a merged hub page.</summary>
public sealed record FeedbackTab(string Slug, string Label);

/// <summary>Tab catalog of the merged hub pages for the feedback page/tab picker; mirrors the RecordSection declarations.</summary>
public static class FeedbackPageTabs
{
    public static readonly FeedbackTab[] Settings =
    [
        new("system", "System & Erscheinungsbild"),
        new("discord", "Discord-Benachrichtigungen"),
        new("discord-rollen", "Discord-Rollen"),
        new("discord-direktnachrichten", "Discord-Direktnachrichten"),
        new("handy-push", "Handy-Benachrichtigungen"),
        new("einsatzalarm", "Einsatzalarm"),
        new("bester-agent", "Bester Agent"),
        new("neuerungen", "Neuerungen"),
        new("status", "System-Status"),
        new("fehler", "Fehler"),
        new("custom-felder", "Custom-Felder"),
        new("tags", "Tags"),
        new("routen-kategorien", "Routen-Kategorien"),
        new("aktualitaet", "Aktualitäts-Ampel"),
        new("bedrohungs-score", "Bedrohungs-Score"),
        new("vorlagen-dok", "Dok-Vorlagen"),
        new("vorlagen-dokument", "Dokument-Vorlagen"),
        new("vorlagen-aktivitaet", "Aktivitäts-Vorlagen"),
        new("vorlagen-personal", "Personal-Vorlagen"),
        new("module", "Ausbildungsmodule"),
        new("einladungen", "Einladungen"),
        new("ehrenzeichen", "Ehrenzeichen"),
        new("inaktivitaet", "Inaktivitäts-Radar"),
        new("finanzierung", "Budget-Regeln"),
        new("verpflegung", "Wochenlimits"),
        new("noosei", "FIBI-Betrieb"),
        new("ki-anbieter", "Anbieter"),
        new("ki-regeln", "Token-Regeln"),
        new("ki-betrieb", "Betriebszahlen"),
        new("ki-kontingente", "Kontingente"),
        new("ki-anfragen", "FIBI-Anfragen"),
        new("partner", "Sichtbarkeit & Freigaben"),
        new("oeffentliche-module", "Module & Not-Aus"),
        new("oeffentliche-seiten", "Öffentliche Seiten"),
        new("oeffentliche-faq", "Häufige Fragen"),
        new("presse", "Pressemitteilungen"),
        new("lage", "Gefahrenlage"),
        new("warnungen", "Öffentliche Warnungen"),
        new("berichte", "Öffentliche Lageberichte"),
        new("recht", "Gesetzesauszüge"),
        new("oeffentliche-kennzahlen", "Kennzahlen des öffentlichen Bereichs"),
        new("oeffentliche-fuehrung", "Öffentliche Mitarbeiterliste"),
        new("warnhinweise", "Warnhinweise"),
        new("oeffentliche-vorlagen", "Öffentliche Vorlagen"),
        new("buerger", "Bürgerkonten"),
        new("basisdaten", "Wertelisten"),
    ];

    public static readonly FeedbackTab[] Wanted =
    [
        new("fahndung", "Fahndung"),
        new("oeffentlich", "Öffentliche Ausschreibungen"),
        new("organisationen", "Öffentliche Organisationsprofile"),
        new("einsprueche", "Einsprüche"),
        new("observationen", "Observationen"),
        new("doks", "Vernehmungen & Maßnahmen"),
    ];

    public static readonly FeedbackTab[] Personnel =
    [
        new("agenten", "Agenten"),
        new("partner", "Partner"),
        new("inaktiv", "Inaktiv"),
        new("gekuendigt", "Gekündigt"),
        new("organigramm", "Organigramm"),
        new("bestenliste", "Bestenliste"),
    ];

    public static readonly FeedbackTab[] Absences =
    [
        new("team", "Wer fehlt"),
        new("meine", "Meine Abmeldungen"),
        new("uebersicht", "Zur Kenntnis"),
        new("anwesenheit", "Anwesenheit"),
        new("papierkorb", "Papierkorb"),
    ];

    public static readonly FeedbackTab[] Recruiting =
    [
        new("eingang", "Eingang"),
        new("sperren", "Sperren"),
        new("vorlagen", "Anschreiben-Vorlagen"),
        new("tests", "Eignungstests"),
        new("anforderungen", "Anforderungen"),
        new("bewertung", "Bewertungskategorien"),
        new("automatik", "Automatik"),
    ];

    public static readonly FeedbackTab[] Statistics =
    [
        new("ueberblick", "Überblick"),
        new("bestand", "Bestand"),
        new("aktivitaet", "Aktivität"),
        new("bedrohung", "Bedrohungslage"),
        new("entfuehrungen", "Entführungen"),
        new("netzwerk", "Netzwerk"),
        new("routen", "Routen"),
        new("kasse", "Kasse"),
        new("finanzierung", "Finanzierungen"),
        new("verpflegung", "Verpflegung"),
        new("dienststelle", "Dienststelle"),
        new("nutzung", "Nutzung"),
        new("ladezeiten", "Ladezeiten"),
        new("lageberichte", "Lageberichte"),
    ];

    public static readonly FeedbackTab[] Monitoring =
    [
        new("chronik", "Chronik"),
        new("aenderungen", "Änderungen"),
        new("zugriffe", "Zugriffe"),
        new("lagebild", "Lagebild"),
        new("agenten-profil", "Agenten-Profil"),
        new("auffaelligkeiten", "Auffälligkeiten"),
        new("regeln", "Regeln"),
    ];

    public static readonly FeedbackTab[] Financing =
    [
        new("meine", "Meine Anträge"),
        new("alle", "Alle Anträge"),
        new("katalog", "Katalog"),
        new("budgets", "Budgets"),
        new("statistik", "Statistik"),
        new("papierkorb", "Papierkorb"),
    ];

    public static readonly FeedbackTab[] Food =
    [
        new("meine", "Meine Anforderungen"),
        new("alle", "Alle Anforderungen"),
        new("katalog", "Katalog"),
        new("limits", "Wochenlimits"),
        new("statistik", "Statistik"),
        new("papierkorb", "Papierkorb"),
    ];

    public static readonly FeedbackTab[] Kasse =
    [
        new("schwarzgeld", "Schwarzgeld"),
        new("gruengeld", "Grüngeld"),
        new("kopfgeld", "Kopfgeld"),
        new("vorlagen", "Vorlagen"),
        new("statistik", "Statistik"),
        new("papierkorb", "Papierkorb"),
    ];

    public static readonly FeedbackTab[] Abductions =
    [
        new("uebersicht", "Übersicht"),
        new("kompromittiert", "Kompromittierte Akten"),
    ];

    public static readonly FeedbackTab[] Evidence =
    [
        new("bestand", "Bestand"),
        new("eintraege", "Einträge"),
    ];

    /// <summary>Tabs of a merged hub page, keyed by its route; /papierkorb stays out (runtime kinds from ITrashService).</summary>
    public static readonly IReadOnlyDictionary<string, FeedbackTab[]> ByRoute =
        new Dictionary<string, FeedbackTab[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["/einstellungen"] = Settings,
            ["/fahndung"] = Wanted,
            ["/abmeldungen"] = Absences,
            ["/personal"] = Personnel,
            ["/bewerbungen"] = Recruiting,
            ["/statistik"] = Statistics,
            ["/nachweis"] = Monitoring,
            ["/finanzierungen"] = Financing,
            ["/verpflegung"] = Food,
            ["/kasse"] = Kasse,
            ["/entfuehrungen"] = Abductions,
            ["/asservatenkammer"] = Evidence,
        };

    /// <summary>Tabs of the given route, empty when the page has no tab rail.</summary>
    public static IReadOnlyList<FeedbackTab> TabsFor(string? route)
        => route is not null && ByRoute.TryGetValue(route, out var tabs) ? tabs : [];
}
