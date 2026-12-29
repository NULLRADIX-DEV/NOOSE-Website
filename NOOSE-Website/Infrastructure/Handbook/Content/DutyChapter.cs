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
                "To-dos der Dienststelle als Tafel, sichtbar für alle.",
                """
                <p>Das <strong>Aufgaben-Board</strong> zeigt die To-dos der Dienststelle in Spalten:
                <em>Offen</em>, <em>In Bearbeitung</em>, <em>Erledigt</em>, <em>Abgebrochen</em>. Du verschiebst
                eine Karte per Ziehen oder über <em>Verschieben</em> an der Karte. Auf dem Handy wählst du oben die
                Spalte. Links zeigst du mit <em>Nur meine</em> oder nach <em>Priorität</em> nur einen Teil.</p>
                <p>Eine Aufgabe hat zugeteilte Agenten, eine Frist und eine Priorität. Drei Tage vor der Frist, am Tag
                davor und am Tag selbst bekommen die Zugeteilten eine Benachrichtigung, solange die Aufgabe in der Spalte
                <em>Offen</em> steht.</p>
                <p>Normalerweise sehen <strong>alle</strong> Agenten alle Aufgaben, das ist der Sinn einer Tafel. Wenn
                eine Aufgabe das nicht verträgt, setzt du den Schalter <em>Eingeschränkt</em>: Dann sehen sie nur die
                Zugeteilten, der Ersteller und die Führung.</p>
                """,
                NavKey: "aufgaben"),

            new Article("art-kalender", "kalender", "Kalender",
                "Deine Termine und die der ganzen Behörde nach Monat, Woche oder Tag.",
                """
                <p>Der <strong>Kalender</strong> zeigt Termine der Dienststelle: Gerichtstermine, interne Termine,
                Einsätze und Fristen. Du legst einen mit <em>Termin anlegen</em> an, oder du klickst auf einen Tag und
                dann auf <em>Eintragen</em>. Die Ansicht <em>Monat</em>, <em>Woche</em>, <em>Tag</em> oder <em>Liste</em>
                wählst du links, ebenso, ob du <em>Nur meine</em> oder die <em>Ganze Behörde</em> siehst. Dort blendest du
                auch einzelne Arten von Einträgen aus.</p>
                <p>Jeder Termin hat eine <strong>Art</strong>, eine Sichtbarkeit und einen Status. Was aus anderen
                Bereichen kommt, erscheint automatisch mit: bei dir Besprechungen, fällige Aufgaben, Reminder und deine
                Abmeldungen, bei der ganzen Behörde etwa Operationen und Besprechungen.</p>
                <p>Achte auf die Sichtbarkeit. Ein Termin, der die ganze Dienststelle betrifft, sollte auch für
                sie sichtbar sein; ein Zugriff, der noch geheim ist, nicht.</p>
                """,
                NavKey: "kalender"),

            new Article("art-kalender-abo", "kalender-abo", "Kalender-Abo für das Handy",
                "Dein Kalender als privater Link für Google, Apple oder Outlook und was dabei die Seite verlässt.",
                """
                <p>Mit dem <strong>Kalender-Abo</strong> stehen deine Termine auch auf dem Handy. Du legst den Link
                in deinem <em>Profil</em> unter <em>Kalender-Abo</em> mit <em>Link erstellen</em> an und trägst ihn in
                deiner Kalender-App als Kalender per Link ein (bei Google <em>Per URL</em>, bei Apple
                <em>Abonnierten Kalender hinzufügen</em>). Die App holt die Einträge dann selbst ab, meist einmal die
                Stunde.</p>
                <p>Im Abo stehen deine Termine, die Besprechungen, deine fälligen Aufgaben, deine Reminder,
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
                heißen Operationen und Reminder im Abo nur <em>Operation</em> und <em>Reminder</em>, ohne
                Namen und ohne Akte. Termine, Besprechungen und Aufgaben tragen ihren Titel: schreibe dort nichts
                hinein, was nicht auf ein Handy gehört, oder schalte <em>Titel neutral halten</em> ein, dann
                steht nur <em>Termin</em>, <em>Besprechung</em> und <em>Aufgabe fällig</em> in der App. Teamleitungen
                und Partnerbehörden haben kein Abo.</p>
                """,
                RoleplayHtml: """
                <p>Im Rollenspiel ist das dein Diensthandy: es erinnert dich an die Besprechung, auch wenn du gerade
                nicht auf der Seite bist. Was auf dem Handy steht, kann auch jemand lesen, der es in die Hand
                bekommt, also keine Klarnamen oder Ziele in Titel schreiben.</p>
                """),

            new Article("art-besprechungen", "besprechungen", "Besprechungen",
                "Tagesordnung vorher, Protokoll nachher und wer was wann sieht.",
                """
                <p>Eine <strong>Besprechung</strong> ist mehr als ein Termin: sie hat eine
                <strong>Tagesordnung</strong>, eine Anwesenheitsliste und hinterher ein
                <strong>Protokoll</strong>.</p>
                <p>Vorher trägst du die Punkte ein, über die gesprochen werden soll, jeder Teilnehmer kann sich darauf
                vorbereiten. Hinterher hältst du fest, was beschlossen wurde.</p>
                <p>Wird zu einem Punkt etwas beschlossen, legt die Führung dort mit <em>Maßnahme festhalten</em> eine
                <strong>Aufgabe</strong> oder einen <strong>Reminder</strong> an, mit Zuständigem und Frist. Der Punkt
                zeigt danach dauerhaft ihren Stand: offen, überfällig oder erledigt. Lass den Punkt offen, wenn er in der
                nächsten Besprechung wieder auf den Tisch soll; er wandert dann samt Maßnahmen mit.</p>
                <p>Eine Besonderheit bei der Sichtbarkeit: Tagesordnung und Protokoll sind
                <strong>zwei Stunden nach dem Ende für jeden internen Agenten lesbar</strong>, unabhängig vom
                Dienstgrad. Vorher sehen sie nur die Eingeladenen. Partnerkonten sehen sie nie.</p>
                <p>Wer fehlt, kann sich abmelden. Die Abmeldung erscheint direkt in der Anwesenheitsliste.</p>
                """,
                NavKey: "besprechungen"),

            new Article("art-praesentationen", "praesentationen", "Präsentationen",
                "Folien anlegen und live vorführen, für alle, eine Gruppe oder Eingeladene.",
                """
                <p>Unter <em>Präsentationen</em> legt jeder interne Agent mit Schreibrecht Folien an. Jede Folie folgt
                einer <strong>Vorlage</strong>: <em>Titelfolie</em>, <em>Titel und Text</em>, Bild links oder rechts vom
                Text, <em>Nur Bild</em>, <em>Kapitel</em>, <em>Große Zahl</em>, <em>Zitat</em> oder <em>Schlussfolie</em>.
                Zu jeder Folie kannst du <strong>Sprechernotizen</strong> schreiben, die nur du beim Vortrag siehst.</p>
                <p>Liegt die Präsentation schon in <strong>Google Slides</strong>, holst du sie mit <em>Aus Google Slides
                importieren</em>: per Freigabe-Link (in Google „Jeder mit dem Link“), über die
                <strong>Google-Anmeldung</strong> (auch für Präsentationen, die nicht freigegeben sind; das FIB liest nur
                die eine Datei, die du im Google-Fenster wählst) oder als hochgeladene PDF-Datei (in Google unter
                <em>Datei</em>, <em>Herunterladen</em>, <em>PDF-Dokument</em>). Jede Seite wird eine Folie und sieht aus wie in Google, auch im
                Vollbild am Beamer; Animationen, Übergänge und eingebettete Videos gehen dabei verloren. In eine
                bestehende Präsentation fügst du Folien im Editor über <em>Folie hinzufügen</em> und <em>Aus Google Slides
                einfügen</em> ein. Im Editor steht links <em>Aus Google Slides</em>. Dort holst du eine geänderte Fassung
                über <em>Ändern</em> und <em>Aktualisieren</em>: Jede Folie behält Platz und Notizen ihrer Seitennummer,
                neue Seiten kommen dahinter. Den Inhalt einer Google-Folie änderst du in Google, hier pflegst du nur ihre
                Notizen.</p>
                <p>Wer eine Präsentation sieht, legst du beim Anlegen fest: <strong>öffentlich</strong> für alle internen
                Agenten, <strong>geschlossen</strong> für eine Gruppe (HRT, Administration Division, eine Taskforce oder
                ab einem Dienstgrad) oder <strong>privat</strong> nur für die Eingeladenen. Schließen kannst du sie nur
                für eine Gruppe, zu der du selbst gehörst. Du und die Führung sehen deine Präsentationen immer. Ist sie ab
                Deputy Section Chief oder höher geschlossen, sieht sie auch die Administration Division, und deren
                Mitglieder dürfen eine solche Präsentation für die Führung selbst anlegen.</p>
                <p>Mit <em>Vorführen</em> startest du den Vortrag. Wer die Präsentation sehen darf und gerade online
                ist, bekommt oben auf der Seite einen Hinweis und eine Benachrichtigung in der Glocke und kann mit
                einem Klick zuschauen. Du blätterst mit den Pfeiltasten, siehst die nächste Folie, deine Notizen und
                wer zuschaut. Im Modus <em>Alle folgen mir</em> sehen die Zuschauer immer deine Folie; im Modus
                <em>Frei blättern</em> dürfen sie vor- und zurückblättern und springen mit einem Knopf zurück zum
                Vortrag.</p>
                <p>Willst du jemanden dabeihaben, der die Präsentation sonst nicht sieht, lädst du ihn zur
                <strong>Vorführung</strong> ein: vor dem Start mit <em>Weitere einladen</em>, während des Vortrags mit
                <em>Agenten einladen</em>. Eingeladene bekommen den Hinweis und die Glocke und schauen live zu wie alle
                anderen, aber nur die Folien dieser Vorführung (im Modus <em>Frei blättern</em> also alle): keine Notizen,
                keine Ansicht der Präsentation, keinen Druck, keinen Editor, und in der Suche taucht sie für sie nicht
                auf. Die Einladung gilt nur für diese eine Vorführung und endet mit ihr; vorher nimmst du sie zurück,
                indem du denselben Dialog öffnest, den Namen abwählst und <em>Übernehmen</em> klickst.</p>
                <p>Schließt du die Vortragsseite, endet die Vorführung nach zwei Minuten von selbst. Bearbeiten,
                vorführen und löschen dürfen nur, wer die Präsentation angelegt hat, und die Führung.</p>
                <p>An der Präsentation steht links der Abschnitt <em>Akten</em>. Mit <em>Akte verknüpfen</em> hängst
                du die Präsentation an eine andere Akte, etwa einen Vorgang, eine Person oder eine Besprechung; das darf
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
                <p>Eine <strong>Abmeldung</strong> meldet, dass du für eine Zeit nicht verfügbar bist: Urlaub, Prüfungen,
                Krankheit, was auch immer. Du gibst Zeitraum, Grund und wenn du willst eine Anmerkung an. Ein Klick in
                <em>Von</em> oder <em>Bis</em> öffnet den Kalender. Liegt der Zeitraum in der Vergangenheit, warnt das
                Formular deutlich.</p>
                <p>Deine eigene Abmeldung änderst oder löschst du, solange sie läuft oder noch kommt. Einen
                falschen Eintrag korrigierst du auch danach noch, bis 24 Stunden nach dem Anlegen. Später ist eine
                abgelaufene Abmeldung ein Nachweis, dann ändern oder löschen sie nur noch die Führung und die
                Administration Division. Die beiden bearbeiten auch Abmeldungen anderer Agents. Darfst du eine
                Anmerkung nicht lesen, zeigt das Formular sie nicht, und sie bleibt, wie sie ist.</p>
                <p>Das ist keine Formalität. Wer abgemeldet ist, trägt beim Zuweisen einer <em>Aufgabe</em>, eines
                <em>Termins</em> oder eines <em>Reminders</em> den Zusatz <em>abgemeldet bis …</em>, im Anlegen-Formular
                ebenso wie später im Abschnitt <em>Agenten</em> einer Aufgabe oder <em>Teilnehmer</em> eines Termins.
                Gefragt wird nach dem Tag, um den es geht: der Fälligkeit, dem Beginn. Steht dort noch kein Datum, gilt
                der heutige Tag. Wählbar bleibst du trotzdem: Die Seite warnt, sie entscheidet nicht. In der
                Anwesenheitsliste von Besprechungen taucht die Abmeldung ebenfalls auf.</p>
                <p>Melde dich lieber zu oft ab als zu selten. Eine Abmeldung kostet nichts; ein Agent, auf den
                eine Woche lang gewartet wird, kostet die Dienststelle Zeit.</p>
                <p>Abgemeldete Tage zählen auch im <em>Inaktivitäts-Radar</em> der Führung nicht mit. Wer wochenlang kein
                Lebenszeichen gibt und nicht abgemeldet ist, landet dort und bekommt zuerst eine Nachricht mit der Bitte,
                sich zu melden.</p>
                """,
                NavKey: "abmeldungen"),

            new Article("art-brett", "schwarzes-brett", "Das Schwarze Brett",
                "Aushänge und die, die du bestätigen musst.",
                """
                <p>Am <strong>Schwarzen Brett</strong> hängen die <strong>Aushänge</strong> der Behörde: Hinweise,
                Termine, Personalien. Jeder Aushang richtet sich an eine bestimmte Gruppe, etwa alle, eine Einheit, eine
                Taskforce oder alle ab einem Dienstgrad. Die Absätze der Dienstverordnung stehen nicht hier, sondern auf
                der Seite <em>Dienstverordnung</em>.</p>
                <p>Manche Aushänge musst du <strong>bestätigen</strong>. Dann steht ein Knopf <em>Kenntnis nehmen</em>
                darunter, und die Zahl am Menüeintrag bleibt stehen, bis du geklickt hast. Wer den Aushang gemacht hat und
                die Führung sehen links unter <em>Bestätigungen</em>, wer schon bestätigt hat.</p>
                <p>Meist gibt es dazu eine <strong>Frist</strong>, sie steht neben dem Knopf. Hast du bis dahin nicht
                bestätigt, erinnert dich die Seite einmal, in der Glocke und, wenn eingerichtet, per Discord-Ping. Bei
                Aushängen an eine Taskforce bleibt es bei der Glocke: Ein gemeinsamer Ping im Kanal würde zeigen, wer in
                der Taskforce ist. Die Führung findet solche Aushänge am Brett links unter <em>Bestätigung überfällig</em>
                und sieht, wer noch fehlt. Wer die Zielgruppe inzwischen verlassen hat, etwa eine Taskforce, muss nicht
                mehr bestätigen.</p>
                <p>Das ist kein Schikane-Werkzeug, sondern ein Nachweis: Die Führung kann belegen, dass ein wichtiger
                Aushang jeden erreicht hat.</p>
                """,
                NavKey: "brett"),

            new Article("art-dienstverordnung", "dienstverordnung", "Dienstverordnung",
                "Die geltende Fassung lesen, zur Kenntnis nehmen und pflegen.",
                """
                <p>Die <strong>Dienstverordnung</strong> hat eine eigene Seite, du findest sie unten unter <em>Hilfe</em>.
                Nur dort steht ihr geltender Wortlaut. Dieses Handbuch gibt ihn nicht wieder, es erklärt nur, wie die
                Seite funktioniert.</p>
                <p>Die Dienstverordnung ist in <strong>Abschnitte</strong> gegliedert, jeder Abschnitt in
                <strong>Absätze</strong>. Die Abschnitte stehen links, ein Klick öffnet einen mit seinen Absätzen. Die
                Startansicht heißt <em>Überblick</em>, aufgehobene Absätze findest du links unter <em>Aufgehoben</em>.
                Gilt ein Absatz nur für eine Einheit, steht darüber <em>Zur Kenntnis nehmen muss</em> mit der Einheit.
                Unter jedem Absatz steht, welche Fassung gilt und seit wann, etwa <em>Fassung 3, gilt seit dem …</em>.</p>
                <p>Oben steht das <strong>Suchfeld</strong>. Ab zwei Zeichen zeigt die Seite alle Absätze, die
                passen, nach Abschnitten geordnet, und hebt die Fundstellen hervor.
                Gesucht wird in Überschriften, Abschnittstiteln und im Text. Jedes Wort muss vorkommen,
                Groß- und Kleinschreibung und Umlaute spielen keine Rolle. Ein Klick auf einen Treffer springt zum
                Absatz an seiner Stelle, den Link dahin kannst du teilen.</p>
                <p>Jeder Absatz hat eine <strong>Zielgruppe</strong>: das ganze FIB, die Administration
                Division, die ID oder das HRT. Absätze, die früher an die CTD gingen, richten sich jetzt an die
                ID. Wer dazugehört, muss den Absatz zur Kenntnis nehmen.
                Was du noch offen hast, trägt <em>Neu für dich</em> und steht als Zahl beim Menüpunkt und in
                <em>Meine Schicht</em>. Einen Absatz bestätigst du mit <em>Zur Kenntnis genommen</em>. Im
                <em>Überblick</em> nimmt <em>Alle gelesen</em> unter <em>Neu für dich</em> genau die Absätze zur
                Kenntnis, die dort stehen. Bekommt ein Absatz eine neue Fassung,
                ist er für seine Zielgruppe wieder offen. Eine reine <strong>Schreibkorrektur</strong> fragt
                niemanden erneut.</p>
                <p><em>Fassungen und Verknüpfungen</em> unter einem Absatz öffnet seine eigene Seite. Dort stehen alle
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
                        "Abschnitt links wählen. Über dem Absatz steht, für welche Einheit er gilt."),
                    new Step("Search", "Suchen",
                        "Begriff ins Suchfeld tippen. Ein Treffer springt zum Absatz an seiner Stelle."),
                    new Step("DoneOutline", "Alle gelesen",
                        "Im Überblick unter „Neu für dich“. Nimmt genau die Fassungen zur Kenntnis, die dort stehen."),
                    new Step("Compare", "Fassungen vergleichen",
                        "Den Absatz öffnen, zwei Fassungen wählen und die Änderungen Wort für Wort ansehen."),
                    new Step("Edit", "Pflegen (Führung)",
                        "Neue Fassung mit Änderungsnotiz, Zielgruppe, Reihenfolge, Aufheben oder Papierkorb."),
                ]),

            new Article("art-dvo-schusswaffengebrauch", "schusswaffengebrauch", "Schusswaffengebrauch melden",
                "Wie der Knopf funktioniert und wer die Meldungen sieht.",
                """
                <p>Den Gebrauch einer Schusswaffe in einer Einsatzlage hältst du auf dieser Seite fest. Wer dazu
                verpflichtet ist, regelt die <em>Dienstverordnung</em> (unten unter <em>Hilfe</em>). Melden kann jeder
                interne Agent.</p>
                <p>Unten in der Leiste sitzt der Knopf <em>Schusswaffengebrauch melden</em>, auf dem Handy liegt er im
                <em>Menü</em>. Ein Klick öffnet einen Dialog mit einem Feld für die <strong>Begründung</strong>. Ein, zwei
                Sätze genügen: wie war die Lage, warum war der Gebrauch nötig, was ist daraus geworden. Gespeichert werden
                dein Name, der Zeitpunkt und die Begründung. Ein angefangener Text bleibt als Entwurf erhalten, falls du
                den Dialog schließt, und verschwindet nach dem Speichern.</p>
                <p>Haben weitere Agenten geschossen, wählst du sie im selben Dialog unter <em>Wer hat noch
                geschossen?</em> aus. Mit <em>Melden</em> schickst du alles ab. Jeder von ihnen bekommt einen eigenen
                Eintrag mit derselben Begründung und demselben Zeitpunkt, und die Listen zeigen dazu „gemeinsam mit …“.
                Wähle nur, wer selbst geschossen hat.</p>
                <p>Trag die Meldung ein, sobald die Lage vorbei ist, solange du dich noch genau erinnerst.</p>
                <p>Wer die Meldungen sieht, ist bewusst eng gefasst:</p>
                <ul>
                <li>Die Übersicht <em>Schusswaffengebrauch</em> im Bereich <em>Leitung</em> zeigt der Führung und
                der Aufsicht alle Meldungen, filterbar nach Agent, Division und Zeitraum. Die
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
                <p>Eine Meldung löschen darf nur die Führung, nie die eigene; sie landet im <em>Papierkorb</em> und lässt
                sich von dort zurückholen. Wer eine Meldung vergessen hat, trägt sie nach, mit der Begründung, warum erst
                jetzt.</p>
                """,
                NavKey: "schusswaffengebrauch",
                Steps:
                [
                    new Step("Add", "Knopf unten", "Unten auf „Schusswaffengebrauch melden“ klicken, auf dem Handy im Menü."),
                    new Step("Edit", "Begründung schreiben",
                        "Lage, Anlass und Ergebnis in zwei, drei Sätzen, dazu die weiteren Agenten, die geschossen haben."),
                    new Step("Save", "Melden",
                        "Die Meldung steht danach in deiner Personalakte und in der Übersicht der Führung."),
                ]),

            new Article("art-aktivitaeten", "dienst-aktivitaeten", "Dienst-Aktivitäten (Archiv)",
                "Die früheren Einsatzvermerke. Neue Einsätze sind Operationen.",
                """
                <p>Bis November 2026 hielten wir Einsätze als <strong>Dienst-Aktivität</strong> fest: Titel,
                Art, Datum und ein Aktivitätsvermerk nach Vorlage. Neue Aktivitäten gibt es nicht mehr. Ein
                Einsatz ist jetzt eine <em>Operation</em> mit Einsatztagebuch, Beteiligten und Einsatzbericht
                (siehe <em>Operationen</em>).</p>
                <p>Die alten Einträge (<em>Aktivitäten (Archiv)</em>) bleiben für alle lesbar, sind an der Fraktion
                sichtbar und zählen weiter für ihren Bedrohungs-Score. Einen eigenen Menüpunkt haben sie nicht mehr,
                unter einem Eintrag führt <em>Alle Aktivitäten</em> zur ganzen Liste. Bearbeiten darf sie wie bisher
                nur, wer sie geschrieben hat, oder die Führung.</p>
                <p>Für den schnellen Eintrag zwischendurch nimmst du <em>Schnellerfassung</em> unten in der Leiste,
                Reiter <em>Einsatz</em>.</p>
                """,
                NavKey: "aktivitaeten"),

            new Article("art-bestenliste", "bestenliste", "Bestenliste",
                "Das Ranking und was es wirklich misst.",
                """
                <p>Die <strong>Bestenliste</strong> steht bei <em>Personal</em> (Bereich <em>Dienststelle</em>) in
                der Liste links. Sie stellt die Agenten nach Ermittlungsarbeit und Einsätzen gegenüber,
                über Woche, Monat oder insgesamt.</p>
                <p>Jeder Beitrag bringt <strong>Grundpunkte</strong>, und wo du schreibst, kommen
                <strong>Textpunkte</strong> nach der Länge dazu. Der Zuwachs wird mit der Länge kleiner und hat
                je Art eine Obergrenze: ein ausführlicher Einsatzbericht bringt viel, ein aufgeblähter nicht
                unbegrenzt mehr. Links kannst du unter <em>Neben den Punkten</em> die <em>Punkte für Texte</em>
                wählen, dann siehst du, was aus Texten kommt.</p>
                <ul>
                <li><strong>Akten</strong>: Person 3, Fraktion, Personengruppe, Partei oder Route 5, Vorgang 5, Operation
                und Ermittlung je 10, dazu Textpunkte für Beschreibung, Ablauf, Bemerkungen, Ergebnis und Tathergang, bei
                Operation und Ermittlung bis zu 20.</li>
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
                <p>Die Führung ab Deputy Section Chief steht links unter <em>Außer Wertung</em>: Ihre Arbeit zählt mit,
                belegt aber keinen Platz. Sonst würde die Liste ausschließlich abbilden, wer am längsten dabei ist.</p>
                """,
                NavKey: "bestenliste"),

            new Article("art-benachrichtigungen", "benachrichtigungen", "Benachrichtigungen",
                "Die Glocke, was dort landet und warum.",
                """
                <p>Oben rechts steht <em>Meldungen</em>, die <strong>Glocke</strong>. Dort landet alles, was dich persönlich
                betrifft: eine Erwähnung in einer Notiz, ein Reminder, eine Änderung an einer
                Akte, der du folgst, eine Entscheidung über deinen Antrag.</p>
                <p>Jede Benachrichtigung führt mit einem Klick genau dorthin, wo etwas passiert ist. Gelesene
                verschwinden aus der Zahl, nicht aus der Liste.</p>
                <p>Die Glocke zeigt nur die zwanzig neuesten. Alles davor steht hinter <em>Alle ansehen</em> ganz
                unten in der Glocke: dort kannst du nach Art und Zeitraum filtern,
                nur die ungelesenen zeigen und seitenweise zurückblättern.</p>
                <p>Hast du etwas versehentlich angeklickt, holst du den Merker dort zurück: <em>Als ungelesen</em> an der
                Zeile. Die Meldung zählt dann wieder in der Glocke, und unter <em>Ungelesen</em> findest du sie im
                Posteingang auch dann, wenn sie älter als die zwanzig neuesten ist. Solange eine Meldung zu einer
                beobachteten Akte ungelesen ist, kommt zu dieser Akte keine zweite dazu, die offene sagt ja schon, dass
                sich dort etwas getan hat.</p>
                <p>Was die Glocke klingeln lässt, stellst du in deinem <em>Profil</em> unter <em>Benachrichtigungen</em>
                ein. Die Arten sind nach Themen geordnet, je Art ein Schalter unter <em>App</em>. Eine ausgeschaltete Art
                geht nicht verloren: sie landet gelesen im Posteingang, nur die Zahl an der Glocke bleibt still. Mit
                <em>Ruhe während meiner Abmeldung</em> unter <em>Allgemein</em> gilt das für alle Arten, solange eine
                Abmeldung den heutigen Tag abdeckt. Erwähnungen, Meldungen zu deinem Konto, Einsatzalarme, der Ausgang
                eines Disziplinarverfahrens gegen dich und die Bitte der Führung um eine Rückmeldung kommen immer an.</p>
                <p>Jede Meldung der Glocke kann dich auch auf <strong>Discord</strong> erreichen. Was dort ankommt, ist
                bewusst knapp: eine Zeile, die sagt, welche Art von Meldung es gibt, und ein Link, nie der Titel einer
                Akte.</p>
                <p>Ob und wann, legst du im selben Abschnitt neben dem Schalter fest, je Art <em>Sofort</em>,
                <em>Gesammelt</em> oder <em>Nie</em>. Erwähnungen, Aufgaben, Einladungen zu einem Termin, Reminder,
                überfällige Quittierungen (Aushänge, die du noch nicht bestätigt hast), Tests, Treffer gespeicherter
                Suchen und der Chat deiner Taskforces stehen von Anfang an auf <em>Sofort</em>, alles andere auf
                <em>Nie</em>, bis du es einschaltest. Neue Nachrichten im Chat einer Taskforce pingen dich einmal, danach
                erst wieder, wenn du den Chat geöffnet hast. Gesammeltes kommt einmal am Tag um 18 Uhr als
                <em>Tagesüberblick</em>, eine Zeile mit der Zahl der Meldungen, die du bis dahin noch nicht gelesen hast.
                Was du vorher in der Glocke liest, pingt dich also gar nicht mehr. Eine Art, die du für die Glocke
                ausgeschaltet hast, kommt schon gelesen an und fehlt deshalb auch im Tagesüberblick. Aushänge am
                Brett, Besprechungen und andere Rundrufe pingen zusätzlich eine ganze Rolle im Kanal; die schaltest du in
                Discord selbst stumm. Bittet dich die Führung um eine Rückmeldung, weil sie lange nichts von dir gesehen
                hat, pingt das immer sofort. Abgemeldet bekommst du diese Bitte gar nicht erst.</p>
                <p>Die meisten Pings kommen als <strong>Direktnachricht vom Bot</strong>, dem Konto, mit dem die Seite in
                Discord schreibt, sobald ein Admin Direktnachrichten an Agenten einschaltet. Nur die Arten von Anfang an
                haben auch einen eigenen Kanal. Willst du sie lieber dort als Erwähnung, schalte <em>Alles als
                Direktnachricht vom Bot</em> unter <em>Allgemein</em> aus. Alle anderen Arten kommen immer privat, weil
                ein geteilter Kanal sonst zeigen würde, wer welche Meldung bekommt; ohne Direktnachrichten bleiben sie
                still.</p>
                <p>Dafür muss Discord dem Bot erlauben, dir zu schreiben. Hast du in den Privatsphäre-Einstellungen des
                Servers Direktnachrichten gesperrt, fallen nur die Pings mit eigenem Kanal für dich dorthin zurück,
                und dein Profil sagt dir, dass Discord keine Direktnachrichten zulässt. Erlaubst du sie wieder, kommt
                der nächste Ping wieder privat.</p>
                <p>Hast du die FIB-App auf dem <strong>Handy</strong> und dort Benachrichtigungen eingeschaltet, kommt
                jeder Ping, den Discord dir privat schicken würde, zusätzlich als Meldung aufs Handy, auch wenn Discord
                aus ist oder dein Konto nicht verknüpft. Es gilt dieselbe Wahl je Art, und der Tagesüberblick kommt
                ebenfalls. Wie du das einschaltest, steht unter <em>Die FIB-App aufs Handy holen</em>.</p>
                """,
                NavKey: "benachrichtigungen",
                Steps:
                [
                    new Step("Inbox", "Alle Meldungen öffnen", "Ganz unten in der Glocke „Alle ansehen“, oder im Menü hinter deinem Namen „Benachrichtigungen“."),
                    new Step("FilterAlt", "Eingrenzen",
                        "Nach Art, Zeitraum oder nur ungelesene. Den Filter kannst du dir als Ansicht merken."),
                    new Step("MarkEmailUnread", "Merker zurückholen",
                        "„Als ungelesen“ an der Zeile holt den Merker zurück, ohne die Akte zu öffnen."),
                ]),

            new Article("art-schnellerfassung", "schnellerfassung", "Schnell etwas festhalten",
                "Die Wege, die weniger als eine Minute brauchen.",
                """
                <p>Vieles muss nur festgehalten, nicht ausgearbeitet werden. Dafür gibt es die kurzen Wege:</p>
                <ul>
                <li><em>Schnellerfassung</em> unten in der Leiste legt eine neue Akte an, schreibt eine Notiz oder
                hält einen Einsatz fest.</li>
                <li><strong>Strg+K</strong> öffnet überall die Schnellsuche, der schnellste Weg zu einer Akte, ohne die
                aktuelle Seite zu verlassen.</li>
                <li>Eine <strong>Notiz</strong> an der Akte ist immer richtig, wenn du dir nicht sicher
                bist, wohin etwas gehört.</li>
                <li>Ein <strong>Bild</strong> fügst du mit Strg+V direkt in ein Textfeld ein; es landet an der
                Akte, nicht bei dir.</li>
                <li>Ein <strong>Reminder</strong> kostet zehn Sekunden und verhindert, dass etwas
                vergessen wird.</li>
                </ul>
                <p>Die Regel dahinter: lieber eine unvollständige Notiz heute als ein perfekter Bericht, den
                nie jemand schreibt.</p>
                """),

            new Article("art-feedback", "feedback", "Feedback zur Seite",
                "Wenn etwas fehlt oder nicht funktioniert.",
                """
                <p>Unter <em>Hilfe</em> und dann <em>Feedback</em> meldest du, was an dieser Seite
                nicht stimmt oder fehlt: ein Fehler, ein Wunsch, eine Verständnisfrage.</p>
                <p>Schreib dazu, <strong>was du tun wolltest</strong> und was stattdessen passiert ist. Das ist
                der Unterschied zwischen einer Meldung, die sich beheben lässt, und einer, die zurückkommt.</p>
                <p>Wenn es um einen Fehler geht: die Fassung, mit der du arbeitest, steht unten auf der Seite
                <em>Neuerungen</em>. Nenn sie mit.</p>
                <p>Steht auf der Seite eine <strong>Nummer</strong> wie F-7K3QM, schreib sie dazu. Unter ihr ist der
                Fehler schon festgehalten.</p>
                """,
                NavKey: "feedback"),
        ]);
}
