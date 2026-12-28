namespace NOOSE_Website.Navigation;

/// <summary>One selectable tab of a merged hub page.</summary>
public sealed record FeedbackTab(string Slug, string Label);

/// <summary>Tab catalog of the merged hub pages for the feedback page/tab picker; mirrors the RecordSection declarations.</summary>
public static class FeedbackPageTabs
{
    // with its group, a name like "Betrieb" says little alone
    public static readonly FeedbackTab[] Settings = SettingsPages.All.Select(e => new FeedbackTab(e.Slug, $"{SettingsPages.Group(e).Name}: {e.Label}")).ToArray();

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
