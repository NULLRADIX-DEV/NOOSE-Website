using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Everything that leaves the building: wanted notices, citizens, press.</summary>
internal static class WantedChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-fahndung", "fahndung-und-oeffentlichkeit", "Fahndung & Öffentlichkeit",
        "Ausschreibung, Kopfgeld, Bürgerhinweise, Tickets, Einspruch und Presse.", "PersonSearch",
        [
            new Article("art-fahndung-grundlagen", "fahndung-grundlagen", "Was nach draußen geht",
                "Bürger sehen nur, was jemand ausdrücklich veröffentlicht hat.",
                """
                <p>Bürger sehen ohne Anmeldung die Fahndungsliste, Pressemitteilungen, Warnungen und freigegebene Auszüge aus dem
                Gesetzbuch. Alles davon hat jemand von uns <strong>ausdrücklich veröffentlicht</strong>.</p>
                <p>Eine Ausschreibung ist eine eigene Abschrift. Sie enthält nur, was du hineinschreibst. Änderst du später die Akte,
                ändert sich die Ausschreibung nicht mit.</p>
                <p>Die öffentliche Seite „Mitarbeiter“ nennt Mitglieder der Führung ab Deputy Section Chief, die das in ihrem Profil
                selbst eingeschaltet haben. Alle anderen Agenten stehen dort nie.</p>
                """),

            new Article("art-fahndung-anlegen", "fahndung-ausschreiben", "Eine Fahndung ausschreiben",
                "Vom Entwurf bis zur Festnahme.",
                """
                <p>Eine Ausschreibung legst du in der Personenakte an. Alle zusammen stehen unter „Ermittlung &amp; Einsatz“, „Fahndung
                &amp; Überwachung“, links bei „Ausschreibungen“.</p>
                <p>Ab <strong>Senior Special Agent</strong> veröffentlichst du selbst. Darunter heißt der Knopf „Veröffentlichung
                beantragen“, und die Führung entscheidet.</p>
                <p>Mit der Veröffentlichung bekommt die Ausschreibung ein eigenes Aktenzeichen mit FA. Darunter melden sich Bürger. Ist
                ein Kanal dafür eingerichtet, erscheint sie auch in Discord, ohne den Vorwurf.</p>
                <p>„Plakat drucken“ auf dem öffentlichen Steckbrief gibt ein Fahndungsposter mit QR-Code aus.</p>
                <p>Ist die Person gefasst, klick auf „Gefasst“. War die Ausschreibung falsch, nimm „Zurückziehen“. Beides nimmt sie sofort
                von der Fahndungsliste.</p>
                """,
                DiagramKey: "fahndung-lebenszyklus",
                NavKey: "fahndung",
                Steps:
                [
                    new Step("EditNote", "Anlegen", "In der Personenakte unter „Fahndung“ auf „Ausschreibung anlegen“ klicken."),
                    new Step("ContactPage", "Ausfüllen", "Foto, Vorwurf und Warnhinweise. Den Vorwurf in einem Satz, den jeder Bürger versteht."),
                    new Step("Send", "Veröffentlichen", "Selbst veröffentlichen oder beantragen."),
                    new Step("Public", "Nachsehen", "Die öffentliche Seite öffnen und so lesen, wie ein Bürger sie sieht."),
                ]),

            new Article("art-sachfahndung", "sachfahndung", "Fahrzeug oder Waffe suchen",
                "Wenn keine Person gesucht wird, sondern eine Sache.",
                """
                <p>Nach einem Fahrzeug oder einer Waffe suchst du mit der <strong>Sachfahndung</strong>. Du legst sie in der
                Personenakte unter „Fahndung“ an. Danach läuft sie wie jede Ausschreibung.</p>
                <p>Ein Foto hat sie nicht. Schreib Kennzeichen, Farbe und Merkmale deshalb so auf, dass man die Sache auf der Straße
                erkennt.</p>
                """),

            new Article("art-kopfgeld", "kopfgeld", "Kopfgeld",
                "Geld auf eine Fahndung setzen.",
                """
                <p>In der Ausschreibung unter „Kopfgeld“ setzt du mit „Kopfgeld setzen“ einen Betrag: „Behördlich“ aus der Kasse oder
                „Privat“ aus eigener Tasche. Behördliches Geld gibt erst ein Senior Special Agent selbst frei, darunter beantragst du
                es.</p>
                <p>Öffentlich steht nur die <strong>Summe</strong>, zum Beispiel $25.000. Wer wie viel gegeben hat, bleibt im Haus. Was
                noch beantragt ist, zählt nicht mit.</p>
                <p>Ob die Kasse für alle Kopfgelder reicht, zeigt in der „Kasse“ die Seite „Kopfgeld“.</p>
                """),

            new Article("art-buergerhinweise", "buergerhinweise", "Bürgerhinweise",
                "Was passiert, wenn draußen jemand etwas meldet.",
                """
                <p>Bürger melden sich über ein Formular, allgemein oder zu einer Fahndung. Ihre Hinweise liegen unter „Ermittlung &amp;
                Einsatz“, „Bürgerhinweise“, links geordnet nach „Eingang“, „In Arbeit“ und „Erledigt“.</p>
                <p>„FIBI-Entwurf“ unter dem Antwortfeld schlägt dir eine Antwort vor. Lies sie, ändere sie und schick sie selbst ab.</p>
                <p>„Führte zur Ergreifung“ stellst du nicht von Hand ein. Das passiert, wenn die Belohnung ausgezahlt ist.</p>
                """,
                DiagramKey: "hinweis-weg",
                NavKey: "buergerhinweise",
                Steps:
                [
                    new Step("AssignmentInd", "Übernehmen", "Im Eingang auf „Übernehmen“ klicken. Dann schreibt dem Bürger niemand doppelt."),
                    new Step("QuestionAnswer", "Nachfragen", "Unter „Mit dem Melder“ schreiben. Der Hinweis wartet dann von selbst auf eine Antwort."),
                    new Step("Link", "In eine Akte", "Unter „In eine Akte“ wird daraus eine Person, ein Vorgang oder eine Observation."),
                    new Step("Gavel", "Abschließen", "Bestätigen oder verwerfen."),
                ]),

            new Article("art-ergreifung", "ergreifungsmeldung", "Ergreifungsmeldung",
                "Ein Bürger meldet, dass er jemanden gestellt hat.",
                """
                <p>Diese Meldung ist ein besonderer Bürgerhinweis und eilt. Sie liegt im selben Eingang und trägt das Wort
                „Ergreifungsmeldung“. „Nur Ergreifungen“ links zeigt sie allein.</p>
                <p>Prüf zuerst, ob die Person wirklich ausgeschrieben ist. Klick in der Ausschreibung erst auf „Gefasst“, wenn die Übergabe
                stattgefunden hat. Sonst ist sie von der Liste verschwunden, und niemand meldet mehr etwas.</p>
                """),

            new Article("art-belohnung", "belohnung", "Belohnung auszahlen",
                "Wenn ein Hinweis zum Erfolg geführt hat.",
                """
                <p>Steht die Ausschreibung auf „Gefasst“, zahlt die Führung dort unter „Kopfgeld“ mit „Auszahlen“ die Belohnung aus. Die
                Auszahlung wird in der Kasse gebucht.</p>
                <p>Ein Hinweisgeber, der anonym bleiben wollte, muss dafür bekannt sein. Die Führung hebt die Anonymität vorher im Hinweis
                unter „Melder“ mit „Anonymität aufheben“ und einer Begründung auf.</p>
                """),

            new Article("art-einspruch", "einspruch", "Einspruch gegen eine Fahndung",
                "Wenn jemand sagt: Das bin ich nicht.",
                """
                <p>Wer öffentlich gesucht wird, kann mit seinem Bürgerkonto Einspruch einlegen. Gegen eine Sachfahndung geht das nicht.
                Einsprüche stehen unter „Fahndung &amp; Überwachung“, „Einsprüche“. Lesen kannst du sie ab Senior Special Agent,
                entscheiden darf nur die Führung.</p>
                <p>Willst du stattgeben, zieh zuerst die Ausschreibung zurück.</p>
                <p>Der Bürger bekommt immer eine Antwort. Schreib deine Gründe in Stichpunkten in das Feld, dann macht „FIBI-Entwurf zum
                Stattgeben“ oder „FIBI-Entwurf zum Ablehnen“ einen Text daraus. Die Entscheidung triffst du danach selbst.</p>
                """),

            new Article("art-tickets", "buerger-tickets", "Tickets",
                "Anliegen an die Führung, von Bürgern und aus dem Haus.",
                """
                <p>Ein Ticket ist ein Anliegen an die Führung. Bürger öffnen es auf der öffentlichen Seite. Auch du kannst eines öffnen: im
                Menü hinter deinem Namen unter „Meine Tickets“ mit „Eigenes Anliegen“.</p>
                <p><strong>Lesen</strong> können es nur die Führung, die Administration Division, der Bearbeiter und die Beteiligten.
                Tickets, an denen du beteiligt bist, stehen ebenfalls unter „Meine Tickets“.</p>
                <p><strong>Antworten</strong> an den Bürger schreibt die Führung unter „Mit dem Bürger“. „Vorlage“ und „FIBI entwirft“ füllen
                das Feld, gesendet wird erst mit „Antwort senden“. Was nur Kollegen lesen sollen, gehört unter „Nur im Haus“.</p>
                <p>Bilder hängst du an, in den Text passen sie nicht. Der Bürger sieht sie ohne Dateinamen und ohne Aufnahmeort.</p>
                <p>Unter „Mehr“ macht „Vorgang anlegen“ aus dem Ticket einen Vorgang. „Abschließen“ schließt es als erledigt, einen anderen
                Grund wählst du unter „Mehr“. Danach kann der Bürger nicht mehr antworten.</p>
                """,
                NavKey: "tickets"),

            new Article("art-presse", "presse-und-warnungen", "Presse und Warnungen",
                "Was die Behörde von sich aus sagt.",
                """
                <p>Eine <strong>Pressemitteilung</strong> schreiben Führung und Administration Division in den „Einstellungen“ unter
                „Pressemitteilungen“. Sie erscheint mit Datum und ohne Verfasser.</p>
                <p>Eine <strong>Warnung</strong> steht oben auf der öffentlichen Startseite. Die Führung schreibt sie in den „Einstellungen“
                unter „Warnungen“. Trag bei „Gilt bis“ ein Ende ein. Eine Warnung, die drei Wochen steht, liest niemand mehr.</p>
                <p>„Zurückziehen“ nimmt beides wieder von der Seite. Wer es schon gelesen hat, hat es gelesen.</p>
                """),

            new Article("art-oeffentliche-lage", "oeffentliche-lage", "Gefahrenlage und öffentliche Zahlen",
                "DEFCON, Zahlen auf der Startseite und Organisationsprofile.",
                """
                <p>Die öffentliche Seite „Lage“ zeigt eine Stufe von DEFCON 5 (Niedrig) bis DEFCON 1 (Kritisch). Je kleiner die Zahl, desto
                ernster ist es. Die Führung setzt sie von Hand in den „Einstellungen“ unter „Gefahrenlage“.</p>
                <p>Auf der öffentlichen Startseite stehen einige Zahlen, etwa wie viele Fahndungen laufen. Sie verraten nichts über
                einzelne Akten.</p>
                <p><strong>Organisationsprofile</strong> sind das, was wir öffentlich über eine Gruppe sagen, nicht ihre Akte. Du findest
                sie unter „Fahndung &amp; Überwachung“, „Organisationsprofile“.</p>
                """),
        ]);
}
