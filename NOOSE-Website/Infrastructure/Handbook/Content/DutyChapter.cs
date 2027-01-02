using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>What an agent needs every day, and how writing works.</summary>
internal static class DutyChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-dienstbetrieb", "dienstbetrieb", "Täglicher Dienst",
        "Deine Schicht, Reminder, Meldungen, Aufgaben, Termine und schnelles Schreiben.", "EventNote",
        [
            new Article("art-meine-schicht", "meine-schicht", "Meine Schicht",
                "Eine Seite für die Frage, was gerade an dir hängt.",
                """
                <p>„Meine Schicht“ steht oben in der Kopfzeile. Unter „Als Nächstes“ steht das Dringendste mit einem Knopf, der
                dich hinbringt. Darunter wählst du:</p>
                <ul>
                <li>„Dran“: Aufgaben, Reminder und Tests.</li>
                <li>„Heute“: deine Termine.</li>
                <li>„Neu“: Erwähnungen, Nachrichten deiner Taskforces und Änderungen an beobachteten Akten.</li>
                <li>„Bestätigen“: Aushänge und Absätze der Dienstverordnung, die du noch lesen musst.</li>
                <li>„Akten“: Akten, die du führst oder denen du folgst.</li>
                <li>„Im Haus“: was andere geändert haben, seit du zuletzt hier warst.</li>
                </ul>
                <p>Links unter „Deine Listen“ stehen die ganzen Listen dazu.</p>
                <p>Mit „Als Startseite“ öffnet sich diese Seite nach jedem Anmelden zuerst.</p>
                """,
                NavKey: "meine-schicht"),

            new Article("art-wiedervorlagen", "wiedervorlagen", "Reminder",
                "Eine Erinnerung an einer Akte, damit nichts liegen bleibt.",
                """
                <p>Ein <strong>Reminder</strong> hängt an einer Akte und meldet sich zur gewählten Zeit. Mit einer Uhrzeit kommt die
                Meldung zur Zeit selbst, 10 Minuten, 1 Stunde oder 1 Tag vorher. Ohne Uhrzeit gilt er den ganzen Tag.</p>
                <p>Bescheid bekommen der Zuständige und alle, die der Akte folgen.</p>
                <p>Alle Reminder, für die du zuständig bist, stehen unter „Meine Reminder“ im Menü hinter deinem Namen. Dort hakst
                du einen mit „Erledigt“ ab oder verschiebst ihn mit „Einen Tag später“ oder „Eine Woche später“. Ist er schon
                überfällig, zählt das Verschieben ab heute.</p>
                <p>Bleibt ein Reminder sieben Tage überfällig, erfährt es die Führung.</p>
                """,
                NavKey: "wiedervorlagen",
                Steps:
                [
                    new Step("Event", "Abschnitt öffnen", "Wähle in der Akte links „Notizen und Reminder“ und dann „Reminder setzen“."),
                    new Step("Schedule", "Zeit und Text", "Trag Tag, Uhrzeit und eine kurze Notiz ein."),
                    new Step("Person", "Zuständig", "Lass das Feld leer, wenn du selbst daran denken willst."),
                ]),

            new Article("art-watchlist", "beobachtete-akten", "Akten beobachten",
                "Einer Akte folgen und erfahren, wenn sich etwas ändert.",
                """
                <p>Auf jeder Akte steht unter „Mehr“ der Eintrag „Akte folgen“. Danach bekommst du eine Meldung, wenn sich etwas
                ändert, etwa eine neue Notiz oder eine neue Einstufung.</p>
                <p>Unter „Beobachtete Akten“ im Menü hinter deinem Namen stehen alle, die geänderten zuerst. „Gesehen“ hakt eine
                Änderung ab, „Nicht mehr folgen“ nimmt die Akte von der Liste.</p>
                <p>Solange du die Meldung zu einer Akte nicht gelesen hast, kommt zu dieser Akte keine zweite.</p>
                <p>Niemand sieht, welchen Akten du folgst.</p>
                """,
                NavKey: "watchlist"),

            new Article("art-benachrichtigungen", "benachrichtigungen", "Meldungen",
                "Was unter „Meldungen“ landet und wie du es einstellst.",
                """
                <p>Oben rechts unter „Meldungen“ steht alles, was dich persönlich betrifft: Erwähnungen, Aufgaben, Reminder,
                Entscheidungen über deine Anträge. Ein Klick führt an die Stelle.</p>
                <p>Dort stehen die zwanzig neuesten. „Alle ansehen“ öffnet den ganzen Posteingang mit Filter nach Art und Zeit.
                „Als ungelesen“ holt eine Meldung zurück, die du später noch brauchst.</p>
                <p><strong>Einstellen</strong> kannst du alles im Profil unter „Benachrichtigungen“. Der Schalter unter „App“ gilt
                für die Meldungen hier. Was du ausschaltest, geht nicht verloren: Es kommt schon gelesen an. „Ruhe während meiner
                Abmeldung“ macht das für alle Arten, solange du abgemeldet bist.</p>
                <p>Manches kommt immer: Erwähnungen, Änderungen an deinem Konto, Einsatzalarme, der Ausgang eines Verfahrens gegen
                dich und die Bitte der Führung um eine Rückmeldung.</p>
                """,
                NavKey: "benachrichtigungen"),

            new Article("art-pings", "discord-pings", "Wann Discord dich anpingt",
                "Sofort, gesammelt oder nie, für jede Art von Meldung.",
                """
                <p>Im Profil unter „Benachrichtigungen“ wählst du neben jedem Schalter, ob dich Discord anpingt:</p>
                <ul>
                <li>„Sofort“: gleich, wenn es passiert.</li>
                <li>„Gesammelt“: einmal am Tag um 18 Uhr, nur mit der Zahl der Meldungen, die du noch nicht gelesen hast.</li>
                <li>„Nie“: gar nicht.</li>
                </ul>
                <p>Von Anfang an sofort kommen Erwähnungen, Aufgaben, Einladungen zu Terminen, Reminder, überfällige Bestätigungen,
                Tests, Treffer überwachter Suchen und der Taskforce-Chat. Alles andere schaltest du selbst ein.</p>
                <p>Der Ping nennt nur die Art der Meldung und einen Link, nie den Titel einer Akte. Er kommt als Nachricht vom Bot.
                Einige Arten haben einen eigenen Kanal. Willst du sie lieber dort, schalte „Alles als Direktnachricht vom Bot“
                aus.</p>
                <p>Kommt nichts an, erlaube in den Privatsphäre-Einstellungen des Discord-Servers Direktnachrichten. Dein Profil
                sagt dir, wenn Discord sie ablehnt.</p>
                <p>Hast du die Handy-App eingerichtet, kommt jeder dieser Pings auch dorthin.</p>
                """),

            new Article("art-plus-knopf", "schnell-erfassen", "Schnell erfassen",
                "Eine Akte, eine Notiz oder einen Einsatz festhalten, ohne die Seite zu verlassen.",
                """
                <p>„Schnellerfassung“ steht unten auf jeder Seite. Sie kann drei Dinge:</p>
                <ul>
                <li>„Neue Akte“: Art wählen, Namen eintippen, „Anlegen“. Danach stehst du auf der neuen Akte.</li>
                <li>„Notiz“: erst die Akte suchen, dann schreiben. Du bleibst auf deiner Seite.</li>
                <li>„Einsatz“: Titel, Zeit, Art und ein paar Sätze. Daraus wird eine Operation. Mit „Läuft noch“ öffnet sich gleich
                das Einsatztagebuch.</li>
                </ul>
                <p>Hast du in eine Notiz schon ein Bild eingefügt, lässt sich die Akte nicht mehr wechseln. Das Bild hängt dann
                schon an ihr.</p>
                <p>Lieber heute eine kurze Notiz als nie ein perfekter Bericht.</p>
                """),

            new Article("art-nachrichten", "nachrichten", "Nachrichten schreiben und ändern",
                "Chats und Schriftwechsel: wer liest mit, und was passiert mit einer geänderten Nachricht.",
                """
                <p>Gespräche gibt es an mehreren Stellen: im Chat einer Taskforce, im Chat der Administration, an Tickets,
                Hinweisen und Bewerbungen. Über dem Feld wählst du, falls es mehrere Leser gibt, wer die Nachricht bekommt.</p>
                <p><strong>Eigene Nachrichten</strong> kannst du ändern. Danach steht „bearbeitet“ dabei. Wer das Gespräch
                bearbeitet, kann die frühere Fassung weiter lesen. Schreib also nichts hinein, was du später verstecken willst.</p>
                <p>Mit <strong>@</strong> erwähnst du einen Agenten oder eine Akte, wo es das Feld anbietet. Strg+Enter
                sendet.</p>
                <p>Bürger und Bewerber sehen nie deinen Namen, für sie schreibt das FIB.</p>
                """),

            new Article("art-aufgaben", "aufgaben", "Das Aufgaben-Board",
                "Aufgaben der Dienststelle in Spalten nach ihrem Stand.",
                """
                <p>Unter „Dienststelle“, „Aufgaben-Board“ hängen alle Aufgaben in vier Spalten: „Offen“, „In Bearbeitung“,
                „Erledigt“ und „Abgebrochen“. Du ziehst eine Karte in eine andere Spalte oder nutzt „Verschieben“ an der Karte.
                Links zeigst du „Nur meine“ oder eine „Priorität“.</p>
                <p>Mit „Aufgabe anlegen“ legst du eine neue an: erst Titel, Priorität und Frist, dann die Zugeteilten und die Akten
                dazu. Zugeteilte bekommen eine Meldung. Drei Tage und einen Tag vor der Frist und am Tag selbst erinnert die Seite
                daran, solange die Aufgabe auf „Offen“ steht.</p>
                <p>Alle Agenten sehen alle Aufgaben. Mit dem Schalter „Eingeschränkt“ sehen sie nur die Zugeteilten, der Ersteller
                und die Führung.</p>
                """,
                NavKey: "aufgaben"),

            new Article("art-kalender", "kalender", "Kalender",
                "Deine Termine und die der ganzen Behörde.",
                """
                <p>Der Kalender liegt unter „Dienststelle“, „Termine &amp; Aushänge“. Links wählst du „Nur meine“ oder „Ganze
                Behörde“, die Ansicht („Monat“, „Woche“, „Tag“, „Liste“) und welche Einträge er zeigt.</p>
                <p>Besprechungen, fällige Aufgaben, Reminder, Operationen und Abmeldungen erscheinen von selbst.</p>
                <p>Achte beim Anlegen darauf, wer den Termin sehen darf. Ein geheimer Zugriff gehört nicht in den Kalender für
                alle.</p>
                """,
                NavKey: "kalender",
                Steps:
                [
                    new Step("Add", "Termin anlegen", "Klick auf „Termin anlegen“ oder auf einen Tag und dann auf „Eintragen“."),
                    new Step("Schedule", "Wann und wo", "Titel, Beginn, Ende und Ort eintragen."),
                    new Step("Group", "Wer kommt", "Teilnehmer wählen. Sie bekommen eine Meldung."),
                    new Step("Visibility", "Worum es geht", "Art und Beschreibung ergänzen und speichern."),
                ]),

            new Article("art-kalender-abo", "kalender-abo", "Kalender-Abo für das Handy",
                "Deine Termine in Google, Apple oder Outlook.",
                """
                <p>Im Profil unter „Kalender-Abo“ erstellst du einen privaten Link. Deine Kalender-App holt damit deine Termine,
                Besprechungen, Aufgaben, Reminder und Operationen selbst ab, von 30 Tagen zurück bis 180 Tage voraus.</p>
                <p><strong>Der Link ist ein Schlüssel.</strong> Wer ihn kennt, sieht deinen Kalender ohne Anmeldung. Er steht nur
                beim Erstellen da. Hast du ihn verloren oder weitergegeben, mach mit „Neuen Link erzeugen“ einen neuen, der alte
                gilt dann nicht mehr. „Widerrufen“ beendet das Abo.</p>
                <p><strong>Die Einträge liegen danach beim Anbieter der App.</strong> Operationen und Reminder stehen deshalb ohne
                Namen darin. Mit „Titel neutral halten“ gilt das auch für Termine, Besprechungen und Aufgaben.</p>
                """,
                RoleplayHtml: """
                <p>Das ist dein Diensthandy. Wer es in die Hand bekommt, liest mit. Schreib also keine Namen und Ziele in Titel.</p>
                """,
                Steps:
                [
                    new Step("Link", "Link erstellen", "Im Profil unter „Kalender-Abo“ auf „Link erstellen“ klicken und den Link kopieren."),
                    new Step("PhoneIphone", "In die App eintragen", "In deiner Kalender-App einen Kalender per Adresse hinzufügen und den Link einsetzen."),
                ]),

            new Article("art-abmeldungen", "abmeldungen", "Abmeldungen",
                "Abwesenheit ankündigen, damit niemand auf dich wartet.",
                """
                <p>Unter „Dienststelle“, „Abmeldungen“ siehst du, wer gerade fehlt. Mit „Abmelden“ trägst du dich selbst ein: Von,
                Bis, Grund und wenn du willst eine Anmerkung.</p>
                <p>Wer abgemeldet ist, gilt bei Besprechungen als entschuldigt und wird bei einem Einsatzalarm nicht gerufen. Beim
                Zuteilen steht „abgemeldet bis“ neben dem Namen. Wählbar bleibst du trotzdem.</p>
                <p>Unter „Meine Abmeldungen“ änderst oder löschst du deine Einträge, solange sie laufen oder noch kommen. Danach
                geht das noch 24 Stunden nach dem Anlegen, später nur durch Führung und Administration Division.</p>
                <p>Wer lange nichts von sich hören lässt und nicht abgemeldet ist, bekommt von der Führung eine Bitte um
                Rückmeldung.</p>
                """,
                NavKey: "abmeldungen"),

            new Article("art-brett", "schwarzes-brett", "Das Schwarze Brett",
                "Aushänge der Behörde und welche du bestätigen musst.",
                """
                <p>Das Brett liegt unter „Dienststelle“, „Termine &amp; Aushänge“. Jeder Aushang gilt für eine Gruppe, etwa alle, eine
                Einheit oder eine Taskforce.</p>
                <p>Manche Aushänge musst du <strong>bestätigen</strong>. Dann steht „Kenntnis nehmen“ darunter, oft mit einer Frist.
                Die Zahl im Menü bleibt, bis du geklickt hast. Nach der Frist erinnert dich die Seite einmal.</p>
                <p>Wer einen Aushang geschrieben hat und die Führung sehen unter „Bestätigungen“, wer noch fehlt.</p>
                """,
                NavKey: "brett",
                Steps:
                [
                    new Step("Add", "Neuer Aushang", "Am Brett auf „Neuer Aushang“ klicken und Titel und Text schreiben."),
                    new Step("Group", "Wer liest es?", "Die Gruppe wählen. „Wichtig“ hält den Aushang oben."),
                    new Step("NotificationsActive", "Meldung und Bestätigung",
                        "Die Schalter „In die Glocke senden“ und „Bestätigung verlangen“ setzen, wenn es jeder wissen muss."),
                    new Step("Campaign", "Aushängen", "Gruppe und Bestätigung stehen danach fest, der Text lässt sich noch ändern."),
                ]),

            new Article("art-dvo-schusswaffengebrauch", "schusswaffengebrauch", "Schusswaffengebrauch melden",
                "Der Knopf unten in der Leiste und wer die Meldung liest.",
                """
                <p>Wer schießt, hält es hier fest, sobald die Lage vorbei ist. Wer melden muss, regelt die „Dienstverordnung“.</p>
                <p>Wähle nur Kollegen aus, die selbst geschossen haben. Jeder von ihnen bekommt einen eigenen Eintrag mit derselben
                Begründung. Hast du eine Meldung vergessen, trag sie nach und schreib dazu, warum erst jetzt.</p>
                <p><strong>Wer liest mit?</strong> Deine Meldungen stehen in deiner Personalakte. Dort und in der Übersicht
                „Schusswaffengebrauch“ lesen sie die Führung, die Administration Division und die Aufsicht. Die Leitung deiner
                Division, die Leitung deines Departments und das Board bekommen eine Meldung ohne den Text. Partnerbehörden sehen
                davon nichts.</p>
                <p>Löschen kann eine Meldung nur die Führung, nie die eigene.</p>
                """,
                NavKey: "schusswaffengebrauch",
                Steps:
                [
                    new Step("Add", "Knopf unten", "Auf „Schusswaffengebrauch melden“ klicken, auf dem Handy im Menü."),
                    new Step("Edit", "Begründung", "In zwei, drei Sätzen: Was war der Anlass, und wie ging es aus?"),
                    new Step("Group", "Weitere Agenten", "Auswählen, wer noch geschossen hat."),
                    new Step("Save", "Melden", "Dein Name und die Uhrzeit kommen von selbst dazu."),
                ]),

            new Article("art-listen-ansichten", "listen-ansichten", "Listen filtern und merken",
                "Eine gefilterte Liste unter einem Namen speichern und mit einem Klick öffnen.",
                """
                <p>In einer Liste wählst du links unter „Zeigen“, was dasteht, und unter „Ordnen“ die Reihenfolge. „Genauer filtern“
                öffnet alle Filter.</p>
                <p>Brauchst du dieselbe Auswahl öfter, merk sie dir als <strong>Ansicht</strong>. Das geht bei Personen, Fraktionen,
                Vorgängen, Operationen, Aufgaben und im Posteingang der Meldungen.</p>
                <p>Du findest sie danach im „Mehr“ der Liste, unten unter „Favoriten“ und mit Strg+K. Ansichten gehören nur dir,
                höchstens zwanzig. Derselbe Name auf derselben Liste ersetzt die alte.</p>
                """,
                Steps:
                [
                    new Step("FilterList", "Filter setzen", "Links unter „Zeigen“ oder mit „Genauer filtern“."),
                    new Step("BookmarkAdd", "Merken", "Neben dem Suchfeld unter „Mehr“ auf „Diese Ansicht merken“ klicken und einen Namen geben."),
                ]),

            new Article("art-textbausteine", "textbausteine", "Textbausteine",
                "Sätze, die du immer wieder schreibst, mit einem Schrägstrich abrufen.",
                """
                <p>Ein Textbaustein ist ein Satz oder Absatz, den du oft brauchst. Er gehört nur dir.</p>
                <p>In normalen Feldern tippst du den Schrägstrich am Anfang eines Wortes, im Text-Editor am Anfang einer Zeile.
                Mitten im Wort passiert nichts.</p>
                <p>Bausteine können <strong>Platzhalter</strong> enthalten: {{Name}}, {{Aktenzeichen}}, {{Datum}}, {{Uhrzeit}},
                {{Agent}} und {{Dienstgrad}}. Sie füllen sich beim Einsetzen. Weiß das Feld nicht, zu welcher Akte es gehört,
                bleiben Name und Aktenzeichen stehen und du trägst sie selbst ein.</p>
                """,
                Steps:
                [
                    new Step("ShortText", "Anlegen", "Im Profil unter „Textbausteine“ auf „Textbaustein anlegen“ klicken, Namen und Text eintragen."),
                    new Step("Keyboard", "Abrufen", "Im Textfeld / und die ersten Buchstaben des Namens tippen, dann auswählen."),
                ]),

            new Article("art-text-editor", "text-editor", "Der Text-Editor",
                "Überschriften, Listen, Bilder und die Hilfe von FIBI.",
                """
                <p>Dokumente, Aushänge, Protokolle und Vermerke schreibst du im Text-Editor. Fahr mit der Maus über einen Knopf, dann
                steht dort, was er tut.</p>
                <ul>
                <li><strong>/</strong> am Anfang einer Zeile öffnet ein Menü mit Überschriften, Listen, Kästen, Trennlinie,
                Inhaltsverzeichnis und deinen Textbausteinen.</li>
                <li>Ein <strong>Bild</strong> kommt über die Leiste oder mit Strg+V hinein. Ein Klick auf das Bild ändert Größe,
                Ausrichtung und Bildtext.</li>
                <li><strong>Strg+Shift+V</strong> fügt Text ohne Formatierung ein.</li>
                <li><strong>Strg+F</strong> sucht und ersetzt, <strong>Strg+S</strong> speichert.</li>
                </ul>
                <p>Ganz rechts stehen, wo es sie gibt, zwei Knöpfe für <strong>FIBI</strong>. Der eine prüft die Rechtschreibung, der
                andere schreibt nach deiner Beschreibung. Du siehst das Ergebnis erst und entscheidest dann. Beides kostet
                Kontingent, auch wenn du es verwirfst.</p>
                """),

            new Article("art-entwuerfe", "entwuerfe", "Wenn die Verbindung abreißt",
                "Was du tippst, bleibt als Entwurf in deinem Browser.",
                """
                <p>Steht „Verbindung unterbrochen“ da, tippe ruhig weiter. Längere Textfelder sichern sich laufend in deinem Browser,
                auch wenn du ein Fenster aus Versehen schließt.</p>
                <p>Beim nächsten Öffnen steht unter dem Feld, dass es einen Entwurf gibt. „Wiederherstellen“ holt ihn zurück,
                „Verwerfen“ löscht ihn. Erst ein gelungenes Speichern räumt ihn weg.</p>
                <p>Entwürfe liegen nur auf diesem Gerät und verfallen nach sieben Tagen. Beim „Abmelden“ sind alle weg. Melde dich an
                fremden Rechnern deshalb immer ab.</p>
                """),

            new Article("art-kurzbefehle", "tastenkuerzel", "Tastenkürzel",
                "Wenige Tasten, die dir Wege sparen.",
                """
                <p>Die Tasten wirken nur, solange du nicht in ein Feld schreibst.</p>
                <ul>
                <li><strong>Strg+K</strong>: Schnellsuche.</li>
                <li><strong>/</strong>: große Suche.</li>
                <li><strong>?</strong>: Übersicht aller Tasten. Sie steht auch unter „Hilfe“, „Tastenkürzel“.</li>
                <li><strong>n</strong>: auf einer Liste etwas Neues anlegen.</li>
                <li><strong>e</strong>: die offene Akte bearbeiten.</li>
                <li><strong>g</strong> und dann ein Buchstabe: in einen Bereich springen, etwa <strong>p</strong> für Personen,
                <strong>f</strong> für Fraktionen, <strong>v</strong> für Vorgänge, <strong>a</strong> für Aufgaben oder
                <strong>k</strong> für den Kalender.</li>
                </ul>
                """),
        ]);
}
