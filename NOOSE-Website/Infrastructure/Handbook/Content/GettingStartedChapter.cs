using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Arriving, finding your way around, who may do what.</summary>
internal static class GettingStartedChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-erste-schritte", "erste-schritte", "Erste Schritte",
        "Anmelden, zurechtfinden, suchen und verstehen, wer was darf.", "Start",
        [
            new Article("art-anmelden", "anmelden", "Anmelden und freigeschaltet werden",
                "Wie du hereinkommst und warum es beim ersten Mal nicht sofort weitergeht.",
                """
                <p>Du meldest dich mit deinem <strong>Discord-Konto</strong> an. Ein eigenes Passwort gibt es nicht.</p>
                <p>Beim ersten Mal steht danach „Konto wartet auf Freigabe“. Das ist kein Fehler: Jemand aus der Führung
                schaltet dich frei und setzt dabei deinen Dienstgrad.</p>
                <p>Ändert sich später dein Dienstgrad oder ein Recht, wirst du einmal abgemeldet. Melde dich neu an, dann gilt
                der neue Stand.</p>
                """,
                Steps:
                [
                    new Step("Login", "Anmelden", "Klick auf „Mit Discord anmelden“ und bestätige in Discord."),
                    new Step("HourglassTop", "Freigabe abwarten", "Sag der Führung Bescheid, dass du wartest."),
                    new Step("Badge", "Noch einmal anmelden", "Nach der Freigabe hast du einen Dienstgrad und siehst die Akten."),
                ]),

            new Article("art-oberflaeche", "oberflaeche", "Aufbau der Oberfläche",
                "Kopfzeile oben, Liste links, Inhalt in der Mitte, Werkzeuge unten.",
                """
                <p><strong>Oben</strong> steht die Kopfzeile. In der ersten Zeile liegen „Dashboard“, „Meine Schicht“ und die
                Bereiche „Akten“, „Ermittlung &amp; Einsatz“, „Analyse“, „Dienststelle“ und, mit den nötigen Rechten, „Leitung“.
                Ein Klick auf einen Bereich zeigt in der zweiten Zeile seine Seiten. Die Zahl an einem Eintrag sagt, wie viel
                dort offen ist.</p>
                <p><strong>Oben rechts</strong> findest du „Nachschlagen“ mit Handbuch, Gesetzbuch, Dienstverordnung,
                Funkplan, Dokumenten und „Rechte des Beschuldigten“ zum Vorlesen, daneben „Suchen“, „Meldungen“ und deinen Namen. Unter deinem Namen
                liegen dein Profil, deine Reminder und Tickets, „Navigation anpassen“ und „Abmelden“.</p>
                <p><strong>Links</strong> steht die Liste der Seite: ihre Abschnitte, bei Listen auch „Zeigen“ und „Ordnen“. Einige
                Einträge oben fassen mehrere Seiten zusammen, etwa „Organisationen“ oder „Termine &amp; Aushänge“. Zwischen ihnen
                wechselst du links.</p>
                <p><strong>In der Mitte</strong> steht der Inhalt, rechts daneben oft ein gezeichnetes Bild. Was nicht als Knopf
                dasteht, findest du unter „Mehr“.</p>
                <p><strong>Unten</strong> liegen die Werkzeuge: „Schnellerfassung“, „Schusswaffengebrauch melden“, „FIBI fragen“,
                „Favoriten“, „Hilfe“ und die Uhr. Unter „Hilfe“ stehen „Tastenkürzel“, „Neuerungen“, „Feedback“ und das
                Rechtliche. Das Zeichen NR unten links öffnet nullradix.de.</p>
                <p><strong>Auf dem Handy</strong> öffnet „Menü“ unten alle Seiten und „Bereiche“ oben die Liste der Seite.</p>
                <p>„FIB“ oben links führt zur öffentlichen Seite. Von dort bringt dich „Dashboard“ zurück.</p>
                """,
                DiagramKey: "oberflaeche",
                NavKey: "hub.akten"),

            new Article("art-dashboard", "dashboard", "Das Dashboard",
                "Die Startseite: was jetzt wichtig ist und wie es um den Bestand steht.",
                """
                <p>Das „Dashboard“ begrüßt dich mit „Jetzt wichtig“: fällige Reminder und, wenn du entscheiden darfst, wartende
                Anträge. Darunter steht der Bestand in Zahlen.</p>
                <p>Links wählst du ein Thema:</p>
                <ul>
                <li>„Bestand“: alle Akten, sortiert nach Art, Einstufung oder Alter.</li>
                <li>„Gefährdung“: welche Personen und Fraktionen gefährlicher werden.</li>
                <li>„Puls“: wie viel in den letzten 30 Tagen geändert wurde.</li>
                <li>„Anträge“: was auf eine Entscheidung wartet.</li>
                <li>„Maßnahmen“: wie Vernehmungen und Zugriffe ausgingen.</li>
                <li>„Pflege“: welche Akten lange niemand angefasst hat.</li>
                </ul>
                <p>Bist du neu, steht oben die Zeile „Erste Schritte“ mit sechs Punkten. Sie haken sich selbst ab und verschwinden,
                wenn alle erledigt sind.</p>
                """,
                NavKey: "dashboard"),

            new Article("art-suchen", "suchen", "Suchen und finden",
                "Die Schnellsuche mit Strg+K und die große Suche über alles.",
                """
                <p><strong>Strg+K</strong> öffnet auf jeder Seite die Schnellsuche. Tippe ein paar Buchstaben, wähle mit den
                Pfeiltasten, öffne mit Enter. Sie findet Akten und Seiten. Du legst dort auch Akten an, meldest einen
                Schusswaffengebrauch oder trägst eine Abmeldung ein.</p>
                <p>Die <strong>große Suche</strong> öffnest du oben mit „Suchen“ oder mit der Taste <strong>/</strong>. Links grenzt
                du die Treffer auf eine Art ein und schaltest unter „So suchen“ dazu:</p>
                <ul>
                <li>„Smart-Suche“ findet auch Tippfehler und ähnlich klingende Namen.</li>
                <li>„Deep-Scan“ liest zusätzlich die Nebenfelder.</li>
                <li>„Archiv“ nimmt Abgelegtes dazu.</li>
                </ul>
                <p>Findest du nichts, liegt es oft an den Rechten: Was du nicht lesen darfst, steht nicht in den Treffern.</p>
                <p><strong>Mehrere Akten auf einmal:</strong> Hake die Kreise vor den Treffern an. In der Leiste unten verknüpfst du
                alle mit einer Akte, gibst ihnen ein „Stichwort“ oder setzt sie mit „Beobachten“ auf deine Liste.</p>
                """,
                NavKey: "suche"),

            new Article("art-suche-ueberwachen", "suche-ueberwachen", "Eine Suche speichern und überwachen",
                "Die Seite sagt dir Bescheid, wenn zu deinem Suchwort etwas Neues auftaucht.",
                """
                <p>Eine Suche, die du öfter brauchst, speicherst du. Lässt du sie <strong>überwachen</strong>, sucht die Seite etwa
                stündlich für dich weiter und meldet, was sie noch nie gefunden hatte, etwa ein Kennzeichen, das plötzlich
                auftaucht.</p>
                <p>Der erste Lauf merkt sich nur, was es schon gibt. Höchstens fünf Suchen laufen gleichzeitig. Überwacht werden
                Akten und ihre Inhalte, nicht deine eigenen Einträge.</p>
                """,
                Steps:
                [
                    new Step("Search", "Suchen", "Gib auf der Suchseite dein Suchwort ein."),
                    new Step("Save", "Speichern", "Wähle unter „Mehr“ den Eintrag „Suche speichern“ und gib einen Namen."),
                    new Step("NotificationsActive", "Überwachen",
                        "Öffne unter „Mehr“ den Eintrag „Gespeicherte Suchen“ und wähle dort „Überwachen lassen“."),
                    new Step("Notifications", "Bescheid bekommen", "Neues steht unter „Meldungen“ und trägt in der Suche ein „Neu“."),
                ]),

            new Article("art-profil", "profil", "Dein Profil",
                "Codename, Foto und alles, was du dir selbst einstellst.",
                """
                <p>„Mein Profil“ öffnest du oben rechts unter deinem Namen.</p>
                <ul>
                <li>Dein <strong>Codename</strong> ist der Name, unter dem dich alle im FIB sehen.</li>
                <li>Deinen <strong>Klarnamen</strong> sehen intern alle ab Special Agent. Trainees, die Aufsicht und
                Partnerbehörden sehen ihn nicht.</li>
                <li>Deine <strong>Dienstnummer</strong> ist eine Zahl von 01 bis 99, vor allem für den Funk.</li>
                </ul>
                <p>Mit „Ändern“ änderst du diese drei, mit „Bild hochladen“ oder „Neues Bild“ dein Foto. Bei der Führung gilt das
                sofort, bei allen anderen nach ihrer Freigabe.</p>
                <p>Links stehen die weiteren Abschnitte:</p>
                <ul>
                <li>„Leistung und Ehrungen“: deine Punkte, Ehrungen und Abzeichen.</li>
                <li>„Benachrichtigungen“: was dich erreicht und wie.</li>
                <li>„Textbausteine“, „Kalender-Abo“ und „Handy-App“: dazu gibt es eigene Artikel.</li>
                <li>„Mitarbeiterliste“: ob dich die Öffentlichkeit sieht. Anfangs ist das aus. Eingeschaltet lässt sich dein
                Dienstausweis prüfen, und als Führung stehst du auf der Seite „Mitarbeiter“.</li>
                <li>„Meine Nutzung“: ob du anonym in der Nutzungsstatistik zählst.</li>
                </ul>
                <p>Den Dienstausweis druckst du unter „Mehr“ mit „Dienstausweis drucken“.</p>
                """,
                NavKey: "profil"),

            new Article("art-rechte", "wer-darf-was", "Wer darf was",
                "Dienstgrad, Division, Department und Kennzeichen zählen zusammen.",
                """
                <p>Was du siehst und darfst, ergibt sich aus vier Dingen:</p>
                <ul>
                <li><strong>Dienstgrad</strong>, von Trainee bis Director.</li>
                <li><strong>Division</strong>: ID oder HRT. Ab Assistant Director gehörst du zum Board of Directors.</li>
                <li><strong>Department</strong>: DOA, GIU oder CIU. Es öffnet dir die Akten dieses Departments.</li>
                <li><strong>Kennzeichen</strong>: Admin, Administration Division oder Teamleitung.</li>
                </ul>
                <p>Ab <strong>Deputy Section Chief</strong> zählst du zur <strong>Führung</strong>. Sie trifft die meisten
                Entscheidungen. Akten jeder Freigabestufe liest erst das <strong>Board</strong>. Ein <strong>Admin</strong> darf
                alles, gleich welchen Dienstgrad er hat.</p>
                <p>Zwei Sonderfälle: Die <strong>Aufsicht</strong> liest alles und ändert nichts. <strong>Partnerbehörden</strong>
                sehen nur, was für sie freigegeben ist.</p>
                <p>Fehlt ein Knopf, den dieses Handbuch nennt, reichen deine Rechte dafür meist nicht.</p>
                """,
                DiagramKey: "rechte-matrix"),

            new Article("art-dvo-dienstgrade", "dienstgrade", "Dienstgrade",
                "Die zehn Dienstgrade, ihre Namen im HRT und ab wann du was darfst.",
                """
                <p>Es gibt zehn Dienstgrade. Die sechs mittleren heißen im HRT anders:</p>
                <ol>
                <li>Trainee</li>
                <li>Special Agent, im HRT Operator</li>
                <li>Senior Special Agent, im HRT Senior Operator</li>
                <li>Assistant Special Agent in Charge, im HRT Assistant Leading Operator</li>
                <li>Special Agent in Charge, im HRT Leading Operator</li>
                <li>Deputy Section Chief, im HRT Deputy Commanding Operator</li>
                <li>Section Chief, im HRT Commanding Operator</li>
                <li>Assistant Director</li>
                <li>Deputy Director</li>
                <li>Director</li>
                </ol>
                <p>Die Namen aus dem HRT stehen nur im Haus. Urkunden, Briefe und öffentliche Seiten nennen den ersten Namen.</p>
                <p>Ab diesen Stufen darfst du mehr:</p>
                <ul>
                <li><strong>Special Agent</strong>: Du gehörst zu einem Department, kannst ins HRT und siehst Klarnamen.</li>
                <li><strong>Senior Special Agent</strong>: Du vergibst die höchste Einstufung, veröffentlichst selbst, zahlst aus
                der Kasse aus und nimmst Asservate heraus.</li>
                <li><strong>Assistant Special Agent in Charge</strong>: Du leitest ein Department und hakst Ausbildungsmodule ab.</li>
                <li><strong>Deputy Section Chief</strong>: Hier beginnt die Führung.</li>
                <li><strong>Assistant Director</strong>: Du gehörst zum Board und liest jede Akte.</li>
                </ul>
                <p>Was ein Dienstgrad im Dienst bedeutet, regelt die „Dienstverordnung“.</p>
                """),

            new Article("art-dvo-abteilungen", "abteilungen", "Divisions, Departments und Board",
                "Wozu ID, HRT, DOA, GIU und CIU da sind und wer dich zuordnet.",
                """
                <p>Jeder Agent gehört zu genau einer <strong>Division</strong>: der Investigation Division (ID) oder dem Hostage
                Rescue Team (HRT). Ins HRT kommst du ab Special Agent. In Listen und Formularen heißt die Division „Abteilung“.</p>
                <p>Quer dazu gibt es drei <strong>Departments</strong>: DOA (Drug Observation Administration), GIU (Gang
                Investigation Unit) und CIU (Criminal Investigation Unit). Von Special Agent bis Special Agent in Charge hast du
                genau eines, in der ID wie im HRT. Trainees und die Führung haben keines.</p>
                <p>Das <strong>Board of Directors</strong> sind alle ab Assistant Director. Die <strong>Administration
                Division</strong> ist kein Teil dieser Ordnung, sondern ein Kennzeichen. Es steht jedem Dienstgrad offen, auch dem
                Trainee.</p>
                <p>Board und Admins ändern die Division, die Administration Division und das Board das Department. Die Plätze sind
                begrenzt: Board 4, ID 27, HRT 9. Ist eine Einheit voll, fragt die Seite nach, bevor jemand dazukommt.</p>
                <p>CID und CTD in älteren Texten gibt es nicht mehr, beide sind in der ID aufgegangen.</p>
                """),

            new Article("art-menue-anpassen", "menue-anpassen", "Navigation und Bewegung anpassen",
                "Favoriten, eigene Reihenfolge, Startseite und wie viel sich bewegt.",
                """
                <p>Klick oben rechts auf deinen Namen und wähle „Navigation anpassen“. Jede Änderung gilt sofort und nur für dich.</p>
                <ul>
                <li>„Menü“: Einträge ordnen, anheften oder ausschalten. Ausgeschaltetes findet Strg+K weiter.</li>
                <li>„Favoriten“ und „Ansichten“: die Reihenfolge ändern oder etwas entfernen.</li>
                <li>„Startseite“: welche Seite sich nach dem Anmelden öffnet.</li>
                <li>„Lesen“: „Fachwörter erklären“ zeigt zu Wörtern aus dem Glossar eine kurze Erklärung. Unter „Bewegung“ wählst
                du „Krass“, „Mittel“ oder „Aus“.</li>
                </ul>
                <p>Eine Seite oder Akte merkst du dir am schnellsten unten unter „Favoriten“ mit „Diese Seite anheften“.</p>
                """),

            new Article("art-handy-app", "handy-app", "Die FIB-App aufs Handy holen",
                "Ein eigenes Symbol, Vollbild und Meldungen auf dem Sperrbildschirm.",
                """
                <p>Die App ist dieselbe Seite wie im Browser, nur mit eigenem Symbol und ohne Adressleiste. Einen App-Store
                brauchst du nicht.</p>
                <ul>
                <li><strong>Android:</strong> Öffne die Seite in Chrome, geh im Profil auf „Handy-App“ und klick auf „App
                installieren“. Fehlt der Knopf, steht derselbe Eintrag im Menü von Chrome.</li>
                <li><strong>iPhone:</strong> Öffne die Seite in Safari, tippe auf Teilen und dann auf Zum Home-Bildschirm.</li>
                </ul>
                <p><strong>Meldungen aufs Handy:</strong> Klick unter „Handy-App“ auf „Auf diesem Gerät einschalten“. Beim iPhone
                geht das nur in der installierten App. Es kommt dasselbe, was dich auch in Discord anpingt, nur mit Art und kurzem
                Titel. Darunter stehen deine Geräte, mit „Testen“ und „Entfernen“.</p>
                <p>Meldest du dich ab, ist auch das Gerät abgeschaltet.</p>
                """),

            new Article("art-hilfe-finden", "hilfe-finden", "Wo du Hilfe findest",
                "Handbuch, Glossar, Neuerungen und Feedback.",
                """
                <p>Das <strong>Handbuch</strong> liegt oben unter „Nachschlagen“. Sein Suchfeld findet Artikel und Begriffe
                zugleich. „Hilfe zu dieser Seite“ öffnet den Artikel zu der Seite, auf der du gerade bist.</p>
                <p>Das <strong>Glossar</strong> steht links im Handbuch und erklärt jedes Fachwort in einem Satz.</p>
                <p>Unter „Hilfe“ unten findest du außerdem „Neuerungen“, „Tastenkürzel“ und „Feedback“. Dort meldest du, was fehlt
                oder nicht geht.</p>
                """,
                NavKey: "handbuch"),
        ]);
}
