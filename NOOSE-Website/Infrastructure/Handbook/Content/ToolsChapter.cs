using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Looking things up, asking FIBI and reading the figures.</summary>
internal static class ToolsChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-werkzeuge", "werkzeuge", "Nachschlagen & Auswerten",
        "Dienstverordnung, Gesetze, Dokumente, Funkplan, FIBI, Statistik und der Bot.", "Handyman",
        [
            new Article("art-dienstverordnung", "dienstverordnung", "Dienstverordnung",
                "Die Regeln lesen und zur Kenntnis nehmen.",
                """
                <p>Die Dienstverordnung liegt oben unter „Nachschlagen“. Nur dort steht, was gilt. Dieses Handbuch erklärt nur die
                Bedienung.</p>
                <p>Sie ist eine lange Seite zum Durchlesen. Die Liste links zeigt die Abschnitte und wandert beim Lesen mit. Ein Klick
                springt an die Stelle.</p>
                <p>Das Suchfeld findet Wörter in Überschriften und im Text. Ein Treffer führt direkt zum Absatz.</p>
                <p><strong>Neu für dich</strong> steht an jedem Absatz, den du noch lesen musst. Bestätige ihn mit „Zur Kenntnis genommen“.
                „Alle gelesen“ bestätigt alle, die dort stehen. Ändert sich ein Absatz, musst du ihn neu bestätigen, außer es war nur ein
                Schreibfehler.</p>
                <p>„Fassungen und Verknüpfungen“ unter einem Absatz zeigt frühere Fassungen und was sich geändert hat.</p>
                <p>Absätze schreibt die Führung, Abschnitte legt das Board an.</p>
                """,
                NavKey: "dienstverordnung"),

            new Article("art-gesetze", "gesetzbuch", "Die Gesetzbücher",
                "Paragrafen finden und Akten damit verknüpfen.",
                """
                <p>Unter „Nachschlagen“, „Gesetzbuch“ stehen alle Gesetzbücher in einem Regal. Ein Klick schlägt ein Buch auf. Du blätterst
                mit den Pfeilen, den Pfeiltasten oder durch Wischen.</p>
                <p>Das Suchfeld über dem Regal durchsucht alle Bücher, das Suchfeld im Buch nur dieses.</p>
                <p>„Mehr“ neben einem Paragrafen zeigt die verknüpften Akten und die Druckansicht. „Paragraf anheften“ legt ihn unten unter
                „Favoriten“.</p>
                <p>Bücher und Paragrafen schreibt die Führung. Was Bürger davon lesen können, stellt sie in den „Einstellungen“ unter
                „Gesetzesauszüge“ ein.</p>
                """,
                NavKey: "gesetze"),

            new Article("art-dokumente", "dokumenten-bibliothek", "Dokumenten-Bibliothek",
                "Texte und Dateien, die zu keiner einzelnen Akte gehören.",
                """
                <p>In der Bibliothek unter „Nachschlagen“ liegen Berichte, Leitfäden und Formulare. Links wechselst du zwischen „Dokumente“
                und „Dateien“.</p>
                <p>Mit „Neues Dokument“ schreibst du eines. „Mit Vorlage beginnen“ füllt den Text vor, Name und Datum setzt die Seite selbst
                ein. „Datei hochladen“ legt eine PDF, ein Bild oder ein Office-Dokument ab.</p>
                <p>Jedes Dokument hat eine Freigabestufe. Sie entscheidet, wer es findet und liest.</p>
                <p>Wie du ein Dokument aus Google holst, steht unter „Aus Google übernehmen“.</p>
                """,
                NavKey: "dokumente"),

            new Article("art-funkplan", "funkplan", "Funkplan",
                "Wer funkt auf welchem Kanal, und wem gehört eine Frequenz?",
                """
                <p>Der Funkplan liegt unter „Nachschlagen“. Er zeigt „Eigene Kanäle“, „Partnerbehörden“, „Sonstige Kanäle“ und
                „Fraktionen“.</p>
                <p>Hast du eine Frequenz aufgeschnappt, tipp sie ins Suchfeld. Komma und Punkt sind egal: 411,7 findet 411.7. Das klappt auch
                mit Strg+K.</p>
                <p>Einen Kanal legst du mit „Neuer Kanal“ an. Die Frequenz einer <strong>Fraktion</strong> änderst du in ihrer Akte im Feld
                „Funk“, der Funkplan zeigt sie dann von selbst.</p>
                <p>Einen Kanal, der zu einer Taskforce gehört, sehen nur ihre Agenten, die Führung und die Aufsicht.</p>
                """,
                RoleplayHtml: """
                <p>Wer auf einer fremden Frequenz sendet, gibt sich zu erkennen. Zuhören tust du auf eigenes Risiko.</p>
                """,
                NavKey: "funk"),

            new Article("art-noosei", "noosei", "FIBI fragen",
                "Die KI der Behörde: was sie kann und was nicht.",
                """
                <p>FIBI beantwortet Fragen zu unseren Akten in normaler Sprache, zum Beispiel „Was wissen wir über die Vagos?“ oder
                „Was fehlt noch in meiner Ermittlung?“. Du findest sie
                unten mit „FIBI fragen“ oder unter „Analyse“, „FIBI“.</p>
                <ul>
                <li><strong>FIBI liest nur, was du lesen darfst.</strong> Auf andere Akten weist sie nicht hin.</li>
                <li><strong>FIBI ändert nichts allein.</strong> Bittest du um einen Reminder, eine Aufgabe oder eine Verknüpfung, schlägt sie
                sie vor. Erst „Übernehmen“ trägt sie ein.</li>
                <li><strong>FIBI kann sich irren.</strong> Unter der Antwort stehen die gelesenen Akten. Öffne sie und prüf nach.</li>
                </ul>
                <p>Deine Unterhaltungen siehst nur du. Das Board kann einzelne Anfragen im Protokoll nachlesen.</p>
                <p>In vielen Akten fasst „Kurzbrief erstellen“ unter „Kurzbrief“ das Wichtigste zusammen.</p>
                """,
                DiagramKey: "noosei-grenzen",
                NavKey: "ki"),

            new Article("art-kontingent", "kontingent", "Dein Kontingent für FIBI",
                "Warum FIBI nicht unbegrenzt antwortet.",
                """
                <p>Jeder Agent hat für jede Woche ein Kontingent. Lange Fragen und Antworten verbrauchen mehr als kurze. Den Stand siehst du
                unter „FIBI“ bei „Mein Kontingent“.</p>
                <p>Ist es leer, wartest du bis zur nächsten Woche. Ab und zu ist FIBI <strong>geschenkt</strong>, dann zählt nichts mit. Das steht
                beim Eingabefeld.</p>
                <p>Eine genaue Frage kostet weniger als fünf ungefähre. Willst du nur eine Akte finden, nimm die Suche. Die ist schneller und
                kostet nichts.</p>
                """),

            new Article("art-statistik", "statistik", "Statistik",
                "Zahlen über den Bestand.",
                """
                <p>Unter „Analyse“, „Statistik“ wählst du links ein Thema und den Zeitraum. Im „Überblick“ findest du unter „Mehr“ den Druck und die
                Tabellen als CSV.</p>
                <p>Gezählt wird nur, was du lesen darfst. Zwei Agenten können deshalb verschiedene Zahlen sehen.</p>
                <p>Die Themen zu Geld, Dienststelle und Lageberichten sehen nur die Führung und die Aufsicht.</p>
                """,
                NavKey: "statistik"),

            new Article("art-nachweis", "nachweis", "Chronik und Protokolle",
                "Wer hat wann was getan?",
                """
                <p>Unter „Analyse“, „Nachweis &amp; Gegenaufklärung“ stehen links:</p>
                <ul>
                <li>„Chronik“: was in der Behörde passiert ist. Die liest jeder Agent.</li>
                <li>„Änderungen“: jede Änderung an einer Akte, mit altem und neuem Wert.</li>
                <li>„Zugriffe“: wer welche Akte geöffnet hat.</li>
                </ul>
                <p>Änderungen und Zugriffe lesen nur die Führung und die Aufsicht. Einträge zu Akten, die du nicht lesen darfst, fehlen.</p>
                <p>Für eine einzelne Akte reicht ihr „Zeitstrahl“.</p>
                """,
                NavKey: "chronik"),

            new Article("art-druck", "druckansichten", "Drucken",
                "Eine Akte auf Papier oder als PDF.",
                """
                <p>In fast jeder Akte steht unter „Mehr“ der Eintrag „Drucken“. Er öffnet eine schlichte Ansicht, die dein Browser druckt oder als
                PDF speichert.</p>
                <p>Auf dem Ausdruck steht nur, was du selbst lesen darfst. Er verlässt aber das Haus. Überleg dir, wer ihn danach in der Hand
                hält.</p>
                """),

            new Article("art-discord-bot", "discord-bot", "Der FIB-Bot in Discord",
                "Akten, Dienstwissen und deine Schicht als Befehle.",
                """
                <p>Tippe auf dem FIB-Server oder in einer Direktnachricht an den Bot einen Schrägstrich. Discord zeigt dir dann alle Befehle. Der
                Bot antwortet mit deinen Rechten, und die Antwort siehst nur du. Mit „teilen“ sieht sie der ganze Kanal.</p>
                <p>Auf dem Server zeigt er nur Akten auf „Offen“ und FAP. Strengere bekommst du in der Direktnachricht, wenn du sie lesen
                darfst.</p>
                <table>
                <thead><tr><th>Befehl</th><th>Was er tut</th></tr></thead>
                <tbody>
                <tr><td>/akte, /fraktion, /route, /suche</td><td>eine Akte finden</td></tr>
                <tr><td>/fahndung, /kopfgeld</td><td>wer gesucht wird und für wie viel</td></tr>
                <tr><td>/gesetz, /dvo, /funk, /lage</td><td>nachschlagen</td></tr>
                <tr><td>/fibi</td><td>FIBI fragen</td></tr>
                <tr><td>/fib, /aufgaben, /termine, /meine-reminder</td><td>was bei dir ansteht, auch offene Bestätigungen</td></tr>
                <tr><td>/abmeldung</td><td>dich abmelden oder die Abmeldung beenden</td></tr>
                <tr><td>/notiz, /reminder, /aufgabe</td><td>etwas eintragen</td></tr>
                <tr><td>/schusswaffe, /alarm</td><td>Schusswaffengebrauch melden, Einsatzalarm auslösen</td></tr>
                <tr><td>/agent, /abgemeldet</td><td>wer ist das, wer fehlt</td></tr>
                <tr><td>/offen, /inaktiv</td><td>nur für die Führung</td></tr>
                </tbody>
                </table>
                <p>Eine Nachricht aus Discord hängst du an eine Akte: Rechtsklick darauf, „Apps“, „An Akte hängen“. Ein Rechtsklick auf einen
                Nutzer zeigt mit „Agentenprofil“, wer das ist.</p>
                """),

            new Article("art-aktivitaeten", "dienst-aktivitaeten", "Dienst-Aktivitäten (Archiv)",
                "Alte Einsatzvermerke zum Nachlesen.",
                """
                <p>Bis November 2026 standen Einsätze als Dienst-Aktivität in der Akte. Neue gibt es nicht mehr, ein Einsatz ist jetzt eine
                <strong>Operation</strong>.</p>
                <p>Die alten Einträge kannst du weiter lesen. Du findest sie in der Akte der Fraktion.</p>
                """,
                NavKey: "aktivitaeten"),

            new Article("art-neuerungen", "neuerungen", "Neuerungen",
                "Was sich an dieser Seite geändert hat.",
                """
                <p>Unter „Hilfe“, „Neuerungen“ liest du, was mit jedem Update neu, verbessert oder behoben ist. Links wählst du ein älteres
                Update oder grenzt auf einen Bereich ein. Neues seit deinem letzten Besuch ist hervorgehoben.</p>
                <p>Nach einem Update zeigt dir die Seite die neuen Zeilen einmal in einem kleinen Fenster.</p>
                """,
                NavKey: "neuerungen"),

            new Article("art-feedback", "feedback", "Feedback geben",
                "Wenn etwas fehlt oder nicht funktioniert.",
                """
                <p>Unter „Hilfe“, „Feedback“ meldest du Fehler, Ideen und Wünsche. Schreib dazu, was du tun wolltest und was stattdessen
                passiert ist.</p>
                <p>Steht auf einer Fehlerseite eine Nummer wie F-7K3QM, schreib sie mit. Dann lässt sich der Fehler sofort finden.</p>
                <p>Antworten liest du unter „Meine Meldungen“. Alle Meldungen kann jeder Agent mitlesen.</p>
                """,
                NavKey: "feedback"),
        ]);
}
