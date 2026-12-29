using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Chapter four: everything that leaves the building - wanted notices, citizens, press.</summary>
internal static class WantedChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-fahndung", "fahndung-und-oeffentlichkeit", "Fahndung & Öffentlichkeit",
        "Ausschreibung, Kopfgeld, Bürgerhinweise, Tickets, Einspruch und Presse.", "PersonSearch",
        [
            new Article("art-fahndung-grundlagen", "fahndung-grundlagen", "Was nach draußen geht",
                "Die wichtigste Regel des öffentlichen Bereichs und warum sie so streng ist.",
                """
                <p>Die Seite hat zwei Hälften. Innen liegen die Akten. Außen liegt das, was jeder Bürger ohne
                Anmeldung sehen kann: die Fahndungsliste, Pressemitteilungen, Warnungen, Gesetzesauszüge.</p>
                <p>Dazwischen steht eine einzige Regel: <strong>nach außen geht nur, was jemand ausdrücklich
                veröffentlicht hat</strong>. Es gibt keinen Weg, auf dem ein Akteninhalt „aus Versehen“ nach
                draußen rutscht. Eine öffentliche Ausschreibung ist eine <em>eigene Abschrift</em>, kein Blick
                in die Akte. Sie trägt genau die Felder, die jemand hineingeschrieben hat.</p>
                <p>Deshalb musst du beim Veröffentlichen zweimal denken, aber danach nie mehr Angst haben:
                Änderst du später die Akte, ändert sich die Ausschreibung nicht von selbst.</p>
                <p>Eine bewusste Ausnahme gibt es: die Seite <strong>Mitarbeiter</strong>. Solange ihr Modul
                eingeschaltet ist, nennt sie jeden aktiven Agenten mit Klarnamen, der sich in seinem Profil dafür
                eingeschaltet hat; diese Freigabe gibt jeder nur für sich selbst. Codename, Einheit und Dienstnummer
                gehen dabei nie mit.</p>
                """),

            new Article("art-fahndung-anlegen", "fahndung-ausschreiben", "Eine Fahndung ausschreiben",
                "Vom Entwurf zur Veröffentlichung und wieder zurück.",
                """
                <p>Die öffentliche Ausschreibung legst du direkt an der Personenakte an, im Abschnitt
                <em>Fahndung</em> mit <em>Ausschreibung anlegen</em>. Alle Ausschreibungen findest du unter
                <em>Fahndung &amp; Überwachung</em>, links bei <em>Ausschreibungen</em>, jede auf einer eigenen
                Seite mit den Teilen <em>Steckbrief</em>, <em>Vorwurf</em> und <em>Kopfgeld</em>. Du füllst Vorwurf, Foto und
                Warnhinweise aus und bleibst zunächst im <strong>Entwurf</strong>.</p>
                <p>Das Foto wählst du aus den Fotos der Akte oder lädst mit <em>Foto hochladen</em> ein neues hoch; es
                landet dann ganz normal in der Foto-Galerie der Akte und ist gleich ausgewählt. Eine Fahrzeug-
                oder Waffen-Ausschreibung trägt kein Foto.</p>
                <p>Wer den Dienstgrad <strong>Senior Special Agent</strong> oder höher hat, veröffentlicht
                selbst. Darunter heißt der Knopf <em>Veröffentlichung beantragen</em>; der Antrag landet
                unter <em>Freigaben</em> und wird dort entschieden.</p>
                <p>Mit der ersten Veröffentlichung bekommt die Ausschreibung ein eigenes Aktenzeichen, das mit
                <em>FA</em> beginnt. Unter dieser Nummer meldet sich später jeder Bürger, der etwas dazu
                sagen will.</p>
                <p>Ist ein Discord-Kanal für öffentliche Fahndungen eingerichtet, erscheint jede Veröffentlichung
                dort als <strong>Steckbrief-Karte</strong>: Art und Name, das Foto, das FA-Aktenzeichen, die
                Gefahrenstufe als Farbe, das Kopfgeld, falls eines steht, Aliase und die Warnhinweise. Ein Klick führt
                auf den öffentlichen Steckbrief. Den <strong>Vorwurf</strong> trägt die Karte bewusst nicht: ein
                Discord-Beitrag lässt sich nicht zurückholen, und nach einem Zurückziehen soll dort keine
                Beschuldigung stehen bleiben, nur ein Link, der ins Leere führt. Teilt jemand den Link auf den
                Steckbrief von Hand, zeigt Discord eine Vorschau mit Name, Vorwurf und Foto.</p>
                <p>Am öffentlichen Steckbrief liegt mit <em>Plakat drucken</em> ein <strong>Fahndungsposter</strong>. Es trägt einen
                QR-Code und eine kurze Adresse, die man abtippen kann: aus <em>FIB-FA-2026-0042</em> wird
                <em>/g/2026-0042</em>. Beides führt direkt zum Steckbrief, wo ein Bürger seinen Hinweis abgibt,
                solange das Hinweisformular eingeschaltet ist. Die kurze Adresse funktioniert nur, solange die
                Ausschreibung öffentlich steht.</p>
                <p>Ist die Person gefasst, klickst du auf <em>Gefasst</em>; war die Ausschreibung
                falsch, auf <em>Zurückziehen</em>. Beides nimmt sie sofort von der Fahndungsliste und schließt den Steckbrief. Gefasste
                stehen danach ohne Vorwurf auf der öffentlichen Seite <em>Gefasst</em>, wenn dieses Modul an ist. Zurückgezogen behält sie
                Aktenzeichen und Inhalt, ein erneutes Veröffentlichen ist ein Klick.</p>
                """,
                DiagramKey: "fahndung-lebenszyklus",
                NavKey: "fahndung",
                Steps:
                [
                    new Step("ContactPage", "Steckbrief prüfen",
                        "Foto und Merkmale müssen stimmen, bevor etwas nach außen geht. Danach ändert sich die Ausschreibung nicht mehr mit der Akte."),
                    new Step("EditNote", "Entwurf schreiben",
                        "Vorwurf in einem Satz, verständlich für Bürger. Keine internen Kürzel, keine Aktenzeichen aus der Ermittlung."),
                    new Step("Send", "Veröffentlichen oder beantragen",
                        "Ab Senior Special Agent direkt. Darunter geht ein Antrag an die Freigaben."),
                    new Step("Public", "Draußen nachsehen",
                        "Die Ausschreibung steht unter ihrem FA-Aktenzeichen öffentlich. Genau das sehen Bürger."),
                    new Step("CheckCircle", "Abschließen",
                        "Gefasst oder Zurückziehen. Beides nimmt sie sofort von der Fahndungsliste."),
                ]),

            new Article("art-sachfahndung", "sachfahndung", "Sachfahndung",
                "Wenn nicht eine Person gesucht wird, sondern ein Fahrzeug oder eine Waffe.",
                """
                <p>Neben der Personenfahndung gibt es die <strong>Sachfahndung</strong> nach einem
                Fahrzeug oder einer Waffe. Du legst sie in der Personenakte im Abschnitt <em>Sachfahndung</em> an. Sie läuft genauso
                vom Entwurf über die Veröffentlichung bis zum Abschluss und erscheint auf derselben öffentlichen Seite.</p>
                <p>Der Unterschied liegt in der Beschreibung: Hier zählen Kennzeichen, Farbe und Merkmale. Ein
                Foto trägt sie nicht, beschreib die Sache also so, dass man sie auf der Straße erkennt.</p>
                """),

            new Article("art-kopfgeld", "kopfgeld", "Kopfgeld",
                "Geld auf eine Fahndung setzen und was davon öffentlich ist.",
                """
                <p>Auf eine Fahndung setzt du in der Ausschreibung unter <em>Kopfgeld</em> mit <em>Kopfgeld setzen</em> ein
                <strong>Kopfgeld</strong>: <em>Behördlich</em> aus der Kasse oder <em>Privat</em> aus eigenen Mitteln.</p>
                <p>Nach außen geht davon <strong>eine einzige Zahl</strong>: die Summe. Wer wie viel gestiftet
                hat, ist öffentlich nicht zu erfahren. Das ist keine Nachlässigkeit, sondern Absicht. Eine
                Aufschlüsselung wäre ein öffentliches Verzeichnis darüber, welcher Agent auf wen Geld
                gesetzt hat.</p>
                <p>In die öffentliche Summe zählen nur <strong>zugesagte und gesicherte</strong> Anteile. Ein
                Anteil, der noch beantragt ist, ist kein Geld und würde nebenbei eine laufende interne
                Entscheidung verraten.</p>
                <p>Ab Senior Special Agent setzt du behördliches Geld selbst; darunter beantragst du es.</p>
                <p>Steigt die öffentliche Summe, kommt im Discord-Kanal der öffentlichen Fahndungen eine goldene
                Karte <em>Kopfgeld erhöht</em> mit der neuen Summe, auch dort ohne Namen der Stifter.</p>
                """),

            new Article("art-buergerhinweise", "buergerhinweise", "Bürgerhinweise",
                "Was passiert, wenn draußen jemand etwas meldet.",
                """
                <p>Bürger können über ein öffentliches Formular <strong>Hinweise</strong> abgeben, allgemein
                oder zu einer bestimmten Fahndung. Diese Hinweise landen im internen Eingang unter
                <em>Bürgerhinweise</em>. Links liegen sie unter <em>Eingang</em>, <em>In Arbeit</em> und
                <em>Erledigt</em>.</p>
                <p>Jeder Hinweis durchläuft feste Zustände: erst <em>Neu</em>, dann <em>In Prüfung</em>, am Ende
                <em>Bestätigt</em> oder <em>Verworfen</em>. Braucht ihr eine Antwort vom Hinweisgeber, klickst du auf
                <em>Rückfrage stellen</em> und schreibst ihm unter <em>Schriftwechsel</em>. Er bekommt sie in seinem Bürgerkonto.</p>
                <p>Klick bei einem Hinweis auf <em>Übernehmen</em>, bevor du daran arbeitest. Dann sieht jeder, dass er nicht liegen
                bleibt, und ihr schreibt dem Bürger nicht zu zweit.</p>
                <p>Unter dem Antwortfeld schreibt dir <em>FIBI-Entwurf</em> einen Vorschlag aus dem Hinweis und dem
                bisherigen Schriftwechsel, ohne interne Notizen. Lies den Entwurf, pass ihn an und schick ihn
                selbst ab.</p>
                """,
                DiagramKey: "hinweis-weg",
                NavKey: "buergerhinweise",
                Steps:
                [
                    new Step("Inbox", "Eingang sichten",
                        "Neue Hinweise liegen unter Eingang, die dringendsten oben. Das Menü zeigt eine Zahl, solange etwas unbearbeitet ist."),
                    new Step("AssignmentInd", "Übernehmen",
                        "Damit bist du zuständig und niemand schreibt doppelt."),
                    new Step("QuestionAnswer", "Rückfragen",
                        "Der Bürger antwortet in seinem Konto. Schreib so, wie du es einem Fremden erklären würdest."),
                    new Step("Link", "Mit der Akte verknüpfen",
                        "Unter In eine Akte wird daraus eine Person, ein Vorgang oder eine Observation. Ohne Verknüpfung findet ihn in zwei Wochen niemand mehr."),
                    new Step("Gavel", "Abschließen",
                        "Bestätigen oder verwerfen. Führte zur Ergreifung entsteht erst durch die Auszahlung einer Belohnung."),
                ]),

            new Article("art-belohnung", "belohnung", "Belohnung",
                "Wenn ein Hinweis zum Erfolg geführt hat.",
                """
                <p>Hat ein Hinweis zur Ergreifung geführt, kann die Führung eine <strong>Belohnung</strong>
                auszahlen, in der Ausschreibung unter <em>Kopfgeld</em> mit <em>Auszahlen</em>, sobald sie auf
                gefasst steht. Erst die Auszahlung setzt den
                Hinweis auf <em>Führte zur Ergreifung</em>, von Hand geht das nicht.</p>
                <p>Die Auszahlung ist eine Buchung in der Kasse und bekommt einen Beleg. Sie ist damit
                nachvollziehbar, ohne dass irgendwo öffentlich steht, wer das Geld bekommen hat.</p>
                <p>Will der Hinweisgeber anonym bleiben, muss die Führung die Anonymität vor der Auszahlung
                im Hinweis unter <em>Melder</em> mit <em>Anonymität aufheben</em> ausdrücklich auflösen, mit Begründung.</p>
                """),

            new Article("art-ergreifung", "ergreifungsmeldung", "Ergreifungsmeldung",
                "Ein Bürger meldet, dass er selbst jemanden gestellt hat.",
                """
                <p>Eine <strong>Ergreifungsmeldung</strong> ist ein Sonderfall des Bürgerhinweises: jemand
                meldet nicht, wo eine gesuchte Person ist, sondern dass er sie bereits gestellt hat.</p>
                <p>Sie kommt im selben Eingang an, ist aber als <em>Ergreifungsmeldung</em> gekennzeichnet, weil sie eilt.
                Links zeigt <em>Nur Ergreifungen</em> sie allein.
                Prüfe zuerst, ob die Person tatsächlich ausgeschrieben ist, dann was mit ihr geschehen soll.</p>
                <p>Setze die Fahndung erst auf <em>gefasst</em>, wenn die Übergabe wirklich stattgefunden hat.
                Eine vorschnell geschlossene Ausschreibung verschwindet von der Fahndungsliste, und niemand
                meldet dann noch etwas.</p>
                """),

            new Article("art-einspruch", "einspruch", "Einspruch gegen eine Fahndung",
                "Wenn ein Bürger sagt: Das bin ich nicht, oder das stimmt nicht.",
                """
                <p>Gegen eine öffentliche Ausschreibung kann der <strong>Einspruch</strong> einlegen, dessen Name darauf steht, mit
                seinem Bürgerkonto. Gegen eine Sachfahndung geht das nicht. Der Einspruch landet unter <em>Fahndung &amp; Überwachung</em> bei <em>Einsprüche</em> und hat vier Zustände: <em>Neu</em>, <em>In
                Prüfung</em>, <em>Stattgegeben</em>, <em>Abgelehnt</em>.</p>
                <p>Ein Einspruch ist kein Ärgernis, sondern eine Kontrolle. Nimm ihn ernst: Eine falsche
                Ausschreibung ist ein Schaden, den die Behörde selbst angerichtet hat. Lesen kannst du Einsprüche ab Senior Special
                Agent, entscheiden kann nur die Führung. Stattgeben geht erst, wenn
                die Ausschreibung zurückgezogen ist, zieh sie also vorher zurück.</p>
                <p>Der Bürger bekommt in jedem Fall eine Antwort. Formuliere sie so, dass sie ohne Kenntnis der
                Akte verständlich ist.</p>
                <p>Dabei hilft <em>FIBI-Entwurf</em> unter dem Begründungsfeld: Schreib deine Gründe in Stichpunkten
                hinein und drück <em>FIBI-Entwurf zum Stattgeben</em> oder <em>FIBI-Entwurf zum Ablehnen</em>. FIBI
                formuliert daraus den
                Text, erfindet aber keine Gründe. Entscheiden tust du danach mit den Knöpfen darunter.</p>
                """),

            new Article("art-tickets", "buerger-tickets", "Tickets",
                "Bürger-Tickets und interne Anliegen an einer Stelle, mit Schriftwechsel.",
                """
                <p>Ein <strong>Ticket</strong> ist ein Anliegen eines Bürgers an die Führung: eine Beschwerde,
                eine Anfrage, ein Anliegen, das in kein anderes Formular passt. Es hat einen Verlauf wie ein
                Schriftwechsel: Beide Seiten schreiben, bis es geschlossen wird. Ein <strong>internes
                Ticket</strong> legt ein Agent selbst an, auf der Seite <em>Tickets</em> mit <em>Eigenes
                Anliegen</em>, für ein Anliegen
                an die Führung.</p>
                <p>Beide Arten liegen auf derselben Seite. Links wählst du unter <em>Zeigen</em> zwischen
                <em>Alle</em>, <em>Von Bürgern</em> und <em>Aus dem Haus</em>, auch bei <em>Beteiligt</em>. Die Wahl
                steht in der Adresse. Ein internes Ticket trägt den Zusatz <em>aus dem Haus</em>.</p>
                <p>Tickets sind <strong>führungsvertraulich</strong>. Ihr Inhalt taucht deshalb bewusst nicht
                im Änderungsprotokoll auf; wer nicht beteiligt ist, sieht sie nicht. Mitlesen darf die
                Administration Division, in ihrem eigenen Bereich unter <em>Tickets</em>. Antworten und
                abschließen bleibt bei der Führung.</p>
                <p>Bist du an einem Ticket beteiligt oder als sein Bearbeiter eingetragen, findest du es unter <em>Meine Tickets</em> im Menü hinter
                deinem Namen oben rechts, auch ohne Führungsrang.</p>
                <p>Deine Antwort schreibst du unter <em>Mit dem Bürger</em> in einem Textfeld mit Formatierung: fett,
                kursiv, Listen und Links kommen beim Bürger genau so an. Eine <em>Vorlage</em> oder <em>FIBI
                entwirft</em> füllt das Feld, gesendet wird erst mit <em>Antwort senden</em>. Notizen für Kollegen
                stehen unter <em>Nur im Haus</em>. Bilder hängst du
                darunter als Anhang an, im Text selbst nimmt das Feld keine. Der Bürger sieht den Anhang unter
                einem neutralen Namen und ohne versteckte Angaben wie den Aufnahmeort; animierte Bilder lehnt das
                Feld ab. Dieselbe Formatierung hat die Nachricht an einen Hinweisgeber.</p>
                <p><em>Vorgang anlegen</em> unter <em>Mehr</em> macht aus einem Ticket einen Vorgang. Im Titel steht nur das Aktenzeichen
                des Tickets, der Schriftwechsel kommt in die Beschreibung, und der Vorgang beginnt auf der Stufe FAP.</p>
                """,
                NavKey: "tickets"),

            new Article("art-presse", "presse-und-warnungen", "Presse und Warnungen",
                "Was die Behörde von sich aus sagt.",
                """
                <p>Zwei Wege führen vom FIB zur Öffentlichkeit, ohne dass jemand fragt:</p>
                <p>Eine <strong>Pressemitteilung</strong> ist ein redaktioneller Text. Die Führung und die Administration Division
                schreiben sie in den <em>Einstellungen</em> unter <em>Pressemitteilungen</em> und veröffentlichen sie, mit Datum und ohne
                Verfasser.</p>
                <p>Eine <strong>Warnung</strong> ist dringender: eine Gefahr, vor der die Bevölkerung jetzt
                gewarnt werden soll. Die Führung schreibt sie in den <em>Einstellungen</em> unter <em>Warnungen</em>. Sie steht oben auf der
                öffentlichen Startseite. Trag bei <em>Gilt bis</em> ein Ende ein: Eine Warnung, die drei Wochen steht, warnt
                niemanden mehr.</p>
                <p>Mit <em>Zurückziehen</em> nimmst du beides wieder von der Seite. Gelesen ist es dann trotzdem: Was einmal draußen
                war, war draußen.</p>
                """),

            new Article("art-oeffentliche-lage", "oeffentliche-lage", "Gefahrenlage und öffentliche Zahlen",
                "Die Gefahrenlage nach außen und was sie zeigt.",
                """
                <p>Die öffentliche Seite <em>Lage</em> zeigt die <strong>Gefahrenlage</strong>: eine Stufe mit einer kurzen
                Einschätzung. Die Führung setzt sie von Hand in den <em>Einstellungen</em> unter <em>Gefahrenlage</em>. Sie ist eine Aussage der Behörde, keine berechnete
                Zahl.</p>
                <p>Angezeigt wird sie als <strong>DEFCON</strong> in fünf Stufen: DEFCON 5 (Niedrig), DEFCON 4
                (Erhöht), DEFCON 3 (Hoch), DEFCON 2 (Schwer) und DEFCON 1 (Kritisch). Je niedriger die Zahl,
                desto ernster die Lage. Was eine Stufe im Dienst ändert, regelt die <em>Dienstverordnung</em> (unter
                <em>Hilfe</em> in der Fußzeile).</p>
                <p>Auf der öffentlichen Startseite stehen <strong>öffentliche Zahlen</strong>: wie viele Fahndungen laufen, wie viele
                abgeschlossen und wie viele Hinweise eingegangen sind. Sie sind bewusst grob: Aus ihnen darf sich nichts über einzelne
                Akten ableiten lassen.</p>
                <p>Ebenfalls öffentlich sind <strong>Organisationsprofile</strong>: das, was die Behörde über
                eine Gruppierung offen sagt. Ein Profil ist eine eigene, freigegebene Darstellung, nicht die
                Fraktionsakte. Du findest sie unter <em>Fahndung &amp; Überwachung</em> bei <em>Organisationsprofile</em>.</p>
                """),

            new Article("art-module", "module-und-notaus", "Module und der Not-Aus",
                "Wie sich der öffentliche Bereich abschalten lässt.",
                """
                <p>Jeder Teil des öffentlichen Bereichs ist ein <strong>Modul</strong>, das sich einzeln
                abschalten lässt: Fahndung, Hinweise, Tickets, Presse, Warnungen. Ein abgeschaltetes Modul
                verschwindet aus dem öffentlichen Menü, und unter seiner Adresse steht nur ein kurzer Hinweis. Schalten kann das nur ein
                Admin, in den <em>Einstellungen</em> unter <em>Module und Not-Aus</em>.</p>
                <p>Darüber steht der <strong>Not-Aus</strong>: ein einziger Schalter, der alles nach außen
                schließt. Er überstimmt jedes einzelne Modul, ohne die gespeicherte Einstellung zu ändern.
                Nach dem Ausschalten ist alles wieder so, wie es vorher war.</p>
                <p>Eine Sache funktioniert auch bei geschlossenem Not-Aus weiter: das <strong>Zurückziehen</strong>
                einer Veröffentlichung. Veröffentlichen braucht ein laufendes Modul, Zurückziehen nie. Sonst
                machte der Not-Aus genau das unmöglich, wofür er da ist.</p>
                """),
        ]);
}
