using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Abstractions;

namespace NOOSE_Website.Services;

/// <summary>Names and case numbers of the records one viewer may not open, to look for in stored FIBI text.</summary>
/// <remarks>
/// <para>The fallback for a text without a source list (<see cref="NamedRecords"/>). It is a guess in both directions:
/// an abbreviation, a nickname or a skipped one-word name slips through, and a namesake of a hidden person withholds a
/// harmless text.</para>
/// <para>Matched as whole words, case included, a genitive ending allowed after a name of several words. One word is
/// enough only for a faction, a group or a party, where it is a proper name; a person, a document, a file, a case, an
/// operation or a route with a one-word name is found by its case number alone. Words FIBI's own text uses as labels
/// are never looked for.</para>
/// </remarks>
public sealed class HiddenNames
{
    private const int MinLength = 4;

    /// <summary>Labels and placeholders of the dossier and the tools; a record named like one is not searched for.</summary>
    internal static readonly IReadOnlySet<string> LabelWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Abgeschlossen am", "Ablauf", "Abmeldung", "Abschlussvermerk", "Abschlüsse", "Abschnitt", "Abteilung",
        "Administration Division", "Agent", "Agenten", "Akten", "Aktenzeichen", "Aktiv", "Aktive Module", "Aktivität",
        "Aliase", "Anfordernder", "Angefordert", "Angenommen", "Angepinnt", "Ankündigung", "Ankündigungen", "Anlage",
        "Anlass", "Anschreiben", "Antrag", "Antragsteller", "Antwort", "Anwesen", "Anwesenheit", "Arbeitgeber",
        "Archiviert", "Asservat", "Asservat-Eintrag", "Asservatenkammer", "Auffälligkeiten", "Aufgabe", "Aufrufe",
        "Ausbildung", "Ausbildungsmodul", "Ausbildungsmodule", "Ausgang", "Ausgegeben am", "Ausgegeben von",
        "Ausgezahlt am", "Ausstellungszeiten", "Außendarstellung", "Badfrak", "Beantragter Zuschuss",
        "Beantwortet von", "Bearbeitender Agent", "Bearbeiter", "Bedingungen hinterlegt", "Bedrohungs-Score",
        "Beförderungsanträge", "Beginn", "Begründung", "Bemerkungen", "Benachrichtigungen", "Beobachtung", "Bericht",
        "Berichtszeitraum", "Beschreibung", "Besprechung", "Bestand", "Bestätigt am", "Bestätigt von",
        "Beteiligte Behörden", "Beteiligte Personen", "Betrag", "Betrifft", "Betroffene Bereiche", "Betroffener Agent",
        "Bewegungen", "Beweismittel", "Bewerbung", "Bewerbungswesen", "Bewilligter Zuschuss", "Bezeichnung",
        "Beziehungen", "Bezug", "Bezüge", "Bibliotheks-Datei", "Bildanhang", "Budgetperiode", "Bürger-Tickets",
        "Bürgerhinweis", "Codename", "Darkchat", "Datei", "Dateiname", "Dateityp", "Datum", "Dienstgrad",
        "Dienstgrad-Verlauf", "Dienstnummer", "Diverse", "Doks", "Dokument", "Drogenroute", "Durchschnitts-Konfidenz",
        "Eigene Wiedervorlagen", "Eigentümer", "Eignungstests", "Eingegangen", "Eingereicht", "Eingeschränkt",
        "Einordnung", "Einstufung", "Einstufung der Zielakte", "Einstufungsverlauf", "Ende", "Entführung",
        "Entscheidungsvermerk", "Entschieden am", "Entschieden von", "Ergebnis", "Erkenntnisse", "Erkennungsfarbe",
        "Erledigt am", "Erstellt", "Erstellt von", "Fahndung", "Fahrzeuge", "Feedback", "Finanzierungsantrag",
        "Folien", "Fotos", "Fraktion", "Fraktionen und Personengruppen", "Fraktionsakte", "Freigabe an", "Freigegeben",
        "Freigelassen", "Funk", "Fällig", "Führender Agent", "Ganztägig", "Gebucht von", "Geburtsdatum",
        "Gefahrenstufe", "Gegenaufklärung", "Gegenaufklärungs-Regel", "Gekündigt", "Geltungsbereich", "Gemeldet am",
        "Gemeldet von", "Gesamtbetrag", "Geschätzte Mitgliederzahl", "Gesetz", "Gesetzbuch", "Geändert am", "Glossar",
        "Grund", "Größe", "Hochgeladen", "Informantenakte", "Informationsabfluss", "Infos", "Inhalt", "Kasse",
        "Kassenbuchung", "Kategorie", "Klarname", "Kommentare", "Kompromittierungen", "Kontakt", "Konto", "Kurzbrief",
        "Kündigungsgrund", "Lagebericht", "Lagerbestände", "Laufende Tickets", "Lebensstatus", "Legitimation",
        "Leitung", "Limitwoche", "Meldung", "Mindest-Dienstgrad", "Mitglieder", "Name", "Neueste", "Notizen",
        "Observationen", "Offen", "Offene Punkte", "Operation", "Operationen", "Operationsakte", "Opfer", "Orte",
        "Paragraf", "Partei", "Parteiakte", "Partnerbehörde", "Person", "Personalakte", "Personalbestand", "Personen",
        "Personenakte", "Personengruppe", "Personengruppen-Akte", "Positionen", "Priorität", "Protokoll",
        "Präsentation", "Quellen", "Quittierung erforderlich", "Quittierungen", "Referenzpersonen", "Registriert",
        "Rolle", "Route", "Routen", "Ränge", "Schritte", "Schwarzes Brett", "Schwere", "Score", "Score berechnet am",
        "Seite", "Sicherheitsprüfung", "Sichtbarkeit", "Sonstige", "Staatsfraktion", "Stationen", "Status",
        "Stichworte", "Strafmaß", "Stream erlaubt", "Tage", "Tagesordnung", "Tags", "Taskforce", "Taskforce-Akte",
        "Taskforce-intern", "Tatort", "Team-Chat", "Teilscores", "Telefonnummern", "Termin", "Text", "Titel",
        "Tot bis", "Treffen", "Täter", "Unbekannt", "Unbekannte", "Unbekannte Person", "Unbekannte Täter",
        "Unbekannter", "Unbekannter Täter", "Urheber", "Freigabestufe", "VS-Stufe", "Verbindungen", "Verknüpfte Personenakte",
        "Verknüpfungen", "Verlauf", "Vermerke", "Verpflegungsanforderung", "Verschlusssache", "Veröffentlicht",
        "Vorerfahrung", "Vorgang", "Vorgangsakte", "Vorlagen & Kataloge", "Waffen", "Waffenbestände", "Wahrheitsserum",
        "Ware", "Weitere Felder", "Wichtig", "Wiedervorlagen", "Wortlaut", "Zeitpunkt", "Zeuge", "Ziele", "Zielgruppe",
        "Zugehörigkeiten", "Zugeteilte Agenten", "Zur Fahndung", "Zusammenfassung", "Zuständig", "Zuverlässigkeit",
        "Zweck",
    };

    // a match may carry a genitive ending
    private readonly List<(string Text, bool Inflects)> _names;

    private HiddenNames(IEnumerable<(string Text, bool Inflects)> names) => _names = names.Distinct().ToList();

    /// <summary>Loads them, trash included; nothing and no query for a viewer who reads every level.</summary>
    public static async Task<HiddenNames> LoadAsync(AppDbContext db, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        var names = new List<(string Text, bool Inflects)>();
        if (scope.Clearance.SeesAll)
        {
            return new HiddenNames(names);
        }

        async Task Add<T>(IQueryable<T> open, bool oneWord, Expression<Func<T, Label>> label) where T : class, IClassifiableRecord
        {
            var readable = open.Select(x => x.Id);
            foreach (var row in await db.Set<T>().AsNoTracking().IgnoreQueryFilters()
                .Where(x => !readable.Contains(x.Id)).Select(label).ToListAsync(cancellationToken))
            {
                if (Searchable(row.Name, oneWord) is { } name)
                {
                    names.Add((name, name.Any(char.IsWhiteSpace)));
                }
                if (row.CaseNumber is { Length: >= MinLength } number)
                {
                    names.Add((number, false));
                }
            }
        }
        Task Record<T>(bool oneWord, Expression<Func<T, Label>> label) where T : class, IClassifiableRecord
            => Add(db.Set<T>().IgnoreQueryFilters().OnlyVisible(db, scope.Clearance), oneWord, label);

        await Record<Data.Entities.People.Person>(false, x => new Label { Name = x.Name, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Factions.Faction>(true, x => new Label { Name = x.Name, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Groups.PersonGroup>(true, x => new Label { Name = x.Name, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Parties.Party>(true, x => new Label { Name = x.Name, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.DrugRoutes.DrugRoute>(false, x => new Label { Name = x.Designation, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Operations.Operation>(false, x => new Label { Name = x.Title, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Cases.Case>(false, x => new Label { Name = x.Title, CaseNumber = x.CaseNumber });
        await Record<Data.Entities.Common.LibraryFile>(false, x => new Label { Name = x.Title });
        // all three layers
        await Add(db.Documents.IgnoreQueryFilters().OnlyVisible(db, scope), false, x => new Label { Name = x.Title });
        return new HiddenNames(names);
    }

    /// <summary>The name to look for, or null when it is too common a word to mean this record.</summary>
    private static string? Searchable(string? name, bool oneWord)
    {
        var text = name?.Trim() ?? string.Empty;
        return text.Length < MinLength || LabelWords.Contains(text) || (!oneWord && !text.Any(char.IsWhiteSpace)) ? null : text;
    }

    /// <summary>True if the text names one of them.</summary>
    public bool In(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }
        foreach (var (name, inflects) in _names)
        {
            for (var at = text.IndexOf(name, StringComparison.Ordinal); at >= 0; at = text.IndexOf(name, at + 1, StringComparison.Ordinal))
            {
                if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && Ends(text, at + name.Length, inflects))
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>True if a word ends here; an apostrophe ends one too, so "Max Voss' Akte" matches by itself.</summary>
    private static bool Ends(string text, int at, bool inflects)
    {
        bool Boundary(int i) => i >= text.Length || !char.IsLetterOrDigit(text[i]);
        return Boundary(at) || (inflects
            && ((text[at] == 's' && Boundary(at + 1))
                || (text[at] == 'e' && at + 1 < text.Length && text[at + 1] == 's' && Boundary(at + 2))));
    }

    private sealed class Label
    {
        public string? Name { get; init; }
        public string? CaseNumber { get; init; }
    }
}
