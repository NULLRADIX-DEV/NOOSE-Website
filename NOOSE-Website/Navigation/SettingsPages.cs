using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Navigation;

/// <summary>One group of the settings.</summary>
/// <param name="About">What it is about, one sentence.</param>
public sealed record SettingsGroup(string Key, string Name, string About);

/// <summary>One section of the settings.</summary>
/// <param name="Label">Its name in the side list, one line.</param>
/// <param name="About">What can be set there, one sentence.</param>
/// <param name="Words">Further words the search finds it by.</param>
public sealed record SettingsEntry(string Slug, string Group, string Label, string About, string Words = "");

/// <summary>The sections of the settings in their groups; the guards stay in <see cref="SectionPolicies"/>.</summary>
public static class SettingsPages
{
    public const string Address = "/einstellungen";

    private const string Site = "website";
    private const string Messages = "meldungen";
    private const string Records = "akten";
    private const string Templates = "vorlagen";
    private const string Office = "dienststelle";
    private const string Fibi = "fibi";
    private const string Public = "oeffentlich";
    private const string News = "bekanntmachungen";

    public static IReadOnlyList<SettingsGroup> Groups { get; } =
    [
        new(Site, "Website", "Wartung, Aussehen, Zustand und Neuerungen der Seite."),
        new(Messages, "Meldungen", "Was in Discord und auf dem Handy ankommt."),
        new(Records, "Akten", "Felder, Listen und Schwellen der Akten."),
        new(Templates, "Vorlagen", "Vorgefertigte Texte für neue Einträge."),
        new(Office, "Dienststelle", "Ausbildung, Ehrungen, Budgets und Partner."),
        new(Fibi, "FIBI", "Betrieb, Kosten und Kontingente der KI."),
        new(Public, "Öffentliche Seite", "Was Bürger auf der Seite finden."),
        new(News, "Bekanntmachungen", "Presse, Warnungen, Lage und Berichte."),
    ];

