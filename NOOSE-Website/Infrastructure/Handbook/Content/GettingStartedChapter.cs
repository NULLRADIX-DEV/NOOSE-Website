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
                "Wie du hereinkommst - und warum es beim ersten Mal nicht sofort weitergeht.",
                """
                <p>Die Anmeldung läuft über <strong>Discord</strong>. Ein eigenes Passwort gibt es nicht:
                du klickst auf <em>Mit Discord anmelden</em>, bestätigst dort einmal, und bist zurück auf der
                Seite.</p>
                <p>Danach ist dein Konto zunächst <strong>ausstehend</strong>. Das ist kein Fehler. Jemand aus
                der Führung muss dich erst freigeben und dabei deinen Dienstgrad setzen. Bis dahin siehst du
                nur eine Hinweisseite.</p>
                <p>Wenn dein Dienstgrad oder deine Kennzeichen später geändert werden, wirst du einmal
                abgemeldet. Melde dich einfach neu an - das ist so gewollt, damit deine neuen Rechte auch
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
                "Was wo liegt: Menü mit Bereichen, Kopfzeile, Profil- und Hilfe-Menü.",
                """
                <p>Links steht das <strong>Menü</strong>: oben das <em>Dashboard</em>, <em>Meine Schicht</em> und
                deine <em>Favoriten</em>, darunter die Bereiche <em>Akten</em>, <em>Ermittlung &amp; Einsatz</em>,
                <em>Analyse</em>, <em>Dienststelle</em> und, wenn deine Rechte reichen, <em>Leitung</em>. Ein Klick
                auf den <strong>Namen</strong> eines Bereichs öffnet seine <strong>Übersicht</strong>: alle Seiten
                des Bereichs, die du öffnen darfst, als Kacheln mit dem, was dort offen ist. Der <strong>Pfeil</strong>
                daneben klappt den Bereich nur auf oder zu. Der Bereich der Seite, auf der du gerade bist, steht immer
                offen, und ein zugeklappter Bereich zeigt, wie viel darin offen ist. Über der Seite führt die
                Pfadzeile ebenfalls zur Übersicht zurück.</p>
                <p>Einige Einträge fassen mehrere Seiten zusammen: <em>Organisationen</em>, <em>Termine &amp;
                Aushänge</em> (Schwarzes Brett, Kalender, Besprechungen, Präsentationen) und in der Leitung der
                <em>Eingang</em> (Freigaben, Bewerbungen, Tickets). Oben auf der Seite wechselst du mit einem Klick
                zwischen ihnen. Die Zahl am Eintrag zählt alles zusammen, die Knöpfe zeigen, wo es liegt. Darfst du
                nur eine dieser Seiten öffnen, steht sie direkt im Menü.</p>
                <p>Lieber die <strong>klassische Symbolleiste</strong>? Unter <em>Navigation anpassen</em> stellst du
                die Darstellung um: links eine schmale Leiste mit einem Symbol je Bereich, daneben die Seiten des
                gewählten Bereichs. Bereiche, Seiten, Favoriten und deine Reihenfolge sind in beiden Darstellungen
                dieselben.</p>
                <p>Oben rechts findest du die Schnellerfassung, den Knopf für den Schusswaffengebrauch, die
                <em>Rechte des Beschuldigten</em> zum Vorlesen bei einer Festnahme, die Suche, <em>FIBI</em>, das
                <strong>Fragezeichen</strong> und die Glocke. Hinter dem Fragezeichen liegt alles zum Nachschlagen:
                Handbuch, Neuerungen, Gesetzbuch, Dienstverordnung, Funkplan, Dokumente und Feedback. Ein Klick auf
                <strong>deinen Namen</strong> öffnet dein Profil, deine Benachrichtigungen, beobachtete Akten, deine Wiedervorlagen und Tickets,
                <em>Navigation anpassen</em> und <em>Abmelden</em>.</p>
                <p>Auf dem <strong>Handy</strong> ist das Menü eingeklappt: Der Knopf oben links klappt es auf, nach
                einem Tipp auf eine Seite geht es wieder zu. Oben rechts bleiben Suche, Glocke und dein Profilbild.
                Ein Tipp auf das Profilbild öffnet zusätzlich die Schnellerfassung, den Schusswaffengebrauch, die
                Rechte des Beschuldigten und die Seiten zum Nachschlagen.</p>
                <p>Passen die Knöpfe einer Seite nicht in die Zeile, stehen sie hinter den <strong>drei Punkten</strong>
                im Seitenkopf (<em>Weitere Aktionen</em>). Es fehlt keiner: Was nicht in der Zeile steht, steht im
                Menü, und auch dort nur, wofür deine Rechte reichen. Im Kopf vieler Akten und Listen stecken die
                selteneren Aktionen hinter dem Knopf <strong>⋯</strong>: Fährst du darüber oder tippst ihn an, gehen
                sie als runde Knöpfe auf, auf dem Handy nach unten und mit Beschriftung. In Listen wählst du auf dem Handy über <em>Spalten</em>, welche Spalten
                stehen bleiben; die Wahl merkt sich die Seite für dich, am Rechner siehst du weiter alle.</p>
                <p>Was du im Menü nicht siehst, darfst du meistens auch nicht öffnen: das Menü zeigt nur,
                wofür deine Rechte reichen. Selten gebrauchte Seiten stehen nicht im Menü, aber
                <strong>Strg+K</strong> findet jede Seite, die du öffnen darfst.</p>
                """,
                DiagramKey: "oberflaeche",
                NavKey: "dashboard"),

            new Article("art-meine-schicht", "meine-schicht", "Meine Schicht",
                "Eine Seite für die Frage, was gerade an dir hängt.",
                """
                <p><em>Meine Schicht</em> ganz oben im Menü sammelt auf einer Seite, was sonst auf
                fünf verteilt ist: deine <strong>offenen Aufgaben</strong>, deine fälligen und in den nächsten sieben
                Tagen anstehenden <strong>Wiedervorlagen</strong>, ungelesene <strong>Erwähnungen</strong>, Einträge
                am Brett und Absätze der Dienstverordnung, die du noch <strong>quittieren</strong> musst, Änderungen an
                <strong>beobachteten Akten</strong> und ungelesene Nachrichten anderer in deinen <strong>Taskforces</strong> - dieselbe
                Zahl, die auch die Taskforce-Liste zeigt.</p>
                <p>Ganz unten steht, was <strong>im Haus</strong> passiert ist, seit du zuletzt hier warst: wie viele
                Akten sich geändert haben und die neuesten Einträge aus der Chronik. Deine eigenen Änderungen zählen
                nicht mit - die kennst du schon. Als ein Besuch zählt alles, was weniger als eine halbe Stunde
                auseinanderliegt - Neuladen löscht den Block also nicht. Beim ersten Besuch zeigt er den letzten Tag,
                nach einer langen Pause höchstens die letzte Woche.</p>
                <p>Ein Klick auf eine Erwähnung oder eine beobachtete Akte öffnet sie und markiert die Meldung als
                gelesen, genau wie in der Glocke. Was du für die Glocke ausgeschaltet hast, kommt schon gelesen an
                und steht deshalb auch hier nicht.</p>
                <p>Der Block <em>Beobachtete Akten</em> listet alle Akten, denen du folgst. Akten mit einer Änderung,
                die du noch nicht gelesen hast, stehen fett ganz oben.</p>
                <p>Mit <em>Als Startseite</em> oben rechts öffnet sich die Seite nach jedem Anmelden zuerst. Zurück
                aufs Lagezentrum stellst du das unter <em>Navigation anpassen</em>.</p>
                """,
                NavKey: "meine-schicht"),

            new Article("art-suchen", "suchen", "Suchen und finden",
                "Die Suche über alles - und die Schnellsuche mit Strg+K.",
                """
                <p>Die Suche durchsucht den <strong>gesamten Bestand</strong>: Personen, Fraktionen, Vorgänge,
                Dokumente, Gesetze und mehr. Sie verzeiht Tippfehler und findet auch klangähnliche Namen -
                „Meier“ findet also auch „Mayer“.</p>
                <p>Für den schnellen Sprung brauchst du die Seite gar nicht: <strong>Strg+K</strong> öffnet
                überall ein Suchfeld. Tippen, mit den Pfeiltasten auswählen, Enter. Dort legst du auch Akten an, meldest
                einen Schusswaffengebrauch, trägst eine Abmeldung ein, forderst Verpflegung an oder löst einen
                Einsatzalarm aus, soweit deine Rechte reichen.</p>
                <p>Findest du nichts, liegt es oft nicht am Suchbegriff, sondern an den Rechten: Akten, die du
                nicht sehen darfst, tauchen in den Treffern gar nicht erst auf.</p>
                <p>Aus den Treffern heraus arbeitest du auch <strong>gleich weiter</strong>: <em>Auswählen</em> setzt
                Kästchen an die Akten. Hake an, was zusammengehört - auch über mehrere Suchen hinweg - und nutze die
                Leiste unten: <em>Verknüpfen</em> hängt alle an eine Akte, etwa einen Vorgang, <em>Stichwort</em> gibt
                allen dasselbe Stichwort, <em>Beobachten</em> nimmt sie auf deine Beobachtungsliste. Kommentare,
                Quellen und Protokolle lassen sich nicht auswählen, nur die Akten selbst.</p>
                <p>Eine Suche, die du öfter brauchst, <strong>speicherst</strong> du unter einem Namen; sie steht dann
                als Knopf über den Treffern. Über das Regler-Symbol daneben lässt du bis zu fünf gespeicherte Suchen
                <strong>überwachen</strong>: Sie laufen etwa stündlich in deinem Namen, mit deinen Rechten von heute,
                und die Glocke meldet dir, was sie noch nie gefunden hatten - eine neue Akte zu „Ballas“ etwa
                oder ein Kennzeichen, das plötzlich auftaucht. Der erste Lauf merkt sich nur, was es schon gibt.
                Öffnest du die Suche, sind die neuen Treffer mit <em>Neu</em> markiert. Überwacht werden Akten, ihre
                Inhalte und die Verwaltung, nicht deine eigenen Einträge und keine Protokolle. Wie Discord dich dazu
                anpingt, stellst du im Profil ein wie bei Erwähnungen.</p>
                """,
                NavKey: "suche",
                Steps:
                [
                    new Step("Search", "Strg+K drücken",
                        "Funktioniert auf jeder Seite, ohne die aktuelle Arbeit zu verlassen."),
                    new Step("Keyboard", "Tippen statt klicken",
                        "Schon nach wenigen Buchstaben erscheinen Treffer. Pfeiltasten wählen aus, Enter öffnet."),
                    new Step("FilterAlt", "Auf einen Typ eingrenzen",
                        "Auf der Suchseite grenzt die Leiste über den Treffern auf Personen, Fraktionen und so weiter ein."),
                    new Step("Checklist", "Mehrere Akten auf einmal",
                        "Über den Treffern „Auswählen“ drücken, anhaken und unten verknüpfen, verschlagworten oder beobachten."),
                    new Step("NotificationsActive", "Eine Suche überwachen lassen",
                        "Suche speichern, dann über das Regler-Symbol „überwachen“ einschalten. Neues meldet die Glocke."),
                ]),

            new Article("art-menue-anpassen", "menue-anpassen", "Das Menü anpassen",
                "Favoriten setzen, Einträge ausblenden, Startseite wählen.",
                """
                <p>Du musst nicht mit dem Menü leben, wie es ist. Über den Knopf <em>Navigation anpassen</em>
                oben im Menü (drei Schieberegler) kannst du <strong>Einträge ausblenden</strong>, die du nie brauchst, und die Reihenfolge ändern.</p>
                <p>Seiten und einzelne Akten lassen sich als <strong>Favorit</strong> anheften; sie stehen
                danach ganz oben. Und du kannst festlegen, welche Seite nach dem Anmelden zuerst erscheint -
                nicht jeder fängt sinnvollerweise im Lagezentrum an.</p>
                <p>Im Reiter <em>Lesen</em> stellst du außerdem ein, wie kräftig sich die Seite bewegt. Steht
                <em>Bewegung: Krass</em> an, wie es von Haus aus ist, schwingen Dialoge, Menüs und die
                Markierungen in Menü und Abschnittsleiste deutlich nach. Schaltest du es aus, gilt
                <strong>Mittel</strong>: dieselben Bewegungen, nur kürzer und ruhiger. Eine neue Seite erscheint in
                beiden Fällen sofort, ohne Übergang. Ganz ohne Bewegung geht es nicht. Die Wahl hängt an deinem Konto.</p>
                """,
                Steps:
                [
                    new Step("Tune", "Menü anpassen öffnen",
                        "Der Knopf „Navigation anpassen“ oben im Menü (drei Schieberegler) öffnet die Einstellungen der Navigation."),
                    new Step("VisibilityOff", "Unnötiges ausblenden",
                        "Ausgeblendete Einträge sind nicht gesperrt - du erreichst sie weiter über die Suche."),
                    new Step("PushPin", "Favoriten anheften",
                        "Das Stecknadel-Symbol an einer Akte oder Seite heftet sie oben an die Menüleiste."),
                ]),

            new Article("art-profil", "profil", "Dein Profil",
                "Codename, Foto, was andere von dir sehen - und was du dir dort selbst einrichtest.",
                """
                <p>Unter <em>Mein Profil</em> pflegst du deinen <strong>Codename</strong> und dein Foto. Der
                Codename ist der Name, unter dem dich alle anderen in der Behörde sehen - in Kommentaren, im
                Protokoll, in Auswahllisten.</p>
                <p>Dein <strong>Klarname</strong> ist etwas anderes. Ihn sehen intern alle ab Special Agent,
                hinter deinem Codenamen, in jeder Division und jedem Department. Ein Trainee, die Aufsicht und die
                Partnerbehörden sehen ihn nicht. Nach außen geht er nur, wenn du dich
                auf die öffentliche Mitarbeiterliste setzt.</p>
                <p>Daneben steht deine <strong>Dienstnummer</strong> - eine Zahl von 01 bis 99. Sie ist
                die interne Kennung, vor allem im Funk, und jede ist nur einmal vergeben. Ändern lässt sie die
                Führung; unterhalb davon stellst du einen Änderungswunsch.</p>
                <p>Weiter unten richtest du dir die Seite selbst ein. Zu jedem dieser Abschnitte gibt es einen
                eigenen Artikel:</p>
                <ul>
                <li><em>Dienstausweis drucken</em> - dein Ausweis mit Foto und QR-Code.</li>
                <li><em>Meine Leistung</em> - was du angelegt und erledigt hast, dazu deine Abzeichen und
                Ehrenzeichen.</li>
                <li><em>Textbausteine</em> - Sätze, die du mit einem Schrägstrich abrufst.</li>
                <li><em>Meine Benachrichtigungen</em> - was die Glocke klingeln lässt und wann Discord dich
                anpingt, im Kanal oder privat.</li>
                <li><em>Kalender-Abo</em> - deine Termine als privater Link für das Handy.</li>
                <li><em>Handy-App</em> - wie du FIB als App auf dein Handy holst.</li>
                <li><em>Öffentliche Mitarbeiterliste</em> - ob du mit Klarnamen auf der öffentlichen Seite
                <em>Mitarbeiter</em> stehst. Anfangs bist du dort nicht.</li>
                </ul>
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
                <p>Als Bewerber findest du dieselbe Anleitung auf deiner Statusseite unter <em>Details</em>. Die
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
                <strong>Dienstgrad</strong> - von Trainee bis Director. Zweitens deine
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
                aber erst das Board, also ab Assistant Director. Das Kennzeichen <strong>Admin</strong> überspringt jede Rangprüfung - ein Admin gilt
                überall als Führung, unabhängig von seinem Dienstgrad.</p>
                <p>Einzelne Agenten können zusätzlich die Freigabe <strong>AAP</strong> oder <strong>RAP</strong> bekommen,
                auch befristet. Was die Stufen bedeuten, steht unter <em>Freigabestufen</em>.</p>
                <p>Es gibt zusätzlich Konten, die <strong>alles lesen, aber nichts schreiben</strong> dürfen -
                die Aufsicht. Und Partnerkonten von LSPD, DoJ, LSMD und Parlament, die nur freigegebene Akten
                sehen.</p>
                """,
                DiagramKey: "rechte-matrix"),

            new Article("art-hilfe-finden", "hilfe-finden", "Wo du Hilfe findest",
                "Handbuch, Glossar, Neuerungen und Feedback - was wofür da ist.",
                """
                <p>Dieses <strong>Handbuch</strong> erklärt die Bedienung. Oben steht ein Suchfeld, das
                gleichzeitig Artikel und Glossarbegriffe durchsucht - schneller als sich durch die Kapitel zu
                klicken.</p>
                <p>Das <strong>Glossar</strong> am Ende des Handbuchs erklärt jedes Fachwort in einem Satz.
                Wenn dir irgendwo ein Begriff begegnet, den du nicht kennst, schlag ihn dort nach, bevor du
                rätst.</p>
                <p>Im Lagezentrum steht für den Anfang eine Karte <strong>Erste Schritte</strong> mit sechs
                Punkten. Die haken sich von selbst ab, sobald du die jeweilige Sache einmal gemacht hast -
                niemand muss dich freigeben, und wenn alle sechs erledigt sind, verschwindet die Karte.</p>
                <p>Unter <em>Neuerungen</em> steht in Alltagssprache, was sich zuletzt geändert hat. Und wenn
                etwas nicht funktioniert oder dir fehlt: <em>Feedback</em> hinter dem Fragezeichen oben rechts.
                Das landet direkt bei denen, die die Seite pflegen.</p>
                """,
                NavKey: "handbuch"),

            new Article("art-kurzbefehle", "tastenkuerzel", "Tastenkürzel",
                "Vier Tasten, die dir den Weg durch Menü und Maus sparen.",
                """
                <p>Neben <strong>Strg+K</strong>, dem Schnellzugriff, gibt es vier Tasten. Sie greifen überall -
                aber nur, solange du <em>nicht</em> gerade in ein Feld schreibst. Wer einen Namen tippt, tippt
                einen Namen; kein Kürzel fährt dazwischen.</p>
                <ul>
                <li><strong>?</strong> - zeigt diese Liste, jederzeit und mit den Sprungzielen, die du
                tatsächlich sehen darfst.</li>
                <li><strong>g</strong> und dann ein Buchstabe - springt in einen Bereich:
                <em>p</em> Personen, <em>f</em> Fraktionen, <em>v</em> Vorgänge, <em>o</em> Operationen,
                <em>a</em> Aufgaben, <em>k</em> Kalender, <em>t</em> Taskforces, <em>s</em> Suche,
                <em>b</em> Brett, <em>h</em> Handbuch, <em>w</em> Beobachtete, <em>d</em> Lagezentrum. Nach dem
                <em>g</em> hast du gut eine Sekunde für den zweiten Buchstaben.</li>
                <li><strong>n</strong> - legt an, was auf die Liste gehört, auf der du stehst. Auf
                <em>Personen</em> eine Personenakte, auf <em>Vorgänge</em> einen Vorgang.</li>
                <li><strong>e</strong> - öffnet die Akte, die du gerade offen hast, im Bearbeiten-Modus:
                Personen, Fraktionen, Gruppen, Parteien, Vorgänge, Operationen, Taskforces, Entführungen und
                V-Personen. Bei Besprechungen, Aufgaben, Terminen, Ankündigungen, Aktivitäten und Dokumenten
                passiert nichts - dort entscheidet nicht dein Schreibrecht allein, ob du bearbeiten darfst,
                und die Taste würde dich auf eine Absage schicken.</li>
                </ul>
                <p>Es gibt bewusst <strong>kein</strong> Kürzel fürs Folgen. Alle vier hier führen dich nur
                irgendwohin; keines ändert etwas an einer Akte. Ein verrutschter Finger soll nichts
                anrichten.</p>
                """),

            new Article("art-plus-knopf", "schnell-erfassen", "Schnell erfassen",
                "Der Plus-Knopf in der Kopfzeile - und was er außer neuen Akten noch kann.",
                """
                <p>Oben in der Kopfzeile sitzt ein <strong>Plus-Knopf</strong>. Er öffnet die
                <em>Schnellerfassung</em>, und die hat drei Reiter: <em>Neue Akte</em>, <em>Vermerk</em> und
                <em>Aktivität</em>. Auf dem Handy steht sie im Menü hinter deinem Profilbild.</p>
                <p>Unter <em>Neue Akte</em> wählst du den Aktentyp, tippst die Bezeichnung, fertig. Danach
                stehst du auf der neuen Akte und füllst sie in Ruhe aus. Darfst du Akten anlegen, sitzt auf den Listen
                und Akten von Personen, Fraktionen, Vorgängen und Operationen zusätzlich unten rechts ein runder
                Plus-Knopf: Er öffnet <em>Neu anlegen</em>
                und führt dich mit einem Klick zum Formular für eine neue Akte dieser vier Typen.</p>
                <p>Unter <em>Vermerk</em> hängst du einen Kommentar an eine Akte, ohne sie zu öffnen. Erst
                suchst du die Akte und wählst sie aus, dann tippst du den Text. Diese Reihenfolge ist so
                gewollt: Jemanden mit dem <strong>@</strong> dazuziehen und ein Bild mit
                <strong>Strg+V</strong> einfügen geht genau wie im Abschnitt <em>Kommentare</em> der Akte -
                und dafür muss vorher feststehen, an welcher Akte du gerade schreibst.</p>
                <p>Erreichbar sind darüber Personen, Fraktionen, Personengruppen, Parteien, Vorgänge,
                Operationen, Taskforces, Aufgaben und Besprechungen. Was du nicht sehen darfst, findest du
                auch hier nicht.</p>
                <p>Eine Kante, über die du sonst stolperst: Hast du ein <strong>Bild eingefügt</strong>,
                lässt sich die Akte nicht mehr wechseln. Das Bild hängt in dem Moment schon an ihr.</p>
                <p>Unter <em>Aktivität</em> hältst du eine <strong>Dienst-Aktivität</strong> fest - einen
                kurzen Eintrag über deinen eigenen Dienst: Titel, Art, ein paar Sätze. Die Zeit steht schon
                auf jetzt, und du kannst eine Fraktion oder eine Personengruppe verknüpfen. Wer mehr Felder
                braucht, eine Vorlage oder formatierten Text, nimmt den Link
                <em>Ausführlich erfassen</em>.</p>
                <p>Vermerk und Aktivität nehmen dich <strong>nie von der Seite</strong>, auf der du gerade
                arbeitest. Genau dafür sind die beiden Reiter da.</p>
                """,
                Steps:
                [
                    new Step("Add", "Plus-Knopf öffnen",
                        "Der Knopf sitzt oben in der Kopfzeile und ist von jeder Seite aus erreichbar."),
                    new Step("Search", "Erst die Akte wählen",
                        "Im Reiter „Vermerk“ suchst du die Akte und wählst sie aus, bevor du tippst."),
                    new Step("Save", "Speichern und weiterarbeiten",
                        "Ein Hinweis nennt die Akte, an der dein Eintrag steht - und du bleibst, wo du warst."),
                ]),

            new Article("art-textbausteine", "textbausteine", "Textbausteine",
                "Sätze, die du ständig neu tippst - einmal hinterlegen, mit einem Schrägstrich abrufen.",
                """
                <p>Ein <strong>Textbaustein</strong> ist ein Stück Text, das du immer wieder schreibst -
                der Kopf eines Protokolls, die Formel „Observation ohne Feststellung“, der Satz, mit
                dem du einen Kontakt bestätigst. Du hinterlegst ihn einmal und holst ihn danach mit zwei
                Handgriffen.</p>
                <p>Angelegt werden Bausteine unter <em>Mein Profil</em> im Abschnitt
                <em>Textbausteine</em>. Sie gehören <strong>dir allein</strong>: niemand sonst sieht sie,
                niemand sonst kann sie ändern.</p>
                <p>Abgerufen wird ein Baustein mit einem <strong>Schrägstrich</strong>, gefolgt von den
                ersten Buchstaben seines Namens. In einem gewöhnlichen Feld - Vermerk an der Akte,
                Taskforce-Chat, Dok, Observation - tippst du ihn am Wortanfang ans Ende dessen, was schon
                dasteht. Im <strong>Text-Editor</strong> der Dokumente und Berichte stehen die Bausteine in
                demselben Menü wie Überschriften und Listen: Schrägstrich am <strong>Anfang einer Zeile</strong>.</p>
                <p>Ein Schrägstrich <strong>mitten in einem Wort</strong> tut nichts. „Vinewood/Ost“
                bleibt also einfach stehen - sonst klappte dir die Liste beim Tippen dauernd auf.</p>
                <p>In einem Baustein darfst du <strong>Platzhalter</strong> benutzen.
                <em>{{Name}}</em> und <em>{{Aktenzeichen}}</em> beziehen sich auf die Akte, an der du gerade
                schreibst; <em>{{Datum}}</em>, <em>{{Uhrzeit}}</em>, <em>{{Agent}}</em> und
                <em>{{Dienstgrad}}</em> auf dich und den Moment. Schreibst du in einem Feld ohne Akte, bleibt
                <em>{{Name}}</em> sichtbar stehen - dann gehört dort etwas hin, das die Seite nicht wissen
                kann. Im Text-Editor ist das immer so: er weiß nicht, an welcher Akte er hängt, also bleiben
                die beiden Akten-Platzhalter dort stehen und du setzt sie selbst ein.</p>
                <p>Verwechsle das nicht mit den <em>Vorlagen</em> unter Einstellungen: die pflegt die
                Führung für alle, Textbausteine pflegst du für dich.</p>
                """,
                Steps:
                [
                    new Step("ShortText", "Baustein anlegen",
                        "Unter „Mein Profil“ im Abschnitt „Textbausteine“ einen Namen und den Text eintragen."),
                    new Step("Keyboard", "Mit Schrägstrich holen",
                        "„/“ am Wortanfang tippen und weiterschreiben - die Liste grenzt sich mit jedem Buchstaben ein."),
                    new Step("AutoFixHigh", "Platzhalter füllen sich",
                        "Name und Aktenzeichen kommen aus der Akte, Datum, Uhrzeit und Dienstgrad von dir."),
                ]),

            new Article("art-text-editor", "text-editor", "Der Text-Editor",
                "Überschriften, Listen, Kästen und Bilder - und FIBI, die Rechtschreibung prüft.",
                """
                <p>Dokumente, Ankündigungen, Besprechungsprotokolle, Vermerke in der Personalakte und viele
                Beschreibungen schreibst du im <strong>Text-Editor</strong>. Oben hat er eine Werkzeugleiste,
                unten eine Zeile mit Wortzahl und Stand. Fährst du mit der Maus über einen Knopf, steht dort,
                was er tut.</p>
                <p>Die Leiste kann mehr als fett und kursiv: <strong>Überschriften</strong> in drei Stufen,
                Schriftgröße, Text- und Hintergrundfarbe, nummerierte Listen, Aufzählungen und
                <strong>Checklisten</strong> zum Abhaken, Einzüge, Ausrichtung, Zitat, Codeblock, Link, Bild und
                Tabelle. Rückgängig und Wiederholen haben eigene Knöpfe.</p>
                <p>Schneller geht es mit dem <strong>Schrägstrich</strong> am Anfang einer Zeile. Das Menü bietet
                Überschriften, Listen, Zitat und Codeblock, dazu drei farbige Kästen - <em>Hinweis</em>,
                <em>Warnung</em> und <em>Info</em> -, eine <em>Trennlinie</em>, ein <em>Inhaltsverzeichnis</em> aus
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
                hast. Du siehst danach jede Änderung farbig - grün hinzugefügt, rot entfernt - und übernimmst sie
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
                <p>Wer jeden Tag dieselbe Auswahl braucht - etwa alle <em>Verdachtsfälle</em>, deren Akte
                <em>rot</em> ist -, muss die Filter nicht jedes Mal neu einstellen. Eine
                <strong>Ansicht</strong> merkt sich die Liste zusammen mit ihren Filtern.</p>
                <p>Das geht auf den Listen der <em>Personen</em>, <em>Fraktionen</em>, <em>Vorgänge</em> und
                <em>Operationen</em> und auf dem <em>Aufgaben-Board</em>. Stell die Filter ein, öffne oben
                rechts <em>Ansichten</em> und wähle <em>Diese Ansicht merken</em>. Ohne gesetzten Filter ist
                der Eintrag abgeblendet - die ungefilterte Liste öffnet ohnehin jeder Klick im Menü.</p>
                <p>Gemerkte Ansichten findest du an drei Stellen: im selben Menü auf ihrer Liste, im Menü
                links unter den <em>Favoriten</em> in der Gruppe <em>Meine Ansichten</em> und im
                <strong>Schnellzugriff</strong> (Strg+K) mit dem Hinweis <em>Ansicht</em>. Ein Klick öffnet
                die Liste genau so, wie du sie gemerkt hast - auch dann, wenn du gerade schon auf ihr bist.</p>
                <p>Merkst du dir auf einer Liste eine Ansicht unter einem Namen, den <strong>diese Liste</strong>
                schon hat, <strong>ersetzt</strong> sie die alte; der Dialog sagt dir das vorher. Auf einer
                anderen Liste darf derselbe Name ruhig noch einmal vorkommen. Löschen kannst du eine Ansicht
                mit dem Papierkorb im Menü ihrer Liste oder über den Knopf <em>Navigation anpassen</em> oben
                im Menü links, Reiter <em>Ansichten</em>. Mehr als zwanzig Ansichten sind nicht vorgesehen.</p>
                <p>Ansichten gehören <strong>dir allein</strong>, so wie deine Favoriten. Wer eine Ansicht
                öffnet, sieht darin trotzdem nur, was er auch ohne sie sehen dürfte. Im öffentlichen
                Demo-Zugang gibt es keine Ansichten: dort teilen sich alle Besucher ein Konto.</p>
                """,
                Steps:
                [
                    new Step("FilterList", "Filter einstellen",
                        "Auf der Liste Einstufung, Freigabe, Aktualität, Status oder Suchbegriff wählen."),
                    new Step("BookmarkAdd", "Ansicht merken",
                        "Oben rechts „Ansichten“ öffnen, „Diese Ansicht merken“ wählen und einen Namen vergeben."),
                    new Step("Bolt", "Wieder öffnen",
                        "Unter den Favoriten im Menü oder mit Strg+K - die Liste steht sofort wieder so da."),
                ]),

            new Article("art-entwuerfe", "entwuerfe", "Nichts geht verloren",
                "Was du tippst, hebt dein Browser auf - auch wenn die Verbindung abreißt.",
                """
                <p>Die Seite hängt an einer ständigen Verbindung zum Server. Reißt sie ab - WLAN weg, Server
                neu gestartet, Rechner im Ruhezustand -, meldet sich oben der Hinweis zum Wiederverbinden. Was
                du bis dahin getippt hast, ist trotzdem nicht weg: jedes längere Textfeld legt deinen Text
                laufend in <strong>deinem Browser</strong> ab, als <strong>Entwurf</strong>.</p>
                <p>Öffnest du dasselbe Feld wieder - nach dem Neuladen, beim nächsten <em>Neues Dok</em>, am
                nächsten Tag -, steht darunter <em>Nicht gespeicherter Entwurf gefunden</em>. Mit
                <em>Wiederherstellen</em> steht der Text wieder im Feld, mit <em>Verwerfen</em> ist er weg.
                Tippst du einfach weiter, verschwindet der Hinweis: dann gilt, was du jetzt schreibst.</p>
                <p>Das gilt für den Text-Editor der Dokumente und Berichte und für die gewöhnlichen Textfelder:
                Doks, Observationen, Vermerke, Taskforce-Chat, Schnellerfassung und die Beschreibungen in den
                Formularen der Akten. Auch ein Dialog, den du aus Versehen mit Escape oder einem Klick daneben
                schließt, verliert nichts - <em>Abbrechen</em> übrigens auch nicht. Ein Entwurf verschwindet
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
                        "Einfach weitertippen - das Feld hebt deinen Text im Browser auf."),
                    new Step("Restore", "Wiederherstellen",
                        "Beim nächsten Öffnen des Felds den Hinweis darunter anklicken."),
                    new Step("Save", "Speichern räumt auf",
                        "Erst ein erfolgreiches Speichern löscht den Entwurf."),
                ]),
        ]);
}
