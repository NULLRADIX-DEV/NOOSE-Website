using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Recruiting, tests and the workspace of the Administration Division.</summary>
internal static class AdministrationChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-administration", "administration-division", "Administration Division",
        "Bewerbungen, Tests, Personalwesen, Disziplin, Presse und Parlament.", "AssuredWorkload",
        [
            new Article("art-administration", "arbeitsbereich-administration", "Der Arbeitsbereich der Administration",
                "Übersicht, Chat und wer dazugehört.",
                """
                <p>Unter „Leitung“, „Administration“ arbeiten die Mitglieder der Administration Division, das Board und Admins. Die „Übersicht“ zeigt,
                was offen ist. Ein Klick öffnet die Aufgabe.</p>
                <p>Links unter „Allgemeines“ findest du:</p>
                <ul>
                <li>„Informationen“: Zuständigkeiten, Abläufe und Ansprechpartner.</li>
                <li>„Chat“: Neues steht unter der Linie „Neu seit deinem letzten Besuch“.</li>
                <li>„Zugeteilte Agents“: wer dazugehört und wer noch kein Department hat. Mit „Department wählen“ gibst du ihm eines.</li>
                <li>„Personalbeziehungen“: Ehen, Beziehungen und enge Verwandtschaft unter Agenten.</li>
                </ul>
                <p>Wer mit jemandem in einer Personalbeziehung steht, darf ihn weder befördern noch beurteilen, ehren oder kündigen. Die Seite lehnt das
                ab, dann übernimmt jemand anderes.</p>
                """,
                NavKey: "administration"),

            new Article("art-bewerbungen", "bewerbungen", "Bewerbungen bearbeiten",
                "Vom Eingang bis zur Entscheidung.",
                """
                <p>Bewerbungen liegen unter „Leitung“, „Eingang“, „Bewerbungen“. Bearbeiten dürfen sie die Administration Division und das Board.
                Die Liste zeigt zuerst die offenen, links unter „Alle Bewerbungen“ stehen auch die entschiedenen.</p>
                <p>Oben auf der Bewerbung steht der Verlauf und darunter immer der nächste Schritt mit seinem Knopf. Anschreiben, Referenzen,
                eigene Auskünfte, Test, Entscheidung und Bewerbungssperre folgen auf derselben Seite. Alles andere liegt unter „Mehr“, und „Nächster
                offener Fall“ bringt dich weiter.</p>
                <p><strong>Sicherheitsüberprüfung:</strong> „Zur Sicherheitsüberprüfung“ führt auf ihre eigene Seite. Dort verknüpfst du die
                Personenakte und trägst das Ergebnis ein. Geburtsdatum, Arbeitgeber und Anhang stehen links unter „Angaben“.</p>
                <p><strong>Chat:</strong> Er steht am Rechner rechts neben der Bewerbung, am Handy darunter. Wähl über dem Feld, ob der Bewerber sie liest oder nur wir. Dein Name wird geschwärzt.</p>
                <p><strong>Bewertung:</strong> Wer beim Gespräch dabei war, gibt je Kategorie 1 bis 10 Punkte. Was die anderen vergeben haben, siehst du
                erst nach deiner eigenen Bewertung.</p>
                <p><strong>Was der Bewerber sieht:</strong> Test und Gespräch heißen bei ihm beide „Auswahlverfahren“. So erfährt er nicht vorab, ob der
                Test gut war.</p>
                <p><strong>Andere Stelle:</strong> Passt jemand besser woanders hin, wähle unter „Mehr“ „Auf andere Stelle verschieben“. Der Stand
                bleibt erhalten, und der Bewerber erfährt die neue Stelle. Das geht nur, solange die Bewerbung läuft.</p>
                <p>„Wieder öffnen“ holt eine entschiedene Bewerbung zurück. Steht „Nicht streamen“ daran, darf niemand die Bearbeitung im Stream
                zeigen.</p>
                """,
                DiagramKey: "bewerbung-ablauf",
                NavKey: "bewerbungen",
                Steps:
                [
                    new Step("Inbox", "Übernehmen", "Lesen und „Mir zuweisen“. Das Dokument für die Überprüfung entsteht dabei von selbst."),
                    new Step("Security", "Sicherheitsüberprüfung", "Personenakte suchen und verknüpfen, dann „Sicherheit bestanden“ oder „Sicherheit nicht bestanden“."),
                    new Step("Quiz", "Test", "„Test zuweisen“ und nach der Abgabe „Test korrigieren“."),
                    new Step("RecordVoice", "Gespräch", "„Zum Gespräch einladen“ und den Termin über die Nachrichten abmachen."),
                    new Step("HowToReg", "Entscheiden", "„Bewerbung annehmen“ oder „Ablehnen“. Die Führung macht daraus mit „Zum Agent hochstufen“ ein Konto."),
                ]),

            new Article("art-stellen", "stellen", "Stellen ausschreiben",
                "Was auf der Karriereseite steht und wie sich Agenten intern bewerben.",
                """
                <p>Auf der Seite „Bewerbungen“ stehen links unter „Stellen“ alle Ausschreibungen. Eine neue Stelle ist ein Entwurf, bis du auf „Ausschreiben“
                klickst. „Schließen“ nimmt sie von der Karriereseite. Hat sie eine Frist, passiert das am Tag danach von selbst.</p>
                <p>Jeder kann sich nur auf <strong>eine Stelle</strong> gleichzeitig bewerben.</p>
                <p>Unter „Für wen?“ legst du fest, ob sich auch <strong>Agenten im Dienst</strong> bewerben können. Sie behalten dabei ihr Konto. Eine
                Ablehnung sperrt sie nicht.</p>
                <p><strong>Mündlich bewerben</strong> geht ohne Anschreiben und ohne Test. Ob die Karriereseite das anbietet, stellst du links unter
                „Automatik“ ein.</p>
                """,
                Steps:
                [
                    new Step("Add", "Anlegen", "Auf „Stelle anlegen“ klicken, Titel, Art und Frist eintragen."),
                    new Step("Edit", "Beschreiben", "Aufgaben, Angebot und Anforderungen, jeder Punkt in einer eigenen Zeile."),
                    new Step("Campaign", "Ausschreiben", "Ab dann steht sie öffentlich."),
                ]),

            new Article("art-sperren", "bewerbungssperren", "Bewerbungssperren",
                "Wer sich gerade nicht bewerben kann.",
                """
                <p>Nach einer Ablehnung, einer geschlossenen Bewerbung oder einer nicht bestandenen Sicherheitsüberprüfung ist das Discord-Konto <strong>14
                Tage</strong> gesperrt. Das passiert von selbst und gilt für alle Stellen.</p>
                <p>Alle Sperren stehen auf der Seite „Bewerbungen“ links unter „Sperren“. Dort änderst du das Datum oder hebst eine Sperre auf.</p>
                <p>Wer nie wieder kommen soll, kommt auf die <strong>Blacklist</strong>. Das machst du in der Bewerbung unter „Bewerbungssperre“ mit „Auf
                Blacklist setzen“.</p>
                """),

            new Article("art-eignungstest", "eignungstest", "Der Eignungstest",
                "Bewerber testen und ohne Namen korrigieren.",
                """
                <p>Den Test wählst du in der Bewerbung über „Test zuweisen“ aus einer Liste, auch mehrere nacheinander. Die Zeit läuft, sobald der Bewerber ihn startet.</p>
                <ul>
                <li>„Zeit verlängern“ gibt ihm mehr Minuten.</li>
                <li>„Test neu freigeben“ löscht seine Antworten und beginnt von vorn.</li>
                </ul>
                <p>Korrigiert wird <strong>ohne Namen</strong>: Auf der Seite „Bewerbungen“ öffnest du „Korrektur“. Wer die Abgabe geschrieben hat, erfährst
                du erst nach dem Abschluss.</p>
                """),

            new Article("art-tests-vergeben", "tests-vergeben", "Interne Tests anlegen und vergeben",
                "Fragen schreiben, Tests zuweisen und korrigieren.",
                """
                <p>Administration Division und Board sehen unter „Interne Tests“ links auch „Zuweisungen &amp; Korrektur“ und „Katalog“.</p>
                <p>Der Katalog gilt für Agenten und Bewerber. In den „Einstellungen“ eines Tests bestimmst du unter „Verwendung“, für wen er ist. Dort
                stehen auch Zeit, Bestehensgrenze, gesperrte Seiten und das Ausbildungsmodul, das beim Bestehen abgehakt wird.</p>
                <p><strong>Fragen je Versuch:</strong> Hat ein interner Test viele Fragen, lässt du je Versuch nur einige davon ziehen, auf Wunsch je
                Kategorie. Fragen, die ein Agent schon hatte, kommen seltener.</p>
                <p>Bei der <strong>Korrektur</strong> sind Fragen mit Lösung schon bewertet. Den Rest bewertest du von Hand und klickst dann auf „Korrektur
                abschließen“. Das Ergebnis steht danach in der Personalakte.</p>
                """,
                Steps:
                [
                    new Step("Add", "Test anlegen", "Im „Katalog“ auf „Test anlegen“ klicken und mit „Frage hinzufügen“ die Fragen schreiben."),
                    new Step("AssignmentInd", "Zuweisen", "Mit „Test zuweisen“ einzelne Agenten oder eine Gruppe wählen, auf Wunsch mit Frist."),
                    new Step("FactCheck", "Korrigieren", "Abgaben stehen unter „Zuweisungen & Korrektur“."),
                ]),

            new Article("art-administration-personalgewinnung", "personalgewinnung", "Sicherheitsüberprüfungen im Blick",
                "Welche Überprüfungen gerade laufen.",
                """
                <p>In der „Administration“ unter „Sicherheitsüberprüfungen“ stehen alle Bewerbungen, die gerade überprüft werden, und die Ergebnisse des
                letzten Monats. Ein Klick öffnet die Bewerbung.</p>
                """,
                NavKey: "administration.sicherheitspruefungen"),

            new Article("art-administration-personalwesen", "personalwesen", "Personalwesen",
                "Beurteilungen, Versetzungen, Auszeichnungen und Dienstzeugnisse.",
                """
                <ul>
                <li>„Beurteilungen“: wer seit 14 Tagen keine oder zuletzt eine schlechte Note hat. Beides sperrt eine Beförderung.</li>
                <li>„Beförderungen“: alle offenen Anträge. Entschieden wird in der Personalakte.</li>
                <li>„Auszeichnungen“: Vorschläge aus dem Haus. Du klickst auf „Verleihen“ oder „Ablehnen“.</li>
                <li>„Dienstzeugnisse“: Mit „Ausstellen“ schreibst du eines, zum Beispiel beim Ausscheiden. Die Note schlägt die Seite aus den Beurteilungen
                vor.</li>
                <li>„Schusswaffengebrauch“: alle Meldungen der Agenten.</li>
                </ul>
                <p>Eine <strong>Versetzung</strong> in die andere Abteilung läuft in drei Schritten. Beantragen kann sie auch der Agent selbst, in seiner
                Personalakte unter „Administration“.</p>
                """,
                NavKey: "administration.beurteilungen",
                Steps:
                [
                    new Step("SwapHoriz", "Beantragen", "Neue Abteilung wählen und begründen."),
                    new Step("RecordVoiceOver", "Anhören", "Mit „Anhörung festhalten“ aufschreiben, was der Agent dazu sagt."),
                    new Step("TaskAlt", "Entscheiden", "Das Board genehmigt oder lehnt ab."),
                ]),

            new Article("art-administration-disziplinar", "disziplinarwesen", "Disziplinarverfahren",
                "Einleiten, ermitteln und abschließen.",
                """
                <p>Verfahren stehen in der „Administration“ unter „Ermittlungsverfahren“, abgeschlossene unter „Disziplinarverfügungen“.</p>
                <p>Der Betroffene sieht das Verfahren erst, wenn es abgeschlossen ist. Dann bekommt er eine Meldung. Solange es läuft, ist seine Beförderung
                gesperrt.</p>
                <p>Läuft wegen derselben Sache ein Strafverfahren, hältst du es unter „Mehr“ mit „Aussetzen“ an.</p>
                <p>Verfahren gegen Mitglieder der Administration führt nur das Board. Eine Maßnahme wie eine Degradierung trägst du danach selbst in der
                „Agenten-Verwaltung“ ein.</p>
                """,
                NavKey: "administration.ermittlungsverfahren",
                Steps:
                [
                    new Step("Gavel", "Einleiten", "Agent wählen und den Anlass beschreiben. Bei Trainees und in der Probezeit reicht die vereinfachte Anhörung."),
                    new Step("Comment", "Ermitteln", "Notizen, Quellen und Reminder in der Akte des Verfahrens sammeln."),
                    new Step("TaskAlt", "Abschließen", "„Einstellen“ oder „Verfügung erlassen“ wählen und begründen."),
                ]),

            new Article("art-administration-oeffentlichkeit", "oeffentlichkeit-und-parlament", "Öffentlichkeit und Parlament",
                "Pressemitteilungen, Anfragen und Tickets.",
                """
                <p>Unter „Öffentlichkeitsarbeit“ schreibt die Administration Pressemitteilungen.</p>
                <p>Unter „Parlamentarische Arbeit“ stehen Anfragen des Parlaments. Die Frist ist sieben Tage. Übernimm die Anfrage, schreib die Antwort und
                gib sie frei. Erst dann liest sie das Parlament.</p>
                <p>Unter „Tickets“ liest die Administration mit und schreibt Notizen. Dem Bürger antwortet die Führung.</p>
                """,
                NavKey: "administration.presse"),

            new Article("art-parlament-anfragen", "parlamentarische-anfragen", "Für das Parlament: Anfragen stellen",
                "So kommt eine Anfrage zum FIB und die Antwort zurück.",
                """
                <p>Konten des Parlaments haben im Menü „Parlamentarische Anfragen“. Mit „Anfrage stellen“ schreiben sie Titel und Frage. Das FIB hat sieben
                Tage Zeit. Ist die Antwort freigegeben, kommt eine Meldung, und sie steht auf derselben Seite.</p>
                """),
        ]);
}