    public static IReadOnlyList<SettingsEntry> All { get; } =
    [
        new("system", Site, "System und Aussehen", "Wartungsmodus, Ankündigung, Farben, Logo und Schwellen.",
            "Erscheinungsbild Banner Theme Wappen Demo Fahndung Gefahrenstufe Besprechungen Auffälligkeiten Bearbeiten direkt in der Akte Primärfarbe"),
        new("status", Site, "System-Status", "Datenbank, Version und Umgebung.", "Technik Health MySQL Verbindung"),
        new("fehler", Site, "Fehler", "Technische Fehler, gezählt und abgehakt.", "Fehlernummer Absturz Bug"),
        new("neuerungen", Site, "Neuerungen", "Einträge und Versionen der Neuerungen.", "Changelog Version Neu Besser Behoben"),

        new("discord", Messages, "Discord-Kanäle", "Welche Meldung in welchen Kanal geht, dazu Teilen und Bot.",
            "Discord-Benachrichtigungen Webhook Rolle Ping Weiterleitung Gefahrenlage Fraktionstafel Fahndungstafel Alarmkanal Befehle Slash Link-Vorschau"),
        new("discord-rollen", Messages, "Discord-Rollen", "Welche Rolle zu Dienstgrad, Division und Department gehört.",
            "Abgleich Server-Id Bewohner Probelauf"),
        new("discord-direktnachrichten", Messages, "Direktnachrichten", "Wem der Bot direkt schreibt.",
            "Discord-Direktnachrichten Einladungslink Bewerber Bürger DM"),
        new("handy-push", Messages, "Handy", "Benachrichtigungen auf dem Handy, an oder aus.", "Handy-Benachrichtigungen Push App"),
        new("einsatzalarm", Messages, "Einsatzalarm", "Wie lange ein Alarm läuft.", "Dauer Minuten Vorgabe"),

        new("custom-felder", Records, "Zusatzfelder", "Eigene Felder je Aktentyp.", "Custom-Felder Pflichtfeld Auswahl"),
        new("tags", Records, "Tags", "Stichwörter, die an Akten hängen.", "Label Farbe"),
        new("routen-kategorien", Records, "Routen-Kategorien", "Wonach Routen geordnet sind.", "Drogen Schwarzgeld Waffen"),
        new("aktualitaet", Records, "Aktualität", "Ab wann eine Akte als veraltet gilt.", "Aktualitäts-Ampel Gelb Rot Tage"),
        new("bedrohungs-score", Records, "Bedrohungs-Score", "Woraus sich der Score zusammensetzt.",
            "EHK Gewichte Caps Halbwertszeit Triage Trend-Alarm neu berechnen"),
        new("basisdaten", Records, "Wertelisten", "Vorschläge und Bezeichnungen in den Formularen.",
            "Katalog Waffen Fahrzeuge Dienstgrade Einstufungen Lebensstatus Aktivitäts-Arten Basisdaten"),

        new("vorlagen-dok", Templates, "Doks", "Vorlagen für Vernehmungen und Maßnahmen.", "Dok-Vorlagen Vernehmung"),
        new("vorlagen-dokument", Templates, "Dokumente", "Vorlagen für die Bibliothek.", "Dokument-Vorlagen Schreiben"),
        new("vorlagen-aktivitaet", Templates, "Aktivitäten", "Vorlagen für Aktivitäten.", "Aktivitäts-Vorlagen"),
        new("vorlagen-personal", Templates, "Personal", "Vorlagen für Einträge in Personalakten.", "Personal-Vorlagen Vermerk Beurteilung"),

        new("module", Office, "Ausbildungsmodule", "Module, Pflichten und ihre Dokumente.", "Ausbildung Probezeit"),
        new("einladungen", Office, "Einladungen", "Links, mit denen neue Konten entstehen.", "Einladungslink Registrierung"),
        new("ehrenzeichen", Office, "Ehrenzeichen", "Orden, Abzeichen und die Urkunde.", "Medaille Urkunde Unterzeichner Ort"),
        new("inaktivitaet", Office, "Inaktivität", "Ab wann jemand als still gilt.", "Inaktivitäts-Radar Nachfassen Kündigung Tage"),
        new("bester-agent", Office, "Bester Agent", "Wie oft die drei Besten genannt werden.", "Top 3 Punkte Ankündigung Woche"),
        new("finanzierung", Office, "Budgets", "Wie viel Budget wem zusteht.", "Budget-Regeln Finanzierung Geld"),
        new("verpflegung", Office, "Wochenlimits", "Wie viel Essen und Trinken pro Woche.", "Verpflegung Limit"),
        new("partner", Office, "Partnerbehörden", "Was Partner sehen und wer dazugehört.", "Sichtbarkeit Freigaben Einheiten LSPD Behörde"),

        new("noosei", Fibi, "Betrieb", "Ob FIBI läuft und womit.", "FIBI-Betrieb NOOSEI Modell KI"),
        new("ki-anbieter", Fibi, "Anbieter", "Wer die Antworten liefert.", "KI Schlüssel Inventar auslesen Gutschein"),
        new("ki-regeln", Fibi, "Token-Regeln", "Wer wie viel fragen darf.", "KI Kontingent Prompt-Zusatz"),
        new("ki-betrieb", Fibi, "Betriebszahlen", "Anfragen, Dauer, Werkzeuge und Fehler.", "KI Statistik Betriebsqualität"),
        new("ki-kontingente", Fibi, "Kontingente", "Wer wie viel verbraucht hat.", "KI Token Auffälligkeiten aufladen"),
        new("ki-anfragen", Fibi, "Anfragen", "Was gefragt und geantwortet wurde.", "KI Protokoll"),

        new("oeffentliche-module", Public, "Module und Not-Aus", "Was öffentlich an ist, dazu der Not-Aus.", "Schalter abschalten Kill-Switch"),
        new("oeffentliche-seiten", Public, "Seiten", "Die Texte der öffentlichen Seiten.", "Öffentliche Seiten Redaktion"),
        new("oeffentliche-faq", Public, "Häufige Fragen", "Fragen und Antworten nach Abschnitten.", "FAQ Rubrik"),
        new("recht", Public, "Gesetzesauszüge", "Welche Gesetze Bürger lesen können.", "Paragraphen Freigabe"),
        new("oeffentliche-kennzahlen", Public, "Kennzahlen", "Hinweise, Belohnungen, Tickets und Aufrufe.", "KPI Statistik Quote Ergreifung"),
        new("oeffentliche-fuehrung", Public, "Mitarbeiterliste", "Wer öffentlich genannt wird.", "Führung Foto Telefon"),
        new("oeffentliche-vorlagen", Public, "Antwortvorlagen", "Texte an Bürger.", "Öffentliche Vorlagen"),
        new("buerger", Public, "Bürgerkonten", "Wer ein Bürgerkonto hat.", "Sperren Profil"),

        new("presse", News, "Pressemitteilungen", "Mitteilungen schreiben und veröffentlichen.", "Presse"),
        new("lage", News, "Gefahrenlage", "Die Stufe, die Bürger sehen.", "DEFCON"),
        new("warnungen", News, "Warnungen", "Warnungen an die Öffentlichkeit.", "Öffentliche Warnungen"),
        new("berichte", News, "Lageberichte", "Berichte für die Öffentlichkeit.", "Öffentliche Lageberichte"),
        new("warnhinweise", News, "Warnhinweise", "Hinweise an ausgeschriebenen Personen.", "bewaffnet Fahndung"),
    ];

