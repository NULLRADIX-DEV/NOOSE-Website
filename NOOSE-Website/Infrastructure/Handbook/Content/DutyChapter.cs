using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Chapter five: the everyday running of the office.</summary>
internal static class DutyChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-dienstbetrieb", "dienstbetrieb", "Dienstbetrieb",
        "Aufgaben, Kalender, Besprechungen, Abmeldungen, Brett, Dienstverordnung und Benachrichtigungen.", "EventNote",
        [
            new Article("art-aufgaben", "aufgaben", "Das Aufgaben-Board",
                "To-dos der Dienststelle als Tafel - sichtbar für alle.",
                """
                <p>Das <strong>Aufgaben-Board</strong> zeigt die To-dos der Dienststelle in Spalten:
                <em>Offen</em>, <em>In Arbeit</em>, <em>Erledigt</em>, <em>Verworfen</em>. Du verschiebst eine
                Karte per Ziehen von einer Spalte in die nächste.</p>
                <p>Eine Aufgabe hat einen Zuständigen, eine Frist und eine Priorität. Wird die Frist fällig,
                bekommt der Zuständige eine Benachrichtigung.</p>
                <p>Normalerweise sehen <strong>alle</strong> Agenten alle Aufgaben - das ist der Sinn einer
                Tafel. Wenn eine Aufgabe das nicht verträgt, setzt du den Schalter
                <strong>eingeschränkt</strong>: dann sehen sie nur die Zugeteilten, der Ersteller und die
                Führung.</p>
                """,
                NavKey: "aufgaben"),

            new Article("art-kalender", "kalender", "Kalender",
                "Termine der Behörde in der Monatsansicht.",
                """
                <p>Der <strong>Kalender</strong> zeigt die Termine der Dienststelle - Einsätze, Besprechungen,
                Schulungen, Fristen. Du legst einen Termin direkt im Kalender an, indem du auf einen Tag
                klickst.</p>
                <p>Jeder Termin hat eine <strong>Kategorie</strong> (die die Farbe bestimmt), eine
                Sichtbarkeitsstufe und einen Status. Termine, die aus anderen Bereichen kommen - Operationen,
                Besprechungen, Wiedervorlagen - erscheinen automatisch mit.</p>
                <p>Achte auf die Sichtbarkeit. Ein Termin, der die ganze Dienststelle betrifft, sollte auch für
                sie sichtbar sein; ein Zugriff, der noch geheim ist, nicht.</p>
                """,
                NavKey: "kalender"),

            new Article("art-kalender-abo", "kalender-abo", "Kalender-Abo für das Handy",
                "Dein Kalender als privater Link für Google, Apple oder Outlook - und was dabei die Seite verlässt.",
                """
                <p>Mit dem <strong>Kalender-Abo</strong> stehen deine Termine auch auf dem Handy. Du legst den Link
                in deinem <em>Profil</em> unter <em>Kalender-Abo</em> mit <em>Link erstellen</em> an und trägst ihn in
                deiner Kalender-App als Kalender per Link ein (bei Google <em>Per URL</em>, bei Apple
                <em>Abonnierten Kalender hinzufügen</em>). Die App holt die Einträge dann selbst ab, meist einmal die
                Stunde.</p>
                <p>Im Abo stehen deine Termine, die Besprechungen, deine fälligen Aufgaben, deine Wiedervorlagen,
                deine Abmeldungen und die Operationen, soweit du sie auch im <em>Kalender</em> siehst, von 30 Tagen
                zurück bis 180 Tage voraus. Abgesagte oder erledigte Einträge fehlen. Observationen, Personen-Doks,
                Fraktions-Aktivitäten und die Abmeldungen anderer stehen nie darin.</p>
                <p><strong>Der Link ist ein Schlüssel.</strong> Wer ihn kennt, sieht deinen Kalender, ohne sich
                anzumelden. Er steht nur im Moment des Erstellens auf der Seite; gespeichert wird er nicht, nur ein
                Fingerabdruck davon. Ist er verloren oder weitergegeben, erzeugst du mit <em>Neuen Link erzeugen</em>
                einen neuen, der alte hört sofort auf zu gelten. <em>Widerrufen</em> beendet das Abo ganz. Wirst du
                gesperrt oder verlässt du die Behörde, hört der Link von selbst auf zu gelten. Jeder Abruf landet,
                höchstens einmal je halbe Stunde, im Zugriffsprotokoll.</p>
                <p><strong>Das Abo verlässt die Seite.</strong> Deine Kalender-App speichert die Einträge bei ihrem
                Anbieter, zum Beispiel Google oder Apple, und das FIB kann sie dort nicht mehr zurückholen. Deshalb
                heißen Operationen und Wiedervorlagen im Abo nur <em>Operation</em> und <em>Wiedervorlage</em>, ohne
                Namen und ohne Akte. Termine, Besprechungen und Aufgaben tragen ihren Titel: schreibe dort nichts
                hinein, was nicht auf ein Handy gehört, oder schalte <em>Titel im Abo neutral halten</em> ein, dann
                steht nur <em>Termin</em>, <em>Besprechung</em> und <em>Aufgabe fällig</em> in der App. Teamleitungen
                und Partnerbehörden haben kein Abo.</p>
                """,
                RoleplayHtml: """
                <p>Im Rollenspiel ist das dein Diensthandy: es erinnert dich an die Besprechung, auch wenn du gerade
                nicht auf der Seite bist. Was auf dem Handy steht, kann auch jemand lesen, der es in die Hand
                bekommt, also keine Klarnamen oder Ziele in Titel schreiben.</p>
                """),

            new Article("art-besprechungen", "besprechungen", "Besprechungen",
                "Tagesordnung vorher, Protokoll nachher - und wer was wann sieht.",
                """
                <p>Eine <strong>Besprechung</strong> ist mehr als ein Termin: sie hat eine
                <strong>Tagesordnung</strong>, eine Anwesenheitsliste und hinterher ein
                <strong>Protokoll</strong>.</p>
                <p>Vorher trägst du die Punkte ein, über die gesprochen werden soll - jeder Teilnehmer kann
                sich darauf vorbereiten. Hinterher hältst du fest, was beschlossen wurde.</p>
                <p>Wird zu einem Punkt etwas beschlossen, legt die Führung dort mit <em>Maßnahme</em> eine
                <strong>Aufgabe</strong> oder eine <strong>Wiedervorlage</strong> an, mit Zuständigem und Frist.
                Der Punkt zeigt danach dauerhaft ihren Stand: offen, überfällig oder erledigt. Lass den Punkt offen,
                wenn er in der nächsten Besprechung wieder auf den Tisch soll; er wandert dann samt Maßnahmen mit.</p>
                <p>Eine Besonderheit bei der Sichtbarkeit: Tagesordnung und Protokoll sind
                <strong>zwei Stunden nach dem Ende für jeden internen Agenten lesbar</strong>, unabhängig vom
                Dienstgrad. Vorher sehen sie nur die Eingeladenen. Partnerkonten sehen sie nie.</p>
                <p>Wer fehlt, kann sich abmelden - die Abmeldung erscheint direkt in der
                Anwesenheitsliste.</p>
                """,
                NavKey: "besprechungen"),

            new Article("art-praesentationen", "praesentationen", "Präsentationen",
                "Folien anlegen und live vorführen - für alle, eine Gruppe oder Eingeladene.",
                """
                <p>Unter <em>Präsentationen</em> legt jeder interne Agent mit Schreibrecht Folien an. Jede Folie
                folgt einer <strong>Vorlage</strong>: Titelfolie, Titel und Text, Text mit Bild links oder rechts,
                nur Bild oder Abschnitt. Zu jeder Folie kannst du <strong>Sprechernotizen</strong> schreiben, die nur
                du beim Vortrag siehst.</p>
                <p>Liegt die Präsentation schon in <strong>Google Slides</strong>, holst du sie mit <em>Aus Google
                Slides importieren</em>: per Freigabe-Link (in Google „Jeder mit dem Link“), über die
                <strong>Google-Anmeldung</strong> (auch für Präsentationen, die nicht freigegeben sind; das FIB liest
                nur die eine Datei, die du im Google-Fenster wählst) oder als hochgeladene PDF-Datei (<em>Datei →
                Herunterladen → PDF-Dokument</em>). Jede Seite wird eine Folie und sieht aus
                wie in Google, auch im Vollbild am Beamer; Animationen, Übergänge und eingebettete Videos gehen dabei
                verloren. Im Editor fügst du so auch Folien in eine bestehende Präsentation ein. Unter
                <em>Google-Importe</em> holst du eine geänderte Fassung mit <em>Aktualisieren</em>: Jede Folie behält
                Platz und Notizen ihrer Seitennummer, neue Seiten kommen dahinter. Den Inhalt einer Google-Folie
                änderst du in Google, hier pflegst du nur ihre Notizen.</p>
                <p>Wer eine Präsentation sieht, legst du beim Anlegen fest: <strong>öffentlich</strong> für alle
                internen Agenten, <strong>geschlossen</strong> für eine Gruppe (HRT, Administration Division, eine Taskforce oder ab einem
                Dienstgrad) oder <strong>privat</strong> nur für die Eingeladenen. Schließen kannst du sie nur für eine
                Gruppe, zu der du selbst gehörst. Du und die Führung sehen deine Präsentationen immer. Ist sie ab
                Deputy Section Chief oder höher geschlossen, sieht sie auch die Administration Division, und deren Mitglieder
                dürfen eine solche Präsentation für die Führung selbst anlegen.</p>
                <p>Mit <em>Vorführen</em> startest du den Vortrag. Wer die Präsentation sehen darf und gerade online
                ist, bekommt oben auf der Seite einen Hinweis und eine Benachrichtigung in der Glocke und kann mit
                einem Klick zuschauen. Du blätterst mit den Pfeiltasten, siehst die nächste Folie, deine Notizen und
                wer zuschaut. Im Modus <em>Alle folgen mir</em> sehen die Zuschauer immer deine Folie; im Modus
                <em>Frei blättern</em> dürfen sie vor- und zurückblättern und springen mit einem Knopf zurück zum
                Vortrag.</p>
                <p>Willst du jemanden dabeihaben, der die Präsentation sonst nicht sieht, lädst du ihn zur
                <strong>Vorführung</strong> ein: schon vor dem Start unter <em>Zusätzlich einladen</em> oder während
                des Vortrags rechts unter <em>Zu dieser Vorführung eingeladen</em>. Eingeladene bekommen den Hinweis
                und die Glocke und schauen live zu wie alle anderen, aber nur die Folien dieser Vorführung (im Modus
                <em>Frei blättern</em> also alle): keine Notizen, keine Ansicht der Präsentation, keinen Druck,
                keinen Editor, und in der Suche taucht sie für sie nicht auf. Die Einladung gilt nur für diese eine Vorführung und endet mit ihr; über das
                Kreuz an einem Namen nimmst du sie vorher zurück.</p>
                <p>Schließt du die Vortragsseite, endet die Vorführung nach zwei Minuten von selbst. Bearbeiten,
                vorführen und löschen dürfen nur, wer die Präsentation angelegt hat, und die Führung.</p>
                <p>Unter den Folien steht <em>Verknüpfte Akten</em>. Mit <em>Akte verknüpfen</em> hängst du die
                Präsentation an eine andere Akte, etwa einen Vorgang, eine Person oder eine Besprechung; das darf
                jeder mit Schreibrecht, der die Präsentation sieht. Umgekehrt wählst du an einem Vorgang, einer
                Person, einer Aufgabe, einem Gesetz oder einer Besprechung beim Verknüpfen den Aktentyp
                <em>Präsentation</em>. Wer die Präsentation nicht sehen darf, findet die Verknüpfung weder in der
                Liste noch im Zeitstrahl. Die Suche findet Präsentationen über Titel, Beschreibung und Folientitel,
                <em>Strg+K</em> über den Titel.</p>
                """,
                NavKey: "praesentationen"),

            new Article("art-abmeldungen", "abmeldungen", "Abmeldungen",
                "Abwesenheit ankündigen, damit niemand auf dich wartet.",
                """
                <p>Eine <strong>Abmeldung</strong> meldet, dass du für eine Zeit nicht verfügbar bist -
                Urlaub, Prüfungen, Krankheit, was auch immer. Du gibst Zeitraum, Kategorie und optional einen
                Grund an. Ein Klick in <em>Von</em> oder <em>Bis</em> öffnet den Kalender. Liegt der Zeitraum in
                der Vergangenheit, warnt das Formular deutlich.</p>
                <p>Deine eigene Abmeldung änderst oder löschst du, solange sie läuft oder noch kommt. Einen
                falschen Eintrag korrigierst du auch danach noch, bis 24 Stunden nach dem Anlegen. Später ist eine
                abgelaufene Abmeldung ein Nachweis, dann ändern oder löschen sie nur noch die Führung und die
                Administration Division. Die beiden bearbeiten auch Abmeldungen anderer Agents. Den Grund zeigt
                das Formular dabei nicht, er bleibt, wie er ist.</p>
                <p>Das ist keine Formalität. Wer abgemeldet ist, trägt beim Zuweisen einer <em>Aufgabe</em>,
                eines <em>Termins</em> oder einer <em>Wiedervorlage</em> den Zusatz <em>abgemeldet bis …</em> -
                im Anlegen-Formular ebenso wie später im Abschnitt <em>Beteiligte</em> beziehungsweise
                <em>Teilnehmer</em>. Gefragt wird nach dem Tag, um den es geht: der Fälligkeit, dem Beginn. Steht
                dort noch kein Datum, gilt der heutige Tag. Wählbar bleibst du trotzdem - die Seite warnt, sie
                entscheidet nicht. In der Anwesenheitsliste von Besprechungen taucht die Abmeldung ebenfalls
                auf.</p>
                <p>Melde dich lieber zu oft ab als zu selten. Eine Abmeldung kostet nichts; ein Agent, auf den
                eine Woche lang gewartet wird, kostet die Dienststelle Zeit.</p>
                <p>Abgemeldete Tage zählen auch im <em>Inaktivitäts-Radar</em> der Führung nicht mit. Wer
                wochenlang kein Lebenszeichen gibt und nicht abgemeldet ist, landet dort - und bekommt zuerst eine
                Nachricht mit der Bitte, sich zu melden.</p>
                """,
                NavKey: "abmeldungen"),

            new Article("art-brett", "schwarzes-brett", "Das Schwarze Brett",
                "Ankündigungen - und die, die du bestätigen musst.",
                """
                <p>Am <strong>Schwarzen Brett</strong> stehen behördliche Ankündigungen: Hinweise, Termine,
                Personalien. Jede Ankündigung richtet sich an eine bestimmte Gruppe - alle, nur die Führung, nur
                eine Einheit. Die Absätze der Dienstverordnung stehen nicht hier, sondern auf der Seite
                <em>Dienstverordnung</em>.</p>
                <p>Manche Ankündigungen sind <strong>quittierungspflichtig</strong>. Dann steht ein Knopf
                <em>Kenntnis nehmen</em> darunter, und die Zahl am Menüeintrag bleibt stehen, bis du
                geklickt hast. Wer angekündigt hat, sieht, wer schon quittiert hat.</p>
                <p>Meist gibt es dazu eine <strong>Frist</strong>, sie steht neben dem Knopf. Hast du bis dahin nicht
                quittiert, erinnert dich die Seite einmal - in der Glocke und, wenn eingerichtet, per Discord-Ping.
                Bei Ankündigungen an eine Taskforce bleibt es bei der Glocke: Ein gemeinsamer Ping im Kanal würde
                zeigen, wer in der Taskforce ist.
                Die Führung sieht oben am Brett, bei welchen Ankündigungen die Frist abgelaufen ist und wer noch
                fehlt. Wer die Zielgruppe inzwischen verlassen hat, etwa eine Taskforce, schuldet die Quittierung
                nicht mehr.</p>
                <p>Das ist kein Schikane-Werkzeug, sondern ein Nachweis: Die Führung kann belegen, dass eine
                wichtige Ankündigung jeden erreicht hat.</p>
                """,
                NavKey: "brett"),

            new Article("art-dienstverordnung", "dienstverordnung", "Dienstverordnung",
                "Die geltende Fassung lesen, zur Kenntnis nehmen und pflegen.",
                """
                <p>Die <strong>Dienstverordnung</strong> hat eine eigene Seite im Menü <em>Wissen</em>. Nur dort
                steht ihr geltender Wortlaut. Dieses Handbuch gibt ihn nicht wieder, es erklärt nur, wie die
                Seite funktioniert.</p>
                <p>Die Dienstverordnung ist in <strong>Abschnitte</strong> gegliedert, jeder Abschnitt in
                <strong>Absätze</strong>. Alle Abschnitte stehen untereinander im Reiter <em>Vorschriften</em>,
                das Inhaltsverzeichnis darüber springt mit einem Klick hin. Aufgehobene Absätze haben einen
                eigenen Reiter. Gilt ein Absatz nur für eine Einheit, trägt er einen Chip: <em>Administration</em>,
                <em>ID</em> oder <em>HRT</em>. Ohne Chip gilt er für das ganze FIB. Unter jedem
                Absatz steht, welche Fassung gilt und ab wann, etwa <em>Fassung 3 ·
                gültig ab …</em>.</p>
                <p>Über den Reitern steht das <strong>Suchfeld</strong>. Ab zwei Zeichen zeigt die Seite statt der
                Reiter alle Absätze, die passen, nach Abschnitten geordnet, und hebt die Fundstellen hervor.
                Gesucht wird in Überschriften, Abschnittstiteln und im Text. Jedes Wort muss vorkommen,
                Groß- und Kleinschreibung und Umlaute spielen keine Rolle. <em>Im Abschnitt zeigen</em> springt
                zum Absatz an seiner Stelle, der Link dahin lässt sich teilen.</p>
                <p>Jeder Absatz hat eine <strong>Zielgruppe</strong>: das ganze FIB, die Administration
                Division, die ID oder das HRT. Absätze, die früher an die CTD gingen, richten sich jetzt an die
                ID. Wer dazugehört, muss den Absatz zur Kenntnis nehmen.
                Was du noch offen hast, ist auf der Seite markiert und steht als Zahl am Menüeintrag und in
                <em>Meine Schicht</em>. <em>Alle gelesen</em> nimmt genau die Absätze zur Kenntnis, die dir
                gerade als offen angezeigt werden, und keinen weiteren. Bekommt ein Absatz eine neue Fassung,
                ist er für seine Zielgruppe wieder offen. Eine reine <strong>Schreibkorrektur</strong> fragt
                niemanden erneut.</p>
                <p>Ein Klick auf diese Zeile öffnet die eigene Seite des Absatzes. Dort stehen alle
                <strong>Fassungen</strong> mit ihrer Änderungsnotiz und der Vergleich zweier Fassungen Wort für
                Wort. Die Führung sieht dort außerdem die Quote, wie viele aus der Zielgruppe die geltende Fassung
                schon zur Kenntnis genommen haben. Die ganze Dienstverordnung druckst du über die Druckansicht.</p>
                <p>Absätze pflegt die <strong>Führung</strong>: eine neue Fassung mit Änderungsnotiz, die
                Zielgruppe, die Reihenfolge im Abschnitt (nach oben, nach unten), das Aufheben und das Löschen in
                den <em>Papierkorb</em>. Ein Section Chief oder Deputy Section Chief bearbeitet nur Absätze,
                deren Zielgruppe seine eigene Division ist. Abschnitte anlegen, ändern und ordnen dürfen nur das
                Board und Admins.</p>
                """,
                NavKey: "dienstverordnung",
                Steps:
                [
                    new Step("Description", "Lesen",
                        "Abschnitt in der Leiste wählen. Ein Chip zeigt, für welche Einheit ein Absatz gilt."),
                    new Step("Search", "Suchen",
                        "Begriff ins Suchfeld tippen. „Im Abschnitt zeigen“ springt zum Absatz an seiner Stelle."),
                    new Step("DoneOutline", "Alle gelesen",
                        "Nimmt genau die Absätze zur Kenntnis, die als offen angezeigt werden. Die Zahl im Menü geht auf null."),
                    new Step("Compare", "Fassungen vergleichen",
                        "Den Absatz öffnen, zwei Fassungen wählen und die Änderungen Wort für Wort ansehen."),
                    new Step("Edit", "Pflegen (Führung)",
                        "Neue Fassung mit Änderungsnotiz, Zielgruppe, Reihenfolge, Aufheben oder Papierkorb."),
                ]),

            new Article("art-dvo-schusswaffengebrauch", "schusswaffengebrauch", "Schusswaffengebrauch melden",
                "Wie der Knopf funktioniert und wer die Meldungen sieht.",
                """
                <p>Den Gebrauch einer Schusswaffe in einer Einsatzlage hältst du auf dieser Seite fest. Wer dazu
                verpflichtet ist, regelt die <em>Dienstverordnung</em> (Menü <em>Wissen</em>). Melden kann jeder
                interne Agent.</p>
                <p>In der Kopfzeile sitzt neben der <em>Schnellerfassung</em> ein eigener Knopf für den
                Schusswaffengebrauch. Ein Klick öffnet einen kleinen Dialog mit einem Feld für die
                <strong>Begründung</strong>. Zwei, drei Sätze genügen: wie war die Lage, warum war der Gebrauch
                nötig, was ist daraus geworden. Gespeichert werden dein Name, der Zeitpunkt und die Begründung.
                Ein angefangener Text bleibt als Entwurf erhalten, falls du den Dialog schließt, und verschwindet
                nach dem Speichern.</p>
                <p>Haben weitere Agenten geschossen, wählst du sie im selben Dialog unter <em>Weitere beteiligte
                Agenten</em> aus. Jeder von ihnen bekommt einen eigenen Eintrag mit derselben Begründung und
                demselben Zeitpunkt, und die Listen zeigen dazu „gemeinsam mit …“. Wähle nur, wer selbst geschossen
                hat.</p>
                <p>Trag die Meldung ein, sobald die Lage vorbei ist, solange du dich noch genau erinnerst.</p>
                <p>Wer die Meldungen sieht, ist bewusst eng gefasst:</p>
                <ul>
                <li>Die Übersicht <em>Schusswaffengebrauch</em> im Bereich <em>Leitung</em> zeigt alle
                Meldungen der Führung und der Aufsicht, filterbar nach Agent, Division und Zeitraum. Die
                Administration Division findet dieselbe Übersicht in ihrem eigenen Bereich.</li>
                <li>Deine eigenen Meldungen stehen in einem eigenen Abschnitt deiner Personalakte. Bei anderen
                Agenten zeigt die Akte den Abschnitt nur der Führung und der Administration Division.</li>
                <li>Bei einer neuen Meldung bekommen das Board, die Führung der Divisionen aller Beteiligten (ab
                Deputy Section Chief) und die Special Agents in Charge und Assistant Special Agents in Charge ihrer
                Departments eine Nachricht in der Glocke, ohne den Text der Begründung. Wer selbst beteiligt ist,
                bekommt keine.</li>
                <li>Nach außen geht nichts. Partnerbehörden sehen keine Meldung, und sie erscheint auf keiner
                öffentlichen Seite.</li>
                </ul>
                <p>Eine Meldung löschen darf nur die Führung, nie dein eigener Eintrag; sie landet im
                <em>Papierkorb</em> und lässt sich von dort zurückholen. Wer eine Meldung vergessen hat, trägt sie
                nach - mit der Begründung, warum erst jetzt.</p>
                """,
                NavKey: "schusswaffengebrauch",
                Steps:
                [
                    new Step("Add", "Knopf in der Kopfzeile",
                        "Neben der Schnellerfassung auf den Knopf für den Schusswaffengebrauch klicken."),
                    new Step("Edit", "Begründung schreiben",
                        "Lage, Anlass und Ergebnis in zwei, drei Sätzen, dazu die weiteren Agenten, die geschossen haben."),
                    new Step("Save", "Speichern",
                        "Die Meldung steht danach in deiner Personalakte und in der Übersicht der Führung."),
                ]),

            new Article("art-aktivitaeten", "dienst-aktivitaeten", "Dienst-Aktivitäten (Archiv)",
                "Die früheren Einsatzvermerke - neue Einsätze sind Operationen.",
                """
                <p>Bis November 2026 hielten wir Einsätze als <strong>Dienst-Aktivität</strong> fest: Titel,
                Art, Datum und ein Aktivitätsvermerk nach Vorlage. Neue Aktivitäten gibt es nicht mehr. Ein
                Einsatz ist jetzt eine <em>Operation</em> mit Einsatztagebuch, Beteiligten und Einsatzbericht
                (siehe <em>Operationen</em>).</p>
                <p>Die alten Einträge bleiben unter <em>Aktivitäten (Archiv)</em> für alle lesbar, an der
                Fraktion sichtbar und zählen weiter für ihren Bedrohungs-Score. Bearbeiten darf sie wie bisher
                nur, wer sie geschrieben hat, oder die Führung.</p>
                <p>Für den schnellen Eintrag zwischendurch nimmst du den Plus-Knopf in der Kopfzeile, Reiter
                <em>Einsatz</em>.</p>
                """,
                NavKey: "aktivitaeten"),

            new Article("art-bestenliste", "bestenliste", "Bestenliste",
                "Das Ranking - und was es wirklich misst.",
                """
                <p>Die <strong>Bestenliste</strong> ist ein Abschnitt der Seite <em>Personal</em> im Bereich
                <em>Dienststelle</em>. Sie stellt die Agenten nach Ermittlungsarbeit und Einsätzen gegenüber,
                über Woche, Monat oder insgesamt.</p>
                <p>Jeder Beitrag bringt <strong>Grundpunkte</strong>, und wo du schreibst, kommen
                <strong>Textpunkte</strong> nach der Länge dazu. Der Zuwachs wird mit der Länge kleiner und hat
                je Art eine Obergrenze: ein ausführlicher Einsatzbericht bringt viel, ein aufgeblähter nicht
                unbegrenzt mehr. Die Spalte <em>Texte</em> zeigt, wie viele deiner Punkte aus Texten kommen.</p>
                <ul>
                <li><strong>Akten</strong>: Person 3, Fraktion, Personengruppe, Partei oder Route 5,
                Vorgang 5, Operation und Ermittlung je 10 - dazu Textpunkte für Beschreibung, Ablauf, Bemerkungen,
                Ergebnis und Tathergang, bei Operation und Ermittlung bis zu 20.</li>
                <li><strong>In einer Ermittlung</strong>: Vernehmung 6 mit Textpunkten für Zusammenfassung, Fragen und
                Antworten; die Textpunkte einer Frage bekommt, wer sie geschrieben hat. Beweismittel 3, Notiz 2,
                Tatvorwurf 2, beteiligte Person 1.</li>
                <li><strong>Berichte</strong>: Einsatztagebuch-Eintrag 2, Dokument in der Bibliothek 4,
                Treffen mit einer Quelle 3, Anordnung 3, alte Dienst-Aktivität 3, jeweils mit Textpunkten.
                Ein Tagebucheintrag unter 15 Zeichen zählt nicht. Ein importiertes Google-Dokument bringt keine
                Textpunkte, weil es nicht hier geschrieben wurde. Bei formatierten Texten zählt etwa die Hälfte
                der Zeichen, der Rest ist Formatierung; ein eingefügtes Bild ist kein Text.</li>
                <li><strong>Einsätze</strong>: Teilnahme an einer laufenden oder beendeten Operation 3, als
                Ermittlungsleitung 5. Geplante Operationen zählen noch nicht.</li>
                <li><strong>Doks</strong> 4 und <strong>Observationen</strong> 3, mit Textpunkten.</li>
                <li><strong>Einstufung</strong> 3, <strong>gelöster Vorgang</strong> 10.</li>
                <li><strong>Foto</strong> in einer Akte oder an einem Beweismittel hochgeladen 2, je Akte zählen
                höchstens fünf deiner Fotos.</li>
                <li><strong>Verknüpfung</strong> oder <strong>Mitglied eintragen</strong> 1. Die
                Kollegen-Verknüpfungen, die beim Eintragen eines Mitglieds von selbst entstehen, zählen nicht.</li>
                </ul>
                <p>Die Grundpunkte bekommt, wer etwas angelegt hat. Die Textpunkte bekommt, wer den Text
                geschrieben hat: ergänzt du den Ablauf einer fremden Operation oder ein fremdes Dokument, zählt
                dein Teil für dich, in der Woche, in der du ihn geschrieben hast. Löschen und neu Einfügen bringt
                nichts extra. Gelöschte Akten zählen nicht. Wer viel tut und nichts aufschreibt, steht weiter
                unten; ausführlich zu dokumentieren lohnt sich.</p>
                <p>Die Führungsränge stehen in einer eigenen Wertung. Sonst würde die Liste ausschließlich
                abbilden, wer am längsten dabei ist.</p>
                """,
                NavKey: "bestenliste"),

            new Article("art-benachrichtigungen", "benachrichtigungen", "Benachrichtigungen",
                "Die Glocke - was dort landet und warum.",
                """
                <p>Oben rechts sitzt die <strong>Glocke</strong>. Dort landet alles, was dich persönlich
                betrifft: eine Erwähnung in einer Notiz, eine fällige Wiedervorlage, eine Änderung an einer
                Akte, der du folgst, eine Entscheidung über deinen Antrag.</p>
                <p>Jede Benachrichtigung führt mit einem Klick genau dorthin, wo etwas passiert ist. Gelesene
                verschwinden aus der Zahl, nicht aus der Liste.</p>
                <p>Die Glocke zeigt nur die zwanzig neuesten. Alles davor steht unter <em>Alle
                Benachrichtigungen</em> ganz unten in der Glocke: dort kannst du nach Art und Zeitraum filtern,
                nur die ungelesenen zeigen und seitenweise zurückblättern.</p>
                <p>Hast du etwas versehentlich angeklickt, holst du den Merker dort zurück: <em>Als ungelesen
                markieren</em>. Die Meldung zählt dann wieder in der Glocke, und unter <em>Nur ungelesene</em>
                findest du sie im Posteingang auch dann, wenn sie älter als die zwanzig neuesten ist. Solange eine
                Meldung zu einer beobachteten Akte ungelesen ist, kommt zu dieser Akte keine zweite dazu - die
                offene sagt ja schon, dass sich dort etwas getan hat.</p>
                <p>Was die Glocke klingeln lässt, stellst du in deinem <em>Profil</em> unter <em>Meine
                Benachrichtigungen</em> ein - je Art ein Schalter. Eine ausgeschaltete Art geht nicht verloren:
                sie landet gelesen im Posteingang, nur die Zahl an der Glocke bleibt still. Mit <em>Ruhe während
                meiner Abmeldung</em> gilt das für alle Arten, solange eine Abmeldung den heutigen Tag abdeckt.
                Erwähnungen, Meldungen zu deinem Konto und die Bitte der Führung um eine Rückmeldung kommen immer
                an.</p>
                <p>Jede Meldung der Glocke kann dich auch auf <strong>Discord</strong> erreichen. Was dort ankommt,
                ist bewusst inhaltsarm - eine Zeile, die sagt, welche Art von Meldung es gibt, und ein Link, nie der
                Titel einer Akte.</p>
                <p>Ob und wann, legst du im selben Abschnitt des Profils unter <em>Pings auf Discord</em> fest, je Art
                <em>Sofort</em>, <em>Gesammelt</em> oder <em>Nie</em>, nach denselben Gruppen wie die Glocke.
                Erwähnungen, Aufgaben, Einladungen zu einem Termin, fällige Wiedervorlagen, überfällige Quittierungen,
                Tests, Treffer gespeicherter Suchen und der Chat deiner Taskforces stehen von Anfang an auf
                <em>Sofort</em>, alles andere auf <em>Nie</em>, bis du es einschaltest. Neue Nachrichten im Chat einer
                Taskforce pingen dich einmal, danach erst wieder, wenn du den Chat geöffnet hast.
                Gesammeltes kommt einmal am Tag um 18 Uhr als <em>Tagesüberblick</em> - eine Zeile mit der Zahl der
                Meldungen, die du bis dahin noch nicht gelesen hast. Was du vorher in der Glocke liest, pingt dich also
                gar nicht mehr. Eine Art, die du für die Glocke ausgeschaltet hast, kommt schon gelesen an und fehlt
                deshalb auch im Tagesüberblick. Ankündigungen, Besprechungen und andere Rundrufe pingen zusätzlich eine
                ganze Rolle im Kanal; die schaltest du in Discord selbst stumm. Bittet dich die Führung um eine
                Rückmeldung, weil sie lange nichts von dir gesehen hat, pingt das immer sofort - abgemeldet bekommst du
                diese Bitte gar nicht erst.</p>
                <p>Die meisten Pings kommen als <strong>Direktnachricht vom Bot</strong> - dem Konto, mit dem die Seite
                in Discord schreibt -, sobald ein Admin Direktnachrichten an Agenten einschaltet. Nur die Arten von
                Anfang an haben auch einen eigenen Kanal. Willst du sie lieber dort als Erwähnung, schalte
                <em>Alles als Direktnachricht vom Bot</em> aus. Alle anderen Arten kommen immer privat, weil ein
                geteilter Kanal sonst zeigen würde, wer welche Meldung bekommt; ohne Direktnachrichten bleiben sie
                still. Im Profil erkennst du sie am Briefsymbol.</p>
                <p>Dafür muss Discord dem Bot erlauben, dir zu schreiben. Hast du in den Privatsphäre-Einstellungen des
                Servers Direktnachrichten gesperrt, fallen nur die Pings mit eigenem Kanal für dich dorthin zurück,
                und dein Profil sagt dir, dass Discord keine Direktnachrichten zulässt. Erlaubst du sie wieder, kommt
                der nächste Ping wieder privat.</p>
                <p>Hast du die FIB-App auf dem <strong>Handy</strong> und dort Benachrichtigungen eingeschaltet, kommt
                jeder Ping, den Discord dir privat schicken würde, zusätzlich als Meldung aufs Handy - auch wenn
                Discord aus ist oder dein Konto nicht verknüpft. Es gilt dieselbe Wahl je Art, und der
                Tagesüberblick kommt ebenfalls. Wie du das einschaltest, steht unter <em>Die FIB-App aufs Handy
                holen</em>.</p>
                """,
                NavKey: "benachrichtigungen",
                Steps:
                [
                    new Step("Inbox", "Alle Benachrichtigungen öffnen",
                        "Ganz unten in der Glocke - oder im Menü hinter deinem Namen oben rechts."),
                    new Step("FilterAlt", "Eingrenzen",
                        "Nach Art, Zeitraum oder nur ungelesene. Den Filter kannst du dir als Ansicht merken."),
                    new Step("MarkEmailUnread", "Merker zurückholen",
                        "Der Knopf am Zeilenende markiert wieder als ungelesen, ohne die Akte zu öffnen."),
                ]),

            new Article("art-schnellerfassung", "schnellerfassung", "Schnell etwas festhalten",
                "Die Wege, die weniger als eine Minute brauchen.",
                """
                <p>Vieles muss nur festgehalten, nicht ausgearbeitet werden. Dafür gibt es die kurzen Wege:</p>
                <ul>
                <li><strong>Strg+K</strong> öffnet überall die Schnellsuche - der schnellste Weg zu einer
                Akte, ohne die aktuelle Seite zu verlassen.</li>
                <li>Eine <strong>Notiz</strong> an der Akte ist immer richtig, wenn du dir nicht sicher
                bist, wohin etwas gehört.</li>
                <li>Ein <strong>Bild</strong> fügst du mit Strg+V direkt in ein Textfeld ein; es landet an der
                Akte, nicht bei dir.</li>
                <li>Eine <strong>Wiedervorlage</strong> kostet zehn Sekunden und verhindert, dass etwas
                vergessen wird.</li>
                </ul>
                <p>Die Regel dahinter: lieber eine unvollständige Notiz heute als ein perfekter Bericht, den
                nie jemand schreibt.</p>
                """),

            new Article("art-feedback", "feedback", "Feedback zur Seite",
                "Wenn etwas fehlt oder nicht funktioniert.",
                """
                <p>Unter <em>Feedback</em> hinter dem Fragezeichen oben rechts meldest du, was an dieser Seite
                nicht stimmt oder fehlt: ein Fehler, ein Wunsch, eine Verständnisfrage.</p>
                <p>Schreib dazu, <strong>was du tun wolltest</strong> und was stattdessen passiert ist. Das ist
                der Unterschied zwischen einer Meldung, die sich beheben lässt, und einer, die zurückkommt.</p>
                <p>Wenn es um einen Fehler geht: die Fassung, mit der du arbeitest, steht oben auf der Seite
                <em>Neuerungen</em>. Nenn sie mit.</p>
                <p>Steht auf der Seite eine <strong>Nummer</strong> wie F-7K3QM, schreib sie dazu. Unter ihr ist der
                Fehler schon festgehalten.</p>
                """,
                NavKey: "feedback"),
        ]);
}
