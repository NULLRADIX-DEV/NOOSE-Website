using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>The records themselves and everything that hangs off them.</summary>
internal static class RecordsChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-akten", "akten-fuehren", "Akten führen",
        "Personen, Fraktionen, Routen, Einstufung, Freigabestufen, Verknüpfungen und Archiv.", "FolderShared",
        [
            new Article("art-personenakte", "personenakte", "Die Personenakte",
                "Die wichtigste Akte und wie sie aufgebaut ist.",
                """
                <p>Zu jeder Person gibt es <strong>genau eine Akte</strong>. Alles, was wir über sie wissen, läuft dort
                zusammen.</p>
                <p>Die Akte öffnet mit dem „Überblick“: ein Satz, die wichtigsten Angaben und darunter die Themen „Zuletzt
                passiert“, „Zu tun“, „Umfeld“, „Unterlagen“ und „Steckbrief“.</p>
                <p>Links stehen alle Seiten der Akte, manche mit mehreren Abschnitten untereinander. „In dieser Akte suchen“ findet ein Wort in allen auf einmal. Du siehst nur
                Abschnitte, für die deine Rechte reichen.</p>
                <p>„Eintrag schreiben“ hält eine Notiz fest, „Bearbeiten“ steht daneben. Die Lage änderst du mit einem Klick
                darauf. Alles Weitere liegt unter „Mehr“, zum Beispiel „Drucken“, „Akte folgen“ oder „Freigabestufe ändern“.</p>
                """,
                DiagramKey: "personenakte",
                NavKey: "personen",
                Steps:
                [
                    new Step("Search", "Zuerst suchen", "Gib den Namen in die Suche ein. Vielleicht gibt es die Akte schon."),
                    new Step("PersonAdd", "Akte anlegen", "Unter „Akten“, „Personen-Akten“ auf „Neue Person“ klicken. Der Name reicht."),
                    new Step("ContactPage", "Steckbrief füllen", "Decknamen, Telefon, Fahrzeuge, Waffen, Orte und Aussehen eintragen."),
                    new Step("Link", "Verknüpfen", "Fraktion, Vorgang und andere Personen verbinden."),
                    new Step("Shield", "Einstufen", "Erst wenn es einen Anlass gibt."),
                ]),

            new Article("art-steckbrief", "steckbrief", "Steckbrief und Aussehen",
                "Die Merkmale, nach denen andere suchen.",
                """
                <p>Im „Steckbrief“ stehen Decknamen, Telefonnummern, Fahrzeuge mit Kennzeichen und Waffen. Bekannte Orte stehen unter
                „Orte“. Nach genau diesen Dingen wird gesucht, wenn jemand nur ein Kennzeichen oder einen Spitznamen
                hat.</p>
                <p>Mit „Aussehen ändern“ wählst du Frisur, Bart, Brille und Merkmale. Die Seite zeichnet daraus ein Gesicht. Wähle nur,
                was jemand wirklich gesehen hat.</p>
                <p>Eine neue Angabe legst du mit „Angabe hinzufügen“ an, einen Ort mit „Ort hinzufügen“. Trag ein, was du belegen
                kannst. Eine Vermutung gehört in eine Notiz.</p>
                <p><strong>Direkt ändern:</strong> Darfst du die Akte bearbeiten, klickst du die Angabe an. Hat jemand sie inzwischen geändert, sagt es dir die Seite, und du speicherst noch einmal. Das geht auch
                in den „Stammdaten“ anderer Akten. Sonst nimmst du „Bearbeiten“.</p>
                """),

            new Article("art-fotos", "fotos", "Fotos hochladen und markieren",
                "Bilder in die Akte bringen und zeigen, worauf es ankommt.",
                """
                <p>Im „Steckbrief“ lädst du Bilder mit „Fotos hochladen“ hoch. Schneller geht ein Screenshot: „Bild einfügen“
                oder <strong>Strg+V</strong>, solange du nicht in einem Textfeld stehst.</p>
                <p>Im „Mehr“ eines Fotos steht „Ausschnitt festlegen“. Damit bestimmst du, was das kleine Bild zeigt.</p>
                <p>Fotos einer Personenakte kannst du <strong>markieren</strong>. Das Foto selbst bleibt unverändert, und
                „Markierungen ausblenden“ zeigt es wieder ohne.</p>
                <p>Bei den Quellen gehst du genauso vor, dort heißt der Knopf „Bilder hochladen“.</p>
                """,
                Steps:
                [
                    new Step("ZoomIn", "Groß öffnen", "„Bild ganz ansehen“ wählen und dann „Markieren“."),
                    new Step("Draw", "Form ziehen", "„Kreis“, „Pfeil“ oder „Rechteck“ wählen und auf dem Bild ziehen."),
                    new Step("Edit", "Text dazu", "Freiwillig ein paar Worte schreiben und auf „Speichern“ klicken."),
                ]),

            new Article("art-dubletten", "akten-zusammenfuehren", "Doppelte Akten",
                "Wie die Seite vor Dubletten warnt und wie zwei Akten eine werden.",
                """
                <p>Beim Anlegen vergleicht die Seite Namen, Decknamen und Telefonnummern mit dem Bestand, auch mit dem Archiv. Klingt
                etwas gleich, fragt sie nach. Ein Klick auf einen Treffer öffnet ihn in einem neuen Tab. Ist es eine andere Person,
                wähle „Trotzdem anlegen“.</p>
                <p>Mögliche Dubletten stehen auch unter „Ermittlungshinweise“.</p>
                <p>Zusammenführen darf nur die <strong>Führung</strong>. Alles aus der ersten Akte zieht in die zweite um, der alte
                Name wird dort zum Decknamen, und die leere Akte liegt danach im Papierkorb. Einstufung und Lebensstatus der
                bleibenden Akte gelten weiter, bei der Freigabestufe gilt die strengere. Trennen lässt sich das nicht mehr.</p>
                """,
                Steps:
                [
                    new Step("MergeType", "Seite öffnen", "Bei den Personen-Akten links „Zusammenführen“ wählen."),
                    new Step("Person", "Beide wählen", "Erst „Diese Akte wird aufgelöst“, dann „Diese Akte bleibt“. „Seiten tauschen“ dreht die Wahl um."),
                    new Step("TaskAlt", "Bestätigen", "Prüfen und auf „Zusammenführen“ klicken."),
                ]),

            new Article("art-aktenzeichen", "aktenzeichen", "Aktenzeichen",
                "Woher die Nummer kommt und wozu sie gut ist.",
                """
                <p>Jede Akte bekommt beim Anlegen von selbst eine feste Nummer, zum Beispiel FIB-P-2026-0001. Darin stehen die
                Behörde, die Art der Akte, das Jahr und eine laufende Nummer.</p>
                <p>Sie ändert sich nie. Nimm sie, wenn du im Funk, in einem Bericht oder gegenüber einer anderen Behörde eine
                bestimmte Akte meinst. Du findest sie unter „Mehr“ in der Akte, und die Suche findet sie auch.</p>
                """),

            new Article("art-einstufung", "einstufung", "Einstufungen",
                "Prüffall, Verdachtsfall, gesichert staatsgefährdend.",
                """
                <p>Die Einstufung sagt, wie ernst wir eine Akte nehmen:</p>
                <ul>
                <li><strong>Prüffall</strong>: Es gibt Anhaltspunkte. Wir schauen hin.</li>
                <li><strong>Verdachtsfall</strong>: Der Verdacht ist belegt genug, um zu ermitteln.</li>
                <li><strong>Gesichert staatsgefährdend</strong>: Die Bewertung ist abgeschlossen.</li>
                </ul>
                <p>Bei Personen setzt du sie unter „Gefahr“, sonst unter „Stammdaten“, immer mit einer Begründung. Jede Änderung bleibt dort im Verlauf stehen.</p>
                <p>Die höchste Stufe vergibt erst ein <strong>Senior Special Agent</strong>. Darunter wählst du sie aus und klickst
                auf „Hochstufung beantragen“. Was daraus wurde, steht in deinem Profil unter „Hochstufungen“.</p>
                <p>Die Einstufung hebt den Bedrohungs-Score auf einen Mindestwert. Stuf deshalb nichts leichtfertig ein.</p>
                """,
                DiagramKey: "einstufung"),

            new Article("art-verschlusssachen", "verschlusssachen", "Freigabestufen",
                "Wer eine Akte lesen darf, von Offen bis SAP.",
                """
                <p>Jede Akte und jedes Dokument hat eine Freigabestufe. Eine neue Akte steht auf <strong>FAP</strong>: Alle Agenten
                lesen sie, Partnerbehörden und Öffentlichkeit nicht. Die übrigen Stufen zeigt das Bild.</p>
                <p>Notizen, Doks, Fotos und Quellen folgen ihrer Akte. Was du nicht lesen darfst, fehlt in Listen, Suche, Statistik
                und bei FIBI.</p>
                <p><strong>Ändern</strong> kannst du die Stufe unter „Mehr“ mit „Freigabestufe ändern“ oder beim Bearbeiten.
                Angeboten wird nur, was du setzen darfst.</p>
                <p><strong>SAP</strong> heißt: Nur die Agenten auf der Liste der Akte lesen mit, dazu das Board. Die Liste steht oben
                auf der Akte und lässt sich mit „Liste ändern“ anpassen. Nimmst du dich selbst herunter, verlierst du den
                Zugriff.</p>
                <p><strong>Nach außen</strong> geht nur eine Akte auf „Offen“. Gibst du eine FAP-Akte für Partner frei oder schreibst
                sie öffentlich aus, fragt die Seite und stuft sie auf „Offen“. Dabei bleibt es, bis jemand sie wieder umstuft.</p>
                <p>Taskforces, Funkkanäle und Einsatzalarme haben keine Stufe, sondern den Schalter „Verschlusssache“ oder „Nur für die
                Führung“.</p>
                <p>Stufe nur strenger ein, wenn du den Grund nennen kannst. Was niemand findet, hilft niemandem.</p>
                """,
                """
                <p>Alle Stufen außer Offen gelten als „Top Secret“. Wer daraus etwas weitergibt, riskiert eine Disziplinarmaßnahme
                nach § 24 Landesbeamtengesetz und Strafe nach § 86 StGB. Den Wortlaut regelt die „Dienstverordnung“.</p>
                """,
                DiagramKey: "vs-stufen"),

            new Article("art-begruendungspflicht", "begruendungspflicht", "Wann du einen Grund brauchst",
                "Vier Änderungen gehen nur mit einer Begründung.",
                """
                <p>Bei diesen Änderungen fragt die Seite nach einem Grund:</p>
                <ul>
                <li>eine Einstufung herabsetzen,</li>
                <li>eine Freigabestufe so ändern, dass jemand Neues mitlesen darf, oder die „Verschlusssache“ einer Taskforce
                aufheben,</li>
                <li>eine Akte löschen,</li>
                <li>eine Fahndung aufheben oder zurückziehen.</li>
                </ul>
                <p>Der Grund steht danach im Zeitstrahl der Akte. Partnerbehörden sehen ihn nicht.</p>
                <p>Schreib ihn so, dass ihn jemand versteht, der die Akte nicht kennt. „Erledigt“ hilft niemandem.</p>
                """),

            new Article("art-fraktionen", "fraktionen", "Fraktionen",
                "Mitglieder, Ränge, Bestände und Beziehungen einer organisierten Gruppe.",
                """
                <p>Eine Fraktion ist eine organisierte Gruppe mit Rängen und Führung. Du findest sie unter „Akten“,
                „Organisationen“. Neben den üblichen Abschnitten hat ihre Akte „Mitglieder“, „Bestände“, „Beziehungen“ und
                „Einsätze“.</p>
                <p><strong>Mitglieder</strong> sind mit ihrer Personenakte verknüpft. Du siehst sie also von beiden Seiten. Mit „Per
                Liste hinzufügen“ trägst du viele Namen auf einmal ein, einen je Zeile. Wechselt jemand die Fraktion, hake „Aus
                bisheriger Fraktion entfernen“ an.</p>
                <p>Ist eine Mitgliedschaft nicht belegt, trag sie als „Verdacht“ ein. Später änderst du sie am Eintrag unter „Mehr“
                auf „Bestätigtes Mitglied“.</p>
                <p>Unter <strong>Bestände</strong> stehen Waffen, Inventar und Routen. Waffen und Dinge siehst du als Modell, das du
                mit der Maus drehst. „Neue Route“ legt eine Route an, die Fraktion ist dann schon eingetragen.</p>
                <p>Das Kennzeichen „Badfrak“ in den „Stammdaten“ entscheidet mit, was Partnerbehörden sehen.</p>
                """,
                NavKey: "fraktionen"),

            new Article("art-personengruppen", "personengruppen", "Personengruppen",
                "Für Leute, die zusammengehören, aber keine Fraktion sind.",
                """
                <p>Eine Personengruppe ist ein loser Zusammenschluss: eine Clique, eine Zelle, ein paar Leute, die zusammen auftreten.
                Sie hat Mitglieder und Beziehungen, aber keine Ränge und keine Bestände.</p>
                <p>Nimm sie im Zweifel. Stellt sich später eine feste Struktur heraus, legst du immer noch eine Fraktion an.</p>
                """,
                NavKey: "personengruppen"),

            new Article("art-parteien", "parteien", "Parteien",
                "Politische Organisationen, getrennt von den Fraktionen.",
                """
                <p>Parteien stehen unter „Akten“, „Organisationen“, links neben Fraktionen und Personengruppen. Ihre Akte funktioniert
                wie die einer Personengruppe: Mitglieder mit einer Rolle, dazu Einstufung, Beziehungen und Notizen.</p>
                """,
                NavKey: "parteien"),

            new Article("art-drogenrouten", "drogenrouten", "Routen",
                "Der Weg der Ware: Stationen, Beweisbilder und Beteiligte.",
                """
                <p>Eine Route hält fest, wie Drogen, Schwarzgeld, Waffen oder andere Ware laufen.</p>
                <ul>
                <li><strong>Beweisbilder</strong>: die Stationen der Reihe nach, zum Beispiel Sammeln, Verarbeiten, Verkauf. Jede hat
                einen Ort und eigene Bilder.</li>
                <li><strong>Beteiligte Personen</strong>: wer dazugehört, mit einer Rolle wie Fahrer oder Verkäufer.</li>
                <li><strong>Aktivität</strong>: Mit „Sichtung eintragen“ hältst du fest, wie viele Leute gerade dort sind. Auch eine 0
                zählt. Daraus entstehen Durchschnitt und Stoßzeiten.</li>
                </ul>
                <p>Eine Route gehört höchstens einer Fraktion. Weißt du nicht, welcher, lass das Feld leer. Jede Route gibt es nur
                einmal, die Seite lehnt denselben Namen ein zweites Mal ab.</p>
                <p>In der Liste ordnest du „Nach Kategorie“ oder „Nach Ware“. Die Kategorien pflegt die Führung in den
                „Einstellungen“ unter „Routen-Kategorien“.</p>
                """,
                NavKey: "drogenrouten",
                Steps:
                [
                    new Step("Add", "Route anlegen", "Unter „Akten“, „Routen“ auf „Neue Route“ klicken. Bezeichnung, Kategorie und Ware eintragen."),
                    new Step("Place", "Stationen", "Im Abschnitt „Beweisbilder“ mit „Station hinzufügen“ den Weg Schritt für Schritt aufbauen."),
                    new Step("Image", "Bilder", "An jeder Station das „Beweisbild zur Station“ hochladen."),
                    new Step("Group", "Beteiligte", "Mit „Person hinzufügen“ eintragen, wer mitmacht."),
                ]),

            new Article("art-verknuepfungen", "verknuepfungen", "Akten verknüpfen",
                "Einmal angelegt, auf beiden Seiten sichtbar.",
                """
                <p>Bei Personen unter „Umfeld“, sonst unter „Verknüpfungen“ verbindest du eine Akte mit jeder anderen. Die Verbindung steht sofort auf beiden
                Akten.</p>
                <p>Zwischen zwei Personen gibt es zusätzlich „Beziehung hinzufügen“, etwa für Verwandte oder Feinde. Organisationen
                halten Bündnisse und Konflikte unter „Beziehungen“ fest, Vorgänge ihre Akten unter „Inhalt“.</p>
                <p>Manche Verbindungen entstehen von selbst, zum Beispiel durch dieselbe Fraktion. Das steht dann dabei.</p>
                """,
                DiagramKey: "verknuepfung",
                Steps:
                [
                    new Step("Link", "Verknüpfen", "Im Abschnitt auf „Verknüpfen“ klicken und wählen, womit."),
                    new Step("Search", "Akte suchen", "Name, Aktenzeichen oder Stichwort eintippen und die Akte wählen."),
                    new Step("Edit", "Bezeichnung", "Kurz schreiben, warum, etwa „gehört zu“. In drei Wochen weiß es sonst niemand mehr."),
                ]),

            new Article("art-quellen", "quellen", "Quellen anhängen",
                "Der Beleg zur Behauptung.",
                """
                <p>Unter „Quellen“, bei Personen unter „Unterlagen“, hängst du Belege an: eine Datei, einen Web-Link, ein Dokument aus der Bibliothek, einen Verweis auf
                eine andere Akte oder ein Zitat als Freitext. „Quelle hinzufügen“ nimmt alles, „Bilder hochladen“ geht bei Bildern
                schneller.</p>
                <p>Was in der Akte steht, soll belegbar sein. Eine Beobachtung ohne Quelle hält vor Gericht nicht.</p>
                <p>Wer die Akte lesen darf, sieht auch ihre Quellen. Verweist eine auf eine Akte, die du nicht lesen darfst, bleibt
                deren Name verdeckt.</p>
                """),

            new Article("art-kommentare", "kommentare", "Notizen und Erwähnungen",
                "Einschätzungen festhalten und jemanden dazuholen.",
                """
                <p>Notizen sind der Ort für Vermutungen, offene Fragen und Absprachen. Das Feld steht oben auf der Seite. Ändern
                kannst du nur deine eigenen.</p>
                <ul>
                <li><strong>@</strong> und ein Name holt einen Kollegen dazu. Er bekommt eine Meldung mit Link.</li>
                <li><strong>@</strong> und eine Akte setzt einen Link mitten in den Text.</li>
                <li><strong>Strg+V</strong> fügt ein Bild ein. Es liegt dann an der Akte.</li>
                </ul>
                <p>Ohne die Akte zu öffnen, geht es unten mit „Schnellerfassung“, „Notiz“.</p>
                """),

            new Article("art-stichworte", "stichworte-und-zusatzfelder", "Tags und Zusatzfelder",
                "Zwei Wege, eine Akte genauer zu beschreiben.",
                """
                <p><strong>Tags</strong> sind Stichworte, mit denen du quer durch alle Akten filterst, etwa nach einem Einsatz oder
                Stadtteil. Du setzt sie unter „Mehr“ mit „Tags ändern“. Nimm ein vorhandenes, bevor du ein neues anlegst: Zwei
                Wörter für dieselbe Sache trennen, was zusammengehört.</p>
                <p><strong>Zusatzfelder</strong> sind eigene Felder, die an jeder Akte einer Art stehen. Welche es gibt, legt die
                Führung in den „Einstellungen“ fest. Du füllst sie bei Personen im „Steckbrief“ und sonst unter „Stammdaten“ aus.</p>
                """),

            new Article("art-aktenfuehrer", "aktenfuehrer", "Wer eine Akte führt",
                "Aktenführung übernehmen, abgeben und die Übersicht behalten.",
                """
                <p>Jede Personenakte kann jemanden für die <strong>Aktenführung</strong> haben und eine Vertretung. Er hält sie
                aktuell. Wer das ist, steht im „Überblick“.</p>
                <p>Hat eine Akte niemanden, übernimmst du sie unter „Mehr“ mit „Aktenführung übernehmen“. Mit „Aktenführung abgeben“
                trittst du zurück, die Vertretung rückt dann nach. „Aktenführung ändern“ können die Führung und wer die Akte
                führt.</p>
                <p>Bei Fraktionen, Personengruppen, Parteien und Operationen gibt es dafür die <strong>Ermittlungsleitung</strong>, bei
                Vorgängen die <strong>Vorgangsleitung</strong>. Beide setzt du im Abschnitt „Agenten“.</p>
                <p>Bei den Personen-Akten zeigen links „Nur meine Akten“ und „Ohne Aktenführung“, worum sich jemand kümmern sollte. Was
                bei dir veraltet, steht in „Meine Schicht“ unter „Akten“.</p>
                """),

            new Article("art-aktualitaet", "aktualitaet", "Wie aktuell ist eine Akte?",
                "Aktuell, wird älter, veraltet.",
                """
                <p>Unter „Stand“ steht, wann jemand zuletzt an der Akte gearbeitet hat: „Aktuell“, „Wird älter“ oder „Veraltet“. Das
                sagt nichts darüber, wie gut sie ist.</p>
                <p>Bei Fraktionen zählen Mitglieder, Bestände, Aktivitäten und Doks einzeln. Der älteste Teil bestimmt den Stand. Du
                siehst alle vier in den „Stammdaten“ unter „Stand der Akte“. Eine Korrektur am Namen macht die Akte nicht wieder
                aktuell.</p>
                <p>In den Listen zeigt „Veraltete Akten“, wo etwas zu tun ist.</p>
                """),

            new Article("art-neu-seit-besuch", "neu-seit-besuch", "Was ist neu an dieser Akte?",
                "Was andere eingetragen haben, seit du zuletzt da warst.",
                """
                <p>Öffnest du eine Akte wieder, steht im „Überblick“ unter „Zu tun“, wie viel seit deinem letzten Besuch
                dazugekommen ist. Deine eigenen Einträge zählen nicht mit.</p>
                <p>Ein Klick darauf öffnet den „Zeitstrahl“. Neue Einträge tragen dort ein „Neu“, und der Filter ganz vorn zeigt nur
                sie.</p>
                <p>Es zählt, wann etwas eingetragen wurde, nicht wann es passiert ist. Kommst du innerhalb einer halben Stunde zurück,
                ist das noch derselbe Besuch.</p>
                """),

            new Article("art-akte-teilen", "akte-in-discord-teilen", "Eine Akte in Discord teilen",
                "Kollegen gezielt auf eine Akte hinweisen.",
                """
                <p>In den Kanal gehen nur Art, Name, Aktenzeichen, dein Hinweis und ein Link, der sich erst nach der Anmeldung öffnet.
                Niemand wird angepingt, und dein Name steht nicht dabei.</p>
                <p>Teilen lassen sich nur Akten auf „Offen“ und FAP. Bei allen anderen steht dort „Teilen gesperrt (eingestufte
                Akte)“. Höchstens fünfmal in zehn Minuten, und jedes Teilen steht im Zugriffsprotokoll.</p>
                <p>Fehlt der Eintrag, hat die Führung noch keinen Kanal dafür eingerichtet.</p>
                """,
                Steps:
                [
                    new Step("Send", "Teilen wählen", "Auf der Akte unter „Mehr“ auf „In Discord teilen“ klicken."),
                    new Step("Forum", "Kanal wählen", "Zur Wahl stehen die Kanäle, die die Führung eingerichtet hat."),
                    new Step("EditNote", "Hinweis schreiben", "Ein Satz, worauf die Kollegen achten sollen. Er ist freiwillig."),
                ]),

            new Article("art-akten-export", "akten-exportieren", "Listen und Akten herunterladen",
                "Eine Liste als Tabelle, eine Akte als Dossier.",
                """
                <p><strong>Eine Liste</strong> lädst du mit „CSV herunterladen“ herunter, meist unter „Mehr“ neben dem Suchfeld. Die
                Datei öffnet sich in Excel oder Google Tabellen und enthält genau, was du gerade siehst.</p>
                <p><strong>Eine Akte</strong> laden Führung und Aufsicht unter „Mehr“ mit „Dossier herunterladen“ als Textdatei
                herunter.</p>
                <p>Jeder Download steht im Zugriffsprotokoll. Eine Datei holt niemand zurück, lade also nur, was du wirklich außerhalb
                brauchst. Für alles andere gibt es „Drucken“ und den Link auf die Akte.</p>
                """),

            new Article("art-archiv", "akten-archivieren", "Akten archivieren",
                "Erledigtes aus dem Weg räumen, ohne es zu löschen.",
                """
                <p>Eine Akte, die gerade niemand braucht, archivierst du unter „Mehr“ mit „Archivieren“. Sie verschwindet aus Listen,
                Auswahlfeldern und der normalen Suche. Lesen kannst du sie weiter, und ihre Verknüpfungen bleiben.</p>
                <p>Du findest sie wieder über „Das Archiv“ links in der Liste oder in der Suche mit „Archiv“. Mit „Zurückholen“ oben auf
                der Akte ist sie wieder da. Das darf jeder, der schreiben darf.</p>
                """),

            new Article("art-papierkorb", "papierkorb", "Der Papierkorb",
                "Gelöschtes ist nicht weg.",
                """
                <p>Löschen darf nur die Führung, unter „Mehr“ mit „Löschen“ und mit einem Grund. Die Akte wandert in den Papierkorb und
                verschwindet überall sonst.</p>
                <p>Unter „Leitung“, „Papierkorb“ liegt alles Gelöschte mit Tag und Namen. Links wählst du die Art. „Zurückholen“ stellt
                einen Eintrag so wieder her, wie er war. Die Aufsicht liest nur mit.</p>
                <p>Willst du eine Akte nur nicht mehr sehen, archivier sie.</p>
                """,
                NavKey: "papierkorb"),
        ]);
}
