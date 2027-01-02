using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>The work itself: cases, operations, surveillance, analysis.</summary>
internal static class InvestigationChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-ermitteln", "ermitteln", "Ermitteln",
        "Vorgänge, Einsätze, Taskforces, Ermittlungen, Asservate und die Auswertung.", "Radar",
        [
            new Article("art-ebenen", "die-vier-ebenen", "Vorgang, Operation oder Taskforce?",
                "Welche Akte du wofür anlegst.",
                """
                <ul>
                <li><strong>Vorgang</strong>: ein Fall, der mehrere Akten zusammenfasst. Er hat Anfang und Ende.</li>
                <li><strong>Operation</strong>: ein einzelner Einsatz mit Ort, Zeit und Ergebnis.</li>
                <li><strong>Taskforce</strong>: ein Team mit einem Auftrag.</li>
                <li><strong>Ermittlung</strong>: die gemeinsame Akte mit der DoJ für ein Strafverfahren.</li>
                </ul>
                <p>Kurz: Ein Fall ist ein Vorgang, ein Termin eine Operation, eine Gruppe Kollegen eine Taskforce.</p>
                """,
                DiagramKey: "akten-ebenen"),

            new Article("art-vorgaenge", "vorgaenge", "Vorgänge",
                "Eine Stelle, an der der ganze Fall steht.",
                """
                <p>Ein Vorgang bündelt andere Akten. Unter „Akten“, „Vorgänge“ legst du ihn mit „Neuer Vorgang“ an. Alles, was dazu
                gehört, steht im Abschnitt „Inhalt“, nach Art geordnet.</p>
                <p>Der Status heißt „Offen“, „In Bearbeitung“, „Ruht“, „Abgeschlossen“ oder „Archiviert“. Wartet ihr auf etwas, nimm
                „Ruht“ statt abzuschließen.</p>
                <p>Unter „Agenten“ steht, wer daran arbeitet und wer die „Vorgangsleitung“ hat.</p>
                """,
                NavKey: "vorgaenge"),

            new Article("art-operationen", "operationen", "Operationen",
                "Der Einsatz von der Planung bis zum Bericht.",
                """
                <p>Eine Operation ist ein einzelner Einsatz: ein Zugriff, eine Durchsuchung, eine Beobachtungsfahrt. Sie steht auf
                „Geplant“, „Laufend“, „Abgeschlossen“ oder „Abgebrochen“.</p>
                <p>Im „Einsatztagebuch“ schreibt ihr währenddessen kurze Meldungen. Wer die Akte offen hat, sieht sie sofort. Schreiben
                dürfen die Zugeteilten, das HRT und die Führung. Nach dem Ende heißen neue Zeilen Nachtrag. „In Ablauf übernehmen“
                macht aus dem Tagebuch den Text für den Bericht.</p>
                <p>Die Operation ist zugleich euer <strong>Einsatzbericht</strong>, auch bei der Lage einer anderen Behörde. Dafür gibt
                es in den „Stammdaten“ das Feld „Legitimation“. „Drucken“ gibt den fertigen Bericht aus, leere Felder fallen weg.
                Wann ein Bericht fällig ist, regelt die „Dienstverordnung“.</p>
                <p>Schnell geht es unten mit „Schnellerfassung“, „Einsatz“.</p>
                """,
                NavKey: "operationen",
                Steps:
                [
                    new Step("AddCircle", "Anlegen", "Unter „Ermittlung & Einsatz“, „Operationen“ auf „Neue Operation“ klicken. Titel, Ort und Beginn reichen."),
                    new Step("Group", "Agenten zuteilen", "Im Abschnitt „Agenten“. Nur wer dort steht, erscheint im Bericht."),
                    new Step("Hub", "Beteiligte eintragen", "Unter „Beziehungen“ mit „Beteiligten hinzufügen“ die Fraktion und die Personen mit ihrer Rolle."),
                    new Step("PlayArrow", "Starten", "Im „Überblick“ auf den Status klicken und „Laufend“ wählen."),
                    new Step("ListAlt", "Mitschreiben", "Im „Einsatztagebuch“ oder mit „Meldung schreiben“ Lage, Anforderungen und Ergebnisse eintragen."),
                    new Step("Description", "Abschließen", "Ergebnis eintragen und den Status auf „Abgeschlossen“ setzen."),
                ]),

            new Article("art-beweisprotokolle", "beweisprotokolle", "Beweisprotokolle",
                "Festhalten, was ihr bei einem Einsatz gefunden habt.",
                """
                <p>In einer Operation legst du unter „Beweisprotokolle“ je Fahrzeug oder Person ein Protokoll an: Gegenstände, Geld,
                Bilder und wer es gesichert hat.</p>
                <p>Gehört das Kennzeichen zu einer Personenakte, schlägt die Seite die Person als Halter vor.</p>
                <p>Geld wird hier nur festgehalten. Gebucht wird es in der „Kasse“. Liegt das Protokoll in der Kammer, sind Gegenstände
                und Geld gesperrt.</p>
                <p>Partnerbehörden sehen diese Protokolle nicht.</p>
                """,
                Steps:
                [
                    new Step("Add", "Protokoll anlegen", "Im Abschnitt „Beweisprotokolle“ auf „Protokoll anlegen“ klicken und Fahrzeug oder Person angeben."),
                    new Step("Image", "Screenshots auslesen", "Bilder vom Kofferraum oder Inventar anhängen, auch mit Strg+V, und auf „Auslesen“ klicken."),
                    new Step("FactCheck", "Vergleichen", "Die Liste mit dem Bild vergleichen und speichern."),
                    new Step("Inventory2", "Einlagern", "„In Asservatenkammer einlagern“ öffnet einen fertig ausgefüllten Eintrag."),
                ]),

            new Article("art-einsatzalarme", "einsatzalarme", "Einsatzalarme",
                "Agenten kurzfristig rufen und sehen, wer kommt.",
                """
                <p>Ein Einsatzalarm meldet sich bei jedem Gerufenen auf der Seite, in Discord und auf dem Handy. Er lässt sich nicht
                stummschalten. Wer heute abgemeldet ist, wird nicht gerufen.</p>
                <p><strong>Antworten:</strong> Im Balken oben steht „Komme“ und „Komme nicht“. Du kannst die Antwort ändern, solange der
                Alarm läuft.</p>
                <p><strong>Auslösen</strong> darf die Führung. Alle anderen nur bei Gefahr im Verzug und mit Begründung, die Führung
                erfährt es sofort.</p>
                <p>Der Alarm endet von selbst nach der eingestellten Zeit, höchstens nach 120 Minuten, oder mit „Beenden“. Danach macht
                „Operation daraus machen“ eine laufende Operation daraus. Wer zugesagt hat, ist dort schon eingetragen.</p>
                <p>HRT und Führung können einen Alarm als „Verschlusssache“ auslösen. Er erreicht dann nur sie.</p>
                <p>Für Übungen und andere feste Termine sendet die Führung mit „Ping senden“ eine Einladung mit Datum und Uhrzeit.</p>
                """,
                NavKey: "einsatzalarme",
                Steps:
                [
                    new Step("NotificationsActive", "Alarm auslösen", "Unter „Ermittlung & Einsatz“, „Einsatzalarme“ auf „Alarm auslösen“ klicken."),
                    new Step("Edit", "Lage", "In einem Satz: Was ist los, und wofür braucht ihr Leute? Den Ort dazu."),
                    new Step("Group", "Wen", "Alle Agenten oder nur ID oder HRT. Das Board kommt nur bei allen."),
                    new Step("Replay", "Nachhaken", "„Offene nochmal rufen“ erinnert einmal, wer noch nicht geantwortet hat."),
                ]),

            new Article("art-taskforces", "taskforces", "Taskforces",
                "Ein Team mit Auftrag, Genehmigung und eigenem Chat.",
                """
                <p>Eine Taskforce wird beantragt und von der Führung genehmigt. Sie sehen nur die Zugeteilten, die Führung und die
                Aufsicht. Für alle anderen gibt es sie nicht, auch nicht in der Suche.</p>
                <p>Im „Chat“ schreiben nur die Zugeteilten. Wie viele Nachrichten du noch nicht kennst, steht in der Liste und am
                Abschnitt. Eigene Nachrichten kannst du ändern, sie tragen dann „bearbeitet“.</p>
                <p>Wer leitet, steht unter „Agenten“ als Rolle: „Chefermittler“, „ID-Lead“ oder „HRT-Lead“.</p>
                <p>Eine Taskforce ist innerbehördlich oder überbehördlich. Bei der zweiten trägst du ein, welche Partnerbehörden
                mitarbeiten. Nur dann können sie an euren Ermittlungen teilnehmen, die unter „Ermittlungen“ liegen.</p>
                """,
                NavKey: "taskforces",
                Steps:
                [
                    new Step("Add", "Beantragen", "Unter „Ermittlung & Einsatz“, „Taskforces“ auf „Neue Taskforce“ klicken, Name und Zweck eintragen."),
                    new Step("HowToReg", "Genehmigen lassen", "Die Führung entscheidet. Bis dahin steht sie auf „Beantragt“."),
                    new Step("Group", "Agenten zuteilen", "Im Abschnitt „Agenten“ mit „Agent zuteilen“, dann mit „Rolle setzen“ die Leitung festlegen."),
                ]),

            new Article("art-ermittlungen", "ermittlungen", "Ermittlungen",
                "Die gemeinsame Akte mit der DoJ für ein Strafverfahren.",
                """
                <p>Eine Ermittlung führen FIB und DoJ zusammen. Links stehen ihre Bereiche, von „Tat und Vorwurf“ und „Zeugen &amp;
                Beschuldigte“ über „Beweismittel“ und „Vernehmungen“ bis „Anordnungen“ und „Beteiligte &amp; Zugriff“.</p>
                <p><strong>Nur Beteiligte sehen sie</strong>, dazu die Leitung der Taskforce, die Führung und die Aufsicht. Für jeden
                Beteiligten legst du je Bereich fest: „Keine“, „Lesen“ oder „Bearbeiten“. Einen einzelnen Eintrag schränkst du mit
                „Sichtbarkeit ändern“ weiter ein.</p>
                <p>Sie taucht deshalb nicht in der Suche auf, und FIBI liest dir nur vor, was du selbst öffnen darfst. In Texten kannst du sie und ihre Einträge mit
                <strong>@</strong> erwähnen, zu sehen ist das nur für Beteiligte.</p>
                <p>Ohne Taskforce bleibt die Akte beim FIB, Partner lassen sich dann nicht beteiligen. Eine Excel-Akte der DoJ holst du
                mit „Aus Excel übernehmen“ herein und prüfst sie vor dem Anlegen.</p>
                <p>Schleust ihr jemanden in eine Fraktion ein, wähle als Art „Infiltration“. Sie funktioniert genauso und hat eine
                eigene Liste.</p>
                """,
                NavKey: "ermittlungen",
                Steps:
                [
                    new Step("Groups", "Taskforce vorbereiten", "Sie muss überbehördlich sein und die beteiligten Behörden nennen."),
                    new Step("NoteAdd", "Anlegen", "In der Taskforce unter „Ermittlungen“ auf „Neue Ermittlung“ klicken."),
                    new Step("ManageAccounts", "Beteiligen", "Unter „Beteiligte & Zugriff“ mit „Beteiligen“ Agenten, Partner und Einheiten eintragen."),
                    new Step("Edit", "Füllen", "Personen, Beweismittel und Vernehmungen eintragen. Offenes steht unter „To-Do“."),
                ]),

            new Article("art-anordnungen", "anordnungen", "Anordnungen",
                "Durchsuchung, Beschlagnahme, Festnahme: beantragen, unterzeichnen, vorzeigen.",
                """
                <p>Eine Anordnung ist das Papier, das du im Einsatz vorzeigst. Sie gilt erst, wenn sie unterschrieben ist, und läuft von
                selbst ab. Die Führung kann sie vorher aufheben.</p>
                <p>Unterschreiben darf die Führung, bei einer Ermittlung auch der eingetragene Staatsanwalt. Eine Unterschrift reicht,
                nur nie auf dem eigenen Antrag.</p>
                <p>Auf dem Papier stehen Person, Gegenstand, Rechtsgrundlage und Gültigkeit. Deine Begründung bleibt intern.</p>
                <p>Mit dem <strong>QR-Code</strong> prüft jeder, ob das Papier noch gilt. Die Prüfseite nennt nur Art, Aktenzeichen,
                Gültigkeit und Unterschrift. Ein Admin schaltet sie in den „Einstellungen“ unter „Module und Not-Aus“ ein.</p>
                """,
                RoleplayHtml: """
                <p>Ein abgelaufenes oder aufgehobenes Papier ist wertlos, und ein Anwalt darf das bemerken. Prüf es, bevor du
                losfährst.</p>
                """,
                NavKey: "anordnungen",
                Steps:
                [
                    new Step("Approval", "Beantragen", "In der Personenakte unter „Unterlagen“, am Vorgang oder in der Ermittlung unter „Anordnungen“ auf „Anordnung beantragen“ klicken."),
                    new Step("Edit", "Ausfüllen", "Art, Gegenstand, mindestens einen Paragrafen, Begründung und Gültigkeit angeben."),
                    new Step("HowToReg", "Unterzeichnen lassen", "Eine andere Führungskraft klickt auf „Unterzeichnen“. Du bekommst Bescheid."),
                    new Step("Print", "Drucken", "Auf der Anordnung unter „Mehr“ die „Druckansicht“ öffnen."),
                ]),

            new Article("art-observationen", "observationen", "Observationen",
                "Eine Beobachtung festhalten: wer, wann, wo, was.",
                """
                <p>Du trägst sie in der Personenakte unter „Orte“ mit „Überwachung eintragen“ ein. Alle Beobachtungen stehen unter
                „Fahndung &amp; Überwachung“, „Observationen“.</p>
                <p>Schreib auf, was du gesehen hast. „Traf sich um 21:40 vor dem Lager mit zwei Unbekannten“ ist eine Beobachtung.
                „Übergabe von Ware“ ist ein Schluss daraus und gehört in das Feld „Ergebnis / Folgerung“.</p>
                """),

            new Article("art-doks", "doks", "Doks",
                "Das Protokoll einer Vernehmung oder Maßnahme.",
                """
                <p>Ein Dok hält fest, was bei einer Vernehmung oder einem Zugriff geschehen ist. Du legst es in der Personenakte unter
                „Doks“ mit „Neues Dok“ an. Gibt es die Person noch nicht, geht es auch unter „Fahndung &amp; Überwachung“,
                „Vernehmungen“: Beim Speichern entsteht ihre Akte.</p>
                <p>Der Ausgang ist „Läuft noch“, „Offiziell entlassen“, „Amnestie-Spritze“ oder „Erschossen“. Er zählt in den
                Bedrohungs-Score.</p>
                <p>Lesen darf es, wer die Personenakte lesen darf.</p>
                """),

            new Article("art-informanten", "informanten", "Informanten",
                "Vertrauliche Quellen und ihre Treffen.",
                """
                <p>Unter „Ermittlung &amp; Einsatz“, „Informanten“ steht, wer uns berichtet, wer ihn führt und wie zuverlässig er ist.
                Jeder interne Agent darf damit arbeiten, Partnerbehörden sehen nichts davon.</p>
                <p>Informanten haben hier keinen Decknamen. Verknüpfe sie mit ihrer Personenakte, wenn es eine gibt.</p>
                <p>Trag jedes Gespräch bald mit „Treffen eintragen“ ein. Eine einzelne Meldung ohne Vorgeschichte lässt sich schwer
                einordnen. Fliegt eine Quelle auf, setz sie auf „Verbrannt“.</p>
                """,
                NavKey: "informanten"),

            new Article("art-entfuehrungen", "entfuehrungen", "Entführungen",
                "Wenn ein Agent des FIB in fremde Hände gerät.",
                """
                <p>Hier hältst du fest, wer den Agenten entführt hat, wie es ausging und vor allem, was die Gegenseite jetzt weiß.</p>
                <p>Akten, deren Inhalt verraten sein kann, markierst du als <strong>kompromittiert</strong>. Wer sie öffnet, sieht das
                sofort. Alle betroffenen stehen links unter „Kompromittierte Akten“. Ist die Gefahr vorbei, setzt du sie mit „Wieder
                als normal einstufen“ zurück.</p>
                <p>Melde es auch, wenn scheinbar nichts passiert ist.</p>
                """,
                NavKey: "entfuehrungen",
                Steps:
                [
                    new Step("Add", "Neue Entführung", "Unter „Ermittlung & Einsatz“, „Entführungen“ auf „Neue Entführung“ klicken und Agent und Täter wählen."),
                    new Step("Schedule", "Wann und wo", "Zeit, Ort und Ausgang eintragen."),
                    new Step("Warning", "Abfluss", "Angeben, was verraten wurde, und die betroffenen Akten markieren."),
                ]),

            new Article("art-asservate", "asservatenkammer", "Asservatenkammer",
                "Sichergestellte Gegenstände ein- und auslagern.",
                """
                <p>Die Kammer ist am Rechner ein <strong>Raum mit Regalen</strong>. Klick auf ein Regal und dann auf einen Gegenstand:
                Du siehst ihn als Modell, das du mit der Maus drehst, dazu Bestand und letzte Bewegungen. „Als Liste“ zeigt alles
                untereinander, „Als Raum zeigen“ führt zurück.</p>
                <p>Einlagern darf jeder Agent. <strong>Herausnehmen</strong> bucht erst ein Senior Special Agent. Ändern und löschen
                kann nur die Führung.</p>
                <p>Der Bestand ergibt sich aus den Buchungen. Sie stehen links unter „Ein- und Auslagerungen“. Ein ganzes Regal räumt
                die Führung unter „Mehr“.</p>
                <p>Geld gehört nicht hierher, das buchst du in der „Kasse“.</p>
                """,
                NavKey: "asservatenkammer",
                Steps:
                [
                    new Step("Add", "Neuer Eintrag", "Einlagern oder herausnehmen wählen und angeben, wem die Gegenstände gehören."),
                    new Step("PersonAdd", "Noch keine Akte?", "Bei „Personenakte“ kannst du gleich eine neue anlegen."),
                    new Step("Image", "Screenshot auslesen", "Bis zu fünf Bilder einfügen und auf „Auslesen“ klicken. FIBI füllt die Liste."),
                    new Step("FactCheck", "Vergleichen", "Liste und Bild vergleichen und auf „Übernehmen“ klicken."),
                    new Step("Save", "Eintrag anlegen", "Erst jetzt ist gebucht."),
                ]),

            new Article("art-graph", "beziehungsgraph", "Beziehungsgraph",
                "Verbindungen als Netz.",
                """
                <p>Unter „Analyse“, „Beziehungsgraph“ siehst du Akten als Zeichen und ihre Verbindungen als Linien. Links wählst du
                „Ganzes Netz“ oder „Umfeld einer Akte“ und welche Arten du sehen willst. Aus einer Akte führt „Im Beziehungsgraph
                anzeigen“ hierher.</p>
                <ul>
                <li>Das Mausrad ändert den Ausschnitt, Ziehen verschiebt ihn.</li>
                <li>Ein Klick auf ein Zeichen zeigt eine Vorschau, ein Doppelklick öffnet die Akte.</li>
                <li>„Frei anordnen“ hält das Netz an, dann ziehst du die Zeichen selbst zurecht.</li>
                <li>„Weg finden“ zeigt, wie zwei Akten zusammenhängen.</li>
                <li>„Schlüsselfiguren“ hebt hervor, über wen viele Wege laufen.</li>
                <li>„Ansicht speichern“ merkt sich deine Anordnung, „Als Bild speichern“ lädt sie herunter.</li>
                </ul>
                <p>„Zeichen erklären“ sagt, was die Formen und Linien bedeuten.</p>
                <p>Findest du etwas, halte es mit „Verknüpfen“ fest.</p>
                """,
                NavKey: "graph"),

            new Article("art-score", "bedrohungs-score", "Der Bedrohungs-Score",
                "Eine Zahl von 0 bis 100 und was sie aussagt.",
                """
                <p>Die Seite berechnet für jede Person und jede Fraktion einen Wert aus dem, was in der Akte steht: Einsätze, Doks,
                Observationen, Größe, Konflikte und Bündnisse. Frisches zählt mehr als Altes. Die Einstufung setzt einen
                Mindestwert.</p>
                <p>Du findest ihn bei Personen unter „Gefahr“ und bei Fraktionen unter „Stammdaten“, mit allen Gründen und dem Verlauf. „Wie sicher ist der Wert?“ sagt, wie
                vollständig die Akte ist.</p>
                <p>Ein niedriger Wert heißt nicht ungefährlich. Er heißt oft nur, dass wir wenig aufgeschrieben haben.</p>
                <p>Die gefährlichsten Fraktionen stehen auch auf einer Liste in Discord. Ab welchem Wert, stellt die Führung in den
                „Einstellungen“ unter „Discord-Kanäle“ ein.</p>
                """,
                DiagramKey: "ehk-score"),

            new Article("art-ermittlungshinweise", "ermittlungshinweise", "Ermittlungshinweise",
                "Was der Seite an euren Akten auffällt.",
                """
                <p>Unter „Analyse“, „Ermittlungshinweise“ sammelt die Seite vier Sorten von Spuren:</p>
                <ul>
                <li>„Verbindungen“: Zwei Personen haben gemeinsame Kontakte, sind aber nicht verknüpft.</li>
                <li>„Konflikte“: Ein Streit zwischen Gruppen ist neu.</li>
                <li>„Veraltete Einstufungen“: Eine hoch eingestufte Akte hat seit über 30 Tagen niemand angefasst.</li>
                <li>„Dubletten“: Zwei Akten gehören vielleicht zur selben Person.</li>
                </ul>
                <p>Das sind Vorschläge. Mit „Verknüpfen“ übernimmst du einen, mit „Ignorieren“ verschwindet er für immer. Dubletten führt
                die Führung mit „Zusammenführen“ zusammen.</p>
                """,
                NavKey: "hinweise"),
        ]);
}
