using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Infrastructure.Changelog;

/// <summary>The changelog as it ships with the code; the seeder writes it into the database.</summary>
/// <remarks>
/// Written for the person using the site, not for the person who built it. Three rules held here:
/// no technology in a line (no table, no service, no framework), one short sentence per line, and nothing at all for
/// a change nobody outside the repository can notice - renames, tests, documentation and refactors are absent on
/// purpose rather than summarised.
/// <para>
/// A version is authored here, not read from the build counter: BuildNumber.txt is gitignored and grows on every
/// build, so it is unknown while these lines are written and was never recorded for the past at all. The build number
/// is stamped later by the seeder, onto the newest release that has none.
/// </para>
/// <para>
/// Raise <see cref="Revision"/> when an existing line is reworded. The seeder then rewrites rows that nobody has
/// edited and leaves edited ones alone; a new line needs no bump because it is recognised by its missing key.
/// </para>
/// </remarks>
public static class ChangelogContent
{
    /// <summary>Revision of the shipped text. Raise it after rewording an existing line.</summary>
    /// <remarks>
    /// Raised to 2 when six lines moved into release 2.2.00. The move itself is carried by their
    /// <c>LegacyKey</c>, but that pass rewrites only the key and the release - the sort order stays behind,
    /// and a line that kept its number from a release of seventy would sit above every line of a release of
    /// six. Only the revision opens the update branch that writes the order with them.
    /// Raised to 4 when 2.2.07 and 2.2.08 were cut to fit the 300-character title column; longer, they failed
    /// the whole seeding batch on MySQL.
    /// Raised to 5 when 2.2.00 was cut into 2.2.00 to 2.6.00: thirty-seven lines moved into the new releases, each
    /// carrying the key it had under 2.2.00 as <c>LegacyKey</c>, and again only the revision writes their order.
    /// Raised to 8 when the lines of 2 November moved from 2.7.00 into 2.8.00 and three older ones closed the gap;
    /// each carries its former key as <c>LegacyKey</c>.
    /// Raised to 9 when the lines of the older releases were reworded from NOOSE to FIB and release 3.0.00 came.
    /// Raised to 10 when three lines of 3.0.00 closed the gap two merges had left at 3.0.22; each carries its former
    /// key as <c>LegacyKey</c>.
    /// </remarks>
    public const int Revision = 12;

    /// <param name="Key">Stable handle; renaming one orphans the old row and creates a second.</param>
    /// <param name="LegacyKey">The key this line shipped under before it moved into another release.</param>
    public sealed record SeededEntry(
        string Key, ChangelogKind Kind, string Title, string? Area, string? LegacyKey = null);

    public sealed record SeededRelease(
        string Version, DateTime Date, string Title, SeededEntry[] Entries, string? LegacyVersion = null);

    private static SeededEntry Neu(string key, string title, string area, string? legacyKey = null)
        => new(key, ChangelogKind.Neu, title, area, legacyKey);

    private static SeededEntry Besser(string key, string title, string area, string? legacyKey = null)
        => new(key, ChangelogKind.Verbessert, title, area, legacyKey);

    private static SeededEntry Fix(string key, string title, string area, string? legacyKey = null)
        => new(key, ChangelogKind.Behoben, title, area, legacyKey);

