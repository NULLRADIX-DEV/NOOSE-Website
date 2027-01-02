using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>The office: colleagues, training, meetings and money.</summary>
internal static class PersonnelChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-personal", "personal-und-fuehrung", "Dienststelle",
        "Personal, Ausbildung, Tests, Besprechungen, Kasse und Verpflegung.", "Groups",
        [
            new Article("art-personalakte", "personalakte", "Die Personalakte",
                "Was über einen Agenten festgehalten wird und wer es sieht.",
                """
                <p>Jeder Agent hat eine <strong>Personalakte</strong>. Sie beschreibt einen von uns, eine Personenakte dagegen jemanden,
                über den wir ermitteln. Du öffnest sie unter „Dienststelle“, „Personal“ oder mit einem Klick auf den Namen eines
                Agenten.</p>
                <p>Links stehen die Abschnitte:</p>
                <ul>
                <li>„Laufbahn“: Dienstgrade, Beförderungen, Module, Tests und Beurteilungen.</li>
                <li>„Personal“: Aussehen, Vermerke, Ehrenzeichen, Abzeichen, Freigaben und Versetzungen.</li>
                <li>„Einsatz“: Schusswaffengebrauch und Entführungen.</li>
                <li>„Versorgung“: Finanzierung, Verpflegung und KI-Kontingent.</li>
                <li>„Führung“: Dienstaufsicht und Notizen.</li>
                </ul>
                <p>Deine eigene Akte zeigt dir fast alles. Bei Kollegen siehst du nur, was deine Rechte erlauben. Dienstaufsicht und Notizen
                lesen nur die Führung, die Administration Division und die Aufsicht.</p>
                <p>Unter „Aussehen“ wählst du, wie die Seite dich zeichnet, wenn du kein Profilbild hast. Bei anderen ändern das nur die
                Führung und die Administration Division.</p>
                <p>Belobigungen und Disziplinarmaßnahmen stehen unter „Vermerke“, dienstliche Beurteilungen mit einer Note von 1 bis 5 unter
                „Beurteilungen“.</p>
                """,
                NavKey: "personal"),

            new Article("art-personal-board", "personal-board", "Personal als Liste oder Board",
                "Alle Agenten finden und in Spalten sehen.",
                """
                <p>Unter „Personal“ stehen alle Agenten. „Als Board zeigen“ macht Karten daraus, „Als Liste zeigen“ wieder eine Liste. Die
                Seite merkt sich deine Wahl.</p>
                <p>Auf dem Board wählst du links unter „Spalten nach“, ob nach „Dienstgrad“, „Department“ oder „Abteilung“ sortiert ist.</p>
                <p>Wer den Wert ändern darf, zieht die Karte in eine andere Spalte oder nutzt „Verschieben“ an der Karte. Die Seite fragt
                vorher nach. Der Agent wird danach einmal abgemeldet.</p>
                """),

            new Article("art-organigramm", "organigramm", "Organigramm",
                "Wer führt wen?",
                """
                <p>Das Organigramm findest du bei „Personal“ links. Oben steht das Board of Directors, darunter ID und HRT mit ihren Agenten
                und den besetzten Plätzen. Links wählst du einen „Teil des Hauses“, etwa ein Department oder eine Taskforce. „Ganzes Haus
                zeigen“ führt zurück.</p>
                """,
                NavKey: "organigramm"),

            new Article("art-bestenliste", "bestenliste", "Bestenliste",
                "Punkte für Ermittlungsarbeit und wie sie entstehen.",
                """
                <p>Die Bestenliste findest du bei „Personal“ links. Sie vergleicht Agenten nach Woche, Monat oder insgesamt.</p>
                <p>Punkte bekommt, wer etwas anlegt. Für geschriebenen Text gibt es mehr, je länger, desto weniger je Zeichen und nur bis zu
                einer Grenze. Aufblähen lohnt sich also nicht.</p>
                <table>
                <thead><tr><th>Was du tust</th><th>Punkte</th><th>dazu für Text</th></tr></thead>
                <tbody>
                <tr><td>Operation oder Ermittlung anlegen</td><td>10</td><td>bis 20</td></tr>
                <tr><td>Vorgang anlegen</td><td>5</td><td>bis 10</td></tr>
                <tr><td>Fraktion, Gruppe, Partei oder Route anlegen</td><td>5</td><td>bis 6</td></tr>
                <tr><td>Person anlegen</td><td>3</td><td>bis 4</td></tr>
                <tr><td>Vernehmung</td><td>6</td><td>bis 15</td></tr>
                <tr><td>Dokument</td><td>4</td><td>bis 20</td></tr>
                <tr><td>Dok</td><td>4</td><td>bis 10</td></tr>
                <tr><td>Observation</td><td>3</td><td>bis 8</td></tr>
                <tr><td>Eintrag im Einsatztagebuch</td><td>2</td><td>bis 6</td></tr>
                <tr><td>An einer Operation teilnehmen</td><td>3</td><td></td></tr>
                <tr><td>Eine Operation leiten</td><td>5</td><td></td></tr>
                <tr><td>Einstufung setzen</td><td>3</td><td></td></tr>
                <tr><td>Vorgang lösen</td><td>10</td><td></td></tr>
                <tr><td>Foto hochladen, höchstens fünf je Akte</td><td>2</td><td></td></tr>
                <tr><td>Verknüpfung oder Mitglied eintragen</td><td>1</td><td></td></tr>
                </tbody>
                </table>
                <p>Ergänzt du den Text eines Kollegen, zählt dein Teil für dich. Gelöschte Akten zählen nicht.</p>
                <p>Die Führung ab Deputy Section Chief steht unter „Außer Wertung“ und belegt keinen Platz.</p>
                """,
                NavKey: "bestenliste"),

            new Article("art-dienstausweis", "dienstausweis", "Der Dienstausweis",
                "Ausweis drucken und seine Echtheit prüfen.",
                """
                <p>Jeder aktive Agent mit einer Dienstnummer hat einen Ausweis. Du druckst ihn im Profil unter „Mehr“ mit „Dienstausweis
                drucken“. Er zeigt Foto, Codename, Dienstgrad, Abteilung, Dienstnummer und einen QR-Code. Dein Klarname steht nie
                darauf.</p>
                <p>Wer den Code scannt, liest, ob der Ausweis gilt, wie sein Inhaber heißt und welchen Dienstgrad er hat.</p>
                <p>Das klappt nur, wenn ein Admin die „Dienstausweis-Prüfung“ eingeschaltet hat und du dich im Profil unter
                „Mitarbeiterliste“ zeigst. Sonst antwortet die Seite, als gäbe es die Nummer nicht.</p>
                """,
                RoleplayHtml: """
                <p>Zeig den Ausweis, wenn dich jemand danach fragt. Wer dir nicht glaubt, scannt den Code mit dem Handy.</p>
                """),

            new Article("art-ehrungen", "ehrungen-und-urkunden", "Ehrungen und Urkunden",
                "Kollegen vorschlagen, Ehrenzeichen verleihen und Urkunden drucken.",
                """
                <p><strong>Vorschlagen</strong> darf jeder: in der Personalakte des Kollegen unter „Auszeichnungen“ mit „Für eine Ehrung
                vorschlagen“. Die Administration Division entscheidet.</p>
                <p><strong>Verleihen</strong> dürfen Führung und Administration Division, nie an sich selbst. Welche Ehrenzeichen es gibt,
                steht in den „Einstellungen“ unter „Ehrenzeichen“. Mit „Korrigieren“ und „Aberkennen“ unter „Mehr“ lässt sich eine Ehrung
                ändern oder zurücknehmen.</p>
                <p>Zu jeder Ehrung und jeder Beförderung gibt es eine <strong>Urkunde</strong>. Drucken können sie die Führung und der
                Geehrte. Du wählst vorher, ob Codename oder Klarname darauf steht.</p>
                """,
                RoleplayHtml: """
                <p>Druck die Urkunde vorher aus und übergib sie mit der Medaille bei einem Antreten oder einer Besprechung.</p>
                """,
                Steps:
                [
                    new Step("MilitaryTech", "Ehrenzeichen wählen", "In der Personalakte auf „Ehrenzeichen verleihen“ klicken, Ehrenzeichen und Tag wählen."),
                    new Step("Edit", "Verleihungstext", "Er steht so auf der Urkunde."),
                    new Step("Campaign", "Bekanntgabe", "Wählen, ob es am Schwarzen Brett, in Discord und in den Meldungen des Agenten steht."),
                ]),

            new Article("art-einarbeitung", "einarbeitung-und-probezeit", "Einarbeitung und Probezeit",
                "Pate, Pflichtmodule und das Ende der Probezeit.",
                """
                <p>Mit deiner Freigabe beginnt die Einarbeitung. Dazu gehören die Pflichtmodule, ein <strong>Pate</strong> und eine
                Probezeit, sonst 14 Tage lang. Wie es steht, siehst du in deiner Personalakte unter „Module“.</p>
                <p>Drei Tage vor dem Ende und am Ende erinnert die Seite den Paten und die Führung. Die Führung schließt mit „Probezeit
                abschließen“ ab: „Bestanden“ oder „Nicht bestanden“. Das Ergebnis steht danach unter „Vermerke“.</p>
                <p>Pate und Frist ändern Administration Division und Board mit „Pate oder Frist ändern“.</p>
                """,
                RoleplayHtml: """
                <p>Der Pate nimmt den Neuen mit auf Streife, zeigt ihm die Abläufe und sagt der Führung, wie er sich macht.</p>
                """),

            new Article("art-ausbildung", "ausbildungsmodule", "Ausbildungsmodule",
                "Was du gelernt haben sollst und wer es abhakt.",
                """
                <p>In der Personalakte unter „Module“ stehen die Schulungen, die jeder durchläuft. Hängt an einem Modul ein Dokument, liest du
                es gleich dort.</p>
                <p>Mit „Geschafft“ abhaken dürfen Agenten ab Assistant Special Agent in Charge und die Administration Division.
                „Zurücksetzen“ nimmt einen Haken zurück. Die eigenen Module hakt nur die Administration Division ab.</p>
                <p>Welche Module es gibt, legt die Führung in den „Einstellungen“ unter „Ausbildungsmodule“ fest. Wofür du eines brauchst,
                regelt die „Dienstverordnung“.</p>
                """),

            new Article("art-interne-tests", "interne-tests", "Einen Test ablegen",
                "Zugewiesene Tests starten, abgeben und das Ergebnis lesen.",
                """
                <p>Tests, die du ablegen sollst, stehen unter „Dienststelle“, „Interne Tests“, „Meine Tests“. Gibt es eine Frist, erinnert
                dich die Seite am Tag davor und wenn sie vorbei ist.</p>
                <p>Manche Tests <strong>sperren Seiten</strong>, zum Beispiel die Dienstverordnung. Welche, steht vor dem Start da. Bis zur
                Abgabe bleiben sie zu, auch in einem zweiten Tab, und FIBI antwortet nicht.</p>
                <p>Bei Fragen mit mehreren Antworten bringt jede richtige Punkte, jede falsche zieht welche ab.</p>
                <p>Nach der Korrektur siehst du Punkte, Prozent und ob du bestanden hast. Welche Frage falsch war, siehst du nicht.</p>
                """,
                NavKey: "tests",
                Steps:
                [
                    new Step("PlayArrow", "Starten", "Auf „Test jetzt starten“ klicken. Ab da läuft die Uhr, auch wenn du das Fenster schließt."),
                    new Step("Edit", "Antworten", "Deine Antworten speichern sich von selbst."),
                    new Step("TaskAlt", "Abgeben", "Ist die Zeit vorbei, wird abgegeben, was du bis dahin eingetragen hast."),
                ]),

            new Article("art-besprechungen", "besprechungen", "Besprechungen",
                "Tagesordnung, Anwesenheit und Protokoll.",
                """
                <p>Besprechungen liegen unter „Dienststelle“, „Termine &amp; Aushänge“. Jede hat eine „Tagesordnung“, eine „Anwesenheit“ und
                ein „Protokoll“.</p>
                <p><strong>Kannst du nicht kommen?</strong> Klick unter „Anwesenheit“ auf „Für diese Besprechung abmelden“. Eine Abmeldung für
                den Tag zählt auch.</p>
                <p>Beschließt ihr etwas, hält die Führung es am Punkt mit „Maßnahme festhalten“ als Aufgabe oder Reminder fest. Ein Punkt, der
                offen bleibt, wandert in die nächste Besprechung.</p>
                <p>Vorher lesen nur die Eingeladenen mit. Zwei Stunden nach dem Ende kann jeder Agent Tagesordnung und Protokoll
                nachlesen.</p>
                """,
                NavKey: "besprechungen"),

            new Article("art-praesentationen", "praesentationen", "Präsentationen",
                "Folien anlegen und live vorführen.",
                """
                <p>Präsentationen liegen unter „Dienststelle“, „Termine &amp; Aushänge“. Beim Anlegen wählst du, wer sie sehen darf: alle
                Agenten, eine Gruppe oder nur Eingeladene. Du selbst und die Führung sehen sie immer.</p>
                <p><strong>Gestalten:</strong> Im Editor wählst du unter „Alle Folien“ Farbwelt, Schrift, Übergang und Tempo. Unter „Aussehen“
                bekommt eine einzelne Folie eigene Farben, einen eigenen Übergang und eine andere Ausrichtung. Hinter Folien ohne
                eigenes Bild passt ein Hintergrundbild.</p>
                <p><strong>Zuschauen:</strong> Läuft gerade eine Vorführung, steht oben auf der Seite ein Hinweis. Ein Klick bringt dich
                hinein.</p>
                <p><strong>Vorführen:</strong> Du blätterst mit den Pfeiltasten und siehst deine Notizen und die nächste Folie. Bei „Alle folgen
                mir“ sehen alle deine Folie, bei „Frei blättern“ blättert jeder selbst. Mit „Agenten einladen“ holst du jemanden nur für diese
                Vorführung dazu. Steht eine Folie auf „Punkt für Punkt“, holt jeder Druck auf „Weiter“ den nächsten Punkt.</p>
                <p>Unter „Akten“ hängst du die Präsentation an einen Vorgang, eine Person oder eine Besprechung.</p>
                """,
                NavKey: "praesentationen",
                Steps:
                [
                    new Step("Add", "Anlegen", "Auf „Neue Präsentation“ klicken, Titel eintragen und wählen, wer sie sehen darf."),
                    new Step("Slideshow", "Folien füllen", "Mit „Folie hinzufügen“ eine Vorlage wählen und den Text schreiben."),
                    new Step("CoPresent", "Vorführen", "Auf „Vorführen“ klicken. Wer online ist und sie sehen darf, bekommt Bescheid."),
                ]),

            new Article("art-google-import", "google-import", "Aus Google übernehmen",
                "Präsentationen aus Google Slides und Dokumente aus Google Docs.",
                """
                <p>Liegt etwas schon bei Google, holst du es mit „Aus Google Slides importieren“ oder in der Bibliothek mit „Aus Google holen“.
                Dafür gibt es drei Wege:</p>
                <ul>
                <li><strong>Link:</strong> In Google muss die Datei für jeden mit dem Link offen sein.</li>
                <li><strong>Anmeldung bei Google:</strong> Du wählst die Datei selbst aus. Das FIB liest nur diese eine.</li>
                <li><strong>Datei:</strong> In Google herunterladen, Präsentationen als PDF und Dokumente als gezippte Webseite, und hier
                hochladen.</li>
                </ul>
                <p>Folien sehen danach aus wie in Google, nur ohne Animationen und Videos. Ändern kannst du sie in Google und holst dann mit
                „Aktualisieren“ die neue Fassung. Deine Notizen bleiben.</p>
                <p>Ein Dokument kommt als Original oder als bearbeitbare Kopie. Beim Original änderst du den Text in Google, die Kopie
                bearbeitest du hier. Aus einem Original machst du später eine Kopie, zurück geht es nicht.</p>
                """),

            new Article("art-kasse", "kasse", "Die Kasse",
                "Schwarzgeld und Grüngeld buchen.",
                """
                <p>Unter „Dienststelle“, „Kasse“ gibt es zwei Konten: „Schwarzgeld“ und „Grüngeld“. Der Stand ergibt sich aus den Buchungen und
                darf nie unter null fallen.</p>
                <ul>
                <li><strong>Einzahlen</strong> darf jeder Agent.</li>
                <li><strong>Auszahlen</strong> darfst du ab Senior Special Agent, immer auf deinen eigenen Namen.</li>
                <li><strong>Den Stand setzen</strong>, für jemand anderen buchen und Buchungen ändern darf nur die Führung.</li>
                </ul>
                <p>Was ihr oft bucht, legt die Führung unter „Vorlagen“ an. „Aus Vorlage“ bucht es dann in zwei Klicks.</p>
                """,
                NavKey: "kasse",
                Steps:
                [
                    new Step("AccountBalanceWallet", "Konto wählen", "Links „Schwarzgeld“ oder „Grüngeld“ öffnen und auf „Buchung eintragen“ klicken."),
                    new Step("Edit", "Betrag", "Art und Betrag eintragen, zum Beispiel $1.250, und wofür."),
                ]),

            new Article("art-finanzierungen", "finanzierungen", "Finanzierungen",
                "Geld für Ausrüstung beantragen.",
                """
                <p>Unter „Dienststelle“, „Finanzierungen“ beantragst du Geld für Ausrüstung. Was es gibt und wie viel das FIB zahlt, steht im
                „Katalog“.</p>
                <p>Du hast ein <strong>Budget im Monat</strong>. Wie hoch es ist, hängt an Division und Dienstgrad. Was noch übrig ist, siehst du
                unter „Meine Anträge“. Es ist kein Gehalt, sondern ein Rahmen für Anträge.</p>
                <p>Hast du etwas vergessen, nimm am Antrag „Etwas nachreichen“. „Zurückziehen“ beendet ihn, solange niemand entschieden hat. Du
                bekommst Bescheid, wenn die Führung entscheidet.</p>
                """,
                NavKey: "finanzierungen",
                Steps:
                [
                    new Step("Add", "Neuer Antrag", "Positionen suchen und hinzufügen."),
                    new Step("Edit", "Wofür", "Kurz begründen. Die Führung soll nicht nachfragen müssen."),
                    new Step("Send", "Antrag stellen", "Den Stand siehst du unter „Meine Anträge“."),
                ]),

            new Article("art-verpflegung", "verpflegung", "Verpflegung",
                "Essen und Trinken aus der Asservatenkammer anfordern.",
                """
                <p>Unter „Dienststelle“, „Verpflegung“ forderst du mit „Neue Anforderung“ Essen und Getränke an. Die Führung entscheidet und kann
                Mengen kürzen. Ausgeben darf ab Senior Special Agent.</p>
                <p>Für Essen und Trinken gibt es je ein <strong>Wochenlimit</strong>. Die Woche beginnt am Montag. Was dir noch zusteht, siehst du
                unter „Meine Anforderungen“.</p>
                <p>Ausgegebenes geht vom Bestand der Asservatenkammer ab. Ist zu wenig da, lässt sich nichts ausgeben.</p>
                """,
                NavKey: "verpflegung"),
        ]);
}
