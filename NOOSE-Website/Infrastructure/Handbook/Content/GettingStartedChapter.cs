using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Chapter one: arriving, finding your way around, opening the first record.</summary>
internal static class GettingStartedChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-erste-schritte", "erste-schritte", "Erste Schritte",
        "Anmelden, zurechtfinden, das Menü einrichten und verstehen, wer was sehen darf.", "Start",
        [
            new Article("art-anmelden", "anmelden", "Anmelden und freigeschaltet werden",
                "Wie du hereinkommst und warum es beim ersten Mal nicht sofort weitergeht.",
                """
                <p>Die Anmeldung läuft über <strong>Discord</strong>. Ein eigenes Passwort gibt es nicht:
                du klickst auf <em>Mit Discord anmelden</em>, bestätigst dort einmal, und bist zurück auf der
                Seite.</p>
                <p>Danach ist dein Konto zunächst <strong>ausstehend</strong>. Das ist kein Fehler. Jemand aus
                der Führung muss dich erst freigeben und dabei deinen Dienstgrad setzen. Bis dahin siehst du
                nur eine Hinweisseite.</p>
                <p>Wenn dein Dienstgrad oder deine Kennzeichen später geändert werden, wirst du einmal
                abgemeldet. Melde dich einfach neu an. Das ist so gewollt, damit deine neuen Rechte auch
                wirklich greifen.</p>
                """,
                Steps:
                [
                    new Step("Login", "Mit Discord anmelden",
                        "Auf der Startseite auf „Mit Discord anmelden“ klicken und in Discord bestätigen."),
                    new Step("HourglassTop", "Freigabe abwarten",
                        "Dein Konto ist erst „ausstehend“. Melde dich bei der Führung, damit dich jemand freigibt."),
                    new Step("Badge", "Dienstgrad erhalten",
                        "Mit der Freigabe bekommst du Dienstgrad und Kennzeichen. Erst dann siehst du die Akten."),
                ]),

            new Article("art-oberflaeche", "oberflaeche", "Aufbau der Oberfläche",
                "Was wo liegt: Kopfzeile mit Bereichen, Liste links, Leiste unten.",
                """
                <p>Oben steht die <strong>Kopfzeile</strong>. In ihrer ersten Zeile liegen <em>Dashboard</em>, <em>Meine Schicht</em> und
                die Bereiche <em>Akten</em>, <em>Ermittlung &amp; Einsatz</em>, <em>Analyse</em>, <em>Dienststelle</em> und, wenn deine
                Rechte reichen, <em>Leitung</em>. Ein Klick auf einen Bereich zeigt in der zweiten Zeile seine Seiten. Die Zahl an einem
                Eintrag sagt, wie viel dort offen ist.</p>
                <p>Links steht eine <strong>Liste</strong>. Darin findest du die Abschnitte der Seite, bei vielen Listen auch Filter und
                den <em>Papierkorb</em>. Einige Einträge fassen mehrere Seiten zusammen: <em>Organisationen</em>, <em>Termine &amp;
                Aushänge</em> (Schwarzes Brett, Kalender, Besprechungen, Präsentationen) und in der Leitung der <em>Eingang</em>
                (Freigaben, Bewerbungen, Tickets). Zwischen ihnen wechselst du links. In der Mitte steht der Inhalt, rechts ein
                gezeichnetes Bild dazu.</p>
                <p>Oben rechts findest du <em>Suchen</em>, die <em>Meldungen</em> und <strong>deinen Namen</strong>. Unter dem Namen
                liegen dein Profil, deine Benachrichtigungen, beobachtete Akten, deine Reminder und Tickets, <em>Navigation
                anpassen</em> und <em>Abmelden</em>.</p>
                <p>Unten steht eine <strong>Leiste</strong>: <em>Schnellerfassung</em>, <em>Schusswaffengebrauch melden</em>, die
                <em>Rechte des Beschuldigten</em> zum Vorlesen bei einer Festnahme, <em>FIBI fragen</em>, <em>Favoriten</em>,
                <em>Hilfe</em> und die Uhr. Unter <em>Hilfe</em> liegen Handbuch, Gesetzbuch, Dienstverordnung, Funkplan, Dokumente,
                Neuerungen, Feedback und die Tastenkürzel. Ganz oben steht dort <em>Hilfe zu dieser Seite</em> und führt zum Artikel,
                der die Seite erklärt.</p>
                <p>Auf dem <strong>Handy</strong> stehen unten <em>Menü</em> und <em>Suchen</em>, oben <em>Bereiche</em>. Im
                <em>Menü</em> findest du alle Seiten, die Favoriten, die Rechte des Beschuldigten und unter <em>Hilfe und
                Nachschlagen</em> auch <em>Hilfe zu dieser Seite</em>.</p>
                <p>Passen die Knöpfe einer Seite nicht in die Zeile, stehen sie unter <em>Mehr</em>. Dort steht nur, wofür deine Rechte
                reichen.</p>
                <p>Was du nicht siehst, darfst du meistens auch nicht öffnen. Selten gebrauchte Seiten stehen nicht in der Kopfzeile,
                aber <strong>Strg+K</strong> findet jede Seite, die du öffnen darfst.</p>
                """,
                DiagramKey: "oberflaeche",
                NavKey: "dashboard"),

            new Article("art-meine-schicht", "meine-schicht", "Meine Schicht",
                "Eine Seite für die Frage, was gerade an dir hängt.",
                """
                <p><em>Meine Schicht</em> oben in der Kopfzeile sammelt auf einer Seite, was sonst verteilt ist: deine
                <strong>offenen Aufgaben</strong>, deine fälligen und in den nächsten sieben Tagen anstehenden
                <strong>Reminder</strong>, ungelesene <strong>Erwähnungen</strong>, Aushänge und Absätze der Dienstverordnung, die du
                noch <strong>bestätigen</strong> musst, Änderungen an <strong>beobachteten Akten</strong> und ungelesene Nachrichten
                anderer in deinen <strong>Taskforces</strong>. Das ist dieselbe Zahl, die auch die Taskforce-Liste zeigt.</p>
                <p>Oben unter <em>Als Nächstes</em> steht, was jetzt am meisten drängt, mit einem Knopf, der dich hinbringt. Darunter
                wählst du zwischen <em>Dran</em>, <em>Heute</em>, <em>Neu</em>, <em>Bestätigen</em>, <em>Akten</em> und <em>Im Haus</em>.
                Links führen <em>Deine Listen</em> zu den ganzen Listen.</p>
                <p><em>Im Haus</em> zeigt, was passiert ist, seit du zuletzt hier warst: wie viele Akten sich geändert haben und die
                neuesten Einträge aus der Chronik. Deine eigenen Änderungen zählen nicht mit. Als ein Besuch zählt alles, was weniger
                als eine halbe Stunde auseinanderliegt, Neuladen löscht den Block also nicht. Beim ersten Besuch zeigt er den letzten
                Tag, nach einer langen Pause höchstens die letzte Woche.</p>
                <p>Ein Klick auf eine Erwähnung oder eine beobachtete Akte öffnet sie und markiert die Meldung als gelesen, genau wie
                unter <em>Meldungen</em>. Was du im Profil ausgeschaltet hast, kommt schon gelesen an und steht deshalb auch hier nicht.</p>
                <p>Unter <em>Beobachtete Akten</em> stehen alle Akten, denen du folgst, die geänderten zuerst.</p>
                <p>Mit <em>Als Startseite</em> unter der Liste öffnet sich die Seite nach jedem Anmelden zuerst. Zurück auf das
                <em>Dashboard</em> stellst du das unter <em>Navigation anpassen</em>.</p>
                """,
                NavKey: "meine-schicht"),

            new Article("art-suchen", "suchen", "Suchen und finden",
                "Die Suche über alles und die Schnellsuche mit Strg+K.",
                """
                <p>Die Suche durchsucht den <strong>gesamten Bestand</strong>: Personen, Fraktionen, Vorgänge, Dokumente, Gesetze und
                mehr. Du öffnest sie oben rechts mit <em>Suchen</em> oder mit der Taste <strong>/</strong>. Tippfehler und
                klangähnliche Namen findet sie, wenn links <em>Smart-Suche</em> eingeschaltet ist. Dann findet „Meier“ auch „Mayer“.
                <em>Deep-Scan</em> liest zusätzlich die Nebenfelder, <em>Archiv</em> nimmt Abgelegtes dazu.</p>
                <p>Für den schnellen Sprung brauchst du die Seite gar nicht: <strong>Strg+K</strong> öffnet überall ein Suchfeld.
                Tippen, mit den Pfeiltasten auswählen, Enter. Dort legst du auch Akten an, meldest einen Schusswaffengebrauch, trägst
                eine Abmeldung ein, forderst Verpflegung an oder löst einen Einsatzalarm aus, soweit deine Rechte reichen.</p>
                <p>Findest du nichts, liegt es oft nicht am Suchbegriff, sondern an den Rechten: Akten, die du nicht sehen darfst,
                tauchen in den Treffern gar nicht erst auf.</p>
                <p>Aus den Treffern heraus arbeitest du auch <strong>gleich weiter</strong>. Vor den Akten steht ein Kreis zum Anhaken. Markiere, was
                zusammengehört, auch über mehrere Suchen hinweg. Dann erscheint eine Leiste: <em>Verknüpfen</em> hängt alle an eine
                Akte, etwa einen Vorgang, <em>Stichwort</em> gibt allen dasselbe Stichwort, <em>Beobachten</em> nimmt sie auf deine
                Beobachtungsliste. Notizen, Quellen und Protokolle lassen sich nicht auswählen, nur die Akten selbst.</p>
                <p>Eine Suche, die du öfter brauchst, speicherst du unter <em>Mehr</em> mit <em>Suche speichern</em>. Du findest sie
                dort unter <em>Gespeicherte Suchen</em>. Im <em>Mehr</em> einer gespeicherten Suche steht <em>Überwachen lassen</em>,
                höchstens fünf gleichzeitig. Eine überwachte Suche läuft etwa stündlich in deinem Namen, mit deinen Rechten von heute,
                und unter <em>Meldungen</em> erfährst du, was sie noch nie gefunden hatte, etwa eine neue Akte zu „Ballas“ oder ein
                Kennzeichen, das plötzlich auftaucht. Der erste Lauf merkt sich nur, was es schon gibt. Öffnest du die Suche, sind die
                neuen Treffer mit <em>Neu</em> markiert. Überwacht werden Akten, ihre Inhalte und die Verwaltung, nicht deine eigenen
                Einträge und keine Protokolle. Wie Discord dich dazu anpingt, stellst du im Profil ein wie bei Erwähnungen.</p>
                """,
                NavKey: "suche",
                Steps:
                [
                    new Step("Search", "Strg+K drücken",
                        "Funktioniert auf jeder Seite, ohne die aktuelle Arbeit zu verlassen."),
                    new Step("Keyboard", "Tippen statt klicken",
                        "Schon nach wenigen Buchstaben erscheinen Treffer. Pfeiltasten wählen aus, Enter öffnet."),
                    new Step("FilterAlt", "Auf einen Typ eingrenzen",
                        "Auf der Suchseite grenzt die Liste links unter „Treffer“ auf Personen, Fraktionen und so weiter ein."),
                    new Step("Checklist", "Mehrere Akten auf einmal",
                        "Den Kreis vor den Treffern anhaken, dann in der Leiste verknüpfen, verschlagworten oder beobachten."),
                    new Step("NotificationsActive", "Eine Suche überwachen lassen",
                        "Suche speichern, dann bei der gespeicherten Suche unter „Mehr“ auf „Überwachen lassen“. Neues steht unter „Meldungen“."),
                ]),

            new Article("art-menue-anpassen", "menue-anpassen", "Das Menü anpassen",
                "Favoriten setzen, Einträge ausblenden, Startseite und Bewegung wählen.",
                """
                <p>Du musst nicht mit dem Menü leben, wie es ist. Klick oben rechts auf deinen Namen und dann auf <em>Navigation
                anpassen</em>. Im Reiter <em>Menü</em> kannst du <strong>Einträge ausblenden</strong>, die du nie brauchst, und die
                Reihenfolge ändern.</p>
                <p>Seiten und einzelne Akten lassen sich als <strong>Favorit</strong> anheften. Du findest sie unten unter
                <em>Favoriten</em>. Im Reiter <em>Startseite</em> legst du fest, welche Seite nach dem Anmelden zuerst erscheint. Von
                Haus aus ist es das <em>Dashboard</em>.</p>
                <p>Im Reiter <em>Lesen</em> schaltest du <em>Fachwörter erklären</em> ein oder aus und wählst unter <em>Bewegung</em>,
                wie sehr sich die Seite bewegt: <em>Krass</em>, wie es von Haus aus ist, <em>Mittel</em> mit ruhigeren Übergängen oder
                <em>Aus</em>, dann steht alles still. Die Wahl hängt an deinem Konto.</p>
                """,
                Steps:
                [
                    new Step("Tune", "Menü anpassen öffnen",
                        "Oben rechts auf deinen Namen klicken und „Navigation anpassen“ wählen."),
                    new Step("VisibilityOff", "Unnötiges ausblenden",
                        "Ausgeblendete Einträge sind nicht gesperrt. Du erreichst sie weiter mit Strg+K."),
                    new Step("PushPin", "Favoriten anheften",
                        "Unten „Favoriten“ öffnen und „Diese Seite anheften“ wählen."),
                ]),

            new Article("art-profil", "profil", "Dein Profil",
                "Codename, Foto, was andere von dir sehen und was du dir dort selbst einrichtest.",
                """
                <p>Unter <em>Mein Profil</em>, oben rechts unter deinem Namen, stehen dein <strong>Codename</strong> und dein Foto. Der
                Codename ist der Name, unter dem dich alle anderen in der Behörde sehen: in Notizen, im
                Protokoll, in Auswahllisten.</p>
                <p>Codename, Klarname und Dienstnummer änderst du mit <em>Ändern</em>, das Foto mit <em>Bild hochladen</em> oder
                <em>Neues Bild</em>. Bei der Führung gilt das sofort. Alle anderen reichen die Änderung ein, und sie gilt, sobald die
                Führung sie freigibt.</p>
                <p>Dein <strong>Klarname</strong> ist etwas anderes. Ihn sehen intern alle ab Special Agent,
                hinter deinem Codenamen, in jeder Division und jedem Department. Ein Trainee, die Aufsicht und die
                Partnerbehörden sehen ihn nicht. Nach außen geht er nur bei der
                Führung ab Deputy Section Chief, und auch dort nur, wenn du dich öffentlich zeigst.</p>
                <p>Daneben steht deine <strong>Dienstnummer</strong>, eine Zahl von 01 bis 99. Sie ist
                die interne Kennung, vor allem im Funk, und jede ist nur einmal vergeben.</p>
                <p>Die Liste links führt zu den Abschnitten, in denen du dir die Seite selbst einrichtest. Zu den meisten gibt es einen
                eigenen Artikel:</p>
                <ul>
                <li><em>Leistung und Ehrungen</em>: was du angelegt und erledigt hast, dazu deine Abzeichen und Ehrenzeichen.</li>
                <li><em>Benachrichtigungen</em>: was dir gemeldet wird und wann Discord dich anpingt, im Kanal oder privat.</li>
                <li><em>Textbausteine</em>: Sätze, die du mit einem Schrägstrich abrufst.</li>
                <li><em>Kalender-Abo</em>: deine Termine als privater Link für das Handy.</li>
                <li><em>Handy-App</em>: wie du FIB als App auf dein Handy holst.</li>
                <li><em>Mitarbeiterliste</em>: ob dein Dienstausweis öffentlich prüfbar ist und ob du als Führung auf der
                öffentlichen Seite <em>Mitarbeiter</em> stehst. Anfangs ist beides aus.</li>
                </ul>
                <p>Deinen Dienstausweis mit Foto und QR-Code druckst du unter <em>Mehr</em> mit <em>Dienstausweis drucken</em>.</p>
                """,
                NavKey: "profil"),

            new Article("art-handy-app", "handy-app", "Die FIB-App aufs Handy holen",
                "Ein eigenes Symbol auf dem Startbildschirm, Vollbild, und du landest direkt auf deiner Startseite.",
                """
                <p>FIB lässt sich wie eine <strong>App</strong> auf dein Handy holen. Du bekommst ein eigenes
                Symbol auf dem Startbildschirm, die Seite läuft im Vollbild ohne Adressleiste, und beim Öffnen
                landest du direkt auf deiner Startseite. Es ist dieselbe Seite wie im Browser: kein App-Store,
                nichts zu aktualisieren, und du bleibst angemeldet.</p>
                <p><strong>Android:</strong> Öffne die Seite in Chrome und geh in dein <em>Profil</em> zum
                Abschnitt <em>Handy-App</em>. Dort steht der Knopf <em>App installieren</em>. Fehlt er, tippe oben
                rechts auf das Menü und dann auf <em>App installieren</em> oder <em>Zum Startbildschirm
                hinzufügen</em>.</p>
                <p><strong>iPhone:</strong> Öffne die Seite in Safari, tippe unten auf <em>Teilen</em> und dann
                auf <em>Zum Home-Bildschirm</em>. Einen Knopf dafür gibt es auf dem iPhone nicht.</p>
                <p>Als Bewerber findest du dieselbe Anleitung auf deiner Statusseite unter <em>Das FIB aufs Handy</em>. Die
                App öffnet dann direkt deine Bewerbung.</p>
                <p><strong>Benachrichtigungen:</strong> Unter <em>Handy-App</em> schaltest du mit <em>Auf diesem Gerät
                einschalten</em> Meldungen auf dem Sperrbildschirm ein. Sie kommen genau dann, wenn Discord dich
                sofort anpingen würde, auch ohne Discord: dieselbe Wahl je Art, derselbe Tagesüberblick um 18 Uhr,
                und der Einsatzalarm kommt immer. Auf dem Sperrbildschirm stehen nur die Art und der kurze Titel der
                Meldung. Beim iPhone geht das nur in der installierten App, nicht in Safari. Darunter siehst du
                jedes angemeldete Gerät, kannst ihm eine Testnachricht schicken oder es entfernen. Meldest du dich
                ab, ist das Gerät abgeschaltet; nach der nächsten Anmeldung schaltest du es wieder ein.</p>
                """),

            new Article("art-rechte", "wer-darf-was", "Wer darf was",
                "Dienstgrad, Division, Department, Kennzeichen und warum alles zusammen zählt.",
                """
                <p>Deine Rechte ergeben sich aus <strong>drei Dingen</strong>. Erstens dein
                <strong>Dienstgrad</strong>, von Trainee bis Director. Zweitens deine
                <strong>Division</strong>: ID oder HRT, und ab Assistant Director das Board of Directors.
                Drittens deine <strong>Kennzeichen</strong>: Admin und Administration Division.</p>
                <p>Dazu kommt dein <strong>Department</strong> (DOA, GIU oder CIU), das jeder Agent ab Special Agent
                bis Special Agent in Charge hat; die Führung ab Deputy Section Chief hat keines. Es sagt, wo du arbeitest, und öffnet dir die Akten, die nur für dein Department bestimmt sind.</p>
                <p>Ein Kennzeichen ist <strong>technisch</strong> nichts anderes als ein eigenes Feld am Konto;
                es entsteht nicht aus deinem Dienstgrad. Die Administration Division steht jedem Dienstgrad offen,
                auch dem Trainee. Nur das <strong>HRT und ein Department gibt es erst ab Special Agent</strong>,
                darunter lehnt die Seite beides ab; ein Department endet zudem beim Deputy Section Chief.</p>
                <p>Ab <strong>Deputy Section Chief</strong> (im HRT <strong>Deputy Commanding Operator</strong>) zählst du zur <strong>Führung</strong>. Das
                ist die Schwelle, ab der du die meisten Entscheidungen siehst und triffst. Akten jeder Freigabestufe liest
                aber erst das Board, also ab Assistant Director. Das Kennzeichen <strong>Admin</strong> überspringt jede Rangprüfung. Ein Admin gilt
                überall als Führung, unabhängig von seinem Dienstgrad.</p>
                <p>Einzelne Agenten können zusätzlich die Freigabe <strong>AAP</strong> oder <strong>RAP</strong> bekommen,
                auch befristet. Was die Stufen bedeuten, steht unter <em>Freigabestufen</em>.</p>
                <p>Es gibt zusätzlich Konten, die <strong>alles lesen, aber nichts schreiben</strong> dürfen:
                die Aufsicht. Und Partnerkonten von LSPD, DoJ, LSMD und Parlament, die nur freigegebene Akten
                sehen.</p>
                """,
                DiagramKey: "rechte-matrix"),

            new Article("art-hilfe-finden", "hilfe-finden", "Wo du Hilfe findest",
                "Handbuch, Glossar, Neuerungen und Feedback: was wofür da ist.",
                """
                <p>Dieses <strong>Handbuch</strong> erklärt die Bedienung. Du öffnest es unten unter <em>Hilfe</em>. Das Suchfeld
                durchsucht Artikel und Glossarbegriffe zugleich, das ist schneller als sich durch die Kapitel zu klicken.</p>
                <p>Das <strong>Glossar</strong> am Ende des Handbuchs erklärt jedes Fachwort in einem Satz. Wenn dir irgendwo ein
                Begriff begegnet, den du nicht kennst, schlag ihn dort nach, bevor du rätst.</p>
                <p>Auf dem <em>Dashboard</em> steht für den Anfang unter <em>Jetzt wichtig</em> die Zeile <strong>Erste
                Schritte</strong> mit sechs Punkten. Die haken sich von selbst ab, sobald du die jeweilige Sache einmal gemacht hast.
                Niemand muss dich freigeben, und wenn alle sechs erledigt sind, verschwindet die Zeile.</p>
                <p>Unter <em>Neuerungen</em> steht in Alltagssprache, was sich zuletzt geändert hat. Und wenn etwas nicht funktioniert
                oder dir fehlt: <em>Feedback</em>, ebenfalls unter <em>Hilfe</em>. Das landet direkt bei denen, die die Seite
                pflegen.</p>
                """,
                NavKey: "handbuch"),

            new Article("art-kurzbefehle", "tastenkuerzel", "Tastenkürzel",
                "Fünf Tasten, die dir den Weg durch Menü und Maus sparen.",
                """
                <p>Neben <strong>Strg+K</strong>, der Schnellsuche, gibt es fünf Tasten. Sie greifen überall,
                aber nur, solange du <em>nicht</em> gerade in ein Feld schreibst. Wer einen Namen tippt, tippt
                einen Namen; kein Kürzel fährt dazwischen.</p>
                <ul>
                <li><strong>?</strong> zeigt diese Liste, jederzeit und mit den Sprungzielen, die du
                tatsächlich sehen darfst.</li>
                <li><strong>/</strong> öffnet die große Suche.</li>
                <li><strong>g</strong> und dann ein Buchstabe springt in einen Bereich:
                <em>p</em> Personen, <em>f</em> Fraktionen, <em>v</em> Vorgänge, <em>o</em> Operationen,
                <em>a</em> Aufgaben, <em>k</em> Kalender, <em>t</em> Taskforces, <em>s</em> Suche,
                <em>b</em> Brett, <em>h</em> Handbuch, <em>w</em> Beobachtete, <em>d</em> Dashboard. Nach dem
                <em>g</em> hast du gut eine Sekunde für den zweiten Buchstaben.</li>
                <li><strong>n</strong> legt an, was auf die Liste gehört, auf der du stehst. Auf
                <em>Personen</em> eine Personenakte, auf <em>Vorgänge</em> einen Vorgang.</li>
                <li><strong>e</strong> öffnet die Akte, die du gerade offen hast, zum Bearbeiten:
                Personen, Fraktionen, Gruppen, Parteien, Routen, Vorgänge, Operationen, Taskforces, Entführungen und
                Informanten. Bei Besprechungen, Aufgaben, Terminen, Aushängen, Aktivitäten und Dokumenten
                passiert nichts. Dort entscheidet nicht dein Schreibrecht allein, ob du bearbeiten darfst,
                und die Taste würde dich auf eine Absage schicken.</li>
                </ul>
                <p>Es gibt bewusst <strong>kein</strong> Kürzel fürs Folgen. Alle fünf führen dich nur
                irgendwohin; keines ändert etwas an einer Akte. Ein verrutschter Finger soll nichts
                anrichten.</p>
                """),

            new Article("art-plus-knopf", "schnell-erfassen", "Schnell erfassen",
                "Die Schnellerfassung unten in der Leiste und was sie außer neuen Akten noch kann.",
                """
                <p>Unten in der Leiste steht <em>Schnellerfassung</em>. Sie hat drei Reiter: <em>Neue Akte</em>, <em>Notiz</em> und
                <em>Einsatz</em>. Du siehst sie, wenn du etwas anlegen darfst.</p>
                <p>Unter <em>Neue Akte</em> wählst du den Aktentyp, tippst die Bezeichnung und klickst auf <em>Anlegen</em>. Danach
                stehst du auf der neuen Akte und füllst sie in Ruhe aus.</p>
                <p>Unter <em>Notiz</em> hängst du eine Notiz an eine Akte, ohne sie zu öffnen. Erst suchst du die Akte und wählst sie
                aus, dann tippst du den Text. Diese Reihenfolge ist so gewollt: Jemanden mit dem <strong>@</strong> dazuziehen und ein
                Bild mit <strong>Strg+V</strong> einfügen geht genau wie im Abschnitt <em>Notizen</em> der Akte, und dafür muss vorher
                feststehen, an welcher Akte du gerade schreibst.</p>
                <p>Erreichbar sind darüber Personen, Fraktionen, Personengruppen, Parteien, Vorgänge, Operationen, Taskforces, Aufgaben
                und Besprechungen. Was du nicht sehen darfst, findest du auch hier nicht.</p>
                <p>Eine Kante, über die du sonst stolperst: Hast du ein <strong>Bild eingefügt</strong>, lässt sich die Akte nicht mehr
                wechseln. Das Bild hängt in dem Moment schon an ihr.</p>
                <p>Unter <em>Einsatz</em> hältst du einen Einsatz fest: Titel, Zeit, Art und ein paar Sätze. Daraus wird eine Operation.
                Die Zeit steht schon auf jetzt, und du kannst eine Fraktion oder eine Personengruppe verknüpfen. Mit <em>Läuft
                noch</em> öffnet sich danach das Einsatztagebuch. Wer mehr Felder braucht, nimmt <em>Ausführlich erfassen</em>.</p>
                <p>Eine Notiz nimmt dich <strong>nie von der Seite</strong>, auf der du gerade arbeitest.</p>
                """,
                Steps:
                [
                    new Step("Add", "Schnellerfassung öffnen",
                        "Sie steht unten in der Leiste und ist von jeder Seite aus erreichbar."),
                    new Step("Search", "Erst die Akte wählen",
                        "Im Reiter „Notiz“ suchst du die Akte und wählst sie aus, bevor du tippst."),
                    new Step("Save", "Speichern und weiterarbeiten",
                        "Nach einer Notiz nennt ein Hinweis die Akte, und du bleibst, wo du warst."),
                ]),

            new Article("art-textbausteine", "textbausteine", "Textbausteine",
                "Sätze, die du ständig neu tippst: einmal hinterlegen, mit einem Schrägstrich abrufen.",
                """
                <p>Ein <strong>Textbaustein</strong> ist ein Stück Text, das du immer wieder schreibst:
                der Kopf eines Protokolls, die Formel „Observation ohne Feststellung“, der Satz, mit
                dem du einen Kontakt bestätigst. Du hinterlegst ihn einmal und holst ihn danach mit zwei
                Handgriffen.</p>
                <p>Angelegt werden Bausteine unter <em>Mein Profil</em> im Abschnitt
                <em>Textbausteine</em> mit <em>Textbaustein anlegen</em>. Sie gehören <strong>dir allein</strong>: niemand sonst sieht sie,
                niemand sonst kann sie ändern.</p>
                <p>Abgerufen wird ein Baustein mit einem <strong>Schrägstrich</strong>, gefolgt von den
                ersten Buchstaben seines Namens. In einem gewöhnlichen Feld (Notiz an der Akte,
                Taskforce-Chat, Dok, Observation) tippst du ihn am Wortanfang ans Ende dessen, was schon
                dasteht. Im <strong>Text-Editor</strong> der Dokumente und Berichte stehen die Bausteine in
                demselben Menü wie Überschriften und Listen: Schrägstrich am <strong>Anfang einer Zeile</strong>.</p>
                <p>Ein Schrägstrich <strong>mitten in einem Wort</strong> tut nichts. „Vinewood/Ost“
                bleibt also einfach stehen, sonst klappte dir die Liste beim Tippen dauernd auf.</p>
                <p>In einem Baustein darfst du <strong>Platzhalter</strong> benutzen.
                <em>{{Name}}</em> und <em>{{Aktenzeichen}}</em> beziehen sich auf die Akte, an der du gerade
                schreibst; <em>{{Datum}}</em>, <em>{{Uhrzeit}}</em>, <em>{{Agent}}</em> und
                <em>{{Dienstgrad}}</em> auf dich und den Moment. Schreibst du in einem Feld ohne Akte, bleibt
                <em>{{Name}}</em> sichtbar stehen. Dann gehört dort etwas hin, das die Seite nicht wissen
                kann. Im Text-Editor ist das immer so: er weiß nicht, an welcher Akte er hängt, also bleiben
                die beiden Akten-Platzhalter dort stehen und du setzt sie selbst ein.</p>
                <p>Verwechsle das nicht mit den <em>Vorlagen</em> unter Einstellungen: die pflegt die
                Führung für alle, Textbausteine pflegst du für dich.</p>
                """,
                Steps:
                [
                    new Step("ShortText", "Baustein anlegen",
                        "Unter „Mein Profil“ im Abschnitt „Textbausteine“ auf „Textbaustein anlegen“, dann Namen und Text eintragen."),
                    new Step("Keyboard", "Mit Schrägstrich holen",
                        "„/“ am Wortanfang tippen und weiterschreiben. Die Liste grenzt sich mit jedem Buchstaben ein."),
                    new Step("AutoFixHigh", "Platzhalter füllen sich",
                        "Name und Aktenzeichen kommen aus der Akte, Datum, Uhrzeit und Dienstgrad von dir."),
                ]),

            new Article("art-text-editor", "text-editor", "Der Text-Editor",
                "Überschriften, Listen, Kästen, Bilder und FIBI, die Rechtschreibung prüft.",
                """
                <p>Dokumente, Aushänge, Besprechungsprotokolle, Vermerke in der Personalakte und viele
                Beschreibungen schreibst du im <strong>Text-Editor</strong>. Oben hat er eine Werkzeugleiste,
                unten eine Zeile mit Wortzahl und Stand. Fährst du mit der Maus über einen Knopf, steht dort,
                was er tut.</p>
                <p>Die Leiste kann mehr als fett und kursiv: <strong>Überschriften</strong> in drei Stufen,
                Schriftgröße, Text- und Hintergrundfarbe, nummerierte Listen, Aufzählungen und
                <strong>Checklisten</strong> zum Abhaken, Einzüge, Ausrichtung, Zitat, Codeblock, Link, Bild und
                Tabelle. Rückgängig und Wiederholen haben eigene Knöpfe.</p>
                <p>Schneller geht es mit dem <strong>Schrägstrich</strong> am Anfang einer Zeile. Das Menü bietet
                Überschriften, Listen, Zitat und Codeblock, dazu drei Kästen (<em>Hinweis-Kasten</em>,
                <em>Warnung-Kasten</em> und <em>Info-Kasten</em>), eine <em>Trennlinie</em>, ein <em>Inhaltsverzeichnis</em> aus
                den Überschriften und deine Textbausteine. Markierst du Text, schwebt darüber eine kleine Leiste mit
                den wichtigsten Formaten.</p>
                <p>Ein <strong>Bild</strong> fügst du über die Leiste oder mit <strong>Strg+V</strong> ein; große
                Bilder verkleinert der Editor selbst. Ein Klick auf das Bild öffnet seine Einstellungen: Größe,
                Ausrichtung und eine Beschriftung darunter. Text aus <strong>Word</strong> oder von einer Webseite
                kommt aufgeräumt an, Listen und Überschriften bleiben. Willst du nur den nackten Text, fügst du mit
                <strong>Strg+Shift+V</strong> ein.</p>
                <p>Bei langen Texten hilft die Zeile unter dem Editor: Sie zählt Wörter und Zeichen, und sobald
                es Überschriften gibt, springt <em>Gliederung</em> zu jeder davon. <strong>Strg+F</strong> öffnet
                <em>Suchen und Ersetzen</em>, der Vollbild-Knopf blendet alles andere aus (Escape beendet ihn).
                Hat die Seite einen Speichern-Knopf, speichert <strong>Strg+S</strong>. Was du tippst, sichert der
                Editor laufend als Entwurf in deinem Browser; wann zuletzt, steht in derselben Zeile.</p>
                <p>Wo die Seite es anbietet, stehen ganz rechts zwei <strong>FIBI-Knöpfe</strong>. Der erste
                korrigiert <em>Rechtschreibung und Grammatik</em>: im ganzen Text oder nur in dem, was du markiert
                hast. Du siehst danach jede Änderung im Text: Neues ist hell hinterlegt, Entferntes durchgestrichen. Du übernimmst sie
                oder verwirfst sie. Der zweite <em>schreibt</em> nach deiner Beschreibung einen Text, den du an der
                Schreibmarke einfügst oder gegen die Markierung tauschst. FIBI erfindet dabei keine Namen, Daten oder
                Aktenzeichen. Beides kostet <strong>Kontingent</strong>, auch ein Ergebnis, das du verwirfst; ist der
                Text zu lang, markiere den Abschnitt, um den es geht.</p>
                """,
                Steps:
                [
                    new Step("ShortText", "Schrägstrich am Zeilenanfang",
                        "Überschriften, Listen, Kästen, Trennlinie, Inhaltsverzeichnis und Textbausteine aus einem Menü."),
                    new Step("Image", "Bild anklicken",
                        "Größe, Ausrichtung und Beschriftung stellst du am Bild selbst ein."),
                    new Step("FindReplace", "Strg+F",
                        "Suchen und Ersetzen im ganzen Text, auch im Vollbild."),
                    new Step("Spellcheck", "FIBI korrigieren lassen",
                        "Erst die Änderungen ansehen, dann übernehmen. Jeder Lauf kostet Kontingent."),
                ]),

            new Article("art-listen-ansichten", "listen-ansichten", "Listen-Ansichten",
                "Eine gefilterte Liste unter einem Namen merken und mit einem Klick wieder öffnen.",
                """
                <p>Wer jeden Tag dieselbe Auswahl braucht, etwa alle veralteten <em>Verdachtsfälle</em>, muss die Filter nicht jedes Mal neu einstellen. Eine
                <strong>Ansicht</strong> merkt sich die Liste zusammen mit ihren Filtern.</p>
                <p>Das geht auf den Listen der <em>Personen</em>, <em>Fraktionen</em>, <em>Vorgänge</em> und <em>Operationen</em>, auf
                dem <em>Aufgaben-Board</em> und bei den <em>Benachrichtigungen</em>. Stell die Filter ein, öffne oben bei der Liste
                <em>Mehr</em> und wähle <em>Diese Ansicht merken</em>. Ohne gesetzten Filter ist der Eintrag abgeblendet, die
                ungefilterte Liste öffnet ohnehin jeder Klick in der Kopfzeile.</p>
                <p>Gemerkte Ansichten findest du an drei Stellen: im selben <em>Mehr</em> auf ihrer Liste, unten unter
                <em>Favoriten</em> in der Gruppe <em>Meine Ansichten</em> und in der <strong>Schnellsuche</strong> (Strg+K) mit dem
                Hinweis <em>Ansicht</em>. Ein Klick öffnet die Liste genau so, wie du sie gemerkt hast, auch dann, wenn du gerade schon
                auf ihr bist.</p>
                <p>Merkst du dir auf einer Liste eine Ansicht unter einem Namen, den <strong>diese Liste</strong> schon hat,
                <strong>ersetzt</strong> sie die alte. Der Dialog sagt dir das vorher. Auf einer anderen Liste darf derselbe Name ruhig
                noch einmal vorkommen. Löschen kannst du eine Ansicht im <em>Mehr</em> ihrer Liste oder unter <em>Navigation
                anpassen</em>, Reiter <em>Ansichten</em>. Mehr als zwanzig Ansichten sind nicht vorgesehen.</p>
                <p>Ansichten gehören <strong>dir allein</strong>, so wie deine Favoriten. Wer eine Ansicht
                öffnet, sieht darin trotzdem nur, was er auch ohne sie sehen dürfte. Im öffentlichen
                Demo-Zugang gibt es keine Ansichten: dort teilen sich alle Besucher ein Konto.</p>
                """,
                Steps:
                [
                    new Step("FilterList", "Filter einstellen",
                        "Auf der Liste Einstufung, Freigabe, Aktualität, Status oder Suchbegriff wählen."),
                    new Step("BookmarkAdd", "Ansicht merken",
                        "Bei der Liste „Mehr“ öffnen, „Diese Ansicht merken“ wählen und einen Namen vergeben."),
                    new Step("Bolt", "Wieder öffnen",
                        "Unten unter „Favoriten“ oder mit Strg+K steht die Liste sofort wieder so da."),
                ]),

            new Article("art-entwuerfe", "entwuerfe", "Nichts geht verloren",
                "Was du tippst, hebt dein Browser auf, auch wenn die Verbindung abreißt.",
                """
                <p>Die Seite hängt an einer ständigen Verbindung zum Server. Reißt sie ab (WLAN weg, Server
                neu gestartet, Rechner im Ruhezustand), meldet die Seite <em>Verbindung unterbrochen</em>. Was
                du bis dahin getippt hast, ist trotzdem nicht weg: jedes längere Textfeld legt deinen Text
                laufend in <strong>deinem Browser</strong> ab, als <strong>Entwurf</strong>.</p>
                <p>Öffnest du dasselbe Feld wieder, nach dem Neuladen, beim nächsten Dok oder am
                nächsten Tag, steht darunter <em>Nicht gespeicherter Entwurf</em> mit seiner Zeit. Mit
                <em>Wiederherstellen</em> steht der Text wieder im Feld, mit <em>Verwerfen</em> ist er weg.
                Tippst du einfach weiter, verschwindet der Hinweis: dann gilt, was du jetzt schreibst.</p>
                <p>Das gilt für den Text-Editor der Dokumente und Berichte und für die gewöhnlichen Textfelder:
                Doks, Observationen, Notizen, Taskforce-Chat, Schnellerfassung und die Beschreibungen in den
                Formularen der Akten. Auch ein Dialog, den du aus Versehen mit Escape oder einem Klick daneben
                schließt, verliert nichts, <em>Abbrechen</em> übrigens auch nicht. Ein Entwurf verschwindet
                erst, wenn du <strong>erfolgreich speicherst</strong>. Schlägt das Speichern fehl, bleibt er
                stehen.</p>
                <p>Kurze Begründungen in Entscheidungsdialogen hebt die Seite bewusst nicht auf: ein Grund, der
                plötzlich unter einer anderen Entscheidung steht, wäre schlimmer als gar keiner.</p>
                <p>Entwürfe liegen <strong>nur auf diesem Gerät</strong> und nur für dich. Nach sieben Tagen
                fallen sie weg, beim <em>Abmelden</em> sofort alle. An einem fremden Rechner meldest du dich
                deshalb immer ab.</p>
                """,
                Steps:
                [
                    new Step("CloudOff", "Verbindung weg",
                        "Einfach weitertippen. Das Feld hebt deinen Text im Browser auf."),
                    new Step("Restore", "Wiederherstellen",
                        "Beim nächsten Öffnen des Felds den Hinweis darunter anklicken."),
                    new Step("Save", "Speichern räumt auf",
                        "Erst ein erfolgreiches Speichern löscht den Entwurf."),
                ]),
        ]);
}