    public static string Label(string slug) => Entry(slug)?.Label ?? slug;

    public static SettingsEntry? Entry(string? slug) => All.FirstOrDefault(e => e.Slug == slug);

    public static SettingsGroup Group(SettingsEntry entry) => Groups.First(g => g.Key == entry.Group);

    /// <summary>The sections a viewer gets; <paramref name="allows"/> answers for a policy.</summary>
    public static async Task<IReadOnlySet<string>> OpenAsync(Func<string, Task<bool>> allows)
    {
        var answers = new Dictionary<string, bool>(StringComparer.Ordinal);
        var open = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in All)
        {
            if (SectionPolicies.For(Address, entry.Slug) is { } policy)
            {
                if (!answers.TryGetValue(policy, out var allowed))
                {
                    answers[policy] = allowed = await allows(policy);
                }
                if (!allowed)
                {
                    continue;
                }
            }
            open.Add(entry.Slug);
        }
        return open;
    }

    /// <summary>The section of a <c>?tab=</c> value; null for the start page, also where the viewer may not go.</summary>
    public static SettingsEntry? Known(string? tab, IReadOnlySet<string> open)
        => tab is not null && open.Contains(tab) ? Entry(tab) : null;

    /// <summary>The open group: that of the section, else the one asked for.</summary>
    public static SettingsGroup? KnownGroup(string? key, SettingsEntry? section)
        => section is not null ? Group(section) : Groups.FirstOrDefault(g => g.Key == key);

    public static string Of(string slug) => $"{Address}?tab={slug}";

    public static string OfGroup(string key) => $"{Address}?bereich={key}";

    /// <summary>The sections of a group this viewer gets.</summary>
    public static IReadOnlyList<SettingsEntry> In(SettingsGroup group, IReadOnlySet<string> open)
        => All.Where(e => e.Group == group.Key && open.Contains(e.Slug)).ToList();

    /// <summary>The side list: every group, and below the open one its sections.</summary>
    public static IReadOnlyList<SideBlock> Blocks(SettingsEntry? section, SettingsGroup? group, IReadOnlySet<string> open,
        IReadOnlyDictionary<string, int?> counts)
    {
        var groups = Groups.Where(g => In(g, open).Count > 0)
            .Select(g => new SideLink(g.Name, OfGroup(g.Key), null, section is null && g == group))
            .Prepend(new SideLink("Alle Einstellungen", Address, null, section is null && group is null))
            .ToList();
        return group is null
            ? [new SideBlock(null, groups)]
            :
            [
                new SideBlock(group.Name, In(group, open)
                    .Select(e => new SideLink(e.Label, Of(e.Slug), counts.GetValueOrDefault(e.Slug), e == section, e.Slug)).ToList()),
                new SideBlock("Bereiche", groups),
            ];
    }

    /// <summary>The sections every typed word is found in: name first, then group, sentence and further words.</summary>
    public static IReadOnlyList<SettingsEntry> Find(string? text, IReadOnlySet<string> open)
    {
        var words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0)
        {
            return [];
        }
        return All.Where(e => open.Contains(e.Slug))
            .Select(e => (Entry: e, Weight: words.Min(w => Weight(e, w))))
            .Where(x => x.Weight > 0)
            .OrderByDescending(x => x.Weight)
            .Select(x => x.Entry)
            .ToList();
    }

    private static int Weight(SettingsEntry entry, string word)
        => Has(entry.Label, word) ? 3
            : Has(entry.Words, word) ? 2
            : Has(entry.About, word) || Has(Group(entry).Name, word) ? 1
            : 0;

    private static bool Has(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);
}
