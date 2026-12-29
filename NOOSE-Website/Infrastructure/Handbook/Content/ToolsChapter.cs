using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Chapter seven: the tools on top of the records.</summary>
internal static class ToolsChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-werkzeuge", "werkzeuge", "Werkzeuge",
        "FIBI, Statistik, Nachweis, Gegenaufklärung, Gesetzbuch, Druck und Einstellungen.", "Handyman",
        [
            new Article("art-noosei", "noosei", "FIBI",
                "Die Behörden-KI: was sie kann, was sie nicht darf.",
                """
                <p><strong>FIBI</strong> ist die KI der Behörde. Du kannst sie in normaler Sprache nach der
                Aktenlage fragen, etwa „Was wissen wir über die Vagos?“ oder „Welche Fahndungen laufen seit mehr als
                vier Wochen?“, und sie schlägt selbst in den Akten nach. Du fragst sie unten in der Fußzeile mit
                <em>FIBI fragen</em> oder unter <em>Analyse</em> bei <em>FIBI</em>.</p>
                <p>Zwei Regeln solltest du kennen:</p>
                <ul>
                <li><strong>FIBI sieht genau so viel wie du.</strong> Eine Akte, deren Freigabestufe du nicht
                lesen darfst, schlägt sie für dich nicht nach. Verlierst du den Zugriff später, blendet der Chat auch
                alte Antworten aus, die sich auf die Akte stützen.</li>
                <li><strong>FIBI schreibt nicht selbst.</strong> Sie liest, fasst zusammen und formuliert
                Entwürfe. Bittest du sie um eine Änderung, etwa einen Reminder, einen Tag, eine Aufgabe, eine
                Verknüpfung oder das Beobachten einer Akte, legt sie unter der Antwort eine
                <strong>Vorschlagskarte</strong> an. Erst dein Klick auf <em>Übernehmen</em> schreibt, und zwar mit
                deinen Rechten, die in diesem Moment noch einmal geprüft werden. <em>Verwerfen</em> schließt die
                Karte ohne Änderung. Eine Akte ändert also weiter immer ein Mensch.</li>
                </ul>
                <p>Unter jeder Antwort stehen die <strong>Quellen</strong>: die Akten, in die sie geschaut hat.
                Klick sie an und prüf nach. Eine Antwort ohne Quelle ist eine Formulierung, kein Befund.</p>
                <p>Viele Akten haben außerdem den Abschnitt <em>Kurzbrief</em>. <em>Kurzbrief erstellen</em> schreibt dort eine
                kurze Zusammenfassung der Akte. Das ist praktisch, wenn du eine fremde Akte zum ersten Mal
                öffnest.</p>
                <p>Im <strong>Text-Editor</strong> von Dokumenten, Ankündigungen, Protokollen und Vermerken hat FIBI
                zwei eigene Knöpfe: Rechtschreibung korrigieren und einen Text nach deiner Beschreibung schreiben. Das
                Ergebnis siehst du vorher und übernimmst es selbst. Mehr dazu steht im Artikel <em>Der Text-Editor</em>.</p>
                <p>Partnerbehörden, für die FIBI freigeschaltet ist, bekommen eine eigene
                <strong>Rechtsauskunft</strong>. Sie beantwortet nur Fragen zu den Gesetzbüchern, zitiert die
                Paragrafen und kann keine Akte lesen, auch keine freigegebene.</p>
                """,
                DiagramKey: "noosei-grenzen",
                NavKey: "ki",
                Steps:
                [
                    new Step("Chat", "Frage stellen",
                        "Ganze Sätze. Je konkreter die Frage, desto brauchbarer die Antwort."),
                    new Step("ManageSearch", "Schritte ansehen",
                        "Unter der Antwort klappst du auf, worin FIBI nachgeschlagen hat."),
                    new Step("FactCheck", "Quellen prüfen",
                        "Die Zeilen der gelesenen Akten führen direkt in die Akte. Nimm nichts ungeprüft in einen Bericht."),
                    new Step("TaskAlt", "Vorschlag ausführen",
                        "Prüf die Karte unter der Antwort. Erst Übernehmen schreibt, Verwerfen schließt sie."),
                    new Step("DataUsage", "Aufs Kontingent achten",
                        "Jede Anfrage kostet Kontingent. Es füllt sich wöchentlich wieder auf."),
                ]),

            new Article("art-kontingent", "kontingent", "Das Kontingent",
                "Warum FIBI nicht unbegrenzt antwortet.",
                """
                <p>Jeder Agent hat ein wöchentliches <strong>Kontingent</strong> für FIBI. Jede Anfrage
                verbraucht davon, lange Fragen und Antworten mehr als kurze. Ist es aufgebraucht, wartest du
                bis zur nächsten Woche oder fragst bei dem nach, der die KI betreibt. Nur er kann dir mehr geben.</p>
                <p>Das Kontingent wird in Token gerechnet, nicht in Geld. Deinen Stand siehst du unter <em>FIBI</em>
                bei <em>Mein Kontingent</em>. Was die Behörde tatsächlich
                bezahlt, sieht nur, wer die KI betreibt.</p>
                <p>Zeitweise ist das Kontingent <strong>geschenkt</strong>: Dann antwortet FIBI über ein sehr
                starkes Modell, und keine Frage zieht etwas ab. Der Chat sagt das beim Eingabefeld. Ein Rest Kontingent muss trotzdem da sein. Ist das Geschenk für den Monat
                aufgebraucht, läuft FIBI wieder wie gewohnt und zählt normal.</p>
                <p>Der praktische Rat: Stell eine gute Frage statt fünf ungefährer. Und wenn du nur wissen
                willst, ob es eine Akte gibt, nimm die Suche: Sie ist schneller und kostet nichts.</p>
                <p>Ungewöhnliche Nutzung fällt auf: Die Führung sieht sie unter <em>Einstellungen</em> im Bereich
                <em>FIBI</em> bei <em>Kontingente</em>, und was in einer Woche neu auffällt, meldet sich von selbst
                oben unter <em>Meldungen</em>.</p>
                """),

            new Article("art-statistik", "statistik", "Statistik",
                "Zahlen über den eigenen Bestand.",
                """
                <p>Die <strong>Statistik</strong> wertet den Bestand aus: wie viele Akten welcher Art, wie sich
                Einstufungen verteilen, wie viel in welchem Zeitraum angelegt wurde, welche Fraktionen am
                stärksten belastet sind.</p>
                <p>Alle Auswertungen sind <strong>rechtegefiltert</strong>: Du siehst nur Zahlen über Akten,
                die du auch öffnen dürftest. Zwei Agenten können dieselbe Auswertung mit unterschiedlichen
                Zahlen sehen; das ist kein Fehler.</p>
                <p>Links wählst du das Thema und den Zeitraum. Auf der Seite <em>Überblick</em> druckst du unter
                <em>Mehr</em> die Statistik oder lädst Tabellen als CSV herunter. Kasse, Finanzierungen, Verpflegung, Dienststelle und
                Lageberichte sehen nur die Führung und die Aufsicht.</p>
                """,
                NavKey: "statistik"),

            new Article("art-nutzungsstatistik", "nutzungsstatistik", "Nutzungsstatistik",
                "Welche Funktionen genutzt werden und was dabei nie gespeichert wird.",
                """
                <p>Nur Admins sehen bei der Statistik im Abschnitt <em>Nutzung</em>, welche Funktionen der
                Seite benutzt werden und welche kaum oder nie. Die Führung und die Aufsicht sehen ihn nicht.
                Das ist kein Kontrollinstrument, sondern der
                Hinweis, wo die Seite besser werden muss: Wenn niemand die Tastenkürzel nutzt, sind sie
                vielleicht schlecht zu finden.</p>
                <p><strong>Gezählt wird:</strong> welche Funktion, an welchem Kalendertag, wie oft und von wie
                vielen verschiedenen Agenten. Dazu zählen aufgerufene Seiten, Tastenkürzel, die Schnellsuche
                mit Strg+K, die Suche, FIBI, Druckansichten und Exporte.</p>
                <p><strong>Nie gespeichert wird:</strong> wer etwas benutzt hat, welche Akte offen war, wonach du
                gesucht oder was du FIBI gefragt hast, und die Uhrzeit. Die verschiedenen Agenten werden nur im
                Arbeitsspeicher gezählt, gespeichert wird allein die Zahl. Hat an keinem Tag des Zeitraums
                mindestens drei verschiedene Agenten eine Funktion benutzt, bleiben ihre Zahlen verdeckt, damit
                sich nichts auf eine Person zurückrechnen lässt. Die Zahlen werden ein Jahr
                aufbewahrt und dann gelöscht.</p>
                <p>Mitgezählt werden nur Agenten mit Dienstgrad, die schreiben dürfen. Die Aufsicht, Partner,
                Bürger und die öffentlichen Seiten kommen nicht vor. Wer nicht mitgezählt werden will, schaltet
                in seinem Profil unter <em>Meine Nutzung</em> den Schalter <em>Meine Nutzung anonym mitzählen</em> aus.</p>
                <p><strong>Ladezeiten:</strong> Im Abschnitt <em>Ladezeiten</em> sehen Admins außerdem, wie lange
                Seiten und Abschnitte vom Klick bis zum fertigen Inhalt brauchen, je Version der Seite. So lässt
                sich nachprüfen, ob eine neue Version wirklich schneller ist. Gespeichert werden nur die Seite
                ohne Akte, der Tag und die Version, nie wer geklickt hat und nie die Uhrzeit. Hier zählen alle
                angemeldeten Konten mit, auch Partner und die Aufsicht, weil eine Ladezeit nichts über das
                Verhalten sagt. Wer den Schalter im Profil ausmacht, wird auch hier nicht gemessen.
                Die Zahlen werden ein halbes Jahr aufbewahrt.</p>
                """),

            new Article("art-lageberichte", "lageberichte", "Lageberichte",
                "Der monatliche Bericht, den die Seite selbst schreibt.",
                """
                <p>Einmal im Monat erzeugt die Seite selbst einen <strong>Lagebericht</strong>: die Zahlen der
                Statistik, wie sie an diesem Tag stehen, dazu die Finanzierungen des Monats. Spätere Änderungen an den Akten ändern
                ihn nicht mehr.</p>
                <p>Er ist ein Ausgangspunkt, kein fertiger Bericht. Einen Text für die Öffentlichkeit schreibt die Führung selbst, in den
                <em>Einstellungen</em> unter <em>Lageberichte</em>.</p>
                <p>Die Führung und die Aufsicht finden die Berichte bei der <em>Statistik</em> unter <em>Lageberichte</em>. Mit
                <em>Bericht für diesen Monat erzeugen</em> stößt die Führung einen von Hand an.</p>
                """),

            new Article("art-nachweis", "nachweis", "Nachweis: Chronik und Protokolle",
                "Wer hat wann was getan, und wer hat nachgesehen.",
                """
                <p>Unter <em>Nachweis &amp; Gegenaufklärung</em> liegen links drei verschiedene Blicke auf
                das, was geschieht:</p>
                <ul>
                <li>Die <strong>Chronik</strong> ist der Tagesverlauf der Behörde: was ist heute passiert,
                über alle Akten hinweg.</li>
                <li>Das Änderungsprotokoll unter <strong>Änderungen</strong> zeigt die Änderungen an den Akten, mit altem und
                neuem Wert, Zeitpunkt und Agent.</li>
                <li>Das Zugriffsprotokoll unter <strong>Zugriffe</strong> zeigt, wer welche Akte geöffnet hat.</li>
                </ul>
                <p>Das ist keine Überwachung der Kollegen, sondern die Grundlage dafür, dass man einer Akte
                überhaupt glauben kann. Jede Akte hat außerdem ihren eigenen <strong>Zeitstrahl</strong>, der
                dasselbe für genau diese Akte zeigt.</p>
                <p>Die Chronik liest <strong>jeder interne Agent</strong>, die beiden Protokolle die Führung und die
                Aufsicht. Einträge zu Akten, die du selbst nicht lesen darfst, fehlen dort. Einzelne besonders
                heikle Inhalte wie Ticket-Texte und Hinweise erscheinen dort bewusst nicht im Wortlaut:
                Wer etwas geändert hat, steht drin, was drinstand, nicht.</p>
                """,
                NavKey: "chronik"),

            new Article("art-gegenaufklaerung", "gegenaufklaerung", "Gegenaufklärung",
                "Eigene Regeln dafür, was auffällig ist.",
                """
                <p>Die <strong>Gegenaufklärung</strong> beobachtet das Verhalten innerhalb der Seite: wer
                ungewöhnlich viel liest, wer nachts in Akten schaut, die ihn nichts angehen, wer kurz vor dem
                Ausscheiden auffällig aktiv wird. Unter <em>Nachweis &amp; Gegenaufklärung</em> findest du links
                <em>Lagebild</em>, <em>Agenten-Profil</em>, <em>Auffälligkeiten</em> und <em>Regeln</em>. Diese vier Seiten sieht nur die
                Führung.</p>
                <p>Was „auffällig“ heißt, ist nicht fest eingebaut, sondern ein <strong>Regel-Baukasten</strong>:
                Die Führung baut eigene Regeln aus Bedingungen: was der Agent tut, an welcher Akte, wie oft und
                wann. In einer Auswahl reicht ein Treffer, die Abschnitte gelten zusammen. Mit <em>Probelauf</em> siehst du vorher, wen
                die Regel träfe.</p>
                <p>Eine ausgelöste Regel ist ein <strong>Anlass zum Hinsehen</strong>, kein Vorwurf. Es gibt
                harmlose Gründe für fast jedes Muster.</p>
                <p>Niemand muss nachsehen, ob etwas anschlägt: Die Regeln <strong>melden sich selbst</strong>. Was
                neu auffällt, kommt als Sammelmeldung bei der Führung oben unter <em>Meldungen</em> an. Sie nennt die Regel und
                die Zahl, nie einen Namen. Wen es betrifft, steht unter <em>Auffälligkeiten</em>, wo neue Funde
                die Marke <em>Neu</em> tragen. Gemeldet wird nur, was passiert, seit eine Regel eingeschaltet
                oder ihre Bedingungen zuletzt geändert wurden, und niemand bekommt eine Meldung über sich selbst.
                Nur Funde zu anonymen Hinweisen gehen immer an alle, damit kein Hinweisgeber erkennbar wird.
                Schlägt eine Regel zu oft an, schaltest du beim Bearbeiten <em>Meldet sich in der Glocke</em> aus. Dann
                meldet sie sich bei niemandem mehr, ihre Treffer bleiben aber unter <em>Auffälligkeiten</em> sichtbar.</p>
                """),

            new Article("art-gesetze", "gesetzbuch", "Die Gesetzbücher",
                "Paragrafen nachschlagen und wie sie nach außen kommen.",
                """
                <p>Unter <em>Gesetzbuch</em> (bei <em>Hilfe</em> in der Fußzeile) stehen die
                <strong>Gesetzbücher</strong>, nach denen die Behörde arbeitet, als Regal mit einem Rücken je Buch.
                Ein Klick schlägt das Buch beim Inhaltsverzeichnis auf, die Paragrafen sind nach den Abschnitten des
                Buchs geordnet. Du blätterst mit den Pfeilen, den Pfeiltasten oder mit einem Wisch. <em>Mehr</em>
                neben einem Paragrafen zeigt die verknüpften Akten und die Druckansicht und heftet ihn an.</p>
                <p>Das Suchfeld oben durchsucht alle Bücher auf einmal, das Suchfeld im Buch nur dieses eine.
                Ein Treffer schlägt das Buch gleich beim Paragrafen auf.</p>
                <p>Die Führung legt mit <em>Neues Gesetzbuch</em> und <em>Neuer Paragraf</em> Bücher und Paragrafen an. Der Gesetzestext ist ein formatierter Text:
                Absätze, Aufzählungen und Hervorhebungen bleiben so stehen, wie du sie schreibst. Ein
                gelöschter Paragraf landet im <em>Papierkorb</em> und lässt sich von dort zurückholen.</p>
                <p>Einzelne Auszüge lassen sich <strong>für die Öffentlichkeit freigeben</strong>. Bürger sehen
                dann genau diesen Auszug, nicht das ganze Buch. Das macht die Führung in den <em>Einstellungen</em> unter
                <em>Gesetzesauszüge</em>.</p>
                <p>Begriffe aus dem Gesetzbuch stehen bewusst <em>nicht</em> im Glossar dieses Handbuchs. Eine
                zweite Fassung derselben Texte würde auseinanderlaufen; wenn du einen Rechtsbegriff suchst,
                such ihn dort.</p>
                """,
                NavKey: "gesetze"),

            new Article("art-druck", "druckansichten", "Druckansichten",
                "Eine Akte auf Papier für Gericht, Partner oder Besprechung.",
                """
                <p>Fast jede Akte hat eine <strong>Druckansicht</strong>. Sie zeigt dieselben Inhalte ohne
                Menü, ohne Knöpfe, auf eine Seite gebracht, und wird über die Druckfunktion des Browsers
                ausgegeben, auch als PDF. In einer Akte findest du sie unter <em>Mehr</em> bei <em>Drucken</em>.</p>
                <p>Die Druckansicht ist <strong>ebenfalls rechtegefiltert</strong>: Was du auf dem Bildschirm
                nicht siehst, steht auch nicht auf dem Ausdruck. Ein Ausdruck ist damit nie mehr als das, was
                du ohnehin lesen durftest, aber er verlässt das Haus. Überleg dir, wer ihn danach in der Hand
                hält.</p>
                """),

            new Article("art-einstellungen", "einstellungen", "Einstellungen",
                "Wo die Führung die Seite selbst einrichtet.",
                """
                <p>Unter <em>Einstellungen</em> liegt alles, was an dieser Seite eingestellt werden kann. Am
                schnellsten geht es über die Suche auf der ersten Seite: Schreib ein Stichwort wie „Wartung“, „Logo“ oder
                „Webhook“ und drück Enter, dann öffnet sich der erste Treffer. Sonst wählst du links einen der acht Bereiche:
                Website, Meldungen, Akten, Vorlagen, Dienststelle, FIBI, Öffentliche Seite und Bekanntmachungen. Darunter
                stehen seine Abschnitte, und jeder hat eine eigene Adresse, die du weitergeben kannst. Du siehst nur, was du
                öffnen darfst.</p>
                <p>Solange <em>Noch nicht gespeichert</em> neben dem Knopf steht, gilt die Änderung nicht. Verlässt du die
                Seite trotzdem, fragt sie nach.</p>
                <p>Drei davon greifen weit: der <strong>Wartungsmodus</strong> (alle außer Admins sehen nur
                einen Hinweis), der <strong>Not-Aus</strong> für den öffentlichen Bereich und die
                <strong>Schwellen des Bedrohungs-Scores</strong>, die jede Zahl im ganzen Bestand
                verschieben.</p>
                <p>Im Abschnitt <em>Discord-Rollen</em> legt ein Admin fest, welche Discord-Rollen zu welchem
                Dienstgrad, zu welcher Division, zu welchem Department und zu welchem Kennzeichen gehören. Danach
                landen die Rollen eines
                Agenten von selbst im Discord: bei der Freigabe, bei jeder Beförderung und Versetzung, und nach einer
                Kündigung nimmt der <strong>Bot</strong> sie wieder weg. So heißt das Konto,
                mit dem die Seite im Discord Rollen vergibt. Maßgeblich ist immer die Seite. Der Bot überträgt nur von hier nach Discord, nie zurück,
                und fasst nur Rollen an, die hier zugeordnet sind. Alles andere im Discord bleibt, wie es ist.
                Markier eine Teamleitung schon vor der Freigabe, sonst tauchen ihre Dienstgrad-Rollen kurz im Discord auf.</p>
                <p>Ein Agent bekommt alle Einträge, die auf ihn passen: die Grundrollen, die Rollen seines Dienstgrads
                in allen Einheiten, die seiner Division, die seines Departments und die seines Dienstgrads in genau
                dieser Division. Jedes Department (DOA, GIU, CIU) hat einen eigenen Eintrag, jede Division ebenfalls;
                in der Liste heißt der Block der Divisions <em>Abteilungen</em>. Soll eine Rolle nur ein
                Dienstgrad einer Division tragen, etwa der Leading Operator im HRT, trag sie unter <em>Dienstgrade in HRT</em>
                ein und nicht unter <em>Dienstgrade in allen Einheiten</em>. Sonst bekommt sie jeder mit diesem Dienstgrad,
                auch in der ID.</p>
                <p>Damit das klappt, braucht der Bot auf dem Discord-Server das Recht <strong>Rollen verwalten</strong>,
                und seine eigene Rolle muss in der Rollenliste <strong>über</strong> allen zugeordneten Rollen stehen.
                Sonst lehnt Discord ab, und der Agent steht mit einem Fehler in der Liste. Schalte den Abgleich nie
                gleich ein: Mach erst einen <em>Probelauf</em>. Er zeigt für jeden Agenten, bei dem sich etwas ändern
                würde, welche Rollen dazukämen und welche wegfielen, und schreibt nichts nach Discord. Erst wenn die Liste stimmt, schaltest du
                <em>Rollenabgleich</em> ein. Ab dann läuft alle fünf Minuten ein Abgleich über alle Agenten, und
                <em>Jetzt abgleichen</em> startet ihn von Hand. Die Zuordnung ändert nur ein Admin, die Führung sieht
                Stand und Fehler.</p>
                <p>Im Abschnitt <em>Direktnachrichten</em> stehen drei Schalter, alle anfangs aus.
                <em>Agenten</em> lässt den Bot Agenten schreiben, im selben neutralen
                Wortlaut und ohne den Titel einer Akte. Wofür, legt jeder Agent in seinem Profil selbst fest; ohne
                den Schalter pingen nur die Meldungen mit eigenem Kanal. <em>Bewerber</em> lässt den Bot Bewerbern kurz Bescheid sagen: Eingang, Test, Nachricht, neuer Stand,
                immer als fester Satz mit Link, nie mit Namen oder Ergebnissen. <em>Bürger</em> tut dasselbe für Bürger bei einer Antwort im Ticket, einer Rückfrage zum Hinweis,
                einer ausgezahlten Belohnung und der Entscheidung über einen Einspruch: ein fester Satz mit Aktenzeichen
                und Link. Ob er das will, entscheidet der Bürger bei jedem Absenden selbst.</p>
                <p>Die Schalter wirken nur, wenn auf dem Server ein Bot-Token hinterlegt ist; der Abschnitt zeigt, ob
                eines da ist. Der Bot kann nur Leuten schreiben, mit denen er einen Server teilt. Er muss also auf
                demselben Discord-Server sein wie Agenten, Bewerber und Bürger. Wer Direktnachrichten gesperrt hat,
                bekommt keine: Agenten erhalten Pings mit eigenem Kanal dann dort; Bewerber und Bürger behalten die
                Glocke im Portal. Die Schalter ändert nur ein Admin, die Führung sieht den Stand.</p>
                <p>Unter <em>Handy</em> schaltet ein Admin die Meldungen aufs Handy für alle an oder
                aus. Ohne die Schlüssel auf dem Server bleibt der Abschnitt ein Hinweis, und niemand sieht den Knopf
                zum Einschalten.</p>
                <p>Unter <em>Fehler</em> sehen Admins und die Aufsicht jeden unerwarteten Fehler der Seite mit Nummer, Seite und
                Häufigkeit. Wer ihn hatte, wird nicht gespeichert. <em>Erledigt</em> räumt einen Fehler weg; kommt er in
                einer neueren Fassung noch einmal vor, steht er von selbst wieder da.</p>
                <p>Die Einstellungen öffnen nur die Führung und die Aufsicht. Die Aufsicht liest dort nur, und einige Abschnitte
                sieht nur ein Admin.</p>
                """,
                NavKey: "einstellungen"),

            new Article("art-neuerungen", "neuerungen", "Neuerungen",
                "Was sich zuletzt geändert hat, in Alltagssprache.",
                """
                <p>Unter <em>Neuerungen</em> steht, was an dieser Seite gemacht wurde, nach Updates gegliedert. Du
                siehst das neueste Update, ältere wählst du links nach Datum oder unten mit <em>Älteres Update</em>.
                Jede Zeile ist ein Satz, sortiert nach <em>Neu</em>, <em>Verbessert</em> und <em>Behoben</em>. Über
                <em>Zeigen</em> und <em>Alle Bereiche</em> grenzt du ein.</p>
                <p>Zeilen, die seit deinem letzten Besuch dazugekommen sind,
                sind hervorgehoben, und die Seite sagt, wie viele es sind.</p>
                <p>Unten steht die Fassung, mit der du gerade arbeitest. Nenn sie, wenn du einen Fehler meldest.</p>
                <p>Ist seit deinem letzten Besuch etwas dazugekommen, öffnet sich beim ersten Aufruf danach
                einmal ein kleines Fenster mit den neuen Zeilen. <em>Alle Neuerungen ansehen</em> bringt dich
                hierher; schließt du es, ist es bis zum nächsten Update weg.</p>
                """,
                NavKey: "neuerungen"),

            new Article("art-discord-bot", "discord-bot", "Der FIB-Bot in Discord",
                "Akten, Dienstwissen und deine Schicht direkt in Discord.",
                """
                <p>Der <strong>FIB-Bot</strong> bringt die Seite nach Discord. Tipp im FIB-Server oder in der
                Direktnachricht mit dem Bot einen Schrägstrich, und Discord zeigt dir alle Befehle. Der Bot erkennt dich an
                deinem Discord-Konto, mit dem du dich hier anmeldest, und antwortet <strong>immer mit deinen Rechten</strong>:
                Was du auf der Seite nicht sehen darfst, zeigt er dir auch nicht.</p>
                <p>Auf einem Server zeigt er nur <strong>offene Akten und FAP</strong>, auch wenn die Antwort nur für dich
                bestimmt ist. Akten mit einer strengeren Freigabestufe zeigt er dir in der <strong>Direktnachricht</strong>,
                soweit du sie lesen darfst. Bei einem Link auf eine solche Akte steht in der Vorschau nur <em>Eingestufte
                Akte</em>.</p>
                <p><strong>Nachschlagen:</strong> <em>/akte</em> zeigt eine Personen- oder Fraktionsakte als Karte mit Foto,
                <em>/fahndung</em> die Fahndungstafel oder den Stand einer Person, <em>/kopfgeld</em> die höchsten Kopfgelder,
                <em>/suche</em> durchsucht alles, <em>/fraktion</em> und <em>/route</em> beantworten, wer wo das Sagen hat.
                <em>/gesetz</em>, <em>/dvo</em>, <em>/lage</em> und <em>/funk</em> holen Gesetze, Dienstverordnung,
                Gefahrenlage und Funkplan, <em>/fibi</em> stellt FIBI eine Frage.</p>
                <p><strong>Deine Schicht:</strong> <em>/fib</em> ist deine Dienst-Zentrale mit Knöpfen für Aufgaben,
                Reminder, offene Kenntnisnahmen und Termine, <em>/meine-reminder</em> listet, woran du denken musst. <em>/abmeldung</em> trägt eine Abmeldung ein oder beendet
                sie. Datumsangaben verstehen „heute“, „morgen“, „+3“ oder „20.11.“.</p>
                <p><strong>Erfassen:</strong> <em>/notiz</em>, <em>/reminder</em>, <em>/aufgabe</em>,
                <em>/schusswaffe</em> und <em>/alarm</em> schreiben direkt in die Akten. Per Rechtsklick auf eine Nachricht
                und unter <em>Apps</em> mit <em>An Akte hängen</em> übernimmst du sie samt Bildern als Notiz in eine Akte; per Rechtsklick
                auf einen Nutzer zeigt <em>Agentenprofil</em>, wer das ist.</p>
                <p>Antworten sieht nur, wer fragt. Mit der Option <em>teilen</em> geht die Karte für alle in den Kanal. Überleg
                vorher, wer dort mitliest. Einsatzalarme und Pings erscheinen im Alarm-Kanal als Tafel, auf der du mit
                einem Klick zusagst, die für das HRT und Verschlusssachen im eigenen HRT-Kanal; die angepinnte Fahndungstafel aktualisiert sich selbst.</p>
                """,
                Steps:
                [
                    new Step("Terminal", "Befehl tippen",
                        "Schrägstrich in Discord, dann den Befehl wählen. Vorschläge erscheinen beim Tippen."),
                    new Step("Visibility", "Privat oder geteilt",
                        "Ohne teilen siehst nur du die Antwort. Mit teilen sieht sie der ganze Kanal. Eingestufte Akten gibt es nur in der Direktnachricht."),
                    new Step("AttachFile", "Nachricht übernehmen",
                        "Rechtsklick auf eine Nachricht, Apps, An Akte hängen."),
                ]),

            new Article("art-handbuch-pflegen", "handbuch-pflegen", "Handbuch und Glossar pflegen",
                "Für Führung und Administration Division: wie du hier etwas änderst.",
                """
                <p>Dieses Handbuch ist nicht in Stein gemeißelt. <strong>Führung und Administration
                Division</strong> können
                Kapitel, Artikel und Glossarbegriffe anlegen und bearbeiten, direkt im Handbuch: <em>Neuer Artikel</em> steht neben der
                Suche, <em>Neues Kapitel</em> unter <em>Mehr</em> und <em>Bearbeiten</em> unter <em>Mehr</em> am Artikel.</p>
                <p>Ein Artikel hat zwei getrennte Textfelder: die <strong>Anleitung</strong> und den Kasten
                <strong>„Im Rollenspiel bedeutet das …“</strong>. Halte sie auseinander. So lassen sich eure
                RP-Regeln ändern, ohne die Bedienungsanleitung anzufassen.</p>
                <p>Zwei Dinge sind bewusst keine freien Texte:</p>
                <ul>
                <li><strong>Diagramme</strong> werden nur ausgewählt, nicht gezeichnet. Sie liegen im Programm
                und veralten damit nicht.</li>
                <li><strong>Schritt-Karten</strong> sind eigene Zeilen. Sie behalten ihre Form, egal was
                jemand am Text darüber ändert.</li>
                </ul>
                <p>Wichtig: Sobald du einen mitgelieferten Artikel speicherst, gehört er
                <strong>dir</strong>. Nachgelieferte Fassungen überschreiben ihn nie wieder. Das gilt genauso
                für gelöschte Artikel: Was im Papierkorb liegt, kommt nicht von selbst zurück.</p>
                """),
            // deliberately no NavKey: "handbuch" belongs to "Hilfe finden" in the first chapter. A key
            // claimed twice means the help button resolves to whichever article sorts first, and the
            // other is never reachable through it.
        ]);
}
