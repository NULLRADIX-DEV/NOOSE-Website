using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>What the leadership decides, watches and sets up.</summary>
internal static class LeadershipChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-leitung", "leitung", "Führung",
        "Freigaben, Konten, Beförderung, Dienstaufsicht, Partnerbehörden und Einstellungen.", "Shield",
        [
            new Article("art-freigaben", "freigaben", "Freigaben: wer wartet auf dich?",
                "Alle offenen Anträge an einer Stelle entscheiden.",
                """
                <p>Unter „Leitung“, „Eingang“ liegen „Freigaben“, „Bewerbungen“ und „Tickets“.</p>
                <p>„Freigaben“ zeigt dir einen Antrag nach dem anderen: neue Konten, Namen und Profilbilder, Beförderungen, Taskforces,
                Anordnungen, Hochstufungen, Ausschreibungen, Kopfgeld und Anfragen von Partnern. Links stehen alle auf einmal. Du blätterst
                mit „Vorige“ und „Nächste“ oder mit den Pfeiltasten.</p>
                <p>Du siehst nur, was du auch entscheiden darfst. Der Antragsteller bekommt danach eine Meldung.</p>
                """,
                NavKey: "admin.freigaben"),

            new Article("art-agenten-verwalten", "agenten-verwalten", "Konten freischalten und Rechte ändern",
                "Wer hereinkommt und was er darf.",
                """
                <p><strong>Neue Konten</strong> schaltest du unter „Freigaben“ frei. Du wählst dabei Dienstgrad und Abteilung und, wenn du willst,
                einen Paten.</p>
                <p><strong>Bestehende Konten</strong> änderst du unter „Leitung“, „Agenten-Verwaltung“: Konto öffnen, dann „Rechte ändern“. Unter
                „Mehr“ stehen „Namen ändern“, „Freigabe vergeben“ und „Sperren“.</p>
                <p>Wer darf was ändern?</p>
                <ul>
                <li><strong>Board und Admins</strong>: jeden Dienstgrad und jede Abteilung.</li>
                <li><strong>Section Chief und Deputy Section Chief</strong>: nur in der eigenen Abteilung und nur bis Special Agent in Charge.</li>
                <li><strong>Department</strong>: das Board und die Administration Division.</li>
                <li><strong>Admin-Rechte</strong>: nur Admins.</li>
                </ul>
                <p>Das HRT und ein Department gibt es erst ab Special Agent. Wer darunter fällt, verliert beides. Wer Deputy Section Chief wird,
                verliert sein Department ebenfalls.</p>
                <p>Nach jeder Änderung wird der Agent einmal abgemeldet. Sag ihm vorher Bescheid.</p>
                """,
                NavKey: "admin.agenten"),

            new Article("art-befoerderung", "befoerderung", "Beförderung",
                "Vom Antrag bis zum neuen Dienstgrad.",
                """
                <p>Beantragen dürfen Führung und Administration Division, in der Personalakte unter „Beförderungen“ mit „Beförderung
                beantragen“. Darfst du den Dienstgrad selbst vergeben, heißt der Knopf „Befördern“, und er gilt sofort.</p>
                <p><strong>Entscheiden</strong> darf das Board für alle. Ein Section Chief oder Deputy Section Chief entscheidet nur in der eigenen
                Abteilung und nur bis Special Agent in Charge.</p>
                <p><strong>Gesperrt</strong> ist eine Beförderung, solange ein Disziplinarverfahren läuft oder die letzte Beurteilung fehlt, schlecht
                ist oder älter als 14 Tage. „Beurteilung anfordern“ gibt den Verantwortlichen Bescheid. Fehlt nur die Beurteilung, kann das
                Board die Sperre mit einer Begründung aufheben.</p>
                <p>Wer Special Agent wird, braucht ein Department. Board und Administration Division wählen es gleich mit aus.</p>
                <p>Die Beförderung erscheint in Discord, sobald ein Kanal dafür eingerichtet ist. Welche Voraussetzungen gelten, regelt die
                „Dienstverordnung“. Das prüfst du selbst.</p>
                """,
                DiagramKey: "befoerderung"),

            new Article("art-einzelvergabe", "aap-und-rap-vergeben", "AAP und RAP einzeln vergeben",
                "Einem Agenten eine Freigabestufe öffnen, die er sonst nicht hätte.",
                """
                <p>AAP liest sonst nur die Administration Division, RAP nur das HRT. Braucht ein anderer Agent eine davon, vergibst du sie
                einzeln.</p>
                <ul>
                <li><strong>AAP</strong>: das Board, Admins und die Administration Division ab Deputy Section Chief.</li>
                <li><strong>RAP</strong>: das Board, Admins und die Leitung des HRT.</li>
                </ul>
                <p>Dir selbst kannst du nichts geben. Mit einer Kündigung endet die Freigabe. Eine Degradierung ändert nichts an ihr, dann
                entziehst du sie von Hand.</p>
                <p>Der Agent liest die Begründung in seiner Personalakte und wird einmal abgemeldet.</p>
                """,
                Steps:
                [
                    new Step("Badge", "Freigabe vergeben", "In der Personalakte unter „Freigaben“ auf „Freigabe vergeben“ klicken."),
                    new Step("Event", "Ende festlegen", "Tag und Uhrzeit eintragen oder „Unbefristet, bis sie entzogen wird“ einschalten."),
                    new Step("LockOpen", "Entziehen", "Geht dort jederzeit unter „Mehr“."),
                ]),

            new Article("art-dienstaufsicht", "dienstaufsicht", "Die Dienstaufsicht",
                "Ein Blatt für das Gespräch mit einem Agenten.",
                """
                <p>In der Personalakte unter „Dienstaufsicht“ stehen die Zahlen zu einem Agenten: wann er zuletzt da war, was er geschrieben hat,
                seine Reminder, Besprechungen, Belobigungen und Vermerke. Als Zeitraum wählst du 30, 90 oder 365 Tage.</p>
                <p>„Team“ daneben ist die Mitte aller Agenten: Die eine Hälfte liegt darüber, die andere darunter.</p>
                <p>Eine niedrige Zahl ist ein Grund nachzufragen, kein Urteil. Wer viel im Einsatz ist, schreibt weniger.</p>
                <p>Die „Druckansicht“ der Personalakte nimmt das Blatt mit.</p>
                """),

            new Article("art-inaktivitaet", "inaktivitaets-radar", "Wer ist inaktiv?",
                "Agenten, von denen die Seite lange nichts gesehen hat.",
                """
                <p>Unter „Personal“ zeigt der Führung links „Inaktiv“, wer schon lange nichts mehr auf dieser Seite getan hat. Tage, an denen
                jemand abgemeldet war, zählen nicht.</p>
                <p>Je nach Dauer schlägt die Seite etwas vor:</p>
                <ul>
                <li><strong>Ab 14 Tagen</strong>: „Nachfassen“ bittet den Agenten um eine Rückmeldung.</li>
                <li><strong>Ab 30 Tagen</strong>: „Vermerk schreiben“ für die Personalakte.</li>
                <li><strong>Ab 60 Tagen</strong>: „Kündigen“.</li>
                </ul>
                <p>Von selbst passiert nichts, du entscheidest. Die Tage stellst du in den „Einstellungen“ unter „Inaktivität“ ein.</p>
                <p>Die Seite sieht nicht, wer im Spiel aktiv ist. Frag deshalb immer zuerst nach.</p>
                """),

            new Article("art-wiedervorlagen-rueckstand", "wiedervorlagen-rueckstand", "Der Reminder-Rückstand",
                "Was in der Behörde liegen bleibt.",
                """
                <p>Unter „Leitung“, „Reminder-Rückstand“ stehen die überfälligen Reminder aller Agenten. Links wechselst du zu „Alle offenen“,
                „Der Führung gemeldet“ oder „Ohne Zuständigen“.</p>
                <p>Mit „Umhängen“ gibst du einen Reminder jemand anderem. Er muss die Akte lesen dürfen und bekommt eine Meldung.</p>
                <p>Ist ein Reminder sieben Tage überfällig, bekommt die Führung einmal Bescheid.</p>
                """,
                NavKey: "wiedervorlagen.rueckstand"),

            new Article("art-gegenaufklaerung", "gegenaufklaerung", "Gegenaufklärung",
                "Auffälliges Verhalten auf der Seite erkennen.",
                """
                <p>Unter „Analyse“, „Nachweis &amp; Gegenaufklärung“ stehen für die Führung zusätzlich „Lagebild“, „Agenten-Profil“,
                „Auffälligkeiten“ und „Regeln“.</p>
                <p>Eine Regel beschreibt, was auffällt, zum Beispiel viele Zugriffe in der Nacht. „Standard-Regeln“ holt einen fertigen Satz. Wen
                eine Regel träfe, siehst du beim Bearbeiten mit „Probelauf“.</p>
                <p>Neue Treffer kommen als Meldung, ohne Namen. Wer es ist, steht unter „Auffälligkeiten“. Meldet sich eine Regel zu oft, schalte
                bei ihr „Meldet sich in der Glocke“ aus.</p>
                <p>Ein Treffer ist ein Anlass hinzusehen, kein Vorwurf.</p>
                """),

            new Article("art-ausscheiden", "ausscheiden", "Kündigen und Arbeit übergeben",
                "Wenn ein Agent die Behörde verlässt.",
                """
                <p>Kündigen dürfen Führung und Administration Division in der Personalakte. Das Konto verliert sofort jeden Zugang. Akten und
                Einträge des Agenten bleiben.</p>
                <p>Danach öffnet sich „Arbeit übergeben“ von selbst: Aktenführungen, Reminder, Aufgaben, Vorgänge, Operationen, Taskforces und
                Informanten. Du kannst das auch später tun, in der Personalakte unter „Mehr“.</p>
                <p>Nicht übergeben werden offene Finanzierungen und Verpflegung. Sie enden mit der Kündigung.</p>
                <p>Kommt jemand zurück, meldet er sich mit demselben Discord-Konto an, und seine Personalakte ist noch da.</p>
                """,
                Steps:
                [
                    new Step("PersonOff", "Kündigen", "Begründung schreiben und das angezeigte Wort abtippen."),
                    new Step("MoveDown", "Nachfolger wählen", "Erst einen „Nachfolger für alles“, dann einzelne Einträge anders verteilen."),
                    new Step("TaskAlt", "Übergeben", "Jeder Nachfolger bekommt eine Meldung, was er übernommen hat."),
                ]),

            new Article("art-partner", "partner-freigaben", "Partnerbehörden",
                "Was LSPD, DoJ, LSMD und Parlament sehen.",
                """
                <p>Partner sehen zuerst <strong>nichts</strong>. Es gibt zwei Wege, ihnen etwas zu zeigen:</p>
                <ul>
                <li><strong>Eine einzelne Akte</strong> gibst du in der Akte unter „Mehr“ mit „Partner-Freigabe“ frei, für eine Behörde, eine
                Einheit oder ein Konto. Du kannst ein Ende festlegen, danach ist sie wieder zu.</li>
                <li><strong>Ganze Aktenarten</strong> gibt ein Admin in den „Einstellungen“ unter „Partnerbehörden“ frei. Das gilt auch für Akten, die
                erst später entstehen.</li>
                </ul>
                <p>Dort steht auch, was eine Behörde nie sieht und welche Funktionen sie hat, etwa die FIBI-Rechtsauskunft oder den Funkplan.</p>
                <p>Partner lesen nur Akten auf „Offen“. Stufst du eine Akte höher, ist sie für sie sofort weg.</p>
                <p>Bittet eine Behörde um eine Akte, steht das unter „Freigaben“, „Partner fragen“. Du wählst die passende Akte aus und klickst auf
                „Freigeben“.</p>
                """,
                DiagramKey: "partner-freigabe"),

            new Article("art-einstellungen", "einstellungen", "Einstellungen",
                "Wo die Führung die Seite einrichtet.",
                """
                <p>Unter „Leitung“, „Einstellungen“ suchst du am besten nach einem Stichwort, zum Beispiel „Logo“ oder „Tags“, und drückst Enter.
                Links stehen auch alle Bereiche: Website, Meldungen, Akten, Vorlagen, Dienststelle, FIBI, Öffentliche Seite und
                Bekanntmachungen.</p>
                <p>Eine Änderung gilt erst, wenn du auf „Speichern“ klickst. Solange „Noch nicht gespeichert“ dasteht, ist nichts passiert.</p>
                <p>Mit diesen dreien änderst du viel auf einmal: dem Wartungsmodus, dem Not-Aus für die öffentliche Seite und den Werten für den
                Bedrohungs-Score.</p>
                <p>Die Aufsicht liest nur mit. Manche Abschnitte sieht oder ändert nur ein Admin.</p>
                """,
                NavKey: "einstellungen"),

            new Article("art-module", "module-und-notaus", "Die öffentliche Seite abschalten",
                "Einzelne Module und der Not-Aus.",
                """
                <p>Fahndung, Hinweise, Tickets, Presse und die anderen Teile der öffentlichen Seite schaltet ein Admin einzeln in den
                „Einstellungen“ unter „Module und Not-Aus“. Wer eine abgeschaltete Seite öffnet, liest dort nur einen kurzen Hinweis.</p>
                <p>Der <strong>Not-Aus</strong> schließt alles auf einmal und wirkt sofort. Die einzelnen Schalter bleiben stehen. Nimmst du ihn
                zurück, ist alles wie vorher.</p>
                <p>„Zurückziehen“ geht immer, auch bei geschlossenem Not-Aus.</p>
                """),

            new Article("art-discord-rollen", "discord-rollen", "Discord-Rollen vergeben lassen",
                "Der Bot hält die Rollen im Discord aktuell.",
                """
                <p>In den „Einstellungen“ unter „Discord-Rollen“ legt ein Admin fest, welche Rolle zu welchem Dienstgrad, zu welcher Abteilung und zu
                welchem Department gehört. Der Bot setzt und entfernt sie dann von selbst, nach jeder Änderung und alle fünf Minuten.</p>
                <p>Rollen, die hier nicht eingetragen sind, fasst er nicht an. Ändere eingetragene Rollen deshalb hier und nicht von Hand im Discord.</p>
                <p>Soll eine Rolle nur für einen Dienstgrad im HRT gelten, trag sie unter „Dienstgrade in HRT“ ein, nicht unter „Dienstgrade in allen
                Einheiten“.</p>
                """,
                Steps:
                [
                    new Step("AdminPanelSettings", "Bot vorbereiten", "Er braucht das Recht, Rollen zu verwalten. Seine eigene Rolle muss über allen anderen stehen."),
                    new Step("Rule", "Rollen zuordnen", "Zu jedem Eintrag die passenden Rollen wählen und speichern."),
                    new Step("Visibility", "Probelauf", "„Probelauf starten“ zeigt, was sich ändern würde. In Discord passiert dabei nichts."),
                    new Step("ToggleOn", "Einschalten", "Stimmt die Liste, „Rollenabgleich“ einschalten."),
                ]),

            new Article("art-direktnachrichten", "direktnachrichten", "Direktnachrichten vom Bot",
                "Wem der Bot in Discord schreiben darf.",
                """
                <p>In den „Einstellungen“ unter „Direktnachrichten“ stehen drei Schalter. Am Anfang sind alle aus, ändern kann sie nur ein Admin.</p>
                <ul>
                <li>„Agenten“: Sie bekommen ihre Pings vom Bot. Was genau, wählt jeder in seinem Profil.</li>
                <li>„Bewerber“: Der Bot sagt Bescheid, wenn sich an ihrer Bewerbung etwas tut.</li>
                <li>„Bürger“: Der Bot meldet eine Antwort oder Entscheidung, wenn der Bürger das möchte.</li>
                </ul>
                <p>Es sind kurze, feste Sätze mit einem Link, ohne Namen und ohne Ergebnis. Der Bot erreicht nur, wer mit ihm auf demselben Server ist
                und Direktnachrichten erlaubt.</p>
                <p>Meldungen aufs Handy schaltet ein Admin unter „Handy“ ein.</p>
                """),

            new Article("art-lageberichte", "lageberichte", "Lageberichte",
                "Der Bericht, den die Seite jeden Monat selbst schreibt.",
                """
                <p>Einmal im Monat hält die Seite die Zahlen der Statistik als Lagebericht fest. Führung und Aufsicht finden ihn unter „Analyse“,
                „Statistik“, „Lageberichte“. „Bericht für diesen Monat erzeugen“ macht sofort einen.</p>
                <p>Einen Bericht für die Öffentlichkeit schreibst du selbst, in den „Einstellungen“ unter „Lageberichte“.</p>
                """),

            new Article("art-nutzungsstatistik", "nutzungsstatistik", "Nutzung und Ladezeiten",
                "Welche Funktionen gebraucht werden und was wir nie speichern.",
                """
                <p>Admins sehen in der „Statistik“ unter „Nutzung“, welche Funktionen oft und welche nie benutzt werden, und unter „Ladezeiten“, wie
                schnell Seiten öffnen.</p>
                <p><strong>Gespeichert</strong> werden die Funktion, der Tag und wie viele Agenten es waren. Bei weniger als drei Agenten bleibt die Zahl
                verdeckt.</p>
                <p><strong>Nie gespeichert</strong> werden dein Name, die Akte, dein Suchwort und die Uhrzeit.</p>
                <p>Willst du nicht mitgezählt werden, schalte im Profil unter „Meine Nutzung“ den Schalter „Meine Nutzung anonym mitzählen“ aus.</p>
                """),

            new Article("art-handbuch-pflegen", "handbuch-pflegen", "Handbuch und Glossar pflegen",
                "Für Führung und Administration Division.",
                """
                <p>Führung und Administration Division ändern Artikel direkt hier. „Neuer Artikel“ steht neben der Suche, „Neues Kapitel“
                daneben unter „Mehr“ und „Neuer Begriff“ im Glossar. Einen Artikel änderst du in der Liste seines Kapitels, unter „Mehr“ mit
                „Bearbeiten“.</p>
                <p>Schreib die Bedienung in das Feld „Anleitung“ und eure Regeln für das Spiel in „Im Rollenspiel bedeutet das …“.</p>
                <p><strong>Achtung:</strong> Speicherst du einen mitgelieferten Artikel, bleibt er so, wie du ihn geschrieben hast. Neue Fassungen aus
                einem Update kommen dort nicht mehr an, du hältst ihn ab dann selbst aktuell.</p>
                """),
        ]);
}
