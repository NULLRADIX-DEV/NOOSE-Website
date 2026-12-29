using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Chapter seven: the workspace of the Administration Division.</summary>
internal static class AdministrationChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-administration", "administration-division", "Administration Division",
        "Der Arbeitsbereich für Personal, Disziplin, Presse und Parlament.", "AssuredWorkload",
        [
            new Article("art-administration", "arbeitsbereich-administration", "Der Arbeitsbereich der Administration",
                "Übersicht, Chat, Informationen und wer zur Administration gehört.",
                """
                <p>Die <strong>Administration Division</strong> hat einen eigenen Arbeitsbereich: oben im Bereich
                <em>Leitung</em> der Eintrag <em>Administration</em>. Ihn sehen die Mitglieder der Administration, das
                Board und die Admins. Alle anderen sehen den Eintrag gar nicht.</p>
                <p>Der Bereich öffnet mit der <strong>Übersicht</strong>: eine Liste dessen, was gerade offen ist, etwa
                laufende Sicherheitsüberprüfungen, offene Anträge, Verfahren oder Anfragen mit Frist. Was drängt, etwa
                eine überschrittene Frist, ist hervorgehoben. Ein Klick auf eine Zeile öffnet die Seite dazu.</p>
                <p>Die Liste links ist nach Aufgaben gegliedert, jeder Eintrag ist eine eigene Seite. Die anderen Aufgaben
                stehen darunter unter <em>Andere Bereiche</em>. Unter <em>Allgemeines</em> findest du neben der Übersicht
                den <strong>internen Chat</strong> der Administration Division, die <em>Informationen</em>
                (Zuständigkeiten, Abläufe, Ansprechpartner, frei bearbeitbar, darunter Verweise auf Dokumente und Links),
                die Liste <em>Zugeteilte Agents</em> und die <em>Personalbeziehungen</em>. Jede Liste hat oben ein
                Suchfeld. Neue Nachrichten im Chat zeigt der Eintrag <em>Administration</em> im Menü als Zahl, und die
                Glocke meldet sich einmal, bis du den Chat wieder gelesen hast.</p>
                <p>Unter <em>Zugeteilte Agents</em> stehen nach der Administration und dem Board auch die Agenten von
                Special Agent bis Special Agent in Charge, die noch kein Department haben, vor allem die früheren
                Mitglieder der CID. Bei ihnen steht <em>Department steht noch aus</em>, und links zeigst du mit
                <em>Department offen</em> nur sie. Die Administration klickt dort je Zeile auf <em>Department
                wählen</em>.</p>
                <p>Unter <em>Verlauf</em> stehen wie in jeder Akte <em>Zeitstrahl</em>, <em>Reminder</em> und
                <em>Notizen</em>. Der Zeitstrahl sammelt Versetzungen, Dienstzeugnisse, Beziehungen,
                Ehrungsvorschläge und parlamentarische Anfragen. Disziplinarverfahren haben ihren eigenen.</p>
                <p><strong>Personalbeziehungen</strong> sind Ehen, Partnerschaften und enge Verwandtschaft unter
                Agents. Wer mit jemandem in Beziehung steht, darf ihn weder befördern noch beurteilen, ihm keine
                Ehrung verleihen und kein Verfahren gegen ihn führen. Die Seite lehnt das ab, und die Sache geht an
                jemand anderen in der Administration.</p>
                """,
                NavKey: "administration",
                Steps:
                [
                    new Step("AssuredWorkload", "Bereich öffnen",
                        "Oben auf Leitung, dann Administration. Die Übersicht zeigt, was offen ist."),
                    new Step("SpaceDashboard", "Zeile wählen", "Ein Klick auf eine Zeile öffnet die Aufgabe. Den Chat findest du links."),
                    new Step("Forum", "Chat lesen",
                        "Neue Nachrichten stehen unter der Linie Neu seit deinem letzten Besuch."),
                    new Step("Favorite", "Beziehung erfassen",
                        "Zwei Agents wählen, Art und Datum eintragen. Ab dann gelten beide als befangen."),
                ]),

            new Article("art-administration-personalgewinnung", "personalgewinnung", "Personalgewinnung",
                "Die laufenden Sicherheitsüberprüfungen auf einen Blick.",
                """
                <p>Unter <em>Sicherheitsüberprüfungen</em> stehen alle Bewerbungen, die gerade in der
                <strong>Sicherheitsüberprüfung</strong> sind, und die Ergebnisse des letzten Monats. Ein Klick öffnet
                die Bewerbung. Dort wird geprüft und entschieden, wie bisher im Bewerbungswesen.</p>
                """,
                NavKey: "administration.sicherheitspruefungen"),

            new Article("art-administration-personalwesen", "personalwesen", "Personalwesen",
                "Beurteilungen, Beförderungen, Versetzungen, Auszeichnungen und Dienstzeugnisse.",
                """
                <p><em>Beurteilungen</em> zeigt je Agent die letzte Note. Markiert ist, wer seit mehr als zwei Wochen
                keine Beurteilung hat oder zuletzt mangelhaft oder ungenügend beurteilt wurde. Beides sperrt eine Beförderung.</p>
                <p><em>Beförderungen</em> listet alle offenen Anträge. Stellen kann die Administration einen Antrag in der
                Personalakte, entscheiden bleibt bei Section Chief, Deputy Section Chief und Board. Läuft gegen den
                Agenten ein Disziplinarverfahren, ist die Zeile markiert.</p>
                <p>Eine <strong>Versetzung</strong> beantragt der Agent selbst in seiner Personalakte (Abschnitt
                <em>Administration</em>), die Führung oder die Administration. Die Administration hält die
                <strong>Anhörung</strong> fest, danach genehmigt oder lehnt das Board ab. Mit der Genehmigung wechselt
                die Division. Jeder Divisionswechsel steht im Versetzungsverlauf.</p>
                <p><em>Auszeichnungen</em> sammelt die <strong>Vorschläge</strong>. Jeder Agent kann einen Kollegen
                für ein Ehrenzeichen vorschlagen. Die Administration verleiht oder lehnt ab.</p>
                <p>Unter <em>Schusswaffengebrauch</em> stehen alle Meldungen der Agents. In den Personalakten sieht die
                Administration wie die Führung die Dienstaufsicht, die Notizen und unter <em>Personal</em> die
                Gekündigten.</p>
                <p>Ein <strong>Dienstzeugnis</strong> stellt die Administration beim Ausscheiden, bei einer Versetzung
                oder auf Anfrage aus. Die Gesamtnote ist aus den Beurteilungen vorbelegt. Der Druck enthält
                Dienstgrade, Verwendungen und Auszeichnungen bis zum Ausstellungstag. Der Agent sieht seine
                Zeugnisse in der eigenen Personalakte.</p>
                """,
                NavKey: "administration.beurteilungen",
                Steps:
                [
                    new Step("SwapHoriz", "Versetzung beantragen",
                        "Zieldivision wählen und begründen."),
                    new Step("RecordVoiceOver", "Anhörung festhalten",
                        "Die Administration notiert, was der Agent dazu sagt."),
                    new Step("TaskAlt", "Entscheiden",
                        "Das Board genehmigt oder lehnt ab. Mit der Genehmigung wechselt die Division."),
                ]),

            new Article("art-administration-disziplinar", "disziplinarwesen", "Disziplinarwesen",
                "Ermittlungsverfahren einleiten, aussetzen und mit Einstellung oder Verfügung abschließen.",
                """
                <p>Ein <strong>Disziplinarverfahren</strong> leitet die Administration unter
                <em>Ermittlungsverfahren</em> ein: Agent wählen, Anlass beschreiben. Bei Trainees und Agents in der
                Probezeit reicht die <strong>vereinfachte Anhörung</strong>. Das Verfahren bekommt ein Aktenzeichen
                und eine eigene Akte mit Ermittlungsnotizen, Quellen, Remindern und Zeitstrahl.</p>
                <p>Läuft wegen derselben Sache ein Strafverfahren, lässt sich das Verfahren unter <em>Mehr</em> mit
                <em>Aussetzen</em> anhalten und später <em>Fortsetzen</em>. Eine vorläufige Suspendierung wird am
                Verfahren vermerkt. Solange es läuft, ist eine Beförderung gesperrt.</p>
                <p>Mit <em>Abschließen</em> endet es auf einem von zwei Wegen: <em>Einstellen</em> mit Begründung oder
                <em>Verfügung erlassen</em>, das ist die <strong>Disziplinarverfügung</strong> mit Maßnahme, Sachverhalt,
                Begründung und Belehrung. Beides lässt sich drucken.</p>
                <p>Der betroffene Agent sieht das laufende Verfahren nicht. Nach dem Abschluss bekommt er eine
                Benachrichtigung und findet das Ergebnis in seiner Personalakte. Verfahren gegen Mitglieder der
                Administration führt nur das Board, und wer mit dem Agenten in Beziehung steht, sieht das Verfahren
                nicht.</p>
                <p>Eine Maßnahme wie eine Degradierung setzt die Seite nicht selbst um. Das geschieht wie bisher in der
                Agenten-Verwaltung.</p>
                """,
                NavKey: "administration.ermittlungsverfahren",
                Steps:
                [
                    new Step("Gavel", "Verfahren einleiten",
                        "Agent und Anlass angeben. Bei Trainees ist die vereinfachte Anhörung vorgeschlagen."),
                    new Step("Comment", "Ermitteln",
                        "Notizen, Quellen und Reminder an der Verfahrensakte."),
                    new Step("TaskAlt", "Abschließen",
                        "Einstellen oder Verfügung erlassen. Der Agent wird benachrichtigt."),
                ]),

            new Article("art-administration-oeffentlichkeit", "oeffentlichkeit-und-parlament", "Öffentlichkeit und Parlament",
                "Pressemitteilungen und parlamentarische Anfragen.",
                """
                <p>Unter <em>Öffentlichkeitsarbeit</em> schreibt und veröffentlicht die Administration
                <strong>Pressemitteilungen</strong>, genau wie die Führung unter <em>Einstellungen</em>.</p>
                <p><strong>Parlamentarische Anfragen</strong> stellt das Parlament selbst über sein Partnerkonto, oder die
                Administration erfasst sie. Sie stehen unter <em>Parlamentarische Arbeit</em>. Jede Anfrage hat eine Frist
                von sieben Tagen, überschrittene Fristen sind hervorgehoben. Wer sie bearbeitet, übernimmt sie, schreibt
                eine Antwort und gibt sie frei. Erst dann sieht das Parlament die Antwort.</p>
                <p>Unter <em>Tickets</em> liest die Administration alle Anliegen und Beschwerden von Bürgern und die
                internen Tickets mit. Interne Notizen kann sie dort schreiben, dem Bürger antwortet weiter die
                Führung.</p>
                """,
                NavKey: "administration.presse"),

            new Article("art-parlament-anfragen", "parlamentarische-anfragen", "Parlamentarische Anfragen stellen",
                "Für Partnerkonten des Parlaments: Anfragen an das FIB und ihre Antworten.",
                """
                <p>Als Konto des <strong>Parlaments</strong> findest du im Menü <em>Parlamentarische Anfragen</em>.
                Dort stellst du eine Anfrage mit Titel und Text. Die Administration Division hat sieben Tage Zeit für
                die Antwort. Sobald sie freigegeben ist, bekommst du eine Benachrichtigung und liest sie auf derselben
                Seite.</p>
                """),
        ]);
}
