using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Chapter three: the work itself - cases, operations, surveillance, analysis.</summary>
internal static class InvestigationChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-ermitteln", "ermitteln", "Ermitteln",
        "Vorgänge, Operationen, Taskforces, Observationen, Doks und die Auswertung.", "Radar",
        [
            new Article("art-ebenen", "die-vier-ebenen", "Vorgang, Operation, Taskforce: was wofür",
                "Vier Ebenen, die oft verwechselt werden. Ein Bild schafft Klarheit.",
                """
                <p>Vier Aktenarten klingen ähnlich und meinen Verschiedenes. Der Unterschied ist die
                <strong>Größe des Ausschnitts</strong>:</p>
                <ul>
                <li><strong>Personen- und Fraktionsakte</strong>: was über ein Subjekt bekannt ist. Sie lebt
                dauerhaft.</li>
                <li><strong>Vorgang</strong>: eine Ermittlung, die mehrere Akten zusammenfasst. Sie hat einen
                Anfang und ein Ende.</li>
                <li><strong>Operation</strong>: ein konkreter Einsatz mit Ort, Zeit und Ergebnis. Sie dauert
                Stunden, nicht Wochen.</li>
                <li><strong>Taskforce</strong>: eine Mannschaft, nicht ein Sachverhalt. Sie ist die Antwort
                auf „wer arbeitet daran“.</li>
                </ul>
                <p>Faustregel: Ein <em>Sachverhalt</em> ist ein Vorgang, ein <em>Termin</em> ist eine
                Operation, eine <em>Gruppe Menschen</em> ist eine Taskforce.</p>
                """,
                DiagramKey: "akten-ebenen"),

            new Article("art-vorgaenge", "vorgaenge", "Vorgänge",
                "Die Sammelakte, die mehrere andere Akten bündelt.",
                """
                <p>Ein <strong>Vorgang</strong> ist die Sammelakte, die mehrere Akten bündelt. Er hat einen Status
                (<em>Offen</em>, <em>In Bearbeitung</em>, <em>Ruht</em>, <em>Abgeschlossen</em>,
                <em>Archiviert</em>), beteiligte Agenten und im Abschnitt <em>Inhalt</em> alles, was dazu
                gehört.</p>
                <p>Alles, was du an einen Vorgang verknüpfst, also Personen, Fraktionen, Dokumente und Operationen,
                erscheint gebündelt im Abschnitt <em>Inhalt</em>, nach Aktenart gruppiert. Das ist der Punkt
                des Vorgangs: eine Stelle, an der der ganze Fall steht.</p>
                <p>Setze den Status <em>Ruht</em> statt abzuschließen, wenn ihr auf etwas wartet. Ein
                abgeschlossener Vorgang, der wieder aufgemacht wird, verliert seinen Abschlusszeitpunkt.</p>
                <p>Ist das <strong>Bearbeiten direkt in der Akte</strong> eingeschaltet, änderst du Titel, Typ, Status
                und die Texte unter <em>Stammdaten</em> einzeln in einem kleinen Fenster, genau wie bei einer Operation.</p>
                """,
                NavKey: "vorgaenge"),

            new Article("art-operationen", "operationen", "Operationen",
                "Der Einsatzbericht: Ort, Zeit, Beteiligte, Ergebnis.",
                """
                <p>Eine <strong>Operation</strong> ist ein einzelner Einsatz: Zugriff, Durchsuchung,
                Beobachtungsfahrt. Sie hat Ort und Zeit, die beteiligten Agenten und einen Status von
                <em>Geplant</em> über <em>Laufend</em> zu <em>Abgeschlossen</em> oder
                <em>Abgebrochen</em>.</p>
                <p>Leg die Operation <strong>vorher</strong> an, wenn es geht. Dann steht der Auftrag fest,
                bevor jemand losfährt, und hinterher fehlt nur noch das Ergebnis.</p>
                <p>Verknüpfe sie mit dem Vorgang, zu dem sie gehört. Eine Operation, die an keinem Vorgang
                hängt, ist hinterher nicht mehr auffindbar.</p>
                <p>Solange sie <em>Laufend</em> ist, führt ihr an der Akte das <strong>Einsatztagebuch</strong>:
                kurze Zeilen als <em>Lagemeldung</em>, <em>Anforderung</em> oder <em>Ergebnis</em>, mit Uhrzeit und
                auf Wunsch einem Ort. Wer die Akte offen hat, sieht jede Zeile sofort. Schreiben dürfen die
                zugeteilten Agenten, das HRT und die Führung. Ist die Operation beendet, gehen neue Zeilen als
                <em>Nachtrag</em> hinein. Mit <em>In Ablauf übernehmen</em> landet das Protokoll im Feld
                <em>Ablauf</em>; steht dort schon Text, wählst du anhängen oder ersetzen. Eine Zeile gibst du im
                Abschnitt <em>Einsatztagebuch</em> mit <em>Meldung schreiben</em> ein.</p>
                <p>Was ihr findet, hältst du im Abschnitt <strong>Beweisprotokolle</strong> mit <em>Protokoll
                anlegen</em> fest: ein Protokoll je Fahrzeug
                oder Person, mit Gegenständen, Geld, Bildern und dem Agenten, der es gesichert hat. Hängst du Screenshots
                vom Kofferraum oder Inventar an, auch mit Strg+V, füllt <em>Auslesen</em> die Liste aus. Prüf sie, bevor
                du speicherst. Steht das Kennzeichen in einer Personenakte, schlägt die Seite die Person als Halter vor.
                Mit <em>In Asservatenkammer einlagern</em> öffnet sich der Eintrag fertig ausgefüllt. Danach zeigt das
                Protokoll das Aktenzeichen des Eintrags, und Gegenstände und Geld sind gesperrt. Geld wird nie
                eingelagert, das buchst du in der <em>Kasse</em>. Partnerbehörden sehen die Protokolle nicht.</p>
                <p>Die Operation ist auch der <strong>Einsatzbericht</strong>, auch für die Lage einer anderen
                Behörde. Wann einer fällig ist, regelt die <em>Dienstverordnung</em> (unter <em>Hilfe</em> in der
                Fußzeile). Auf
                der Seite gehören hinein: Beginn mit Uhrzeit, Leitung und beteiligte Agents, bei der Lage einer
                anderen Behörde die <em>Legitimation</em>, der Sachverhalt im <em>Ablauf</em> und der
                Abschlussvermerk im <em>Ergebnis</em>. Beteiligte Behörden, Beweismittel, Fahrzeuge oder
                Forderungen trägst du ein, wenn es sie gibt.</p>
                <p>Im Abschnitt <em>Beziehungen</em> hängst du mit <em>Beteiligten hinzufügen</em> die Gruppierung
                an und die Personen mit ihrer
                Rolle: <em>Beschuldigter</em>, <em>Geisel</em>, <em>Opfer</em>, <em>Zeuge</em> und so weiter. Eine
                verknüpfte Fraktion zählt den Einsatz für ihren Bedrohungs-Score und ihre Aktualität, sobald er
                läuft oder vorbei ist, ein geplanter noch nicht. Die Druckansicht gibt das Ganze als Einsatzbericht
                aus; leere Abschnitte fallen weg.</p>
                <p>Schnell geht es über <em>Schnellerfassung</em> in der Fußzeile, Reiter <em>Einsatz</em>: Titel,
                Zeit, Art und Fraktion. Läuft der Einsatz noch, landest du gleich im Einsatztagebuch.</p>
                <p>Ist das <strong>Bearbeiten direkt in der Akte</strong> eingeschaltet, klickst du unter
                <em>Stammdaten</em> auf eine Angabe, änderst sie in einem kleinen Fenster und klickst auf <em>Speichern</em>.
                Die langen Texte haben darunter je einen eigenen Knopf, etwa <em>Ablauf ändern</em> oder <em>Ergebnis
                eintragen</em>. Hat ein Kollege dasselbe inzwischen geändert, wird nichts still überschrieben: Das Fenster
                sagt es dir, und erst wenn du noch einmal speicherst, gilt deine Änderung. Auch
                <em>Bearbeiten</em> speichert nur, was du dort geändert hast.</p>
                """,
                NavKey: "operationen",
                Steps:
                [
                    new Step("AddCircle", "Operation anlegen",
                        "Unter Operationen auf Neue Operation. Titel, Ort und geplante Zeit reichen für den Anfang."),
                    new Step("Group", "Agenten zuteilen",
                        "Nur zugeteilte Agenten erscheinen später im Bericht als beteiligt."),
                    new Step("Hub", "Gruppierung und Personen verknüpfen",
                        "Die Fraktion als Beteiligte, Personen mit Rolle. Erst dann zählt der Einsatz für die Fraktion."),
                    new Step("PlayArrow", "Auf laufend setzen",
                        "Damit sieht die Dienststelle, dass gerade etwas passiert."),
                    new Step("ListAlt", "Einsatztagebuch führen",
                        "Lage, Anforderungen und Ergebnisse gleich während des Einsatzes eintragen, nicht hinterher aus dem Gedächtnis."),
                    new Step("Description", "Ergebnis nachtragen",
                        "Abschlussvermerk, Beweismittel, Legitimation. Ohne Nachtrag war die Operation umsonst."),
                ]),

            new Article("art-einsatzalarme", "einsatzalarme", "Einsatzalarme",
                "Kurzfristig Agenten zusammenrufen und sehen, wer kommt.",
                """
                <p>Ein <strong>Einsatzalarm</strong> ruft Agenten kurzfristig zusammen. Du gibst die
                <em>Lage</em> in einem Satz an, auf Wunsch einen <em>Ort</em>, und wählst, wen er trifft:
                <em>alle Agenten</em> oder eine Division, also die ID oder das HRT. Das Board wird nur bei
                <em>alle Agenten</em> gerufen. Wer heute abgemeldet ist, bekommt keinen Alarm.</p>
                <p>Auslösen darf die Führung. Jeder andere Agent mit Schreibrecht darf es nur bei
                <strong>Gefahr im Verzug</strong>: dann ist eine Begründung Pflicht, und die Führung wird sofort
                benachrichtigt. Ein Alarm ohne echten Anlass schadet allen, denn er soll ernst genommen werden.</p>
                <p>Jeder Gerufene bekommt eine Glocke, die sich nicht stummschalten lässt, und einen Ping im
                Discord. Oben auf jeder Seite steht ein Balken mit <em>Komme</em> und <em>Komme nicht</em>, bis du
                antwortest. Auf der Alarmseite heißen die Knöpfe <em>Ich komme</em> und <em>Ich komme nicht</em>. Die Antwort lässt sich ändern, solange der Alarm läuft. Auf der Alarmseite
                sehen alle live, wer kommt, wer absagt und wer noch offen ist.</p>
                <p>Wer den Alarm ausgelöst hat, kann die Offenen <strong>einmal</strong> mit <em>Offene nochmal
                rufen</em> erneut rufen. Wie lange der Alarm läuft, bestimmst du beim Auslösen im Feld
                <em>Dauer in Minuten</em> oder mit <em>dauer</em> bei <code>/alarm</code> im Discord, von 1 bis 120
                Minuten. Lässt du es leer, gilt die Vorgabe, die ein Admin in den Einstellungen festlegt; ohne eine
                solche Vorgabe sind es 30 Minuten. Danach schließt sich der Alarm selbst; der Auslöser oder die
                Führung kann ihn vorher mit <em>Beenden</em> schließen.</p>
                <p>Ist der Alarm beendet, machen der Auslöser oder die Führung mit <em>Operation
                daraus machen</em> eine laufende Operation oder hängen ihn mit <em>An Operation hängen</em> an eine
                bestehende. Alle, die <em>Komme</em> gesagt haben, werden dort als Beteiligte eingetragen.
                Anhängen darfst du nur, wenn du zur Führung gehörst oder Ermittlungsleiter dieser Operation bist.</p>
                <p>HRT und Führung können einen Alarm als <strong>Verschlusssache</strong> auslösen. Er erreicht dann
                nur das HRT und die Führung, und andere Agenten sehen ihn auch in der Liste nicht. Wird daraus eine
                Operation, bekommt sie die Freigabestufe RAP. Neu anlegen können sie deshalb nur das HRT, Agenten mit
                RAP-Freigabe, das Board und Admins; alle anderen hängen den Alarm an eine bestehende Operation. Alarme
                für das HRT und Verschlusssachen gehen im Discord in einen eigenen Kanal, wenn ein Admin ihn eingerichtet hat; eine Verschlusssache ohne diesen Kanal
                bleibt dem Discord ganz fern.</p>
                <p>Für geplante Termine wie Übungen sendet die Führung statt eines Alarms einen <strong>Ping</strong>:
                mit Datum, Uhrzeit und auf Wunsch einem Ort, höchstens 30 Tage im Voraus. Geantwortet wird genauso mit
                <em>Komme</em> oder <em>Komme nicht</em>, und zwar bis zum Termin. Ein Ping wird keine Operation.</p>
                """,
                NavKey: "einsatzalarme",
                Steps:
                [
                    new Step("NotificationsActive", "Alarm auslösen",
                        "Unter Einsatzalarme auf Alarm auslösen. Lage, Ort, Ziel und Dauer angeben, bei Gefahr im Verzug die Begründung."),
                    new Step("Event", "Ping senden",
                        "Unter Einsatzalarme auf Ping senden, neben Alarm auslösen. Worum es geht, Datum, Uhrzeit, Ort und Ziel angeben."),
                    new Step("CheckCircle", "Antworten",
                        "Im Balken oben Komme oder Komme nicht wählen, auf der Alarmseite Ich komme oder Ich komme nicht."),
                    new Step("Radar", "In eine Operation überführen",
                        "Nach dem Ende eine Operation anlegen oder den Alarm an eine bestehende hängen."),
                ]),

            new Article("art-taskforces", "taskforces", "Taskforces",
                "Eine Einheit mit Auftrag, Genehmigung und eigenem Chat.",
                """
                <p>Eine <strong>Taskforce</strong> ist eine Mannschaft für eine bestimmte Aufgabe. Sie wird
                beantragt und muss von der Führung <strong>genehmigt</strong> werden. Der Status geht von
                <em>Beantragt</em> zu <em>Genehmigt</em>, <em>Abgelehnt</em> oder <em>Aufgelöst</em>.</p>
                <p>Sie hat einen eigenen <strong>Chat</strong>, in dem nur die zugeteilten Agenten schreiben.
                Und sie <em>schließt andere aus</em>: Wer weder zugeteilt ist noch zur Führung oder Aufsicht gehört,
                sieht die Taskforce gar nicht, weder in der Liste noch in der Suche. Eine eigene Nachricht änderst
                du über die drei Punkte mit <em>Bearbeiten</em>. Danach steht <em>bearbeitet</em> daran. Ein Klick
                darauf zeigt dir und der Führung, was vorher dastand.</p>
                <p>Was im Chat neu ist, siehst du, ohne hineinzuschauen: In der Liste steht neben jeder deiner
                Taskforces, wie viele <strong>Nachrichten anderer</strong> du noch nicht gelesen hast, und in der
                Akte trägt der Abschnitt <em>Chat</em> dieselbe Zahl. Öffnest du den Chat, trennt eine Linie
                <em>Neu seit deinem letzten Besuch</em> das Gelesene vom Neuen, und der Zähler steht wieder auf null.
                Gezählt wird nur in Taskforces, denen du zugeteilt bist, und erst ab dem Tag, an dem du dazugekommen
                bist.</p>
                <p>Der <strong>Umfang</strong> unterscheidet innerbehördlich von überbehördlich. Eine
                überbehördliche Taskforce ist die Form, in der mit LSPD, DoJ oder LSMD zusammengearbeitet
                wird. Dort trägst du ein, welche <strong>Behörden beteiligt</strong> sind; das ändern nur die Führung
                und die Leitung der Taskforce. Partnerkonten sehen die Taskforce nur, wenn sie ihnen freigegeben ist
                oder ihre Einheitsleitung alles sieht, und die Agentenliste bleibt intern. Im Abschnitt
                <em>Ermittlungen</em> liegen die gemeinsamen Ermittlungsakten; eine Taskforce mit offenen Ermittlungen
                lässt sich nicht löschen.</p>
                <p>Wer die <strong>Leitung</strong> hat, zeigt die Rolle im Abschnitt <em>Agenten</em>:
                <em>Chefermittler</em>, <em>ID-Lead</em> oder <em>HRT-Lead</em>, sonst <em>Mitglied</em>. Gesetzt
                wird sie dort beim jeweiligen Agenten.</p>
                """,
                NavKey: "taskforces"),

            new Article("art-observationen", "observationen", "Observationen",
                "Beobachtung festhalten: wer, wann, wo, was gesehen.",
                """
                <p>Eine <strong>Observation</strong> hält eine Beobachtung fest: Zeitpunkt, Ort, was
                beobachtet wurde und wer beobachtet hat. Sie hängt an der Personenakte im Abschnitt
                <em>Überwachung</em>, dort trägst du sie mit <em>Überwachung eintragen</em> ein.</p>
                <p>Schreib auf, was du <strong>gesehen</strong> hast, nicht was du daraus schließt. „Traf sich
                um 21:40 vor dem Lager mit zwei Unbekannten“ ist eine Observation. „Übergabe von Ware“ ist
                eine Schlussfolgerung und gehört ins Feld <em>Ergebnis / Folgerung</em>.</p>
                <p>Observationen zählen in den Bedrohungs-Score ein, allerdings mit abnehmendem Gewicht: eine
                Beobachtung von gestern wiegt schwerer als eine vom Frühjahr.</p>
                """),

            new Article("art-doks", "doks", "Personen-Doks",
                "Das Protokoll einer Vernehmung oder Maßnahme.",
                """
                <p>Ein <strong>Dok</strong> ist das Protokoll einer Maßnahme an einer Person: Vernehmung,
                Zugriff, Befragung. Es steht im Abschnitt <em>Doks</em> ihrer Akte und hält fest, was geschehen ist
                und wie es ausging. Jedes Dok hat eine eigene Seite mit eigener Adresse, dort bearbeitest und
                löschst du es auch.</p>
                <p>Der <strong>Ausgang</strong> kennt vier Werte: <em>Läuft noch</em>, <em>Offiziell
                entlassen</em>, <em>Amnestie-Spritze</em> und <em>Erschossen</em>. Er ist keine Formalie: Er
                entscheidet mit darüber, wie schwer die Person im Bedrohungs-Score wiegt.</p>
                <p>Ein Dok hat keine eigene Freigabestufe, es folgt der Personenakte. Wer die Akte nicht lesen darf,
                sieht auch ihre Doks nicht.</p>
                """),

            new Article("art-informanten", "informanten", "Informanten",
                "V-Personen führen und warum es hier keine Decknamen gibt.",
                """
                <p>Ein <strong>Informant</strong> (V-Person) ist eine Quelle aus dem Milieu. Die Akte hält
                fest, wer die Person ist, welcher Agent sie führt, und protokolliert jedes Treffen mit Datum
                und Inhalt.</p>
                <p>Anders als man erwarten würde gibt es <strong>keinen Decknamen und keine zweite
                Geheimhaltungsstufe</strong>. Hat der Informant eine Personenakte, verknüpfst du sie mit ihm, und jeder
                interne Agent darf mit jeder V-Personen-Akte arbeiten. Partnerkonten sehen davon
                nichts.</p>
                <p>Trag jedes Treffen zeitnah mit <em>Treffen eintragen</em> ein. Der Wert eines Informanten liegt im Verlauf: Eine einzelne
                Meldung ohne Vorgeschichte lässt sich nicht einordnen.</p>
                """,
                NavKey: "informanten"),

            new Article("art-entfuehrungen", "entfuehrungen", "Entführungen",
                "Wenn ein eigener Agent in fremde Hände gerät.",
                """
                <p>Der Bereich <strong>Entführungen</strong> behandelt einen einzigen Fall: ein FIB-Agent
                wurde entführt. Festgehalten wird, wer die Täter sind, wie lange es dauerte und vor allem, <strong>welche Informationen abgeflossen sind</strong>.</p>
                <p>Zu jeder Entführung lassen sich die Akten benennen, die als kompromittiert gelten müssen.
                Sie werden markiert, damit jeder, der sie später öffnet, weiß, dass die Gegenseite ihren
                Inhalt womöglich kennt.</p>
                <p>Melde eine Entführung auch dann, wenn scheinbar nichts passiert ist. Die Einschätzung, was
                abgeflossen ist, trifft nicht der Betroffene.</p>
                """,
                NavKey: "entfuehrungen"),

            new Article("art-ermittlungen", "ermittlungen", "Ermittlungen",
                "Die gemeinsame Ermittlungsakte mit der DoJ: Zeugen, Beweise, Vernehmungen, Anordnungen.",
                """
                <p>Eine <strong>Ermittlung</strong> ist die Akte, die FIB und DoJ gemeinsam führen. Sie hängt meist an
                einer <strong>Taskforce</strong> und bekommt ein Aktenzeichen mit <em>ER</em>. Daneben stehen das
                Aktenzeichen der SID und der 5Net-Eintrag, der Status (<em>Ermittlung</em>, <em>Anklage erhoben</em>,
                <em>Hauptverhandlung</em>, <em>Eingestellt</em>, <em>Abgeschlossen</em>) und der Anklage-Vermerk.</p>
                <p>Die Akte hat feste Abschnitte in der Liste links: <em>Deckblatt</em>, <em>Tatvorwurf</em> (Paragrafen aus dem Gesetzbuch mit Prüfung),
                <em>Tathergang</em>, <em>Zeugen &amp; Beschuldigte</em> (mit Status), <em>Beweismittel</em>
                (laufend nummeriert, mit Bildern), <em>Vernehmungen</em> (Frage und Antwort, bei mehr als vier
                Fragen mit Nummern zum Springen), <em>To-Do</em>, <em>Notizen</em>, <em>Anordnungen</em>,
                <em>Verknüpfungen</em>, <em>Beteiligte &amp; Zugriff</em> und <em>Verlauf</em>.</p>
                <p>Soll jemand in eine Fraktion <strong>eingeschleust</strong> werden, legst du die Akte mit der Art
                <em>Infiltration</em> an. Sie ist dieselbe Akte mit denselben Abschnitten und Rechten, steht aber in
                der Liste unter <em>Infiltrationen</em>. Die Art lässt sich unter <em>Bearbeiten</em> jederzeit
                ändern.</p>
                <p><strong>Sehen darf sie nur, wer eingetragen ist.</strong> Dazu kommen die Leitung der Taskforce und die
                Führung (beide bearbeiten alles) sowie die Aufsicht (liest). Wer eingetragen ist, bekommt je Bereich
                <em>Keine</em>, <em>Lesen</em> oder <em>Bearbeiten</em>. Ohne eigene Einstellung gilt die Vorgabe der
                Rolle oder der Partner-Einheit; die Ermittlungsleitung kann sie je Beteiligtem überschreiben. Einzelne
                Einträge lassen sich zusätzlich auf bestimmte Beteiligte beschränken. Den <em>Verlauf</em> sieht
                nur, wer alle Bereiche lesen darf. Eine Person, deren Personenakte du nicht lesen darfst, fehlt für dich auch in der
                Ermittlung, samt ihren Vernehmungen.</p>
                <p>Anlegen dürfen Agenten der Taskforce und Partner-Einheiten mit Anlegerecht (bei der DoJ die SID), wenn
                ihre Behörde an der Taskforce beteiligt ist. Agenten legen eine Ermittlung auch ohne Taskforce an, unter
                <em>Ermittlungen</em> mit <em>Keine Taskforce</em>. Eine solche Akte bleibt beim FIB: Partner lassen sich
                erst beteiligen, wenn die Führung sie an eine überbehördliche Taskforce hängt. Die Leitung einer Einheit sieht und bearbeitet, wenn die
                Einheit es erlaubt, alle Ermittlungen der Taskforces, an denen ihre Behörde beteiligt ist; löschen und die
                Ermittlungsleitung vergeben kann sie nicht. Eine bisherige Excel-Akte holst du in der Liste neben dem Suchfeld mit
                <em>Aus Excel übernehmen</em> herein, bei der Führung steht das unter <em>Mehr</em>. Vorher siehst du eine Vorschau.</p>
                <p>Die Akte und jeder Eintrag (Tatvorwurf, Person, Beweismittel, Vernehmung, Aufgabe, Notiz) lassen sich
                per <strong>@</strong> in Texten erwähnen, in der Akte selbst genauso wie in Dokumenten oder den Notizen anderer Akten.
                Ein Klick springt direkt zum Eintrag. Unter <em>Verknüpfungen</em> hängst du Personen, Fraktionen,
                Vorgänge oder andere Ermittlungen an die Akte; dort erscheint sie in der Gruppe <em>Ermittlungen</em>.
                Wer nicht beteiligt ist, sieht weder den Verweis noch die Verknüpfung.</p>
                <p>Ermittlungen tauchen nicht in der Suche, bei FIBI, in der Beobachtungsliste oder im öffentlichen
                Bereich auf. Diese Wege kennen keine Beteiligten.</p>
                """,
                NavKey: "ermittlungen",
                Steps:
                [
                    new Step("Groups", "Taskforce vorbereiten",
                        "Geltungsbereich „Überbehördlich“ und die beteiligten Behörden eintragen."),
                    new Step("NoteAdd", "Ermittlung anlegen",
                        "Im Abschnitt „Ermittlungen“ der Taskforce mit Neue Ermittlung, unter „Ermittlungen“ auch ohne Taskforce oder per Excel-Import."),
                    new Step("ManageAccounts", "Beteiligte eintragen",
                        "Agenten, Partnerkonten und Einheiten mit Rolle und Rechten je Bereich."),
                ]),

            new Article("art-anordnungen", "anordnungen", "Anordnungen",
                "Durchsuchung, Beschlagnahme, Festnahme: beantragen, unterzeichnen, vorzeigen.",
                """
                <p>Eine <strong>Anordnung</strong> ist das Papier, das du im Rollenspiel vorzeigst: eine
                <em>Durchsuchungs</em>-, <em>Beschlagnahme</em>- oder <em>Festnahmeanordnung</em> gegen eine Person.
                Du beantragst sie unter <em>Anordnungen</em> oder direkt an der Personenakte oder am Vorgang im
                Abschnitt <em>Anordnungen</em>. Dazu gehören der <strong>Gegenstand</strong> (was durchsucht oder beschlagnahmt
                wird, wer festgenommen wird), mindestens ein Paragraf aus dem Gesetzbuch als
                <strong>Rechtsgrundlage</strong>, eine Begründung und die gewünschte Gültigkeit.</p>
                <p>Jede Anordnung bekommt sofort ein eigenes Aktenzeichen, das mit <em>AN</em> beginnt. Gelten tut sie
                aber erst, wenn die <strong>Führung</strong> sie unter <em>Freigaben</em> oder auf ihrer
                Seite mit <em>Unterzeichnen</em> unterschreibt. Die eigene Anordnung unterzeichnet immer eine andere Führungskraft. Mit der
                Unterschrift läuft die Gültigkeit los; danach ist sie von selbst <strong>abgelaufen</strong>, ohne dass
                jemand etwas tun muss. Die Führung kann eine gültige Anordnung vorher <strong>aufheben</strong>.</p>
                <p>Die <em>Druckansicht</em> gibt es nur für unterzeichnete Anordnungen. Sie zeigt Art, Person, Gegenstand,
                Rechtsgrundlage, Gültigkeit und die Unterschrift. Die Begründung bleibt intern und steht nie auf dem
                Papier. Ist die Anordnung abgelaufen oder aufgehoben, trägt der Ausdruck den Vermerk
                <strong>ungültig</strong>.</p>
                <p>Unten auf dem Papier steht ein <strong>QR-Code</strong> mit der Adresse darunter. Wer ihn scannt,
                landet auf der öffentlichen Prüfseite <em>/anordnung/…</em>. Sie sagt, ob die Anordnung
                <strong>gültig</strong>, abgelaufen oder aufgehoben ist, und zeigt Art, Aktenzeichen, Gültigkeit und
                die Unterschrift, also nur, was ohnehin auf dem Papier steht. Person, Gegenstand, Rechtsgrundlage und
                Begründung zeigt sie nie. Ein Antrag, eine abgelehnte oder gelöschte Anordnung und eine erfundene
                Adresse bekommen dieselbe Antwort: gibt es nicht. Die Adresse lässt sich nicht erraten, sie steht nur
                auf dem Papier. Die Prüfseite ist <strong>standardmäßig abgeschaltet</strong>; ein Admin schaltet das
                Modul <em>Anordnungs-Prüfung</em> in den <em>Einstellungen</em> unter <em>Module und Not-Aus</em> ein.</p>
                <p>Wer eine Anordnung sieht, entscheidet die Personenakte: Sie ist nie weiter sichtbar als die Person
                und, falls angegeben, der Vorgang, um die es geht. Hängt sie an einer <em>Ermittlung</em>, sieht sie
                nur, wer dort den Bereich <em>Anordnungen</em> lesen darf, auch intern. Andere Anordnungen sehen
                Partnerbehörden nicht.</p>
                <p>Eine Anordnung an einer Ermittlung unterzeichnet die Führung <strong>oder</strong> der dort
                eingetragene <strong>Staatsanwalt</strong> der DoJ; einer reicht. Auf dem Papier steht dann seine
                Funktion statt eines Dienstgrads.</p>
                """,
                RoleplayHtml: """
                <p>Vorzeigen darfst du nur eine <strong>gültige</strong> Anordnung. Ein abgelaufenes oder aufgehobenes
                Papier ist wertlos, und ein Anwalt darf das bemerken. Wer dir nicht glaubt, scannt den Code in der
                Spielwelt auf dem Handy und sieht selbst, ob das Papier gilt.</p>
                """,
                NavKey: "anordnungen",
                Steps:
                [
                    new Step("Approval", "Beantragen",
                        "Art, Person, Gegenstand, Rechtsgrundlage und Begründung angeben. Der Antrag landet bei der Führung."),
                    new Step("HowToReg", "Unterzeichnen lassen",
                        "Eine andere Führungskraft unterzeichnet oder lehnt ab. Du bekommst Bescheid."),
                    new Step("Print", "Drucken und vorzeigen",
                        "Die Druckansicht zeigt das Papier ohne interne Begründung. Gilt nur bis zum aufgedruckten Ende."),
                ]),

            new Article("art-asservate", "asservatenkammer", "Asservatenkammer",
                "Ein- und Auslagern von Gegenständen mit Bestand und Besitzer.",
                """
                <p>Die <strong>Asservatenkammer</strong> führt Buch über sichergestellte Gegenstände. Jede
                Bewegung ist eine Buchung: <em>Einlagerung</em> oder <em>Herausnahme</em>, mit Menge, Datum
                und dem Agenten, der sie vorgenommen hat.</p>
                <p><strong>Geld gehört nicht hierher.</strong> Schwarzgeld und Grüngeld buchst du in der
                <em>Kasse</em>.</p>
                <p><strong>Einlagern darf jeder Agent, eine Herausnahme bucht erst ein Senior Special
                Agent.</strong> Was hereinkommt, trägst du also selbst ein; was hinausgeht, buchst du ab diesem
                Dienstgrad selbst, darunter lässt du es buchen. Eine Buchung nachträglich ändern oder löschen
                bleibt Sache der Führung.</p>
                <p>Den Inhalt eines Kofferraums oder Inventars musst du nicht abtippen. Füge im Eintrag unter
                <em>Screenshot auslesen</em> bis zu fünf <strong>Screenshots</strong> ein, auch mit Strg+V, und klicke
                auf <em>Auslesen</em>. FIBI liest die Bilder, gleiche Gegenstände werden zusammengezählt. Vergleiche die
                Liste mit dem Bild, bevor du sie mit <em>Übernehmen</em> in den Eintrag holst: <em>Summe stimmt</em> heißt, dass die
                gelesene Menge zur Anzeige im Bild passt, sonst steht eine Warnung dabei. Stehen im Eintrag schon
                Gegenstände, wählst du stattdessen <em>Ersetzen</em> oder <em>Dazuzählen</em>. <em>gelesen als</em> unter
                einem Namen heißt, dass der Gegenstand im Bild anders heißt als im Katalog. Gespeichert wird der
                Screenshot nicht, und gebucht ist erst, wenn du den Eintrag speicherst.</p>
                <p>Die Kammer öffnet als Raum mit einem Regal je Kategorie, ein Klick auf einen Gegenstand zeigt
                Bestand, Herkunft und die letzten Bewegungen. Mit <em>Als Liste</em> bekommst du die Liste. Die
                Buchungen selbst stehen links unter <em>Ein- und Auslagerungen</em>.</p>
                <p>Der Bestand ergibt sich aus den Buchungen, er lässt sich nicht direkt setzen. Herausnehmen
                kannst du nur, was da ist. Soll ein ganzes Regal auf null, räumt die Führung es unter <em>Mehr</em>; die nötigen
                Buchungen entstehen dabei von selbst.</p>
                <p>Bei jeder Buchung gibst du an, <strong>von wem</strong> die Gegenstände kommen oder an wen sie gehen: das
                <em>FIB</em>, ein <em>Agent</em> oder eine <em>Personenakte</em>. In der Personenakte stehen sie dann im Abschnitt
                <em>Asservate</em>, und die Akte einer Fraktion zeigt dort, was ihren Mitgliedern abgenommen wurde.</p>
                <p>Hat der Besitzer noch keine Akte, wählst du <em>Personenakte</em> und darunter
                <em>Neue Akte anlegen</em> und gibst seinen Namen ein. Beim Speichern entsteht die Akte mit
                eigenem Aktenzeichen. Gibt es schon eine Akte mit ähnlichem Namen, fragt die Seite vorher nach.</p>
                """,
                NavKey: "asservatenkammer"),

            new Article("art-graph", "beziehungsgraph", "Beziehungsgraph",
                "Verbindungen als Netz statt als Liste.",
                """
                <p>Der <strong>Beziehungsgraph</strong> zeichnet Akten als Punkte und ihre Verbindungen als
                Linien. Du findest ihn unter <em>Analyse</em> und von Personen- und Organisationsakten aus mit
                <em>Im Beziehungsgraph anzeigen</em>. Links wählst du zwischen <em>Ganzes Netz</em> und <em>Umfeld
                einer Akte</em>, unten führt <em>Weg finden</em> von einer Akte zur anderen.</p>
                <p>Er zeigt drei Sorten Verbindung zusammen: <strong>Mitgliedschaften</strong> (Person in
                Fraktion, Partei, Personengruppe), <strong>Beziehungen zwischen Personen</strong> und die
                <strong>Verknüpfungen</strong>, die jemand von Hand gesetzt hat.</p>
                <p>Der Graph ist ein Suchwerkzeug, keine Dokumentation. Was du dort entdeckst, gehört als
                Verknüpfung mit Begründung in die Akte, sonst ist die Erkenntnis mit dem Schließen des
                Fensters weg.</p>
                """,
                NavKey: "graph"),

            new Article("art-score", "bedrohungs-score", "Der Bedrohungs-Score",
                "Die Zahl zwischen 0 und 100: was sie misst und was nicht.",
                """
                <p>Jede Person und jede Fraktion hat einen <strong>Bedrohungs-Score</strong> (auch
                EHK-Score): eine Zahl von 0 bis 100, die das System selbst berechnet. Daneben steht eine
                <strong>Konfidenz</strong>. Sie sagt, wie gut die Datenlage ist, auf der die Zahl beruht.</p>
                <p>Die Zahl entsteht aus dem, was in der Akte steht: Einsätze und frühere Aktivitäten, Doks und Observationen
                (frische wiegen schwerer als alte), Größe und Struktur einer Fraktion, Konflikte und
                Bündnisse, die Stellung im Beziehungsnetz. Die <strong>Einstufung</strong> setzt zusätzlich
                einen Sockel: ein Verdachtsfall startet nie unter 50, gesichert staatsgefährdend nie unter
                75.</p>
                <p>Aus dem Score wird die <strong>Gefährdungsstufe</strong>: bis 24 niedrig, bis 49 mittel,
                bis 74 hoch, ab 75 kritisch.</p>
                <p>Auf dem <em>Dashboard</em>, bei deinen beobachteten Akten und in der Akte im Abschnitt
                <em>Gefährdung</em> siehst du auch, wie sich der Wert über die letzten Bewertungen bewegt. Das
                beantwortet, was die nackte Zahl offenlässt: steigt er oder sinkt er? Wurde ein Score erst einmal
                berechnet, gibt es noch keinen Verlauf.</p>
                <p>Fraktionen, deren Score über einer Schwelle liegt (anfangs 90, die Führung stellt sie in den
                <em>Einstellungen</em> unter <em>Discord-Kanäle</em> ein), stehen zusätzlich auf einer <strong>Liste im eigenen
                Discord-Kanal</strong>, die höchste zuerst. Das ist eine einzige Nachricht, die sich selbst
                aktualisiert, kein neuer Post. Ein Neuzugang pingt deshalb niemanden. Es stehen nur
                Fraktionen darauf, deren Akte offen oder FAP ist, und keine Staatsfraktionen.</p>
                <p>Zwei Dinge solltest du wissen. Erstens: Eine niedrige Konfidenz heißt nicht „ungefährlich“,
                sondern „wir wissen zu wenig“. Zweitens: Der Score misst, was <em>dokumentiert</em> ist. Eine
                gefährliche Fraktion mit leerer Akte hat eine niedrige Zahl. Das ist ein Befund über uns,
                nicht über sie.</p>
                """,
                DiagramKey: "ehk-score"),

            new Article("art-ermittlungshinweise", "ermittlungshinweise", "Ermittlungshinweise",
                "Was dem System an deinem Bestand auffällt.",
                """
                <p><strong>Ermittlungshinweise</strong> sind Beobachtungen, die das System selbst am Bestand
                macht: Zwei Personen haben gemeinsame Kontakte, sind aber nicht verknüpft. Ein Konflikt wurde gerade erst
                eingetragen. Eine hoch eingestufte Akte hat seit mehr als 30 Tagen niemand angefasst. Links wählst du, welche Sorte
                du sehen willst.</p>
                <p>Das sind <strong>Vorschläge, keine Feststellungen</strong>. Jeder Hinweis nennt, worauf er
                sich stützt, und verlinkt die betroffenen Akten. Was du daraus machst, entscheidest du.</p>
                <p>Eine eigene Sorte sind <strong>mögliche Dubletten</strong>: zwei Personenakten mit gleichem
                oder gleich klingendem Namen, einem vertippten Namen oder Alias oder derselben Telefonnummer. Der
                Hinweis nennt den Grund. Die Führung öffnet mit <em>Zusammenführen</em> die Seite, auf der aus beiden eine
                Akte wird. Sind es zwei verschiedene Menschen, blendest du den Hinweis mit <em>Ignorieren</em>
                aus; er kommt dann nicht wieder.</p>
                <p>Bei einem Hinweis, der eine Verbindung zwischen zwei Akten vorschlägt, legst du sie mit
                <em>Verknüpfen</em> direkt an. Jeden anderen Hinweis kannst du ignorieren, wenn er nicht
                weiterhilft.</p>
                <p>Geh die Liste gelegentlich durch. Sie findet vor allem das, was niemand sucht, weil es
                zwischen zwei Zuständigkeiten liegt.</p>
                """,
                NavKey: "hinweise"),

            new Article("art-dokumente", "dokumenten-bibliothek", "Dokumenten-Bibliothek",
                "Die zentrale Ablage und die Vorlagen dahinter.",
                """
                <p>Die <strong>Dokumenten-Bibliothek</strong> ist die Ablage für alles Schriftliche, das nicht
                an einer einzelnen Akte hängt: Berichte, Vermerke, Konzepte.</p>
                <p>Ein Dokument wird im Editor geschrieben, mit Formatierung, Tabellen und eingefügten
                Bildern. Beim Anlegen kannst du <em>Mit Vorlage beginnen</em>; die Platzhalter darin
                werden beim Einsetzen automatisch gefüllt (Name, Aktenzeichen, Datum, Uhrzeit, dein Codename,
                dein Dienstgrad).</p>
                <p>Jedes Dokument trägt eine <strong>Freigabestufe</strong>. Sie entscheidet, wer es lesen darf.
                Verknüpfungen und Suche richten sich danach. Dasselbe gilt für hochgeladene Dateien, sie stehen links unter <em>Dateien</em>.</p>
                <p>Die <strong>Dienstverordnung</strong> liegt nicht hier, sondern auf ihrer eigenen Seite
                <em>Dienstverordnung</em> unter <em>Hilfe</em> in der Fußzeile. Nur dort steht ihr geltender Wortlaut.</p>
                <p>Ein Dokument aus <strong>Google Docs</strong> holst du mit <em>Aus Google holen</em>: per
                Freigabe-Link (in Google auf „Jeder mit dem Link“ stellen), über die <strong>Google-Anmeldung</strong>
                oder als hochgeladene Datei (in Google <em>Datei</em>, <em>Herunterladen</em>, <em>Webseite (.html, gezippt)</em>). Bei der
                Anmeldung meldest du dich im Google-Fenster an und wählst das Dokument; das geht auch, wenn es nicht
                freigegeben ist. Das FIB darf dabei nur diese eine Datei lesen und merkt sich keinen Zugang, zum
                Aktualisieren meldest du dich wieder an. Als <strong>Original</strong> sieht es
                aus wie in Google, der Text bleibt dort. Den neuen Stand holst du unter <em>Bearbeiten</em>, je nach Herkunft mit <em>Neu aus Google
                holen</em>, <em>Über Google aktualisieren</em> oder <em>Neue Fassung als Zip-Datei</em>. Als
                <strong>bearbeitbare Kopie</strong> wird es ein normales Dokument; Schriften und Abstände, die der
                Editor nicht kennt, gehen dabei verloren. Ein Original machst du dort später mit <em>In bearbeitbare Kopie
                umwandeln</em> zur Kopie, zurück geht es nicht.</p>
                """,
                NavKey: "dokumente"),

            new Article("art-funkplan", "funkplan", "Funkplan",
                "Wer auf welchem Kanal funkt und zu wem eine aufgeschnappte Frequenz gehört.",
                """
                <p>Der <strong>Funkplan</strong> beantwortet zwei Fragen. Von oben nach unten gelesen: auf
                welchem Kanal erreiche ich wen. Rückwärts gelesen: wem gehört die Frequenz, die ich eben
                aufgeschnappt habe.</p>
                <p>Er zeigt vier Blöcke: <em>Eigene Kanäle</em>, <em>Partnerbehörden</em>, <em>Sonstige Kanäle</em>
                und <em>Fraktionen</em>. Die ersten drei pflegst du hier über <em>Neuer Kanal</em>. Die
                Fraktionsfrequenzen stehen <strong>nicht</strong> hier, sondern werden direkt aus den
                Fraktionsakten gelesen: geändert wird eine Fraktionsfrequenz im Feld <em>Funk</em> der
                jeweiligen Akte, und der Funkplan zieht das sofort nach. So gibt es je Frequenz nur eine
                Stelle, an der sie steht.</p>
                <p>Das Suchfeld oben durchsucht alle Blöcke gleichzeitig. <strong>Komma und Punkt sind
                gleichwertig</strong>: Wer <em>411,7</em> tippt, findet <em>411.7</em>. Dasselbe gilt für die
                große Suche und für Strg+K: eine eingetippte Frequenz führt dich zum Kanal oder zur
                Fraktionsakte, ohne dass du den Deep-Scan einschalten musst.</p>
                <p>Zwei Kanäle siehst du unter Umständen nicht. Ein Kanal, der an eine <strong>Taskforce</strong>
                gebunden ist, erscheint nur bei den ihr zugeteilten Agenten, bei der Führung und der Aufsicht, so wie die Taskforce selbst.
                Und einen Kanal mit dem Vermerk <strong>Nur für die Führung</strong> sehen nur Führung und Aufsicht, ändern kann ihn
                nur die Führung.</p>
                """,
                RoleplayHtml:
                """
                <p>Ein Kanal im Plan heißt nicht, dass er frei ist. Wer auf einer fremden Frequenz mithört,
                tut das im Spiel auf eigenes Risiko. Und wer dort sendet, gibt sich zu erkennen.</p>
                <p>Eine Frequenz, die du im Einsatz aufschnappst, gehört in die Akte, bevor du sie hier
                einträgst: der Funkplan ist ein Verzeichnis, kein Ermittlungsergebnis.</p>
                """,
                NavKey: "funk",
                Steps:
                [
                    new Step("Search", "Frequenz eintippen",
                        "Tippe die Zahl ins Suchfeld. Mit Komma oder Punkt, beides findet dasselbe."),
                    new Step("Add", "Kanal anlegen",
                        "Über Neuer Kanal: Frequenz, Wofür und Bereich. Alles Weitere ist optional."),
                    new Step("Groups2", "Taskforce binden",
                        "Bei einem eigenen Kanal kannst du eine Taskforce wählen. Dann sehen ihn nur ihre Agenten, die Führung und die Aufsicht."),
                    new Step("Lock", "Nur für die Führung",
                        "Nur die Führung kann den Schalter setzen. Danach sehen den Kanal nur noch sie und die Aufsicht."),
                ]),
        ]);
}