    public static readonly IReadOnlyList<SeededRelease> Releases =
    [
        new("0.1.00", new DateTime(2026, 6, 12), "Der Anfang: Akten, Suche und Lagezentrum",
        [
            Neu("0.1.00-personenakten", "Personenakten mit Steckbrief, Fotos und Protokollen.", "Personen"),
            Neu("0.1.01-gruppierungen", "Fraktionen, Parteien und Personengruppen als eigene Akten.", "Akten"),
            Neu("0.1.02-vorgaenge", "Vorgänge und Operationen bündeln zusammengehörige Ermittlungen.", "Ermittlung"),
            Neu("0.1.03-taskforces", "Taskforces mit eigenem Chat.", "Taskforces"),
            Neu("0.1.04-dashboard", "Lagezentrum mit den wichtigsten Zahlen auf einen Blick.", "Lagezentrum"),
            Neu("0.1.05-suche", "Suche über den gesamten Aktenbestand.", "Suche"),
            Neu("0.1.06-aufgaben", "Aufgaben und Schwarzes Brett für den Dienstbetrieb.", "Dienstbetrieb"),
            Neu("0.1.07-kalender", "Kalender für Termine der Behörde.", "Kalender"),
            Neu("0.1.08-druck", "Jede Akte lässt sich als Druckansicht ausgeben.", "Druck"),
            Besser("0.1.09-tabellen", "Alle Listen lassen sich sortieren, Datumsangaben sind einheitlich deutsch.", "Bedienung"),
        ], "0.1"),

        new("0.2.00", new DateTime(2026, 6, 16), "Verschlusssachen, Ausbildung und Partnerbehörden",
        [
            Neu("0.2.00-vs", "Verschlusssachen: Dokumente nur für die Führung, für TRU oder für HRB.", "Dokumente"),
            Neu("0.2.01-ausbildung", "Ausbildungsmodule in der Personalakte.", "Personal"),
            Neu("0.2.02-gesetze", "Gesetzbuch zum Nachschlagen.", "Gesetze"),
            Neu("0.2.03-graph", "Beziehungsgraph zeigt, wer mit wem zu tun hat.", "Analyse"),
            Neu("0.2.04-score", "Bedrohungs-Score schätzt die Gefährdung je Person und Fraktion.", "Analyse"),
            Neu("0.2.05-partner", "Zugänge für LSPD, DoJ und LSMD, mit Freigabe je Akte.", "Partner"),
            Besser("0.2.06-fraktionsraenge", "Fraktionsränge lassen sich umbenennen und in der Reihenfolge ändern.", "Fraktionen"),
        ], "0.2"),

        new("0.3.00", new DateTime(2026, 6, 26), "Bewerbungen, Demo-Modus und ein besserer Chat",
        [
            Neu("0.3.00-bewerbungen", "Bewerbungen werden auf der Seite eingereicht und bearbeitet.", "Bewerbungen"),
            Neu("0.3.01-demo", "Demo-Modus zum Vorführen der Seite ohne echte Daten.", "Betrieb"),
            Neu("0.3.02-dok-stichworte", "Dokumente lassen sich mit Stichworten versehen.", "Dokumente"),
            Besser("0.3.03-chat", "Der Taskforce-Chat wurde überarbeitet.", "Taskforces"),
            Besser("0.3.04-navigation", "Das Menü wurde aufgeräumt und reagiert schneller.", "Bedienung"),
            Fix("0.3.05-doks-loeschen", "Protokolle an einer Person lassen sich jetzt auch löschen.", "Personen"),
        ], "0.3"),

        new("0.4.00", new DateTime(2026, 7, 3), "Bilder, Verknüpfungen und eigene Felder",
        [
            Neu("0.4.00-bilder", "Mehrere Bilder auf einmal hochladen, Vollbild-Ansicht per Klick.", "Bilder"),
            Neu("0.4.01-verknuepfungen", "Verknüpfungen zwischen Akten an einer Stelle gesammelt.", "Akten"),
            Neu("0.4.02-customfelder", "Eigene Felder je Aktentyp, von der Führung festgelegt.", "Konfiguration"),
            Neu("0.4.03-vorlagen", "Vorlagen für Dokumente und Protokolle.", "Vorlagen"),
            Neu("0.4.04-wartung", "Wartungsmodus und eigene Akzentfarben der Behörde.", "Betrieb"),
            Besser("0.4.05-partner-dokumente", "Partnerbehörden können eigene Dokumente anlegen und bearbeiten.", "Partner"),
            Besser("0.4.06-vs-eigene", "TRU und HRB dürfen ihre eigenen Verschlusssachen bearbeiten.", "Dokumente"),
        ], "0.4"),

        new("0.5.00", new DateTime(2026, 7, 16), "Fahndung, Nachweis und Discord",
        [
            Neu("0.5.00-fahndungsbrett", "Fahndungsbrett mit allen ausgeschriebenen Personen.", "Fahndung"),
            Neu("0.5.01-nachweis", "Nachweis: wer hat wann was geändert und eingesehen.", "Nachweis"),
            Neu("0.5.02-discord", "Meldungen gehen automatisch in die passenden Discord-Kanäle.", "Discord"),
            Neu("0.5.03-ankuendigungen", "Ankündigungen mit Textgestaltung, Frist und Lesebestätigung.", "Brett"),
            Neu("0.5.04-anhaenge", "Anhänge lassen sich direkt in der Akte ansehen.", "Anhänge"),
            Besser("0.5.05-mitglieder", "Mitglieder einer Fraktion lassen sich in einem Rutsch pflegen.", "Fraktionen"),
            Besser("0.5.06-suche-relevanz", "Die Suche zeigt Passenderes zuerst.", "Suche"),
        ], "0.5"),

        new("0.6.00", new DateTime(2026, 7, 28), "Besprechungen, Abmeldungen und Kündigungen",
        [
            Neu("0.6.00-besprechungen", "Besprechungen mit Tagesordnung und Protokoll.", "Besprechungen"),
            Neu("0.6.01-abmeldungen", "Abmeldungen zeigen, wer wann nicht erreichbar ist.", "Abmeldungen"),
            Neu("0.6.02-kuendigung", "Kündigungen laufen als eigener, nachvollziehbarer Ablauf.", "Personal"),
            Neu("0.6.03-vermerke", "Vermerke in der Personalakte, mit Vorlagen.", "Personal"),
            Neu("0.6.04-erwaehnungen", "Wer in einem Text erwähnt wird, bekommt eine Benachrichtigung.", "Benachrichtigungen"),
            Besser("0.6.05-bewerbung-status", "Der Status einer Bewerbung lässt sich nachträglich ändern.", "Bewerbungen"),
        ], "0.6"),

        new("0.7.00", new DateTime(2026, 8, 2), "Neues Erscheinungsbild",
        [
            Besser("0.7.00-redesign", "Die Seite hat ein neues Erscheinungsbild bekommen.", "Bedienung"),
            Neu("0.7.01-bilder-text", "Bilder lassen sich direkt in Texte einfügen.", "Texte"),
            Neu("0.7.02-wertelisten", "Auswahllisten wie Status und Kategorien sind selbst pflegbar.", "Konfiguration"),
        ], "0.7"),

        new("0.8.00", new DateTime(2026, 8, 8), "Asservatenkammer, Kasse und FIBI",
        [
            Neu("0.8.00-asservate", "Asservatenkammer für Beweismittel, mit Ein- und Auslagerung.", "Asservate"),
            Neu("0.8.01-kasse", "Kasse der Behörde mit Buchungen und Belegen.", "Kasse"),
            Neu("0.8.02-finanzierung", "Finanzierungsanträge mit Genehmigungsweg.", "Finanzierung"),
            Neu("0.8.03-entfuehrungen", "Entführungen als eigene Akte.", "Ermittlung"),
            Neu("0.8.04-noosei", "FIBI beantwortet Fragen zum Aktenbestand.", "FIBI"),
            Neu("0.8.05-bestenliste", "Bestenliste der Agenten.", "Bestenliste"),
            Neu("0.8.06-feedback", "Feedback-Seite für Rückmeldungen zur Website.", "Feedback"),
            Besser("0.8.07-kasse-offen", "Kasse und Asservatenkammer stehen allen Agenten offen.", "Berechtigungen"),
            Besser("0.8.08-statistik", "Die Statistik wurde um viele Auswertungen erweitert.", "Statistik"),
        ], "0.8"),

        new("0.9.00", new DateTime(2026, 8, 12), "Die neue Suche und @-Erwähnungen",
        [
            Besser("0.9.00-suche-neu", "Die Suche wurde neu gebaut und findet jetzt auch bei Tippfehlern.", "Suche"),
            Neu("0.9.01-mentions", "@-Erwähnungen in allen Textfeldern, mit Sprung zur Akte.", "Texte"),
            Neu("0.9.02-informanten", "Informanten als eigene Akte.", "Ermittlung"),
            Neu("0.9.03-chronik", "Chronik als Tages-Feed statt langer Liste.", "Chronik"),
            Besser("0.9.04-nachweis-filter", "Im Nachweis lassen sich auch Teamleitungen und Partner filtern.", "Nachweis"),
        ], "0.9"),

        new("1.0.00", new DateTime(2026, 8, 25), "Der öffentliche Bereich geht online",
        [
            Neu("1.0.00-startseite", "Öffentliche Startseite mit Karriere-Bereich.", "Öffentlich"),
            Neu("1.0.01-gesucht", "Öffentliche Fahndung: Bürger sehen gesuchte Personen.", "Fahndung"),
            Neu("1.0.02-kopfgeld", "Kopfgeld auf ausgeschriebene Personen.", "Fahndung"),
            Neu("1.0.03-buergerkonto", "Bürgerkonten mit eigenem Bereich.", "Bürger"),
            Neu("1.0.04-hinweise", "Bürger können Hinweise einreichen.", "Hinweise"),
            Neu("1.0.05-tickets", "Tickets: Bürger schreiben der Führung.", "Tickets"),
            Neu("1.0.06-presse", "Presse, Warnungen und Lageberichte für die Öffentlichkeit.", "Öffentlich"),
            Neu("1.0.07-gefahrenlage", "Gefahrenlage-Ampel auf der öffentlichen Seite.", "Öffentlich"),
            Neu("1.0.08-oeff-suche", "Öffentliche Suche über die freigegebenen Inhalte.", "Öffentlich"),
            Neu("1.0.09-organisationen", "Organisationsprofile bekannter Gruppierungen.", "Öffentlich"),
        ], "1.0"),

        new("1.1.00", new DateTime(2026, 9, 2), "Belohnungen, Einspruch und ein gehärteter Außenbereich",
        [
            Neu("1.1.00-belohnung", "Belohnungen für nützliche Hinweise, mit Beleg.", "Hinweise"),
            Neu("1.1.01-einspruch", "Einspruch gegen eine Ausschreibung.", "Fahndung"),
            Neu("1.1.02-galerien", "Fotogalerien für Personengruppen und Parteien.", "Akten"),
            Besser("1.1.03-buerger-nav", "Der Bürgerbereich hat eine eigene Navigation bekommen.", "Bürger"),
            Fix("1.1.04-kpi", "Die Zahlen auf den öffentlichen Seiten stimmen jetzt.", "Öffentlich"),
            Fix("1.1.05-anmeldung", "Die Anmeldeseite lässt sich nicht mehr von außen blockieren.", "Anmeldung"),
            Fix("1.1.06-gesperrt", "Gesperrte Bürger bekommen eine ehrliche Auskunft statt einer leeren Seite.", "Bürger"),
            Fix("1.1.07-module-aus", "Abgeschaltete Bereiche antworten sauber, statt halb zu laden.", "Öffentlich"),
        ], "1.1"),

        new("1.2.00", new DateTime(2026, 9, 4), "Ergreifungsmeldung, FAQ und Eignungstests mit Zeitlimit",
        [
            Neu("1.2.00-organigramm", "Öffentliches Organigramm der Führung.", "Öffentlich"),
            Neu("1.2.01-ergreifung", "Ergreifungsmeldung: Bürger melden, dass sie jemanden gestellt haben.", "Fahndung"),
            Neu("1.2.02-faq", "Häufige Fragen auf einer eigenen Seite.", "Öffentlich"),
            Neu("1.2.03-test-zeit", "Eignungstests mit Bearbeitungszeit.", "Bewerbungen"),
            Neu("1.2.04-ticket-beteiligte", "An einem Ticket beteiligte Agenten und ein interner Nebenstrang.", "Tickets"),
            Neu("1.2.05-buerger-name", "Bürger vergeben ihren Namen einmal selbst.", "Bürger"),
            Besser("1.2.06-nachricht-bearbeiten", "Bürger können ihre Nachricht nachträglich bearbeiten.", "Bürger"),
            Besser("1.2.07-gefahr-manuell", "Die Gefahrenlage lässt sich von Hand setzen.", "Öffentlich"),
        ], "1.2"),

        new("1.3.00", new DateTime(2026, 9, 10), "Feinschliff",
        [
            Besser("1.3.00-kopfzeile", "Die Kopfzeile wurde aufgeräumt.", "Bedienung"),
            Besser("1.3.01-betraege", "Die Übersicht zeigt die Beträge mit an.", "Kasse"),
            Fix("1.3.02-belohnung-gebucht", "Eine Belohnung gilt erst als ausgezahlt, wenn sie gebucht ist.", "Hinweise"),
            Fix("1.3.03-test-antworten", "Antworten auf einen Test werden nicht mehr mit veralteten Angaben gespeichert.", "Bewerbungen"),
        ], "1.3"),

        new("2.0.00", new DateTime(2026, 9, 12), "Handbuch, Glossar und diese Seite hier",
        [
            Neu("2.0.00-neuerungen", "Diese Seite: hier steht ab jetzt, was sich geändert hat.", "Bedienung"),
            Neu("2.0.01-neuerungen-hinweis", "Nach dem Anmelden weist eine Karte auf Neuerungen hin.", "Bedienung"),
            Neu("2.0.02-handbuch", "Handbuch mit Anleitungen zu jeder Seite und jedem Ablauf.", "Handbuch"),
            Neu("2.0.03-glossar", "Glossar: über 140 Fachwörter in je einem Satz erklärt.", "Handbuch"),
            Neu("2.0.04-schaubilder", "Schaubilder zu Fahndung, Bewerbung, Bürgerhinweis und Rechten.", "Handbuch"),
            Neu("2.0.05-handbuch-suche", "Eigenes Suchfeld im Handbuch, das Artikel und Begriffe zugleich findet.", "Handbuch"),
            Neu("2.0.06-handbuch-pflege", "Führung und HRB können Handbuch und Glossar selbst bearbeiten.", "Handbuch"),
            Neu("2.0.07-module-hrb", "Das HRB kann Ausbildungsmodule jetzt selbst abhaken.", "Personal"),
            Neu("2.0.08-hilfe-knopf", "Ein Fragezeichen in der Kopfzeile führt zur Anleitung für diese Seite.", "Handbuch"),
            Neu("2.0.09-erklaerblasen", "Fachwörter in Texten erklären sich selbst, wenn du mit der Maus darüberfährst.", "Handbuch"),
            Neu("2.0.10-erklaerblasen-aus", "Die Worterklärungen lassen sich unter „Menü anpassen“ abschalten.", "Bedienung"),
            Neu("2.0.11-einarbeitung", "Eine Karte im Lagezentrum zeigt neuen Agenten die ersten sechs Schritte.", "Bedienung"),
            Neu("2.0.12-einarbeitung-stand", "Führung und HRB sehen in der Personalakte, wie weit die Einarbeitung ist.", "Personal"),
            Neu("2.0.13-noosei-handbuch", "FIBI beantwortet Fragen zur Bedienung aus dem Handbuch, mit Quellenangabe.", "Handbuch"),
            Neu("2.0.14-suche-handbuch", "Die Suche findet jetzt auch Handbuch-Artikel und Glossarbegriffe.", "Suche"),
        ], "1.4"),

        new("2.1.00", new DateTime(2026, 9, 14), "Geteilte Links sehen nach Behörde aus",
        [
            Neu("2.1.00-link-vorschau", "Ein Link auf eine öffentliche Seite erscheint im Discord als Karte mit "
                + "Titel, Kurztext und Bild.", "Öffentlich"),
            Neu("2.1.01-fahndung-vorschau", "Ein geteilter Fahndungslink zeigt Name, Vorwurf und das Fahndungsfoto.",
                "Fahndung"),
            Besser("2.1.02-dienstnummer", "Die Dienstnummer wird aus den freien römischen Nummern gewählt.", "Personal"),
            Fix("2.1.03-bewerbung-terminauswahl", "Die Termin-Auswahl in Bewerbungsnachrichten wird nicht mehr abgeschnitten.",
                "Bewerbungen"),
            Besser("2.1.04-verknuepfen", "Beim Verknüpfen sieht das Fenster überall gleich aus und schlägt schon "
                + "Verknüpftes nicht mehr vor.", "Bedienung"),
            Fix("2.1.05-tagesordnung-notiz", "Die erste Zeile einer Notiz in der Tagesordnung liegt nicht mehr unter "
                + "der Formatierungsleiste.", "Besprechungen"),
            Neu("2.1.06-editor-struktur", "Der Texteditor hat jetzt Checklisten, Einzüge und Ausrichtung, und über "
                + "den Schrägstrich am Zeilenanfang lassen sich Überschriften und Listen einfügen.", "Bedienung"),
            Neu("2.1.07-editor-komfort", "Lange Texte zeigen Wortzahl und Gliederung und lassen sich im Vollbild "
                + "durchsuchen und ersetzen.", "Bedienung"),
            Neu("2.1.08-editor-entwurf", "Ein nicht gespeicherter Text geht nicht mehr verloren: Beim nächsten "
                + "Öffnen bietet der Editor ihn zur Wiederherstellung an.", "Bedienung"),
            Neu("2.1.09-editor-bilder", "Bilder im Text lassen sich jetzt in der Größe anpassen, ausrichten "
                + "und mit einer Beschriftung versehen – ein Klick auf das Bild öffnet die Einstellungen.", "Bedienung"),
            Neu("2.1.10-noosei-kontingent", "Das FIBI-Wochenkontingent lässt sich für alle Dienstgrade zugleich "
                + "anheben, ohne die Regeln je Dienstgrad anzufassen.", "FIBI"),
            Neu("2.1.11-editor-einfuegen", "Eingefügtes aus Word oder einer Webseite kommt jetzt aufgeräumt an, und "
                + "mit Strg+Shift+V fügt man nur den reinen Text ein.", "Bedienung"),
            Neu("2.1.12-editor-struktur", "Hinweis-, Warnungs- und Info-Kästen, Trennlinien und ein "
                + "Inhaltsverzeichnis lassen sich jetzt direkt im Text setzen.", "Bedienung"),
            Neu("2.1.13-editor-komfort", "Der Editor zeigt, wann der Entwurf zuletzt gesichert wurde, hat Knöpfe "
                + "für Rückgängig und Wiederholen, und Strg+S speichert.", "Bedienung"),
            Neu("2.1.14-editor-auswahl", "Über markiertem Text schwebt jetzt eine kleine Leiste mit den "
                + "wichtigsten Formaten, und eingefügte Bilder werden automatisch verkleinert, damit alles "
                + "schnell bleibt.", "Bedienung"),
            Fix("2.1.15-editor-ersetzen", "„Alle ersetzen\" trifft jetzt auch in Texten mit Bildern oder "
                + "Erwähnungen die richtige Stelle und lässt Erwähnungen unangetastet.", "Bedienung"),
            Fix("2.1.16-editor-inhaltsverzeichnis", "Die Einträge des Inhaltsverzeichnisses springen jetzt "
                + "wirklich zur Überschrift – auch in Texten ohne Bild und in Handbuch-Artikeln.", "Bedienung"),
            Fix("2.1.17-editor-entwurf", "Nach dem Speichern wird ein Entwurf nicht mehr beim nächsten Öffnen "
                + "erneut angeboten – betraf Ankündigungen, Handbuch, Glossar, Beförderungen und Fragen.", "Bedienung"),
            Fix("2.1.18-editor-bilder", "Zwei Bilder in derselben Zeile gehen beim Speichern nicht mehr "
                + "verloren.", "Bedienung"),
            Fix("2.1.19-noosei-kontingent", "Ein individuelles Kontingent lässt sich bestätigen, ohne dass sich "
                + "der Wert dabei jedes Mal vervielfacht.", "FIBI"),
            Fix("2.1.20-editor-codeblock", "In einem Codeblock bleiben Raute, Strich und Schrägstrich stehen, "
                + "statt die Zeile umzuformatieren, und „Text\" löst jetzt auch Zitat und Codeblock auf.", "Bedienung"),
            Fix("2.1.21-editor-gliederung", "Das eingefügte Inhaltsverzeichnis behält seine Ebenen.", "Bedienung"),
            Fix("2.1.22-glossar-ausgeblendet", "Ein ausgeblendeter Glossarbegriff ist für die Redaktion wieder "
                + "sichtbar und lässt sich zurückholen; sein Artikel-Link geht beim Speichern nicht mehr "
                + "verloren.", "Handbuch"),
            Fix("2.1.23-handbuch-tempo", "Das Handbuch lädt für Lesende deutlich weniger im Hintergrund.", "Handbuch"),
            Fix("2.1.24-entfuehrung-auswahl", "Die Auswahl „Kompromittierte Akte\" bietet nur noch echte Akten "
                + "an – Handbuch-Artikel und Glossarbegriffe standen fälschlich mit drin.", "Akten"),
            Fix("2.1.25-erste-schritte", "Der Punkt „Menü angepasst\" in den ersten Schritten verweist jetzt "
                + "auf den Knopf „Navigation anpassen\" oben im Menü, statt ins Leere zu führen.", "Bedienung"),
            Fix("2.1.26-rechtstexte", "Geteilte Links auf Datenschutz und Nutzungsbedingungen zeigen jetzt eine "
                + "Vorschaukarte statt einer nackten Adresse.", "Öffentlich"),
            Fix("2.1.27-glossar-wortmitte", "Eine Worterklärung erscheint nicht mehr mitten in einem längeren "
                + "Wort, wenn ein Teil davon fett oder kursiv gesetzt ist.", "Handbuch"),
            Fix("2.1.28-glossar-link", "Der „mehr dazu\"-Link eines Glossarbegriffs führt nicht mehr auf einen "
                + "Artikel, dessen Kapitel ausgeblendet ist.", "Handbuch"),
            Fix("2.1.29-handbuch-asservate", "Der Artikel zur Asservatenkammer sagt jetzt richtig, dass "
                + "einlagern jeder darf und eine Herausnahme nur die Führung bucht.", "Handbuch"),
            Fix("2.1.30-menue-zurueck", "Eine gerade geänderte Menü-Einstellung springt nicht mehr kurzzeitig "
                + "auf den alten Stand zurück.", "Bedienung"),
            Fix("2.1.31-neuerungen-fassung", "Die Hinweiskarte nennt nur noch eine Fassung, die auf dieser "
                + "Seite auch zu finden ist.", "Bedienung"),
            Besser("2.1.32-fraktion-wechsel", "Beim Hinzufügen zu einer Fraktion lässt sich eine Person "
                + "gleich aus ihrer bisherigen Fraktion entfernen.", "Fraktionen"),
            Fix("2.1.33-word-einfuegen", "Beim Einfügen aus Word geht kein Inhalt mehr verloren - vorher "
                + "verschwanden ganze Absätze und Rasterblöcke.", "Bedienung"),
            Fix("2.1.34-word-listen", "Eine nummerierte Liste aus Word bleibt nummeriert und behält ihre "
                + "Einrückung.", "Bedienung"),
            Fix("2.1.35-inhaltsverzeichnis", "Das eingefügte Inhaltsverzeichnis führt jetzt auch in Presse, "
                + "Warnungen, Lageberichten und Vorlagen zu den Überschriften.", "Bedienung"),
            Fix("2.1.36-trennlinie", "Ein Text, der nur aus einer Trennlinie besteht, geht beim Speichern "
                + "nicht mehr verloren.", "Bedienung"),
            Fix("2.1.37-auswahl-fett", "Der Fett-Knopf über einer gemischt formatierten Auswahl setzt die "
                + "Fettung, statt sie zu entfernen.", "Bedienung"),
            Fix("2.1.38-listen-nummern", "Eingerückte nummerierte Listen zählen in der Leseansicht und im "
                + "Ausdruck richtig durch.", "Bedienung"),
            Fix("2.1.39-druck-schrift", "Gedruckte Akten zeigen ihren Fließtext wieder in Schwarz statt "
                + "beinahe weiß.", "Druck"),
            Fix("2.1.40-editor-schmal", "Suchen und Ersetzen im Texteditor passt auch auf ein schmales "
                + "Fenster.", "Bedienung"),
            Fix("2.1.41-entwurf-abmelden", "Beim Abmelden werden die im Browser zwischengespeicherten "
                + "Entwürfe entfernt.", "Bedienung"),
            Fix("2.1.42-entwurf-wegklicken", "Ein Entwurf wird auch dann gesichert, wenn direkt nach dem "
                + "letzten Wort weggeklickt wird.", "Bedienung"),
            Fix("2.1.43-tagesordnung-notiz", "Beim Wechsel zwischen zwei Tagesordnungspunkten geht eine "
                + "getippte Notiz nicht mehr verloren.", "Besprechungen"),
            Fix("2.1.44-handbuch-ausgeblendet", "Ein ausgeblendetes Kapitel und ein ausgeblendeter Artikel "
                + "bleiben für die Redaktion sichtbar und lassen sich zurückholen.", "Handbuch"),
            Fix("2.1.45-handbuch-suchtreffer", "Ein Glossartreffer aus der Suche öffnet sich auch dann, wenn "
                + "das Handbuch schon offen ist; die Adresse bleibt danach sauber.", "Handbuch"),
            Fix("2.1.46-handbuch-menuepunkt", "Zwei Handbuch-Artikel können nicht mehr denselben Menüpunkt "
                + "beanspruchen — der „?\"-Knopf zeigt sonst auf den falschen.", "Handbuch"),
            Fix("2.1.47-handbuch-adresse", "Die Adresse eines Kapitels wird beim Speichern nicht mehr "
                + "stillschweigend gekürzt.", "Handbuch"),
            Fix("2.1.48-handbuch-redaktion", "Das Handbuch lädt für die Redaktion spürbar schneller.", "Handbuch"),
            Fix("2.1.49-handbuch-start", "Ein selbst angelegter Artikel oder Begriff bringt die Seite nach "
                + "einem Update nicht mehr zum Stillstand.", "Handbuch"),
            Fix("2.1.50-glossar-am-bild", "Eine Worterklärung fällt nicht mehr aus, wenn direkt daneben ein "
                + "Bild steht.", "Handbuch"),
            Fix("2.1.51-glossar-schalter", "Der Schalter „Fachwörter erklären\" wirkt sofort, nicht erst nach "
                + "einem Seitenwechsel.", "Bedienung"),
            Fix("2.1.52-neuerungen-karte", "Die Hinweiskarte verschwindet, sobald die Seite mit den Neuerungen "
                + "geöffnet wurde.", "Bedienung"),
            Fix("2.1.53-nur-lesen-knoepfe", "Wer nur lesen darf, bekommt keine Knöpfe mehr angeboten, die "
                + "beim Klick ohnehin abgelehnt werden.", "Bedienung"),
            Fix("2.1.54-verknuepfen-dublette", "Die Personenakte schlägt beim Verknüpfen keine Akte mehr vor, "
                + "die schon verknüpft ist.", "Akten"),
            Fix("2.1.55-entfuehrung-typen", "Auch beim Anlegen und Bearbeiten einer Entführung lassen sich "
                + "nur echte Akten als kompromittiert vermerken.", "Akten"),
            Fix("2.1.56-noosei-kontingent-parallel", "Zwei gleichzeitig gestellte FIBI-Fragen überziehen das "
                + "Wochenkontingent nicht mehr.", "FIBI"),
            Fix("2.1.57-noosei-handbuch", "FIBI sagt zuverlässig, wenn im Handbuch nichts zu einer Frage "
                + "steht, statt leer zu antworten.", "FIBI"),
            Fix("2.1.58-bilder-aufraeumen", "Ein ersetztes oder gelöschtes Bild belegt keinen Speicherplatz "
                + "mehr.", "Bedienung"),
            Fix("2.1.59-doppelte-eingabe", "Legen zwei Redakteure gleichzeitig dieselbe Fassung oder Adresse "
                + "an, erscheint eine verständliche Meldung statt einer technischen.", "Bedienung"),
            Fix("2.1.60-einfuegen-ersetzt", "Eingefügter Text landet an der Schreibmarke, statt den bereits "
                + "geschriebenen Text zu ersetzen.", "Bedienung"),
            Besser("2.1.61-werkzeugleiste", "Die Knöpfe des Texteditors und der Hinweis im leeren Feld sind "
                + "wieder gut lesbar.", "Bedienung"),
            Neu("2.1.62-dienstvorschrift", "Das Handbuch hat zwei neue Kapitel: die Dienstverordnung in "
                + "Kurzform und die Listen zu Ausrüstung, Funk, Fahrzeugen und Einrichtungen.", "Handbuch"),
            Besser("2.1.63-freigaben-erklaert", "Das Handbuch erklärt jetzt, wie die Sicherheitsfreigaben der "
                + "Dienstverordnung und die Verschlusssachen-Stufen der Seite zusammenhängen.", "Handbuch"),
            Fix("2.1.64-kennzeichen-rang", "TRU und HRB lassen sich nur noch ab dem Dienstgrad Special Agent "
                + "vergeben, wie es die Dienstverordnung vorsieht. Wird jemand darunter herabgestuft, "
                + "verliert er die Zugehörigkeit automatisch.", "Personal"),
        ], "1.5"),

        new("2.2.00", new DateTime(2026, 9, 22), "Archiv, Funkplan und kurze Wege",
        [
            Neu("2.2.00-archiv", "Personen, Fraktionen, Gruppen, Parteien, Vorgänge, Operationen und "
                + "Taskforces lassen sich archivieren: sie verschwinden aus Listen und Suche, bleiben aber "
                + "lesbar und sind mit einem Klick wieder da.", "Akten", "2.1.65-archiv"),
            Neu("2.2.01-score-verlauf", "Neben der Gefährdung steht jetzt eine kleine Verlaufskurve – in den "
                + "Listen der Personen und Fraktionen, im Lagezentrum und bei den beobachteten Akten. Du "
                + "siehst damit auf einen Blick, ob ein Wert steigt, fällt oder sich nicht bewegt.",
                "Akten", "2.1.66-score-verlauf"),
            Neu("2.2.02-funkplan", "Es gibt einen Funkplan: wer auf welchem Kanal funkt – eigene Kanäle, "
                + "Partnerbehörden und die Frequenzen der Fraktionen an einer Stelle. Tippst du eine "
                + "aufgeschnappte Frequenz in die Suche, bekommst du heraus, zu wem sie gehört; Komma und "
                + "Punkt sind dabei gleichwertig.", "Ermittlung", "2.1.67-funkplan"),
            Neu("2.2.03-abwesenheit", "Wer abgemeldet ist, steht jetzt mit dem Hinweis „abgemeldet bis …“ in "
                + "den Auswahllisten für Aufgaben, Termine und Wiedervorlagen – und zwar für den Tag, den du "
                + "im Formular eingetragen hast. Wählen kannst du ihn trotzdem; du weißt es nur vorher.",
                "Dienstbetrieb", "2.1.68-abwesenheit"),
            Neu("2.2.04-kurzbefehle", "Es gibt Tastenkürzel: „?“ zeigt sie alle, „g“ und ein "
                + "Buchstabe springen in einen Bereich, „n“ legt auf einer Liste einen neuen Eintrag an "
                + "und „e“ öffnet die Akte zum Bearbeiten. Solange du in ein Feld schreibst, passiert "
                + "nichts davon.", "Bedienung", "2.1.69-kurzbefehle"),
            Neu("2.2.05-schnellerfassung", "Der Plus-Knopf oben in der Kopfzeile kann mehr als neue Akten "
                + "anlegen: Du hängst darüber auch einen Vermerk an eine gesuchte Akte oder hältst eine "
                + "Dienst-Aktivität fest – und bleibst dabei auf der Seite, auf der du gerade arbeitest.",
                "Bedienung", "2.1.70-schnellerfassung"),
            Neu("2.2.06-textbausteine", "Du kannst dir eigene Textbausteine anlegen: Sätze, die du immer "
                + "wieder schreibst, holst du mit einem Schrägstrich in jedes Textfeld. Platzhalter wie "
                + "Name, Aktenzeichen und Datum füllen sich dabei von selbst.", "Bedienung"),
        ]),

        new("2.3.00", new DateTime(2026, 9, 24), "Ansichten, Entwürfe und Posteingang",
        [
            Neu("2.3.00-ansichten", "Auf den Listen der Personen, Fraktionen, Vorgänge und Operationen und "
                + "auf dem Aufgaben-Board merkst du dir eine gefilterte Auswahl unter einem Namen – sie steht "
                + "dann unter den Favoriten und im Schnellzugriff. Das Aufgaben-Board behält seine Filter "
                + "jetzt auch, wenn du die Seite neu lädst.", "Bedienung", "2.2.07-ansichten"),
            Neu("2.3.01-entwuerfe", "Was du in ein Dok, eine Observation, einen Vermerk, den Taskforce-Chat oder "
                + "die Beschreibung einer Akte tippst, hebt dein Browser jetzt mit auf. Reißt die Verbindung ab "
                + "oder schließt du einen Dialog aus Versehen, bietet dir das Feld den Text beim nächsten Öffnen "
                + "wieder an.", "Bedienung", "2.2.08-entwuerfe"),
            Neu("2.3.02-neu-seit-besuch", "Öffnest du eine Akte wieder, steht oben, was andere seit deinem "
                + "letzten Besuch eingetragen haben – etwa „Einstufung geändert, 1 Dok und 3 Kommentare“. Im "
                + "Zeitstrahl trägt jeder dieser Einträge ein „Neu“, und ein Klick filtert auf genau sie. Was "
                + "du selbst eingetragen hast, zählt nicht mit.", "Akten", "2.2.09-neu-seit-besuch"),
            Besser("2.3.03-neuerungen-fenster", "Nach einem Update zeigt dir die Seite beim ersten Aufruf in einem "
                + "kleinen Fenster, was sich geändert hat – mit einem Knopf zu allen Neuerungen. Bisher stand dort "
                + "nur eine Karte mit der Anzahl, und die hat manche Neuerung übersehen.",
                "Bedienung", "2.2.10-neuerungen-fenster"),
            Neu("2.3.04-mehrfachauswahl", "In der Suche wählst du über „Auswählen“ mehrere Akten auf einmal aus – "
                + "auch über mehrere Suchbegriffe hinweg – und verknüpfst sie in einem Schritt mit einem Vorgang, "
                + "gibst ihnen ein Stichwort oder beobachtest sie alle.", "Bedienung", "2.2.11-mehrfachauswahl"),
            Neu("2.3.05-posteingang", "Unten in der Glocke führt „Alle Benachrichtigungen“ auf eine eigene Seite: "
                + "dort findest du auch ältere Meldungen als die zwanzig neuesten, filterst nach Art und Zeitraum und "
                + "holst eine versehentlich angeklickte Meldung mit „Als ungelesen markieren“ zurück.", "Bedienung",
                "2.2.12-posteingang"),
            Neu("2.3.06-routen", "Eine Drogenroute gehört jetzt immer nur einer Fraktion. Trägst du eine Route ein, "
                + "die schon eine andere Fraktion hält, fragt die Seite nach – bestätigst du, geht sie beim Speichern "
                + "über, und beide Akten vermerken den Wechsel.", "Akten", "2.2.13-routen"),
        ]),

        new("2.4.00", new DateTime(2026, 10, 6), "Gesetzbücher und mehr Zugang für Partnerbehörden",
        [
            Besser("2.4.00-asservat-herausnahme", "Etwas aus der Asservatenkammer herausnehmen und die Buchung "
                + "dazu anlegen darfst du jetzt schon ab dem Dienstgrad Senior Special Agent, nicht erst als "
                + "Führung.", "Asservate", "2.2.14-asservat-herausnahme"),
            Neu("2.4.01-gesetzbuecher", "Unter Gesetze siehst du zuerst die Gesetzbücher. Ein Klick öffnet das "
                + "Buch mit allen Paragrafen nach Abschnitten, und jeden Paragrafen klappst du direkt dort auf.",
                "Gesetze", "2.2.15-gesetzbuecher"),
            Besser("2.4.02-gesetzestext-formatiert", "Gesetzestexte lassen sich jetzt formatieren – mit Absätzen, "
                + "Aufzählungen, Fett und Kursiv –, und bestehende Texte behalten ihre Zeilen.",
                "Gesetze", "2.2.16-gesetzestext-formatiert"),
            Fix("2.4.03-zeilenumbrueche", "Zeilenumbrüche in Texten bleiben nach dem Speichern sichtbar, statt "
                + "zu einer Zeile zusammenzulaufen.", "Bedienung", "2.2.17-zeilenumbrueche"),
            Fix("2.4.04-noosei-lange-antworten", "FIBI schreibt lange Antworten auf umfangreiche Fragen jetzt zu "
                + "Ende, statt sie nach wenigen Sätzen abzubrechen.", "FIBI", "2.2.18-noosei-lange-antworten"),
            Neu("2.4.05-parlament", "Das Parlament bekommt einen eigenen Partnerzugang: Gesetzbücher, Badfraks mit "
                + "ihren Mitgliedern, Personengruppen und Parteien – Doks und Befragungen sieht es nie.",
                "Partner", "2.2.19-parlament"),
            Neu("2.4.06-behoerdenzugang", "Unter Einstellungen → Partnerbehörden stellst du je Behörde ein, welche "
                + "Akten sie automatisch sieht – auch künftige – und welche Inhalte ihr nie gezeigt werden.",
                "Partner", "2.2.20-behoerdenzugang"),
            Neu("2.4.07-badfrak", "Fraktionen lassen sich als Badfrak kennzeichnen, und die Fraktionsliste filtert "
                + "auf Wunsch nur Badfraks.", "Fraktionen", "2.2.21-badfrak"),
            Fix("2.4.08-partner-doks", "Partner sehen Doks im Doks-Bereich einer Fraktion nur noch, wenn genau "
                + "dieser Dok für sie freigegeben ist.", "Partner", "2.2.22-partner-doks"),
            Fix("2.4.09-partner-erwaehnung", "Partner bekommen eine Erwähnung nur noch gemeldet, wenn sie die Akte "
                + "sehen dürfen – und nie aus einem Dok.", "Partner", "2.2.23-partner-erwaehnung"),
            Neu("2.4.10-partner-funktionen", "Partnerbehörden können je nach Freischaltung den Beziehungsgraph, den "
                + "Funkplan und die Lageberichte öffnen – jeweils nur mit dem, was für sie freigegeben ist.",
                "Partner", "2.2.24-partner-funktionen"),
            Neu("2.4.11-partner-anfragen", "Partnerbehörden fragen unter „Freigaben anfragen“ nach weiteren Akten; die "
                + "Führung beantwortet die Anfrage im Eingang, indem sie die passende Akte freigibt.",
                "Partner", "2.2.25-partner-anfragen"),
            Neu("2.4.12-noosei-rechtsauskunft", "Partnerbehörden können FIBI Fragen zu den Gesetzbüchern stellen; "
                + "die Antwort zitiert die Paragrafen, Akten sieht diese Rechtsauskunft nie.",
                "FIBI", "2.2.26-noosei-rechtsauskunft"),
        ]),

        new("2.5.00", new DateTime(2026, 10, 13), "Meine Schicht und Benachrichtigungen nach Wunsch",
        [
            Neu("2.5.00-benachrichtigungen-steuern", "In deinem Profil legst du fest, welche Benachrichtigungen die "
                + "Glocke klingeln lassen. Was du ausschaltest, landet still im Posteingang, und auf Wunsch bleibt die "
                + "Glocke während deiner Abmeldung ruhig. Erwähnungen kommen immer an.",
                "Bedienung", "2.2.27-benachrichtigungen-steuern"),
            Neu("2.5.01-discord-pings", "Ob Discord dich bei Erwähnungen, Aufgaben und Wiedervorlagen sofort anpingt, "
                + "gar nicht oder gesammelt in einem Tagesüberblick um 18 Uhr, legst du jetzt selbst im Profil fest.",
                "Discord", "2.2.28-discord-pings"),
            Neu("2.5.02-meine-schicht", "Neu unter Mein Dienst: Meine Schicht zeigt auf einer Seite deine offenen "
                + "Aufgaben, Wiedervorlagen, ungelesenen Erwähnungen, offene Quittierungen, neue Taskforce-Nachrichten und "
                + "was seit deinem letzten Besuch passiert ist. Auf Wunsch ist sie deine Startseite.",
                "Bedienung", "2.2.29-meine-schicht"),
            Neu("2.5.03-taskforce-ungelesen", "Die Taskforce-Liste zeigt, wie viele Chat-Nachrichten du noch nicht "
                + "gelesen hast, und im Chat markiert eine Linie, was seit deinem letzten Besuch neu ist.",
                "Taskforces", "2.2.30-taskforce-ungelesen"),
            Neu("2.5.04-quittierung-erinnern", "Eine Ankündigung mit Lesebestätigung bekommt eine Frist: Wer danach noch "
                + "nicht quittiert hat, wird einmal erinnert, und die Führung sieht am Brett, wer noch fehlt.",
                "Brett", "2.2.31-quittierung-erinnern"),
            Neu("2.5.05-suche-ueberwachen", "Eine gespeicherte Suche lässt sich überwachen: Sie läuft dann etwa stündlich "
                + "für dich und meldet über die Glocke, was neu dazugekommen ist. Öffnest du sie, sind die neuen Treffer "
                + "markiert.", "Suche", "2.2.32-suche-ueberwachen"),
        ]),

        new("2.6.00", new DateTime(2026, 10, 14), "Ehrungen, Inaktivitäts-Radar und Meldungen für die Führung",
        [
            Neu("2.6.00-gegenaufklaerung-meldet", "Die Regeln der Gegenaufklärung melden neue Auffälligkeiten jetzt "
                + "von selbst in der Glocke der Führung, ohne einen Namen zu nennen. Unter Auffälligkeiten ist markiert, "
                + "was seit deinem letzten Blick neu ist, und für jede Regel lässt sich die Meldung abschalten.",
                "Gegenaufklärung", "2.2.33-gegenaufklaerung-meldet"),
            Neu("2.6.01-noosei-auffaelligkeiten-melden", "Auch neue Auffälligkeiten bei der FIBI-Nutzung melden sich "
                + "von selbst in der Glocke der Führung und sind in den Kontingenten als neu markiert.",
                "FIBI", "2.2.34-noosei-auffaelligkeiten-melden"),
            Fix("2.6.02-suche-regel-link", "Ein Suchtreffer auf eine Gegenaufklärungs-Regel öffnet jetzt die Regeln "
                + "statt der Chronik.", "Suche", "2.2.35-suche-regel-link"),
            Fix("2.6.03-chronik-neu-markierung", "Die Linie „Seit deinem letzten Besuch“ in der Chronik verschwindet "
                + "beim Neuladen der Seite nicht mehr, bevor du sie gesehen hast.",
                "Chronik", "2.2.36-chronik-neu-markierung"),
            Fix("2.6.04-lagebild-farbe", "Das Lagebild der Gegenaufklärung warnt jetzt auch, wenn nur Auffälligkeiten "
                + "der Stufe „Hoch“ vorliegen.", "Gegenaufklärung", "2.2.37-lagebild-farbe"),
            Neu("2.6.05-ehrenzeichen", "Die Führung kann Ehrenzeichen verleihen. Die Ehrung wird am Schwarzen Brett und "
                + "auf Discord bekanntgegeben, und der Geehrte bekommt eine Meldung in der Glocke.",
                "Personal", "2.2.38-ehrenzeichen"),
            Neu("2.6.06-urkunden", "Zu jeder Ehrung, Ernennung und Beförderung lässt sich eine Urkunde im Querformat "
                + "drucken, wahlweise mit Codename oder Klarname.", "Personal", "2.2.39-urkunden"),
            Neu("2.6.07-ehrenzeichen-plaketten", "Verliehene Ehrenzeichen erscheinen als Plaketten im Profil, im "
                + "Organigramm, in der Bestenliste, im Lagezentrum und auf Wunsch am öffentlichen Führungsprofil.",
                "Personal", "2.2.40-ehrenzeichen-plaketten"),
            Fix("2.6.08-personalakte-druck", "Die Druckansicht der Personalakte zeigt den Kündigungsgrund nur noch der "
                + "Führung, so wie die Akte selbst.", "Personal", "2.2.41-personalakte-druck"),
            Neu("2.6.09-inaktivitaets-radar", "Unter Personal zeigt der neue Reiter „Inaktiv“ der Führung, wer seit "
                + "Wochen kein Lebenszeichen auf der Seite gegeben hat – abgemeldete Tage zählen nicht mit. Von dort aus "
                + "lässt sich nachfassen, ein Vermerk schreiben oder eine Kündigung prüfen.",
                "Personal", "2.2.42-inaktivitaets-radar"),
            Neu("2.6.10-gefahrenlage-discord", "Ein eigener Discord-Kanal zeigt jetzt laufend alle Fraktionen mit einem "
                + "Bedrohungs-Score über 90, die höchste zuerst. Die Nachricht wird aktualisiert statt neu gepostet; "
                + "Verschlusssachen stehen nie darauf.", "Discord", "2.2.43-gefahrenlage-discord"),
        ]),

        new("2.7.00", new DateTime(2026, 10, 15), "Interne Tests und Google-Import",
        [
            Neu("2.7.00-interne-tests", "HRB und Führung können Agenten jetzt Tests zuweisen, einzeln oder als Gruppe "
                + "und auf Wunsch mit Frist. Du legst sie unter „Interne Tests“ ab und siehst nach der Korrektur deine "
                + "Punkte; das Ergebnis steht in der Personalakte, und ein verknüpftes Ausbildungsmodul wird beim "
                + "Bestehen abgehakt.", "Personal"),
            Neu("2.7.01-google-docs-import", "Google-Docs lassen sich in die Dokumenten-Bibliothek holen, per "
                + "Freigabe-Link oder als hochgeladene Datei: als Original, das aussieht wie in Google und sich "
                + "aktualisieren lässt, oder als bearbeitbare Kopie.", "Dokumente"),
            Neu("2.7.02-praesentationen", "Neu unter Dienststelle: Präsentationen. Du legst Folien aus Vorlagen an "
                + "und führst sie live vor; wer zuschauen darf, sieht oben auf der Seite einen Hinweis. Sichtbar sind "
                + "sie für alle, für eine Gruppe wie TRU, HRB oder eine Taskforce, oder nur für Eingeladene.",
                "Präsentationen"),
            Neu("2.7.03-google-slides-import", "Präsentationen aus Google Slides lassen sich importieren, per "
                + "Freigabe-Link oder als PDF-Datei. Jede Seite wird eine Folie, sieht aus wie in Google und bleibt "
                + "auch im Vollbild am Beamer scharf; eine geänderte Fassung holst du mit „Aktualisieren“, deine "
                + "Notizen bleiben.", "Präsentationen"),
            Neu("2.7.04-google-anmeldung", "Google-Docs und -Präsentationen, die nicht freigegeben sind, holst du "
                + "jetzt über die Google-Anmeldung: Du wählst die Datei im Google-Fenster, und das FIB liest nur diese "
                + "eine. Einen Zugang merkt sich die Seite nicht.", "Dokumente"),
            Neu("2.7.05-praesentationen-verknuepfen", "Präsentationen lassen sich mit anderen Akten verknüpfen, etwa "
                + "mit einem Vorgang, einer Person oder einer Besprechung: auf der Präsentation selbst oder dort beim "
                + "Verknüpfen. Die Suche und Strg+K finden Präsentationen jetzt auch.", "Präsentationen"),
            Neu("2.7.06-vorfuehrung-einladen", "Zu einer Vorführung lädst du jetzt Agenten ein, die die Präsentation "
                + "sonst nicht sehen: Sie bekommen einen Hinweis und schauen live zu, aber nur diese eine Vorführung "
                + "und ohne Zugriff auf die Präsentation selbst.", "Präsentationen"),
            Fix("2.7.07-vorfuehrung-schwarz", "Google-Folien erscheinen bei Zuschauern jetzt auch, wenn die Seite die "
                + "Bühne beim Start noch nicht als sichtbar erkannt hat; vorher blieb sie dann schwarz, bis man selbst "
                + "blätterte.", "Präsentationen"),
            Fix("2.7.08-eingeschraenkte-aufgabe-verknuepft", "Eine eingeschränkte Aufgabe, die mit einer anderen Akte "
                + "verknüpft ist, steht dort nur noch für die, die sie auch sehen dürfen.", "Dienstbetrieb"),
            Neu("2.7.09-noosei-praesentationen", "FIBI öffnet jetzt auch Präsentationen und liest ihre Folien, "
                + "soweit du sie selbst sehen darfst. Die Sprechernotizen bekommt nur, wer die Präsentation angelegt "
                + "hat, und die Führung.", "FIBI"),
            Neu("2.7.10-noosei-buergerantworten", "FIBI entwirft jetzt auch die Nachricht an einen Hinweisgeber "
                + "und die Begründung, wenn über einen Einspruch entschieden wird. Beim Einspruch schreibst du erst "
                + "deine Stichpunkte ins Feld. Der Entwurf landet im Textfeld, abschicken tust du selbst.", "FIBI"),
            Neu("2.7.11-besprechung-massnahmen", "Aus einem Tagesordnungspunkt wird mit „Maßnahme“ eine Aufgabe oder "
                + "Wiedervorlage mit Zuständigem und Frist. Der Punkt zeigt danach, ob sie offen, überfällig oder "
                + "erledigt ist, auch in der nächsten Besprechung.", "Dienstbetrieb"),
            Neu("2.7.12-termin-ping-eingeladene", "Ein neuer Termin pingt auf Discord nur noch die eingeladenen "
                + "Teilnehmer, nicht mehr die ganze Behörde; wer später dazukommt, wird ebenfalls gepingt. Im Profil "
                + "stellst du den Ping wie bei Aufgaben auf sofort, gesammelt oder nie.", "Discord"),
            Besser("2.7.13-kasse-auszahlen", "Auszahlungen aus der Kasse bucht jetzt schon ein Senior Special Agent, "
                + "immer auf den eigenen Namen. Einzahlen darf weiter jeder, den Stand setzt weiter die Führung.",
                "Kasse"),
            Besser("2.7.14-dienstnummern-40", "Für die Dienstnummer stehen jetzt 40 römische Nummern zur Wahl, von I "
                + "bis XL.", "Personal"),
            Neu("2.7.15-oeffentliche-mitarbeiterliste", "Die öffentliche Seite „Mitarbeiter“ zeigt jetzt die aktiven "
                + "Agenten mit Klarnamen: oben die Führung mit Dienstgrad und Telefonnummer, darunter alle anderen "
                + "nur mit Namen. Die Telefonnummern trägt die Führung in den Einstellungen ein.", "Öffentlich"),
            Besser("2.7.16-mitarbeiter-organigramm", "Auf der Seite „Mitarbeiter“ steht die Führung jetzt als "
                + "Organigramm nach Dienstgrad, auf Wunsch mit Foto. Das Foto lädt die Führung in den Einstellungen "
                + "unter Mitarbeiterliste hoch.", "Öffentlich"),
            Neu("2.7.17-mitarbeiterliste-ausblenden", "Auf der öffentlichen Seite „Mitarbeiter“ stehst du nur, wenn du "
                + "dich im eigenen Profil einschaltest; anfangs ist niemand dort. Wer ausgeschaltet bleibt, fehlt "
                + "einfach, die Seite verrät nicht, dass jemand fehlt.", "Öffentlich"),
            Fix("2.7.18-nicht-gefunden-navigation", "Wer als Bürger oder Besucher auf einer Seite landet, die es nicht "
                + "gibt, oder auf der Fehlerseite, sieht dort jetzt nur noch die öffentliche Navigation und nicht mehr "
                + "das interne Menü.", "Öffentlich"),
            Fix("2.7.19-nicht-gefunden-reiter", "Auf der Seite für Adressen, die es nicht gibt, fehlten manchmal alle "
                + "Reiter außer „Start“. Jetzt steht dort dieselbe Leiste wie auf der Startseite.", "Öffentlich"),
            Neu("2.7.20-dubletten-radar", "Beim Anlegen einer Person warnt die Seite jetzt auch, wenn es einen ähnlich "
                + "klingenden oder vertippten Namen schon gibt, und die Ermittlungshinweise zeigen mögliche doppelte "
                + "Personenakten, die die Führung direkt zusammenführt.", "Personen", "2.7.22-dubletten-radar"),
            Neu("2.7.21-dienstuebergabe", "Scheidet ein Agent aus, übergibt die Führung mit „Arbeit übergeben“ in "
                + "seiner Personalakte alles, was noch offen an ihm hängt, in einem Schritt an Nachfolger; nach einer "
                + "Kündigung öffnet sich das von selbst.", "Personal", "2.7.23-dienstuebergabe"),
            Neu("2.7.22-dienstaufsicht", "Der neue Reiter „Dienstaufsicht“ in der Personalakte zeigt der Führung auf "
                + "einem Blatt, was vor einem Beförderungs-, Ermahnungs- oder Kündigungsgespräch zählt, über 30, 90 "
                + "oder 365 Tage und im Vergleich zu den übrigen Agenten.", "Personal", "2.7.24-dienstaufsicht"),
        ]),

        new("2.8.00", new DateTime(2026, 11, 2), "FIBI schlägt vor, Steckbrief-Karten und Akten-Export",
        [
            Besser("2.8.00-fahndung-steckbrief-karte", "Neue öffentliche Fahndungen erscheinen auf Discord jetzt als "
                + "Steckbrief-Karte mit Foto, Kopfgeld und Warnhinweisen; auch ein erhöhtes Kopfgeld kommt als Karte.",
                "Öffentlich", "2.7.20-fahndung-steckbrief-karte"),
            Neu("2.8.01-noosei-vorschlaege", "Bittest du FIBI um eine Wiedervorlage, ein Stichwort, eine Aufgabe, "
                + "eine Verknüpfung oder das Beobachten einer Akte, erscheint unter der Antwort eine Karte. Erst dein "
                + "Klick auf „Ausführen“ schreibt, mit deinen Rechten; „Verwerfen“ schließt sie.",
                "FIBI", "2.7.21-noosei-vorschlaege"),
            Neu("2.8.02-akten-export", "Die Listen der Personen, Gruppierungen, Vorgänge und Operationen lädst du mit "
                + "„CSV“ genau so herunter, wie du sie gefiltert und sortiert siehst, und die Führung lädt jede dieser "
                + "Akten als Dossier herunter; jeder Export steht im Zugriffsprotokoll.", "Akten", "2.7.25-akten-export"),
        ]),

        new("3.0.00", new DateTime(2026, 11, 3), "Aus NOOSE wird das FIB",
        [
            Neu("3.0.00-fib-umbenennung", "Aus der NOOSE wird das FIB: neuer Name, neues Wappen und die neue Adresse "
                + "fibhq.com. Aktenzeichen beginnen jetzt mit FIB; ein altes Aktenzeichen mit NOOSE- führt auf den "
                + "öffentlichen Seiten weiter zur richtigen Akte.", "Behörde"),
            Neu("3.0.01-dienstgrade", "Acht Dienstgrade statt sechs: Trainee, Special Agent, Senior Special Agent, "
                + "Special Agent in Charge, Section Chief, Assistant Director, Deputy Director und Director. Aus Junior "
                + "Agent wurde der Trainee, aus Supervisory Special Agent der Special Agent in Charge.", "Personal"),
            Neu("3.0.02-abteilungen", "Jeder Agent gehört jetzt genau einer Abteilung an: CID, CTD oder HRT. Das Board "
                + "of Directors ergibt sich aus dem Dienstgrad, die Administration Division löst das HRB ab. Ist eine "
                + "Abteilung voll, fragt die Seite vor jeder weiteren Einteilung nach.", "Personal"),
            Neu("3.0.03-organigramm", "Das Organigramm zeigt das Board mit seinen Plätzen und darunter CID, CTD und "
                + "HRT mit „besetzt / Limit“. Im HRT stehen die Titel Operator, Senior Operator, Leading Operator und "
                + "Commanding Operator – nur intern, nach außen gilt der normale Dienstgrad.", "Organigramm"),
            Neu("3.0.04-section-chief", "Ein Section Chief entscheidet in seiner eigenen Abteilung über Beförderungen "
                + "und vergibt dort Dienstgrade bis zum Special Agent in Charge. Darüber entscheidet das Board. Die "
                + "Liste der Anträge zeigt jedem nur, was er entscheiden darf.", "Personal"),
            Neu("3.0.05-urkunden-abteilung", "Urkunden tragen die Unterschrift der Abteilung des Agenten. Unter "
                + "Einstellungen lässt sich je Abteilung ein eigener Unterzeichner eintragen, sonst unterschreibt wie "
                + "bisher der der Behörde.", "Personal"),
            Neu("3.0.06-schusswaffengebrauch", "Neuer Knopf in der Kopfzeile neben der Schnellerfassung: "
                + "Schusswaffengebrauch melden. Wer in der CID oder CTD unterhalb des Special Agent in Charge dient, "
                + "trägt ihn mit einer kurzen Begründung ein; die Führung sieht alle Meldungen in der neuen Übersicht "
                + "Schusswaffengebrauch.", "Schusswaffengebrauch"),
            Neu("3.0.07-defcon", "Die Gefahrenlage heißt jetzt DEFCON und hat fünf statt vier Stufen: von DEFCON 5 "
                + "(Niedrig) bis DEFCON 1 (Kritisch).", "Öffentlich"),
            Besser("3.0.08-farben-logo", "Neue Farben und neues Logo: Anthrazit und Bronze statt Blau und Cyan, dazu "
                + "das Wappen des FIB.", "Bedienung"),
            Besser("3.0.09-fibi", "Die KI der Behörde heißt jetzt FIBI statt NOOSEI.", "FIBI"),
            Besser("3.0.10-handbuch", "Das Handbuch folgt dem neuen Konzept: Dienstgrade, Abteilungen, Dienstregeln, "
                + "Bewaffnung, Gehalt, Kleidung, Fahrzeuge je Dienstgrad und DEFCON sowie die Sicherheitsfreigaben "
                + "sind neu geschrieben.", "Handbuch"),
            Neu("3.0.11-wiedervorlagen-planung", "Neu unter Mein Dienst: Meine Wiedervorlagen ordnet deine "
                + "Wiedervorlagen nach überfällig, heute, diese Woche und später; verschieben und erledigen geht per "
                + "Klick. Die Führung sieht im Wiedervorlagen-Rückstand, was liegen bleibt, hängt es um und erfährt, was "
                + "sieben Tage überfällig ist.", "Bedienung"),
            Neu("3.0.12-fahndungsposter-qr", "Das Fahndungsposter trägt jetzt einen QR-Code und eine kurze Adresse zum "
                + "Abtippen; beide führen direkt zum Steckbrief, wo man gleich einen Hinweis geben kann. Ein altes Poster "
                + "mit NOOSE- im Aktenzeichen führt weiter zur richtigen Ausschreibung.", "Öffentlich"),
            Neu("3.0.13-fahndungsfoto-hochladen", "Das Foto einer Fahndung lässt sich jetzt direkt im Dialog hochladen. "
                + "Es landet wie jedes andere in der Foto-Galerie der Akte und ist gleich ausgewählt.", "Öffentlich"),
            Neu("3.0.14-begruendungspflicht", "Wer eine Einstufung herabsetzt, eine Verschlusssache lockert, eine Akte "
                + "löscht oder eine Fahndung aufhebt, gibt jetzt einen Grund an; er steht danach im Zeitstrahl der Akte "
                + "und im Änderungsprotokoll.", "Akten"),
            Besser("3.0.15-organigramm-archiv", "Archivierte Taskforces erscheinen nicht mehr im Organigramm.",
                "Organigramm"),
            Besser("3.0.16-dienstnummer-frei", "Die Dienstnummer eines gekündigten Agenten ist sofort wieder frei. "
                + "Wird die Kündigung zurückgenommen und hat inzwischen jemand anderes die Nummer, wählt er eine neue.",
                "Personal"),
            Neu("3.0.17-anordnungen", "Durchsuchungs-, Beschlagnahme- und Festnahmeanordnungen beantragst du jetzt unter "
                + "„Anordnungen“ oder an der Personenakte. Hat die Führung unterzeichnet, druckst du das Papier mit "
                + "Aktenzeichen, Rechtsgrundlage und Gültigkeit aus und zeigst es im Rollenspiel vor.", "Ermittlung"),
            Neu("3.0.18-akte-teilen", "Mit dem neuen Knopf auf einer Akte teilst du sie in einen Discord-Kanal, den die "
                + "Führung eingerichtet hat: Name, Aktenzeichen, dein kurzer Hinweis und ein Link, ohne Ping. "
                + "Verschlusssachen lassen sich nicht teilen.", "Akten"),
            Neu("3.0.19-partner-freigabe-auf-zeit", "Eine Freigabe an eine Partnerbehörde lässt sich jetzt befristen: "
                + "1 Tag, 7 Tage, 30 Tage oder bis zu einem Datum. Danach endet der Zugriff von selbst, und der "
                + "Verlauf der Akte hält fest, dass die Freigabe abgelaufen ist.", "Akten"),
            Neu("3.0.20-dienstausweis", "In deinem Profil und in der Personalakte druckst du jetzt deinen Dienstausweis "
                + "mit Foto, Dienstgrad, Dienstnummer und QR-Code. Die Führung druckt ihn für jeden Agenten. Ist die "
                + "Prüfseite freigeschaltet, sieht jeder, der den Code scannt, ob der Ausweis noch gilt.", "Personal"),
            Neu("3.0.21-finanzierung-abteilungen", "Der Finanzierungskatalog kennt jetzt eigene Freigaben je Abteilung: "
                + "das HRT darf manche Waffe und manches Fahrzeug früher beantragen als CID und CTD. Auch das Monatsbudget "
                + "stellt die Führung jetzt für jede Abteilung und jeden Dienstgrad getrennt ein.", "Finanzierung"),
            Besser("3.0.22-kurzbrief", "Der FIBI-Kurzbrief einer Akte kommt schneller und scheitert deutlich seltener.",
                "FIBI", "3.0.23-kurzbrief"),
            Neu("3.0.23-kalender-abo", "In deinem Profil legst du jetzt einen privaten Kalender-Link an, mit dem du deine "
                + "Termine, Besprechungen und Fristen in Google, Apple oder Outlook auf dem Handy abonnierst. Du kannst "
                + "den Link jederzeit erneuern oder widerrufen.", "Kalender", "3.0.24-kalender-abo"),
            Neu("3.0.24-anordnung-pruefung", "Auf dem Ausdruck einer unterzeichneten Anordnung steht jetzt ein QR-Code. "
                + "Ist die Prüfseite freigeschaltet, sieht jeder, der ihn scannt, ob die Anordnung echt ist und noch gilt: "
                + "Art, Aktenzeichen, Gültigkeit und Unterschrift, nie die Person oder der Gegenstand.", "Ermittlung",
                "3.0.25-anordnung-pruefung"),
            Neu("3.0.25-einsatztagebuch", "Läuft eine Operation, führen die Beteiligten, das HRT und die Führung jetzt "
                + "ein Einsatztagebuch an der Akte: Lagemeldungen, Anforderungen und Ergebnisse mit Uhrzeit und Ort, die "
                + "alle sofort sehen. Nach dem Einsatz übernimmst du das Protokoll per Knopf in den Ablauf.", "Akten"),
            Neu("3.0.26-einsatzbericht", "Einsätze hältst du jetzt als Operation fest, nicht mehr als Aktivität: mit "
                + "Legitimation, beteiligten Behörden, Beschuldigten und Geiseln samt Rolle, Beweismitteln und einem "
                + "Einsatzbericht zum Drucken. Eine verknüpfte Fraktion zählt den Einsatz für ihren Score. Die alten "
                + "Aktivitäten bleiben lesbar.", "Akten"),
            Neu("3.0.27-einarbeitung", "Neue Agenten bekommen bei der Freigabe jetzt eine Einarbeitung: einen Paten, "
                + "die Pflichtmodule und ein Probezeit-Ende. Eine Ampel in der Personalakte zeigt den Stand, vor dem "
                + "Ende erinnert die Glocke Pate und Führung, und das Ergebnis landet als Vermerk in der Akte.", "Personal"),
            Neu("3.0.28-bewerbung-wieder-oeffnen", "Angenommene und abgelehnte Bewerbungen lassen sich jetzt wieder öffnen "
                + "und in einen beliebigen Schritt zurückstellen. In der Bewerbungsübersicht suchst du nach Name, "
                + "Aktenzeichen, Bearbeiter oder Arbeitgeber.", "Bewerbungen"),
            Neu("3.0.29-einsatzalarm", "Mit einem Einsatzalarm rufst du Agenten kurzfristig zusammen, alle oder eine "
                + "Abteilung. Jeder Gerufene antwortet mit Komme oder Komme nicht, und alle sehen live, wer kommt. "
                + "Danach wird aus dem Alarm per Knopf eine Operation.", "Akten"),
            Neu("3.0.30-bewerbung-stream", "Bewerber geben jetzt an, ob ihre Bewerbung gestreamt werden darf. Ihre "
                + "Antwort steht in der Bewerbung ganz oben bei den Stammdaten.", "Bewerbungen"),
            Neu("3.0.31-discord-rollen", "Dienstgrad, Abteilung und Kennzeichen landen jetzt von selbst als Rollen im "
                + "Discord, und nach einer Kündigung verschwinden die FIB-Rollen dort wieder.", "Personal"),
            Besser("3.0.32-favoriten-leiste", "Deine ersten fünf Favoriten stehen jetzt direkt in der linken "
                + "Leiste unter dem Stern und sind mit einem Klick erreichbar.", "Bedienung"),
            Neu("3.0.33-pings-privat", "Wenn ein Admin es einschaltet, schreibt dir der Bot Pings zu Erwähnungen, "
                + "Aufgaben und Wiedervorlagen privat als Direktnachricht, nicht mehr in einem Kanal, den alle sehen. "
                + "Lässt du Direktnachrichten nicht zu, kommen sie weiter im Kanal, falls einer eingerichtet ist, "
                + "und dein Profil sagt dir warum.", "Discord"),
            Neu("3.0.34-bewerber-discord", "Bewerber bekommen jetzt per Discord-Direktnachricht kurz Bescheid, wenn "
                + "ihre Bewerbung eingegangen ist, ein Test ansteht, eine Nachricht für sie da ist oder sich ihr Stand "
                + "ändert. Die Nachricht nennt nie einen Namen oder ein Ergebnis; ein Admin schaltet sie ein.",
                "Bewerbungen"),
            Neu("3.0.35-bewerbung-discord", "Bewerben kann sich jetzt nur, wer auf unserem Discord-Server ist; "
                + "das Formular zeigt sonst gleich den Einladungslink.", "Bewerbungen"),
            Besser("3.0.36-handy-ansicht", "Jede Seite passt jetzt auf das Handy, ohne seitlich zu scrollen. Knöpfe, "
                + "die nicht in die Zeile passen, stehen hinter den drei Punkten; Profil, Schnellerfassung und Abmelden "
                + "hinter deinem Profilbild.", "Bedienung"),
            Neu("3.0.37-handy-spalten", "In Listen wählst du auf dem Handy über „Spalten“, welche Spalten stehen bleiben. "
                + "Die Wahl bleibt gespeichert, am Rechner siehst du weiter alle.", "Bedienung"),
            Besser("3.0.38-discord-rollen-einheit", "Discord-Rollen lassen sich jetzt auch für einen Dienstgrad in "
                + "einer einzelnen Abteilung festlegen. Ein Leading Operator im HRT bekommt so seine eigene Rolle statt "
                + "der des Special Agent in Charge.", "Personal"),
            Besser("3.0.39-bewerbungen-uebersicht", "Die Bewerbungsliste hat jetzt einen Reiter je Schritt, auch für "
                + "ausstehende und absolvierte Tests. Eine Spalte zeigt den Stand des Tests, und du filterst danach, ob "
                + "gestreamt werden darf.", "Bewerbungen"),
            Neu("3.0.40-anonym-korrigieren", "Abgegebene Eignungstests lassen sich jetzt anonym korrigieren. Du "
                + "siehst nur die Antworten und ein Kürzel, wer den Test geschrieben hat, erfährst du erst nach der "
                + "Korrektur.", "Bewerbungen"),
            Neu("3.0.41-mehrere-tests", "Eine Bewerbung kann jetzt mehrere Tests bekommen, zum Beispiel den "
                + "Einstellungstest und den psychologischen Eignungstest. Jeder Test wird für sich bearbeitet und "
                + "korrigiert.", "Bewerbungen"),
            Besser("3.0.42-handy-abschnitte", "Auf dem Handy öffnet die Leiste über einer Akte wieder die Liste der "
                + "Abschnitte, und die ganze Leiste ist der Knopf dafür.", "Bedienung"),
            Neu("3.0.43-dienstanweisungen", "Dienstanweisungen haben jetzt einen eigenen Bereich: jede mit fester "
                + "Nummer, Fassungen und einem Datum, ab dem sie gilt. Was du noch zur Kenntnis nehmen musst, zeigen "
                + "das Menü und Meine Schicht.", "Dienstbetrieb"),
            Neu("3.0.44-dienstverordnung", "Die Dienstverordnung ersetzt die Dienstanweisungen: Abschnitte und Absätze unter "
                + "Wissen, jeder Absatz mit vergleichbaren Fassungen. Geänderte Absätze nimmst du mit „Alle gelesen“ zur "
                + "Kenntnis; Menü und Meine Schicht zeigen, was offen ist. Das Handbuch erzählt die Regeln nicht mehr nach.", "Dienstbetrieb"),
            Neu("3.0.45-dvo-suche", "In der Dienstverordnung kannst du jetzt suchen. Die Seite zeigt alle passenden "
                + "Absätze mit hervorgehobener Fundstelle, ein Klick springt zum Absatz. Die Zahlen offener Absätze "
                + "in der Leiste sind wieder vollständig zu sehen.", "Dienstbetrieb"),
            Neu("3.0.46-discord-bot", "Der FIB-Bot kann jetzt mehr als Nachrichten verschicken: Mit /fib, /akte, /fahndung, "
                + "/gesetz, /dvo, /fibi, /abmeldung, /alarm und vielen weiteren Befehlen schlägst du direkt in Discord nach "
                + "und trägst ein, immer mit deinen eigenen Rechten. Antworten siehst nur du, außer du teilst sie.", "Discord"),
            Neu("3.0.47-discord-tafeln", "Einsatzalarme erscheinen im Alarm-Kanal als Tafel mit „Komme“ und „Komme nicht“, "
                + "die sich bei jeder Antwort aktualisiert, und eine angepinnte Fahndungstafel zeigt die Gesuchten und "
                + "Kopfgelder. Per Rechtsklick hängst du eine Discord-Nachricht samt Bildern an eine Akte.", "Discord"),
            Neu("3.0.48-beurteilungen", "Die Personalakte hat einen eigenen Reiter für Beurteilungen mit Titel, Note von "
                + "1 bis 5 und Text. Lesen kann sie der Agent selbst und die Führung, eintragen Führung und Administration "
                + "Division.", "Personal"),
            Neu("3.0.49-discord-befehlsliste", "Der FIB-Bot hält in einem eigenen Kanal eine Liste aller Befehle bereit: wie "
                + "du sie aufrufst, was sie tun und was die Felder bedeuten. Kommt ein Befehl dazu oder ändert sich einer, "
                + "passt sich die Liste von selbst an.", "Discord"),
            Neu("3.0.50-discord-fraktionstafel", "Eine angepinnte Fraktionstafel zeigt in Discord, welche Fraktion gerade "
                + "die gefährlichste ist, mit Bedrohung, Routen und den fünf Fraktionen dahinter. Sie aktualisiert sich "
                + "von selbst.", "Discord"),
            Neu("3.0.51-aktenfuehrer", "Personenakten haben jetzt einen Aktenführer und eine Vertretung. Eine Akte ohne "
                + "Aktenführer übernimmst du mit einem Klick auf der Steckkarte, und Meine Schicht zeigt dir, welche deiner "
                + "Akten veralten.", "Akten"),
            Neu("3.0.52-test-seitensperre", "Ein interner Test kann Seiten sperren, etwa die Dienstverordnung. Vom Start "
                + "bis zur Abgabe zeigt eine gesperrte Seite nur einen Hinweis, auch im zweiten Tab, die Suche und der "
                + "Discord-Bot halten sie zurück, und FIBI pausiert.", "Personal"),
            Neu("3.0.53-taskforce-chat-discord", "Schreibt jemand im Chat einer deiner Taskforces, bekommst du einen Ping "
                + "in Discord, aber nur einmal, bis du den Chat wieder geöffnet hast. Wie bei den anderen Pings wählst du "
                + "im Profil Sofort, Gesammelt oder Nie.", "Discord"),
            Neu("3.0.54-ermittlungen", "FIB und DoJ führen Ermittlungen gemeinsam als Akte an einer Taskforce, mit Rechten "
                + "je Beteiligtem und Tab. Staatsanwälte zeichnen Anordnungen, Excel-Akten lassen sich importieren, und die Akte "
                + "lässt sich per @ erwähnen und mit anderen Akten verknüpfen, sichtbar nur für Beteiligte.", "Akten"),
            Neu("3.0.55-discord-bot-karten", "Discord-Meldungen sind jetzt Karten des FIB-Bots, mit Knöpfen zum "
                + "Erledigen, Quittieren, Übernehmen und Details. Der Einsatzalarm ist eine Karte mit Komme und Komme "
                + "nicht, Gefahrenlage und Fraktionstafel eine Tafel, Änderungen der Dienstverordnung postet der Bot "
                + "selbst in einen eigenen Kanal.", "Discord"),
            Neu("3.0.56-drogenrouten", "Drogenrouten haben eine eigene Akte mit Stationen in Reihenfolge, Beweisfotos je "
                + "Station, beteiligten Personen und der Fraktion, die sie betreibt. Die bisherigen Routen der Fraktionen "
                + "sind als Akten übernommen, und die Fraktionsakte zeigt sie unter Bestände.", "Akten"),
            Neu("3.0.57-administration", "Die Administration Division hat links in der Leiste einen eigenen Bereich mit "
                + "Chat, Informationen, Personalbeziehungen, Sicherheitsüberprüfungen, Beurteilungen, Beförderungen, "
                + "Versetzungen, Ehrungsvorschlägen, Dienstzeugnissen, Disziplinarverfahren, Presse und parlamentarischen "
                + "Anfragen.", "Personal"),
            Neu("3.0.58-versetzung-und-vorschlag", "In deiner Personalakte kannst du eine Versetzung beantragen und "
                + "Kollegen für ein Ehrenzeichen vorschlagen. Ergebnisse von Disziplinarverfahren und deine "
                + "Dienstzeugnisse findest du dort im Reiter Administration.", "Personal"),
            Neu("3.0.59-parlament", "Das Parlament stellt seine Anfragen jetzt direkt auf der Seite und liest dort die "
                + "Antwort, sobald die Administration sie freigegeben hat.", "Partner"),
            Besser("3.0.60-administration-ab-trainee", "Schon ein Trainee kann in die Administration Division, und wer "
                + "herabgestuft wird, bleibt dort.", "Personal"),
            Besser("3.0.61-dvo-aenderungen-lesbar", "Wird ein Absatz der Dienstverordnung umgeschrieben, zeigt der Vergleich "
                + "erst den alten Text durchgestrichen und dann den neuen fett, statt beides Wort für Wort zu mischen.",
                "Dienstverordnung"),
            Besser("3.0.62-zeitstrahl-details", "Der Verlauf einer Akte zeigt bei neuen Fotos ein Vorschaubild, das sich per "
                + "Klick groß öffnet, und bei Mitgliedern den Namen mit Link zur Personenakte.", "Akten"),
            Besser("3.0.63-klarnamen-intern", "Ab Special Agent siehst du den Klarnamen deiner Kollegen neben dem "
                + "Codenamen, etwa im Protokoll, im Zeitstrahl einer Akte und in Kommentaren.", "Personal"),
            Besser("3.0.64-klarnamen-hrt-ctd", "Agenten aus HRT und CTD siehst du weiter nur mit Codenamen, ihre "
                + "Klarnamen kennt wie bisher nur die Führung.", "Personal"),
            Besser("3.0.65-administration-zugriff", "Die Administration Division sieht in den Personalakten jetzt "
                + "Dienstaufsicht, Kommentare und Kündigungen, dazu den gemeldeten Schusswaffengebrauch und Präsentationen "
                + "für die Führung.", "Personal"),
            Besser("3.0.66-administration-listen", "Im Bereich der Administration hat jede Liste ein Suchfeld, die "
                + "Agentenauswahl zeigt alle Agents, und unter Informationen gibt es Platz für Verweise auf Dokumente.",
                "Personal"),
            Besser("3.0.67-kuendigung-ohne-sperre", "Eine Kündigung sperrt nicht mehr automatisch für neue Bewerbungen, "
                + "damit eine Wiedereinstellung möglich bleibt.", "Personal"),
            Besser("3.0.68-administration-tickets", "Die Administration Division liest jetzt die Bürger-Tickets mit, "
                + "in ihrem eigenen Bereich. Antworten bleibt bei der Führung.", "Personal"),
            Fix("3.0.69-sue-an-bewerbung", "Die Sicherheitsüberprüfung entsteht jetzt auch, wenn du sie an einer Bewerbung "
                + "startest, ohne sie dir vorher zuzuweisen, und steht an der Bewerbung unter Quellen & Anhänge.",
                "Personal"),
            Neu("3.0.70-befoerderungsgrund", "Wer eine Beförderung genehmigt, schreibt jetzt einen Beförderungsgrund dazu. "
                + "Er steht am Antrag, und jede Beförderung erscheint mit ihm in einem eigenen Discord-Kanal, der den "
                + "Beförderten anpingt.", "Personal"),
            Neu("3.0.71-verpflegung", "Unter Verpflegung forderst du Essen und Getränke an. Die Führung entscheidet, "
                + "jeder Agent hat ein Wochenlimit für Essen und eines für Trinken, und die Ausgabe bucht die Mengen "
                + "von selbst als Herausnahme aus der Asservatenkammer.", "Verpflegung"),
        ]),
        new("3.1.00", new DateTime(2026, 11, 17), "Neue Navigation",
        [
            Besser("3.1.00-navigation-neu", "Das Menü links ist eine beschriftete Liste mit aufklappbaren Bereichen. "
                + "Persönliches liegt hinter deinem Namen oben rechts, Handbuch, Gesetze und Dienstverordnung hinter dem "
                + "Fragezeichen, und die Administration hat ihre Unterpunkte auf der eigenen Seite.", "Bedienung"),
            Neu("3.1.01-bereichsuebersicht", "Ein Klick auf den Namen eines Bereichs im Menü öffnet seine Übersicht mit "
                + "allen Seiten als Kacheln und dem, was dort offen ist. Der Pfeil daneben klappt nur auf oder zu.",
                "Bedienung"),
            Besser("3.1.02-personal-abschnitte", "Organigramm und Bestenliste sind jetzt Abschnitte der Seite Personal. "
                + "Alte Links führen dorthin weiter.", "Bedienung"),
            Besser("3.1.03-organisationen", "Fraktionen, Personengruppen und Parteien stehen im Menü als ein Eintrag "
                + "Organisationen. Oben auf jeder der drei Listen wechselst du zwischen ihnen.", "Bedienung"),
            Besser("3.1.04-meine-schicht-oben", "Meine Schicht steht im Menü jetzt ganz oben direkt unter dem Dashboard.",
                "Bedienung"),
            Besser("3.1.05-menue-lesbarer", "Im Menü heben sich die Bereiche deutlicher ab, ihre Seiten stehen eingerückt "
                + "darunter. Strg+K setzt den Cursor gleich ins Suchfeld, und das Fragezeichen-Menü führt zu den "
                + "Tastenkürzeln.", "Bedienung"),
            Neu("3.1.06-klassische-leiste", "Unter Navigation anpassen wählst du zwischen der neuen Liste und der "
                + "klassischen Symbolleiste mit Panel. Bereiche und Seiten sind in beiden dieselben.", "Bedienung"),
            Neu("3.1.07-nutzungsstatistik", "Admins sehen bei der Statistik im Abschnitt Nutzung, welche Funktionen "
                + "wie oft genutzt werden und welche kaum, ganz ohne Namen, Akten oder Suchtexte. Im Profil schaltest du "
                + "ab, dass deine Nutzung mitgezählt wird.", "Statistik"),
            Besser("3.1.08-suche-markiert", "In der Suche sind die gefundenen Wörter in Titel und Textausschnitt markiert, "
                + "und der Ausschnitt zeigt die Stelle, an der sie stehen. Das gilt auch bei Umlauten und ß.", "Suche"),
            Besser("3.1.09-ermittlung-auswahl", "In der Ermittlungsakte wählst du den sichernden Beamten, die vernehmenden "
                + "Beamten und den anwesenden Staatsanwalt aus einer Liste, dein eigener Name steht schon drin. Die Listen "
                + "funktionieren auch für Partner, und die Rolle einer neuen Person startet leer.", "Ermittlung"),
            Fix("3.1.10-kuendigung-blacklist", "Wer vor der Umstellung gekündigt wurde, steht nicht mehr auf der Blacklist. "
                + "Gekündigte Accounts lassen sich wieder löschen, gesperrt bleibt das Löschen nur bei einer von Hand "
                + "gesetzten Blacklist. Eine zurückgenommene Kündigung hebt diese nicht mehr mit auf.", "Personal"),
            Neu("3.1.11-alarmdauer", "Ein Einsatzalarm läuft nicht mehr fest 30 Minuten. Ein Admin legt die Vorgabe in den "
                + "Einstellungen fest, beim Auslösen änderst du die Dauer für den einen Alarm, auf der Seite und mit dem "
                + "Feld dauer bei /alarm im Discord.", "Einsatzalarm"),
            Neu("3.1.12-bewerbung-referenzen", "In der Bewerbung gibst du bis zu fünf Referenzpersonen an, mit denen du "
                + "dich gut verstehst, mit Geburtsdatum und Telefonnummer. Die Bearbeiter sehen sie bei den Stammdaten.",
                "Bewerbungen"),
            Neu("3.1.13-bewerbung-zuverlaessigkeit", "Die Bewerbung fragt jetzt sechs Pflichtfragen zur Zuverlässigkeit ab, "
                + "etwa zu Schulden oder Nebentätigkeiten. Wer mit Ja antwortet, gibt an, worum es geht.",
                "Bewerbungen"),
            Besser("3.1.14-sue-ohne-vorgang", "Für eine Bewerbung entsteht nur noch das Dokument zur "
                + "Sicherheitsüberprüfung, kein eigener Vorgang mehr. Es steht an der Bewerbung unter Quellen & Anhänge.",
                "Bewerbungen"),
            Fix("3.1.15-dienstzeugnis-gekuendigte", "Ein Dienstzeugnis lässt sich jetzt auch für gekündigte Agents "
                + "ausstellen. Sie stehen in der Auswahl mit dem Zusatz „gekündigt“.", "Personal"),
            Neu("3.1.16-administration-kuendigung", "Die Administration Division kann in der Personalakte kündigen, eine "
                + "Kündigung zurücknehmen und die Arbeit des Gekündigten übergeben. Führungskräfte, Admins und eigene "
                + "Mitglieder kündigt weiter nur die Führung.", "Personal"),
            Besser("3.1.17-referenzen-pflicht", "Mindestens eine Referenzperson mit Name und Telefonnummer ist in der "
                + "Bewerbung jetzt Pflicht. Die Bearbeiter sehen den Abschnitt immer, auch wenn keine angegeben wurde.",
                "Bewerbungen"),
            Besser("3.1.18-dvo-ein-reiter", "Die Dienstverordnung zeigt alle Abschnitte untereinander in einem Reiter "
                + "Vorschriften statt einem Reiter je Abschnitt. Ein Inhaltsverzeichnis oben springt zum Abschnitt.",
                "Dienstverordnung"),
            Neu("3.1.19-discord-pings-alle", "Im Profil legst du für jede Art von Meldung fest, ob Discord dich "
                + "anpingt: sofort, gesammelt oder nie. Auf Wunsch kommt alles als Direktnachricht vom Bot.",
                "Discord"),
            Neu("3.1.20-discord-buerger", "Bürger können sich beim Absenden eines Tickets, Hinweises oder Einspruchs "
                + "auf Discord benachrichtigen lassen, sobald es eine Antwort oder Entscheidung gibt.",
                "Bürger"),
            Neu("3.1.21-muendliche-bewerbung", "Neben der schriftlichen gibt es die mündliche Bewerbung: ohne Anschreiben "
                + "und ohne Test, erst das Gespräch, dann eine kleine Sicherheitsüberprüfung. Sie lässt sich an- und ausschalten.",
                "Bewerbungen"),
            Neu("3.1.22-bewertungsbogen", "Bewerber im Gespräch gemeinsam bewerten: jeder vergibt je Kategorie 1 bis 10, "
                + "die Übersicht zeigt den Score.",
                "Bewerbungen"),
            Neu("3.1.23-fragenpool", "Interne Tests können ein Fragenpool sein: Jeder Versuch zieht je Kategorie "
                + "eine feste Zahl zufälliger Fragen, schon gestellte Fragen kommen seltener. Fragen lassen sich als "
                + "Text einfügen, und Fragen mit mehreren richtigen Antworten geben Teilpunkte.", "Personal"),
            Besser("3.1.24-division-id", "CID und CTD sind zur Investigation Division (ID) zusammengelegt. Es gibt jetzt "
                + "zwei Divisions, die ID und das HRT, und jeder Agent gehört zu genau einer.", "Personal"),
            Neu("3.1.25-departments", "Ab Special Agent gehört jeder Agent zusätzlich zu einem Department: DOA, GIU oder "
                + "CIU. Die früheren CTD-Mitglieder sind in der CIU, wer aus der CID kommt, steht auf Department offen.",
                "Personal"),
            Neu("3.1.26-department-zuteilen", "Ein fehlendes Department teilen die Führung, das Board und die "
                + "Administration Division zu, in der Agenten-Verwaltung und unter Zugeteilte Agents. Bei der Beförderung "
                + "vom Trainee zum Special Agent wird es gleich mitgewählt.", "Personal"),
            Neu("3.1.27-neue-dienstgrade", "Zwei neue Dienstgrade: Assistant Special Agent in Charge und Deputy Section "
                + "Chief, im HRT Assistant Leading Operator und Deputy Commanding Operator. Sie haben die Rechte des "
                + "Dienstgrads darüber.", "Personal"),
            Besser("3.1.28-fuehrung-ab-deputy", "Die Führung beginnt jetzt beim Deputy Section Chief. Section Chief und "
                + "Deputy Section Chief leiten eine Division, Special Agent in Charge und Assistant Special Agent in "
                + "Charge ein Department.", "Personal"),
            Besser("3.1.29-schusswaffe-meldung", "Eine Meldung zum Schusswaffengebrauch geht an das Board, die Führung "
                + "der Division und die Special Agents in Charge und Assistant Special Agents in Charge des Departments.",
                "Schusswaffengebrauch"),
            Besser("3.1.30-klarnamen-alle", "Ab Special Agent siehst du die Klarnamen aller Kollegen. Die Ausnahme für das "
                + "HRT und die frühere CTD ist weggefallen.", "Personal"),
            Besser("3.1.31-dvo-ctd-id", "Absätze der Dienstverordnung, die an die CTD gerichtet waren, richten sich jetzt an "
                + "die ID.", "Dienstverordnung"),
            Besser("3.1.32-discord-finanzierung", "Im Discord gibt es je Department eine Rolle, und /alarm abteilung bietet "
                + "die ID und das HRT an. Eine Finanzierung hat einen Mindestdienstgrad für die ID und einen für das HRT.",
                "Discord"),
            Neu("3.1.33-neu-anmelden", "Nach der Umstellung musst du dich einmal neu anmelden, damit Division, Department "
                + "und Dienstgrad stimmen.", "Personal"),
            Besser("3.1.34-test-editor", "Der Test-Editor ist neu: Die Fragen stehen so da, wie sie im Test erscheinen, "
                + "richtige Antworten markiert. Bearbeitet wird in einem Fenster, das erst beim Speichern übernimmt, und "
                + "mit Speichern und nächste legst du viele Fragen am Stück an.", "Personal"),
            Neu("3.1.35-zufallstest", "Ein interner Test kann jedem Versuch einfach eine feste Zahl zufälliger Fragen "
                + "geben, ganz ohne Kategorien.", "Personal"),
            Besser("3.1.36-test-korrektur", "Die Korrektur von Tests ist übersichtlicher: Ergebnis oben, jede Frage mit "
                + "angekreuzten und richtigen Antworten, Richtig und Falsch per Knopf und ein Filter für offene Fragen.",
                "Personal"),
            Besser("3.1.37-board-ohne-department", "Das Board braucht kein Department. Ein Mitglied des Boards darf seines "
                + "behalten oder es in der Agenten-Verwaltung entfernen.", "Personal"),
            Besser("3.1.38-dienst-beobachtet", "Mein Dienst zeigt alle Akten, denen du folgst. Akten mit einer ungelesenen "
                + "Änderung stehen fett oben.", "Dienstbetrieb"),
            Besser("3.1.39-abschnittsleiste", "Seiten mit Abschnittsleiste wie Einstellungen, Kasse oder die Akten scrollen "
                + "jetzt als Ganzes. Die Leiste bleibt dabei sichtbar, und nichts überlappt sich mehr.", "Bedienung"),
            Fix("3.1.40-deutsche-tabellen", "Listen, Kalender und Auswahlfelder sprechen durchgehend Deutsch, auch "
                + "beim Blättern durch lange Listen.", "Bedienung"),
            Fix("3.1.41-steckbrief-deutsch", "Der Steckbrief einer Person nennt Aliasse, Telefonnummern, Fahrzeuge und "
                + "Waffen auf Deutsch.", "Akten"),
            Besser("3.1.42-bewerbung-neu", "Die Bewerbung ist neu gestaltet: Eine Leiste zeigt, wo das Verfahren steht, "
                + "der nächste Schritt steht ganz oben, und die Nachrichten an Bewerber und intern liegen in Reitern "
                + "nebeneinander.", "Bewerbungen"),
            Besser("3.1.43-aktenkoepfe", "Akten, Vorgänge, Operationen, Taskforces und die Personalakte haben einen "
                + "neuen Kopf: Name, Kennzeichen und die wichtigsten Angaben stehen gebündelt oben, auf dem Handy "
                + "aufklappbar.", "Akten"),
            Besser("3.1.44-lagezentrum", "Das Lagezentrum ist neu geordnet: Karten in zwei Spalten, jede Liste mit "
                + "gleicher Höhe und einem Link zu allen Einträgen.", "Lagezentrum"),
            Besser("3.1.45-meine-schicht", "Meine Schicht zeigt jeden Block als Karte mit Zähler. Was überfällig ist, "
                + "ist rot markiert, und leere Blöcke sagen kurz, dass nichts ansteht.", "Dienstbetrieb"),
            Neu("3.1.46-administration-uebersicht", "Die Administration startet mit einer Übersicht: Je Bereich eine "
                + "Karte mit allem, was offen oder dringend ist. Der Chat hat einen eigenen Abschnitt.", "Personal"),
            Besser("3.1.47-discord-einstellungen", "Die Discord-Einstellungen zeigen oben auf einen Blick, was "
                + "eingerichtet ist und wo es hakt. Die Erklärung lässt sich aufklappen.", "Discord"),
            Besser("3.1.48-oeffentliches-menue", "Das Menü der öffentlichen Seiten ist nach Themen gruppiert und "
                + "zeigt, in welchem Bereich du gerade bist.", "Öffentlich"),
            Fix("3.1.49-excel-import", "Der Knopf zum Hochladen einer Excel-Datei beim Import einer Ermittlung "
                + "öffnet wieder die Dateiauswahl.", "Akten"),
            Besser("3.1.50-verfahren-neu", "Disziplinarverfahren, Parlamentsanfragen und Kassenbuchungen haben "
                + "denselben neuen Kopf wie die Akten. Fristen und Beträge stehen gleich oben.", "Personal"),
            Besser("3.1.51-oeffentliches-menue-zeilen", "Das öffentliche Menü steht in zwei Zeilen, die links und rechts "
                + "bündig abschließen. Dein Bereich steht in der zweiten Zeile.", "Öffentlich"),
            Fix("3.1.52-loeschen-nach-freigabe", "Wer einen gerade freigeschalteten Agenten löscht, kann danach "
                + "weiter Agenten hochstufen und befördern, ohne die Seite neu zu laden.", "Personal"),
            Besser("3.1.53-personalwesen-ad", "Bewerbungen, Tests, Einarbeitung und Departments liegen allein bei "
                + "der Administration Division und dem Board. Ab Deputy Section Chief hat niemand mehr ein Department.",
                "Personal"),
            Besser("3.1.54-test-restzeit", "Bei laufenden Tests siehst du in der Liste, wie viel Zeit noch bleibt. "
                + "Die Anzeige zählt mit, und ist die Zeit um, steht dort „Zeit abgelaufen“.", "Personal"),
            Neu("3.1.55-handy-app", "FIB lässt sich als App aufs Handy holen: eigenes Symbol, Vollbild, und beim "
                + "Öffnen landest du direkt auf deiner Startseite. Wie es geht, steht im Profil unter Handy-App.",
                "Bedienung"),
            Neu("3.1.56-handy-push", "Die FIB-App meldet sich auf dem Sperrbildschirm, wann immer Discord dich sofort "
                + "anpingen würde, auch ohne Discord. Einschalten kannst du es im Profil unter Handy-App.",
                "Bedienung"),
            Besser("3.1.57-bewerben-auswahl", "Auf der Karriereseite gibt es nur noch einen Knopf zum Bewerben. Sind "
                + "mündliche Bewerbungen offen, wählst du beim Klick, ob du dich schriftlich oder mündlich bewirbst.",
                "Bewerbungen"),
            Besser("3.1.58-handy-dichter", "Auf dem Handy passt mehr auf den ersten Blick: Kopfzeile ohne Dienstgrad, "
                + "Zahlenkacheln in einer Zeile, engere Listen und knappere Seitentexte.", "Bedienung"),
            Besser("3.1.59-sue-titel-datum", "Eine neue Sicherheitsüberprüfung heißt „Name | Sicherheitsüberprüfung vom "
                + "Datum“. So siehst du gleich, wen sie betrifft und von wann sie ist.", "Bewerbungen"),
            Besser("3.1.60-module-ab-asac", "Module tragen jetzt auch Agents ab Assistant Special Agent in Charge, im HRT "
                + "Assistant Leading Operator, in der Personalakte ein. Die eigenen Module bleiben bei der Administration "
                + "Division.", "Personal"),
            Besser("3.1.61-drogenrouten-substanz", "Die Liste der Drogenrouten fasst die Routen nach Substanz zusammen, "
                + "etwa alle Bufo-Routen unter „Bufo“.", "Akten"),
            Besser("3.1.62-fotos-einfuegen", "In der Personenakte kommen Fotos auch direkt aus der Zwischenablage, über den "
                + "Knopf „Einfügen“ oder mit Strg+V.", "Akten"),
            Neu("3.1.63-infiltrationen", "Ermittlungen haben einen eigenen Tab für Infiltrationen, mit denen ihr Leute in "
                + "Fraktionen einschleust. Es ist dieselbe Akte, die Art wählst du auf dem Deckblatt.", "Akten"),
            Besser("3.1.64-muendlich-sue-zuerst", "Mündliche Bewerbungen beginnen jetzt mit der Sicherheitsüberprüfung, "
                + "erst danach folgt das Gespräch. Die Überprüfung entsteht schon beim Übernehmen.", "Bewerbungen"),
            Besser("3.1.65-fotos-einfuegen-ueberall", "Bilder aus der Zwischenablage gehen jetzt überall, wo Akten "
                + "Bilder haben: Galerien von Fraktionen, Personengruppen, Parteien und Drogenrouten sowie Quellen & "
                + "Anhänge, mit dem Knopf „Einfügen“ oder Strg+V.", "Akten"),
            Besser("3.1.66-schusswaffe-mehrere", "Beim Melden eines Schusswaffengebrauchs wählst du weitere beteiligte "
                + "Agenten gleich mit aus. Jeder bekommt einen eigenen Eintrag mit derselben Begründung, und die Listen "
                + "zeigen „gemeinsam mit …“.", "Schusswaffengebrauch"),
            Besser("3.1.67-operationen-agenten", "Die Operationsübersicht zeigt die beteiligten Agents, die "
                + "Ermittlungsleitung zuerst und mit Stern. Den Klarnamen siehst du, wenn du Klarnamen sehen darfst, und "
                + "die Suche findet Operationen auch über die Agents.", "Akten"),
            Neu("3.1.68-modul-dokumente", "An Ausbildungsmodule lassen sich Dokumente aus der Bibliothek hängen. Die "
                + "Führung pflegt sie in der Modulverwaltung, und jeder sieht sie in der Personalakte beim Modul, soweit er "
                + "das Dokument lesen darf.", "Personal"),
            Neu("3.1.69-pings", "Neben dem Einsatzalarm gibt es den Ping für geplante Termine wie Übungen: mit Datum, "
                + "Uhrzeit und Ort, beantwortet mit Komme oder Komme nicht bis zum Termin. Pings sendet die Führung.",
                "Dienstbetrieb"),
            Neu("3.1.70-alarm-hrt-vs", "Alarme und Pings für das HRT gehen in einen eigenen Discord-Kanal. HRT und Führung "
                + "können als Verschlusssache alarmieren; dann erreichen sie nur HRT und Führung, und andere sehen sie "
                + "nicht.", "Discord"),
            Neu("3.1.71-beschuldigtenrechte", "Ein neuer Knopf oben rechts zeigt die Rechte des Beschuldigten zum "
                + "Vorlesen bei einer Festnahme. Auf dem Handy steht er im Profilmenü.",
                "Dienstbetrieb"),
            Besser("3.1.72-asservat-neue-person", "Gibt es den Besitzer eines sichergestellten Gegenstands noch nicht, "
                + "legst du beim Erfassen des Eintrags gleich eine neue Personenakte für ihn an.", "Asservate"),
            Besser("3.1.73-ermittlung-ohne-taskforce", "Ermittlungen lassen sich auch ohne Taskforce anlegen. Eine "
                + "solche Akte bleibt beim FIB, bis die Führung sie an eine Taskforce hängt.", "Akten"),
            Fix("3.1.74-tabellenmenue-deutsch", "Das Menü für Zeilen und Spalten im Texteditor und das Fenster für "
                + "eine eigene Größe sind jetzt auf Deutsch statt auf Chinesisch und Englisch.", "Bedienung"),
            Besser("3.1.75-bestenliste-punkte", "Die Bestenliste zählt neu: Operationen und Ermittlungen samt Vernehmungen "
                + "zählen am meisten, lange Texte und Fotos bringen mehr, Ergänzungen an fremden Berichten zählen für dich, "
                + "und ein eingetragenes Fraktionsmitglied bringt nur noch einen Punkt.", "Personal"),
            Besser("3.1.76-beschuldigtenrechte-text", "Die Rechte des Beschuldigten sind neu formuliert und sagen jetzt "
                + "auch, dass Aussagen vor Gericht verwendet werden können und dass ein Verteidiger gestellt wird.",
                "Dienstbetrieb"),
            Fix("3.1.77-schnellzugriff-fokus", "Nach Strg+K kannst du im Schnellzugriff sofort tippen, ohne erst ins "
                + "Suchfeld zu klicken.", "Bedienung"),
            Besser("3.1.78-neuerungen-neueste-oben", "Unter Neuerungen steht in jeder Fassung die neueste Änderung "
                + "jetzt oben.", "Bedienung"),
            Besser("3.1.79-organigramm-departments", "Das Organigramm teilt die ID nach Departments auf: die Führung "
                + "obenan, darunter DOA, GIU und CIU mit ihren Agenten, Trainees und Agenten ohne Department am Ende.",
                "Personal"),
            Besser("3.1.80-icon-knoepfe", "Knöpfe mit Symbol zeigen nur noch das Symbol, die Beschriftung erscheint beim Darüberfahren. "
                + "Die Abschnittsliste und der Inhalt einer Akte sind so hoch wie der Bildschirm und scrollen jeweils für "
                + "sich.", "Bedienung"),
            Neu("3.1.81-ladezeiten", "Admins sehen in der Statistik, wie schnell Seiten nach einem Klick fertig sind, "
                + "und können zwei Versionen der Seite vergleichen. Gemessen wird anonym, ohne Akte und ohne Namen.",
                "Statistik"),
            Neu("3.1.82-operation-direkt-bearbeiten", "Operationen lassen sich Feld für Feld direkt in der Akte "
                + "bearbeiten, ohne die Seite zum Bearbeiten zu öffnen, sobald die Leitung das einschaltet.", "Bedienung"),
            Fix("3.1.83-bearbeiten-ohne-ueberschreiben", "Wer eine Operation über Bearbeiten speichert, überschreibt "
                + "nicht mehr still, was ein Kollege inzwischen geändert hat. Betroffene Felder werden genannt, deine "
                + "Eingaben bleiben stehen.", "Bedienung"),
            Besser("3.1.84-stationsfotos-loeschen", "Fotos einer Station auf der Drogenroute lassen sich direkt an der "
                + "Station löschen, ohne sie erst in der Galerie zu suchen.", "Akten"),
            Besser("3.1.85-speichern-mit-text", "Speichern und Hauptaktionen wie Neue Person stehen wieder mit Symbol "
                + "und Beschriftung da. Bearbeiten, Löschen, Abbrechen und andere eindeutige Knöpfe zeigen nur das Symbol.",
                "Bedienung"),
            Besser("3.1.86-allein-mit-text", "Knöpfe, die allein in ihrer Zeile stehen, wie Zur Kenntnis bei den "
                + "Abmeldungen, zeigen wieder Symbol und Beschriftung.", "Bedienung"),
            Besser("3.1.87-buergerantwort-formatiert", "Antworten an Bürger und Hinweisgeber schreibst du in einem "
                + "größeren Feld und kannst sie formatieren, etwa fett, mit Listen oder Links.", "Tickets"),
        ]),
        new("3.2.00", new DateTime(2026, 12, 15), "Performance und Fluidity",
        [
            Besser("3.2.00-listen-schneller", "Personen, Fraktionen, Vorgänge, Operationen, Gruppen, Parteien, "
                + "Drogenrouten und Dienstaktivitäten laden nur noch die sichtbare Seite und sind dadurch deutlich "
                + "schneller.", "Akten"),
            Besser("3.2.01-klick-schneller", "Seiten öffnen schneller, weil Menü, Brotkrumen und „Zuletzt besucht“ "
                + "nichts mehr nachladen.", "Allgemein"),
            Besser("3.2.02-dateien-cache", "Nach einem Update lädt der Browser jede Datei nur einmal und fragt danach "
                + "nicht mehr nach.", "Allgemein"),
            Besser("3.2.03-vorladen", "Listen und Akten beginnen zu laden, sobald du mit der Maus darüber fährst.", "Akten"),
            Besser("3.2.04-dashboard-stueckweise", "Das Dashboard zeigt seine Zahlen, sobald sie da sind, statt auf "
                + "alles zu warten.", "Statistik"),
            Besser("3.2.05-suche-erwaehnungen-schneller", "Suche und Erwähnungen antworten schneller.", "Bedienung"),
            Besser("3.2.06-kommentar-ohne-warten", "Kommentare speichern, ohne auf Discord zu warten.", "Bedienung"),
            Besser("3.2.07-weniger-nachladen", "Chats zeigen neue Nachrichten, ohne neu zu laden. Der Einsatzalarm "
                + "oben aktualisiert sich nur bei Agenten, die ein Alarm betrifft, bei unklarem Empfängerkreis bei "
                + "allen. Hinweis- und Ticketlisten laden bei internen Notizen nicht neu und sonst seltener.",
                "Bedienung"),
            Besser("3.2.08-verlauf-in-abschnitten", "Der Verlauf einer Akte zeigt sich in Abschnitten und bleibt auch bei "
                + "langen Akten flüssig.", "Akten"),
            Neu("3.2.09-bewegung", "Menü und Akten haben eine gleitende Markierung, Menügruppen klappen weich auf und "
                + "zu, und neue Abschnitte blenden kurz ein.", "Bedienung"),
            Besser("3.2.10-bilder-schneller", "Fotos in Listen laden als kleine Vorschau, und die Schrift kommt vom "
                + "eigenen Server, die Seite baut sich dadurch schneller auf.", "Bedienung"),
            Besser("3.2.11-server-schneller", "Die Seite startet nach einem Update schneller und antwortet nach "
                + "Ruhephasen zügiger.", "Bedienung"),
            Besser("3.2.12-akten-schneller", "Akten öffnen sich deutlich schneller: Kopf und Leiste stehen sofort, "
                + "der Rest lädt nebenher.", "Akten"),
            Besser("3.2.13-gefaehrdung-nebenher", "Das Speichern einer Person wartet nicht mehr auf die "
                + "Neuberechnung der Gefährdung, der Wert erscheint danach von selbst.", "Akten"),
            Besser("3.2.14-knoepfe-federn", "Knöpfe federn beim Drücken nach, und Dialoge und Menüs wachsen aus der "
                + "Stelle, an der du klickst.", "Bedienung"),
            Besser("3.2.15-seitenwechsel", "Beim Seitenwechsel gleitet die alte Seite weg und die neue schwingt herein, "
                + "ohne dass du länger wartest.", "Bedienung"),
            Neu("3.2.16-akte-aus-liste", "Aus den Aktenlisten geht eine Akte direkt aus ihrer Zeile auf und taucht beim "
                + "Zurückgehen wieder dorthin ein.", "Akten"),
            Besser("3.2.17-zeilen-und-zaehler", "Listenzeilen fliegen beim Laden nacheinander herein, und Zähler hüpfen "
                + "kurz, wenn sich ihre Zahl ändert.", "Bedienung"),
            Besser("3.2.18-ladeschimmer", "Solange etwas lädt, läuft ein Lichtstreifen über die Platzhalter.", "Bedienung"),
            Besser("3.2.19-markierung-gleitet", "Die Markierung unter Reitern gleitet jetzt auch, und neuer Inhalt schwingt "
                + "aus der Richtung herein, in die du wechselst.", "Bedienung"),
            Neu("3.2.20-weitere-aktionen", "Seltenere Aktionen im Kopf vieler Akten und Listen stecken hinter ⋯ und gehen "
                + "beim Darüberfahren oder Klicken als runde Knöpfe auf.", "Bedienung"),
            Neu("3.2.21-schnell-anlegen", "Wenn du Akten anlegen darfst, öffnet der runde Plus-Knopf unten rechts auf den "
                + "Seiten der Personen, Fraktionen, Vorgänge und Operationen „Neu anlegen“.", "Akten"),
            Neu("3.2.22-bewegung-waehlbar", "Unter Navigation anpassen wählst du im Reiter Lesen, wie kräftig sich die "
                + "Seite bewegt: Krass oder ruhiger mit Mittel.", "Bedienung"),
            Besser("3.2.23-meldungen-glocke", "Meldungen unten gleiten beim Schließen weg, und die Glocke wackelt kurz, "
                + "wenn eine neue Benachrichtigung kommt.", "Bedienung"),
            Besser("3.2.24-gegenaufklaerung-schneller", "Die Gegenaufklärung und ihre Agentenprofile laden "
                + "deutlich schneller.", "Bedienung"),
            Besser("3.2.25-vorschau-sofort", "Neue Fotos erscheinen in Listen und Akten gleich nach dem "
                + "Hochladen als schnelle Vorschau.", "Bedienung"),
            Besser("3.2.26-erster-klick", "Nach einem Update reagieren die Listen schon beim ersten Klick "
                + "schnell.", "Bedienung"),
            Besser("3.2.27-seitenwechsel-ruhig", "Die Markierung im Menü springt jetzt kurz und glatt.", "Bedienung"),
            Fix("3.2.28-symbole-farbig", "Löschen ist wieder rot, Bearbeiten und Wiederherstellen haben wieder "
                + "ihre Farben, auch in den Aktionsmenüs.", "Bedienung"),
            Fix("3.2.29-aktionen-einzeln", "Die Knöpfe hinter ⋯ gleiten einzeln heraus und kleben nicht mehr "
                + "aneinander.", "Bedienung"),
            Besser("3.2.30-seite-sofort", "Eine neue Seite erscheint jetzt sofort, ohne Übergang.", "Bedienung"),
            Besser("3.2.31-alles-schneller", "Fenster, Menüs, Meldungen und Knöpfe gehen deutlich schneller auf.", "Bedienung"),
            Besser("3.2.32-fibi-eingabe", "Im FIBI-Chat steht der Senden-Knopf neben dem Eingabefeld, das Feld wächst mit "
                + "deinem Text, Strg+Enter schickt die Frage ab, und die neueste Antwort bleibt im Blick.", "FIBI"),
            Neu("3.2.33-fibi-geschenkt", "FIBI antwortet zeitweise über ein sehr starkes Modell, und deine Fragen kosten "
                + "dann kein Kontingent. Der Chat zeigt an, wenn dein Kontingent gerade geschenkt ist.", "FIBI"),
            Neu("3.2.34-abmeldung-aendern", "Eine eigene Abmeldung lässt sich bearbeiten und löschen, solange sie läuft "
                + "oder noch kommt. Die Führung und die Administration Division korrigieren auch fremde Einträge.", "Dienstbetrieb"),
            Besser("3.2.35-abmeldung-kalender", "Ein Klick in Von oder Bis öffnet den Kalender, und ein Zeitraum in der "
                + "Vergangenheit zeigt eine deutliche Warnung.", "Dienstbetrieb"),
            Besser("3.2.36-routen", "Drogenrouten heißen jetzt Routen und erfassen auch Schwarzgeld, Waffen und "
                + "andere Ware.", "Akten"),
            Besser("3.2.37-beweisbilder", "In der Routenakte liegen die Fotos jetzt unter Beweisbilder direkt bei ihrer "
                + "Station, der eigene Bereich Beweisfotos entfällt.", "Akten"),
            Besser("3.2.38-mehr-zeilen", "Listen zeigen jetzt 25 Zeilen pro Seite statt 10.", "Bedienung"),
            Besser("3.2.39-tickets-umschalten", "Bürger-Tickets und interne Tickets liegen unter Tickets an einer Stelle, "
                + "ein Umschalter wechselt zwischen Alle, Extern und Intern.", "Tickets"),
            Neu("3.2.40-mitglied-verdacht", "Fraktionsmitglieder sind entweder bestätigt oder nur Verdacht, und die "
                + "Mitgliederliste trennt beide Gruppen.", "Fraktionen"),
            Besser("3.2.41-sofort-befoerdern", "Wer einen Dienstgrad selbst vergeben darf, befördert direkt aus dem "
                + "Antrag, ohne ihn danach noch zu genehmigen.", "Personal"),
            Besser("3.2.42-degradierung", "Eine Herabstufung über einen Antrag heißt im Dienstgrad-Verlauf und am Antrag "
                + "jetzt Degradierung, mit Pfeil nach unten.", "Personal"),
            Besser("3.2.43-ui-verbessert", "Die Oberfläche wurde verbessert.", "Bedienung"),
            Besser("3.2.44-dienstnummer-zahl", "Die Dienstnummer ist jetzt eine normale Zahl von 1 bis 40 statt einer "
                + "römischen. Vorhandene Nummern sind umgestellt, gedruckte Ausweise bitte neu drucken.", "Personal"),
            Neu("3.2.45-freigabestufen", "Akten, Dokumente und Dateien haben jetzt neun Freigabestufen: Offen, FAP, EAP, "
                + "RAP, AAP, SAP und je eine interne Stufe für DOA, GIU und CIU. Die Stufe bestimmt, wer die Akte lesen "
                + "darf.", "Akten"),
            Besser("3.2.46-eap", "„VS – Führung“ heißt jetzt EAP und gilt nur noch für das Board. „VS – HRT“ heißt RAP, "
                + "„VS – Administration“ heißt AAP. Section Chief und Deputy Section Chief lesen diese Stufen nur, wenn "
                + "sie selbst dazugehören.", "Akten"),
            Neu("3.2.47-sap-liste", "Bei der Stufe SAP wählst du einzeln aus, wer die Akte lesen darf. Die Liste steht "
                + "oben auf der Akte und lässt sich dort ändern. Das Board liest immer mit.", "Akten"),
            Neu("3.2.48-einzelvergabe", "AAP und RAP lassen sich einzelnen Agenten geben, auch befristet. AAP vergibt die "
                + "Führung der Administration Division, RAP die Leitung des HRT, das Board beides. In der Personalakte "
                + "steht es unter Sicherheitsfreigaben.", "Personal"),
            Besser("3.2.49-discord-stufen", "In Discord-Kanäle gehören offene Akten und FAP. Akten auf anderen Stufen "
                + "zeigt dir der Bot in der Direktnachricht, soweit du sie lesen darfst.", "Discord"),
            Neu("3.2.50-filter-freigabe", "Alle Aktenlisten, die Dokumente und die Dateien der Bibliothek lassen sich nach "
                + "Freigabestufe filtern.", "Akten"),
            Besser("3.2.51-lockern-dokumente", "Wer die Freigabestufe eines Dokuments oder einer Datei der Bibliothek "
                + "lockert, gibt jetzt auch dort einen Grund an.", "Dokumente"),
            Besser("3.2.52-stufen-ueberall", "FIBI, Statistik und die Protokolle unter Nachweis richten sich nach den neuen "
                + "Freigabestufen.", "Akten"),
            Besser("3.2.53-alarm-operation", "Eine Operation aus einem Einsatzalarm unter Verschluss bekommt die Stufe RAP. "
                + "Wer sie daraus anlegt, muss selbst RAP lesen dürfen.", "Dienstbetrieb"),
            Fix("3.2.54-ticket-bearbeiter", "Wer als Bearbeiter eines Tickets eingetragen ist, kann es jetzt auch ohne "
                + "Führungsrang öffnen und findet es unter Meine Tickets.", "Tickets"),
            Fix("3.2.55-vorgang-aus-ticket", "Ein Vorgang aus einem Ticket trägt jetzt das Aktenzeichen des Tickets im "
                + "Titel statt der Worte des Bürgers und beginnt auf der Stufe FAP.", "Tickets"),
            Besser("3.2.56-anhang-neutral", "Bilder, die du einem Bürger im Ticket schickst, kommen mit neutralem Namen "
                + "und ohne versteckte Angaben wie den Aufnahmeort an. Animierte Bilder gehen nicht mehr raus.",
                "Tickets"),
            Fix("3.2.57-archiv-suche", "Doks archivierter Personen erscheinen in der Suche nur noch, wenn du das Archiv "
                + "einschließt. Archivierte Akten fehlen jetzt auch bei den größten Bewegungen im Bedrohungs-Score.",
                "Suche"),
            Besser("3.2.58-neuerungen-nach-updates", "Die Neuerungen sind nach Updates sortiert: das neueste steht "
                + "aufgeklappt oben, und was du noch nicht gelesen hast, ist gekennzeichnet.", "Bedienung"),
            Besser("3.2.59-dienstnummern-99", "Dienstnummern gehen jetzt von 01 bis 99. Aus einer einstelligen Nummer wie "
                + "4 wird 04, gedruckte Ausweise bleiben gültig.", "Personal"),
            Besser("3.2.60-fap-vorgabe", "Neue Akten, Dokumente und Dateien stehen von Anfang an auf FAP. Nur was eine "
                + "automatische Freigabe für Partnerbehörden trifft, startet offen. Bestehende offene Akten ohne "
                + "Freigabe nach außen sind ebenfalls auf FAP gestellt.", "Akten"),
            Neu("3.2.61-freigabe-oeffnet", "Gibst du eine Akte auf FAP für Partner frei oder schreibst sie öffentlich "
                + "aus, fragt die Seite nach und stuft sie auf Offen. Dasselbe gilt für eine Anordnung aus einer "
                + "Ermittlung.", "Akten"),
            Besser("3.2.62-offen-gekennzeichnet", "In den Listen sind jetzt die offenen Akten gekennzeichnet, weil sie nach "
                + "außen dürfen. FAP ist der Normalfall und hat kein Zeichen mehr.", "Akten"),
            Neu("3.2.63-befoerderungssperre", "Befördern geht nur noch mit einer Beurteilung, die höchstens 14 Tage alt und "
                + "nicht mangelhaft oder ungenügend ist. Das Board und Admins können mit Begründung eine Ausnahme machen.",
                "Personal"),
            Neu("3.2.64-person-fraktion-direkt", "Personen- und Fraktionsakten lassen sich Feld für Feld direkt in der "
                + "Akte bearbeiten, auch Aliasse, Fahrzeuge, Ränge und Bestände, sobald die Leitung das einschaltet.",
                "Bedienung"),
            Fix("3.2.65-person-fraktion-ohne-ueberschreiben", "Wer eine Person oder Fraktion über Bearbeiten speichert, "
                + "überschreibt nicht mehr still, was ein Kollege inzwischen geändert hat. Betroffene Felder werden "
                + "genannt, deine Eingaben bleiben stehen.", "Bedienung"),
            Neu("3.2.66-schnellzugriff-aktionen", "Mit Strg+K meldest du jetzt auch einen Schusswaffengebrauch, trägst eine "
                + "Abmeldung ein, forderst Verpflegung an oder löst einen Einsatzalarm aus. Im Menü steht ein Hinweis darauf.",
                "Bedienung"),
            Besser("3.2.67-termine-aushaenge", "Schwarzes Brett, Kalender, Besprechungen und Präsentationen stehen im Menü "
                + "als ein Eintrag Termine & Aushänge. Auf der Seite wechselst du mit einem Klick.", "Bedienung"),
            Besser("3.2.68-eingang-leitung", "Freigaben, Bewerbungen und Tickets stehen im Menü als ein Eingang mit einer "
                + "gemeinsamen Zahl. Neue Bewerbungen und offene Tickets zählen jetzt mit.", "Bedienung"),
            Fix("3.2.69-archivgrund-laenge", "Beim Archivieren zeigt das Feld für den Grund, wie viel hineinpasst. Ein zu "
                + "langer Grund bricht das Archivieren nicht mehr mit einer unklaren Meldung ab.", "Akten"),
            Fix("3.2.70-hinweisgeber-geschuetzt", "Anonyme Hinweisgeber sind in der Gegenaufklärung noch besser geschützt.",
                "Sicherheit"),
            Neu("3.2.71-beurteilung-anfordern", "Fehlt für eine Beförderung eine frische Beurteilung, forderst du sie mit "
                + "einem Klick an. In der Übersicht der Beurteilungen steht oben, wo eine Beförderung wartet.", "Personal"),
            Neu("3.2.72-weitere-akten-direkt", "Auch Vorgänge, Personengruppen, Parteien und Routen lassen sich Feld für "
                + "Feld direkt in der Akte bearbeiten, sobald die Leitung das einschaltet.", "Bedienung"),
            Fix("3.2.73-weitere-akten-ohne-ueberschreiben", "Wer einen Vorgang, eine Personengruppe, eine Partei oder eine "
                + "Route über Bearbeiten speichert, überschreibt nicht mehr still, was ein Kollege inzwischen geändert hat.",
                "Bedienung"),
            Neu("3.2.74-routen-aktivitaet", "In einer Route trägst du jetzt ein, wie viele Personen gerade dort oder an einer "
                + "Station sind. Die Akte zeigt Verlauf und Stoßzeiten, die Statistik vergleicht alle Routen.", "Akten"),
            Besser("3.2.75-notizen", "Aus den Kommentaren an einer Akte sind Notizen geworden: Der Text steht vorn, Datum und "
                + "Verfasser klein darunter. Alle bisherigen Kommentare sind noch da.", "Akten"),
            Besser("3.2.76-asservate-kassenhinweis", "Die Asservatenkammer weist jetzt darauf hin, dass Schwarzgeld und "
                + "Grüngeld in der Kasse gebucht werden, und führt mit einem Klick dorthin.", "Asservate"),
            Neu("3.2.77-fehlernummer", "Stürzt eine Seite ab, steht dort jetzt eine Nummer. Gib sie weiter, dann lässt "
                + "sich der Fehler schnell finden.", "Bedienung"),
            Neu("3.2.78-bilder-einfuegen", "Bilder fügst du jetzt überall mit Strg+V ein, wo du sie bisher hochladen "
                + "musstest. Klick den Bildbereich an und füge ein.", "Bedienung"),
            Fix("3.2.79-seitenwechsel-ohne-umweg", "Ein Klick auf einen Link öffnet die nächste Seite wieder ohne "
                + "zusätzliche Verzögerung.", "Bedienung"),
            Neu("3.2.80-screenshot-auslesen", "Ein Screenshot vom Kofferraum oder Inventar füllt die Gegenstände in der "
                + "Asservatenkammer aus. Gleiche werden zusammengezählt, du prüfst nur noch.", "Asservate"),
            Neu("3.2.81-beweismittelprotokolle", "An einer Operation hältst du jetzt je Fahrzeug oder Person fest, welche "
                + "Gegenstände gefunden wurden, und lagerst sie mit einem Klick ein.", "Akten"),
            Fix("3.2.82-bibliothek-mehrere-dateien", "Lädst du mehrere Dateien auf einmal in die Bibliothek hoch, kommen "
                + "jetzt alle an. Klappt eine nicht, steht dort, welche.", "Dokumente"),
        ]),
        new("4.0.00", new DateTime(2026, 12, 31), "Ein neues Aussehen",
        [
            Besser("4.0.00-aussehen", "Am Bildschirm sieht alles neu aus: helle Schrift auf dunklem Grund, keine Kacheln und Kästen mehr, und "
                + "auf vielen Seiten zeichnet sich daneben ein Bild aus Punkten.",
                "Bedienung"),
            Besser("4.0.01-kopfzeile", "Das Menü links ist weg. Oben stehen die Bereiche und darunter ihre Seiten, links wählst du, was die "
                + "Seite zeigt. Am Handy öffnest du alles unten über Menü oder oben über Bereiche.",
                "Bedienung"),
            Besser("4.0.02-fussleiste", "Unten stehen jetzt Werkzeuge wie Schnellerfassung, Schusswaffengebrauch melden, Rechte des "
                + "Beschuldigten, FIBI fragen, Favoriten, Hilfe und die Uhr. Ein Klick auf die Uhr blendet die Sekunden ein oder aus.",
                "Bedienung"),
            Besser("4.0.03-profil-meldungen", "Profil, Navigation anpassen und Abmelden liegen oben rechts hinter deinem Namen. Die Glocke heißt "
                + "jetzt Meldungen, und ein laufender Einsatzalarm steht oben in der Kopfzeile.",
                "Bedienung"),
            Besser("4.0.04-hilfe", "Die Hilfe zur Seite, das Handbuch, das Gesetzbuch, die Dienstverordnung, den Funkplan und die "
                + "Bibliothek findest du jetzt unten unter Hilfe.",
                "Bedienung"),
            Besser("4.0.05-dashboard", "Das Dashboard begrüßt dich mit dem, was jetzt wichtig ist. Die weiteren Themen wählst du links, und "
                + "die Ehrungen findest du nun in deinem Profil unter Leistung und Ehrungen.",
                "Bedienung"),
            Besser("4.0.06-akten-ueberblick", "Akten öffnen mit einem Überblick aus Name, wichtigsten Angaben und Themen wie Zuletzt passiert. Die "
                + "Abschnitte stehen links, dort kannst du auch in der Akte suchen.",
                "Akten"),
            Besser("4.0.07-akten-mehr", "Drucken, Löschen und viele andere Knöpfe, die bisher oben an der Akte standen, findest du jetzt "
                + "unter Mehr.",
                "Akten"),
            Besser("4.0.08-listen", "In vielen Listen wählst du links unter Zeigen und Ordnen, was dasteht und in welcher Reihenfolge. "
                + "Spalten wählst du nicht mehr aus, und die Listen der Personen und Fraktionen haben keine Verlaufskurve mehr.",
                "Akten"),
            Neu("4.0.09-personen", "Personen haben jetzt die Abschnitte Aussehen und Bekannte Orte, die Suche der Personenliste findet "
                + "auch danach. Zusammengeführt wird auf einer eigenen Seite neben der Liste.",
                "Akten"),
            Neu("4.0.10-fotos-markieren", "Fotos in Personenakten lassen sich in der großen Ansicht mit Kreis, Pfeil oder Rechteck markieren. "
                + "Das Foto selbst bleibt unverändert.",
                "Akten"),
            Neu("4.0.11-reminder", "Wiedervorlagen heißen jetzt Reminder. Sie haben auf Wunsch eine Uhrzeit, dann kommt die Meldung zur "
                + "Zeit selbst oder 10 Minuten, eine Stunde oder einen Tag vorher. In Discord heißen die Befehle /reminder und "
                + "/meine-reminder.",
                "Bedienung"),
            Besser("4.0.12-agentennamen", "Ein Klick auf den Namen eines Agenten führt an vielen Stellen direkt zu seiner Personalakte.",
                "Personal"),
            Neu("4.0.13-asservatenkammer", "Die Asservatenkammer ist am Rechner ein Raum mit Regalen, durch den du klickst. Als Liste zeigt "
                + "alles untereinander, am Handy siehst du zuerst die Liste.",
                "Asservate"),
            Besser("4.0.14-gesetze-dokumente", "Gesetze stehen als Bücher im Regal und lassen sich durchblättern. Die Dienstverordnung zeigt zuerst, "
                + "was für dich neu ist.",
                "Dokumente"),
            Besser("4.0.15-routen-bewerbungen", "Routen sind nach Kategorien geordnet, wer einen Vorgang leitet, heißt jetzt Vorgangsleitung, und eine "
                + "entschiedene Bewerbung schließt ihren Vorgang von selbst.",
                "Akten"),
            Neu("4.0.16-taskforce-chat", "Deine eigenen Nachrichten im Taskforce-Chat kannst du jetzt ändern. Danach steht bearbeitet "
                + "dabei, und die Führung kann die früheren Fassungen lesen.",
                "Ermittlung"),
            Neu("4.0.17-folien", "Präsentationen haben eine neue Vorlage und zusätzliche Folienarten wie Große Zahl, Zitat und "
                + "Schlussfolie. Der Inhalt deiner Folien bleibt gleich.",
                "Bedienung"),
            Besser("4.0.18-brett-eingestuft", "Am Schwarzen Brett heißt eine Ankündigung jetzt Aushang, und statt zu quittieren bestätigst du ihn. "
                + "Akten mit Freigabestufe nennen wir an vielen Stellen eingestuft statt Verschlusssache.",
                "Bedienung"),
            Besser("4.0.19-einstellungen", "Die Einstellungen haben eine Suche und sind in Bereiche geordnet. Die frei wählbaren Farben der "
                + "Seite gibt es nicht mehr.",
                "Bedienung"),
            Besser("4.0.20-aktivitaeten-archiv", "Aktivitäten (Archiv) steht nicht mehr im Menü. Die alten Einträge findest du weiter über die "
                + "Suche und an der Fraktion.",
                "Bedienung"),
            Besser("4.0.21-oeffentlich", "Die öffentliche Seite ist neu gestaltet, mit Bereichen und Seiten in zwei Zeilen oben. Die "
                + "Startseite zeigt zuerst, was gerade wichtig ist.",
                "Öffentlich"),
            Besser("4.0.22-buergerbereich", "Bürger und Bewerber haben dieselbe neue Gestaltung. Neues zu ihren Anliegen steht für Bürger unter "
                + "Mein Bereich bei Neu für Sie, und die Statusseite der Bewerbung hat keinen Knopf Details mehr.",
                "Öffentlich"),
            Fix("4.0.23-texte-ganz", "Lange Namen, Aktenzeichen und Uhrzeiten werden am Handy und am Rechner seltener abgeschnitten oder "
                + "getrennt.",
                "Bedienung"),
            Besser("4.0.24-bewerbungen", "Eine Bewerbung zeigt auf einen Blick, wo sie steht und was als Nächstes zu tun ist. Das Anschreiben "
                + "liegt daneben und öffnet sich mit einem Klick.",
                "Bewerbungen"),
            Neu("4.0.25-organigramm", "Das Organigramm ist jetzt ein Baum aus Board, Divisions und Departments. Links wählst du einen "
                + "Teil davon aus.",
                "Personal"),
            Besser("4.0.26-wege", "FIB oben links führt jetzt zur öffentlichen Seite. Dort bringt dich der Knopf Dashboard von jeder "
                + "Seite zurück.",
                "Öffentlich"),
            Besser("4.0.27-mitarbeiterseite", "Auf der öffentlichen Seite Mitarbeiter steht nur noch die Führung.", "Öffentlich"),
            Neu("4.0.28-stellen", "Die Administration Division schreibt Stellen jetzt einzeln aus, mit Frist, Aufgaben und "
                + "Anforderungen. Die Karriereseite zeigt alle offenen Stellen.",
                "Bewerbungen"),
            Neu("4.0.29-intern-bewerben", "Auch Agenten im Dienst können sich auf Stellen bewerben, die für sie ausgeschrieben sind.",
                "Bewerbungen"),
            Besser("4.0.30-schalter", "An und aus ist jetzt überall ein Schalter, und lange Auswahlen sind Listen, die alle gleich aussehen. "
                + "Uhrzeiten wählst du mit zwei Klicks oder tippst sie ein.",
                "Bedienung"),
            Besser("4.0.31-nachschlagen", "Nachschlagen steht jetzt oben neben der Suche.", "Bedienung"),
            Besser("4.0.32-lesen", "Die Dienstverordnung liest du in einem Zug von oben bis unten. Dokumente haben mehr Platz für den Text.",
                "Bedienung"),
            Besser("4.0.33-dollar", "Beträge haben das Dollarzeichen jetzt vorn, zum Beispiel $1.250.", "Bedienung"),
            Neu("4.0.34-nachrichten-aendern", "Eigene Nachrichten kannst du jetzt in jeder Unterhaltung ändern. Sie tragen dann bearbeitet, "
                + "und wer mit der Unterhaltung arbeitet, kann die frühere Fassung lesen.",
                "Bedienung"),
            Besser("4.0.35-beziehungsgraph", "Der Beziehungsgraph ordnet sich wieder wie früher an, und Namen liegen nicht mehr übereinander.",
                "Analyse"),
            Neu("4.0.36-drehen", "Bestände und Asservate siehst du jetzt als 3D-Modelle, die du drehen kannst.", "Akten"),
            Besser("4.0.37-handbuch", "Das Handbuch ist neu geschrieben und passt wieder zur Seite.", "Bedienung"),
            Besser("4.0.38-markierungen", "Markierungen auf Fotos bestehen jetzt aus vielen feinen Punkten.", "Bilder"),
            Fix("4.0.39-doa-name", "Das Department DOA heißt jetzt überall Drug Observation Agency.", "Personal"),
            Fix("4.0.40-fraktionsakte-absturz", "Fraktionsakten stürzen beim Öffnen nicht mehr gelegentlich ab.",
                "Akten"),
            Neu("4.0.41-intro", "Zur neuen Seite gibt es ein kurzes Intro mit Ton. Es begrüßt dich beim ersten Besuch, danach findest "
                + "du es unten unter Hilfe.",
                "Bedienung"),
            Neu("4.0.42-logo", "Das FIB hat ein neues Logo in Schwarz-Weiß, passend zum neuen Aussehen.",
                "Bedienung"),
            Besser("4.0.43-druck", "Gedruckte Akten, Ausweise, Fahndungsplakate und Urkunden sehen jetzt aus wie die neue Seite, schwarz auf weiß.",
                "Bedienung"),
            Neu("4.0.44-karriere-film", "Wer die Karriereseite zum ersten Mal öffnet, sieht einen kurzen Film über das FIB. Danach lässt "
                + "er sich dort jederzeit noch einmal ansehen, solange eine Stelle für Bewerber von außen offen ist.",
                "Öffentlich"),
            Besser("4.0.45-bilddatum", "Unter jedem Beweisbild von Routen und Ermittlungen steht jetzt, wann es hinzugefügt wurde.",
                "Akten"),
            Besser("4.0.46-offene-bewerbungen", "Die Bewerbungen zeigen zuerst nur die offenen. Alle anderen findest du links unter Alle "
                + "Bewerbungen.",
                "Bewerbungen"),
            Besser("4.0.47-test-auswahl", "Einen Test weist du einer Bewerbung jetzt direkt über eine Auswahlliste zu, ohne die Seite zu "
                + "wechseln.",
                "Bewerbungen"),
            Fix("4.0.48-logo-im-tab", "Auch der Tab im Browser zeigt jetzt das neue Logo.", "Bedienung"),
            Neu("4.0.49-fibi-ermittlungen", "FIBI kennt jetzt auch deine Ermittlungen und Infiltrationen. Sie liest nur, was du selbst "
                + "öffnen darfst.",
                "Ermittlung"),
            Neu("4.0.50-aussehen-personal", "In der Personalakte lässt sich das Aussehen wählen. Danach zeichnet die Seite Agenten ohne "
                + "Profilbild.",
                "Personal"),
            Fix("4.0.51-antwortfeld", "In Tickets und Hinweisen ist das Antwortfeld jetzt flach und wächst beim Schreiben. So bleibt "
                + "mehr Platz für das Gespräch.",
                "Tickets"),
            Fix("4.0.52-anmeldung-abgelaufen", "Wer bei der Anmeldung zu lange wartet oder sie bei Discord abbricht, landet wieder auf "
                + "der Anmeldeseite und kann es gleich noch einmal versuchen.",
                "Bedienung"),
            Neu("4.0.53-stelle-wechseln", "Eine laufende Bewerbung lässt sich jetzt unter Mehr auf eine andere Stelle verschieben.",
                "Bewerbungen"),
            Besser("4.0.54-eine-bewerbung", "Wer schon eine Bewerbung laufen hat oder gesperrt ist, sieht das jetzt direkt auf der Seite "
                + "jeder Stelle.",
                "Bewerbungen"),
            Besser("4.0.55-zeugen-lesbar", "Zeugen und Beschuldigte stehen jetzt nach Rolle geordnet und mit großem Namen. Darunter "
                + "stehen die ersten zwei Zeilen, ein Klick öffnet den ganzen Text.",
                "Ermittlung"),
            Besser("4.0.56-bewerbung-eine-seite", "Eine Bewerbung steht jetzt auf einer Seite: Angaben, Anschreiben, Überprüfung, Test "
                + "und Entscheidung. Die Nachrichten haben ihre eigene Seite.",
                "Bewerbungen"),
            Besser("4.0.57-weniger-unterseiten", "Akten haben weniger Unterseiten. Was zusammengehört, steht jetzt untereinander.", "Akten"),
            Besser("4.0.58-status-am-ueberblick", "Die Lage einer Person und den Status einer Operation änderst du jetzt mit einem Klick "
                + "darauf. Bearbeiten steht daneben.",
                "Akten"),
            Neu("4.0.59-naechster-fall", "In Bewerbungen, Tickets, Hinweisen und Anträgen führt ein Link gleich zum nächsten offenen Fall.",
                "Bedienung"),
            Besser("4.0.60-hinweis-gespraech", "Das Gespräch mit dem Melder und die Notizen stehen jetzt direkt unter dem Hinweis.",
                "Hinweise"),
            Neu("4.0.61-reminder-erledigt", "Reminder lassen sich direkt in Meine Schicht abhaken.", "Bedienung"),
            Besser("4.0.62-mehr-platz", "Texte und Listen haben am Rechner mehr Platz, das Bild daneben ist etwas schmaler.", "Bedienung"),
            Besser("4.0.63-lange-texte", "Lange Texte zeigen überall nur die ersten zwei Zeilen. Ein Klick darauf öffnet sie in groß.",
                "Bedienung"),
            Besser("4.0.64-platz-fuer-gespraeche", "Gespräche in Tickets, Hinweisen und Bewerbungen sind jetzt deutlich größer.", "Bedienung"),
            Besser("4.0.65-weniger-klicks", "Notizen, Einsatzmeldungen und Aufgaben schreibst du direkt auf der Seite. Vieles, was unter "
                + "Mehr lag, steht jetzt als Knopf daneben.",
                "Bedienung"),
            Neu("4.0.66-und-weitere", "Beim Eintragen von Personen, Beweismitteln, Tatvorwürfen und Stationen hält „Und weitere“ das "
                + "Fenster für den nächsten Eintrag offen.",
                "Bedienung"),
            Besser("4.0.67-schneller-entscheiden", "Tickets und Hinweise übernimmst du direkt aus der Liste. Anträge im Rahmen "
                + "genehmigst du mit einem Klick.",
                "Bedienung"),
            Fix("4.0.68-neuerungen-nummer", "Die Neuerungen zeigen jetzt die genaue Nummer des aktuellen Stands.", "Neuerungen"),
            Fix("4.0.69-bild-folgt", "Auf Seiten mit mehreren Abschnitten folgt das Bild daneben wieder dem Eintrag unter der Maus. "
                + "So leuchten auch die Orte auf der Karte.",
                "Bedienung"),
            Besser("4.0.70-aussehen-zugeklappt", "Das Aussehen ist in Bewerbungen und im Steckbrief zugeklappt, bis du es ändern willst.",
                "Bedienung"),
            Neu("4.0.71-folien-uebergaenge", "Präsentationen haben neun Übergänge zur Auswahl, vom Punkteflug über Einschlag und Bildstörung "
                + "bis zum harten Schnitt, in drei Geschwindigkeiten.",
                "Präsentationen"),
            Neu("4.0.72-folien-gestalten", "Du wählst Farbwelt und Schrift für alle Folien. Einzelne Folien bekommen eigene Farben, eine "
                + "andere Ausrichtung oder ein Hintergrundbild.",
                "Präsentationen"),
            Neu("4.0.73-punkt-fuer-punkt", "Beim Vorführen können die Punkte einer Folie nacheinander erscheinen.", "Präsentationen"),
            Besser("4.0.74-bewerbung-mit-chat", "In einer Bewerbung steht der Chat jetzt neben Anschreiben, Referenzen, Test und "
                + "Entscheidung. Die Sicherheitsüberprüfung hat ihre eigene Seite.",
                "Bewerbungen"),
        ]),
    ];
}
